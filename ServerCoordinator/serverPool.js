'use strict';

const crypto = require('crypto');
const { spawn } = require('child_process');

class DedicatedServerPool {
  constructor({
    gameServerBin = '',
    publicHost = '',
    coordinatorInternalUrl = 'http://127.0.0.1:8080',
    udpPortStart = 7777,
    maxConcurrentMatches = 4,
    noShowTimeoutSeconds = 45,
    maxMatchDurationMs = 90 * 60 * 1000,
    serverVersion = '0.27.0',
    mockServerMode = false,
    onMatchProcessExited = null
  } = {}) {
    this.gameServerBin = gameServerBin;
    this.publicHost = publicHost;
    this.coordinatorInternalUrl = coordinatorInternalUrl;
    this.udpPortStart = udpPortStart;
    this.maxConcurrentMatches = Math.max(1, maxConcurrentMatches);
    this.noShowTimeoutSeconds = noShowTimeoutSeconds;
    this.maxMatchDurationMs = maxMatchDurationMs;
    this.serverVersion = serverVersion;
    this.mockServerMode = mockServerMode;
    this.onMatchProcessExited = onMatchProcessExited;

    this.activeByPort = new Map();
    this.activeByMatchId = new Map();
  }

  hasFreeSlot() {
    return this.activeByPort.size < this.maxConcurrentMatches;
  }

  _allocateFreePort() {
    for (let offset = 0; offset < this.maxConcurrentMatches; offset++) {
      const port = this.udpPortStart + offset;
      if (!this.activeByPort.has(port)) {
        return port;
      }
    }
    return null;
  }

  allocateMatch({ queue, bluePlayer, redPlayer, seed }) {
    const port = this._allocateFreePort();
    if (port === null) return null;

    const matchId = `m_${Date.now().toString(36)}_${crypto.randomBytes(4).toString('hex')}`;
    const blueToken = crypto.randomBytes(16).toString('hex');
    const redToken = crypto.randomBytes(16).toString('hex');
    const serverSecret = crypto.randomBytes(24).toString('hex');
    const resolvedSeed = seed || ((crypto.randomInt(1, 0x7fffffff)) | 1);

    const allocation = {
      matchId,
      queue,
      port,
      serverHost: this.publicHost,
      blueToken,
      redToken,
      serverSecret,
      seed: resolvedSeed,
      bluePlayerId: bluePlayer.playerId,
      blueName: bluePlayer.displayName,
      blueElo: bluePlayer.elo,
      redPlayerId: redPlayer.playerId,
      redName: redPlayer.displayName,
      redElo: redPlayer.elo,
      child: null,
      watchdog: null
    };

    if (!this.mockServerMode && this.gameServerBin) {
      const args = [
        '-batchmode',
        '-nographics',
        '-dedicated-server',
        '-port', String(port),
        '-match-id', matchId,
        '-queue', queue,
        '-seed', String(resolvedSeed),
        '-blue-token', blueToken,
        '-red-token', redToken,
        '-blue-name', bluePlayer.displayName,
        '-red-name', redPlayer.displayName,
        '-blue-elo', String(bluePlayer.elo),
        '-red-elo', String(redPlayer.elo),
        '-coordinator-url', this.coordinatorInternalUrl,
        '-server-secret', serverSecret,
        '-noshow-timeout', String(this.noShowTimeoutSeconds),
        '-server-version', String(this.serverVersion || '')
      ];

      const child = spawn(this.gameServerBin, args, {
        stdio: ['ignore', 'pipe', 'pipe']
      });
      allocation.child = child;

      child.stdout?.on('data', (chunk) => {
        const line = chunk.toString().trim();
        if (line) console.log(`[Server ${matchId}:${port}] ${line}`);
      });
      child.stderr?.on('data', (chunk) => {
        const line = chunk.toString().trim();
        if (line) console.error(`[Server ${matchId}:${port} ERR] ${line}`);
      });

      child.on('exit', (code, signal) => {
        this.releaseMatch(matchId);
        if (typeof this.onMatchProcessExited === 'function') {
          this.onMatchProcessExited(matchId, code, signal);
        }
      });
    }

    allocation.watchdog = setTimeout(() => {
      console.warn(`[ServerPool] Match ${matchId} exceeded max duration; terminating.`);
      this.releaseMatch(matchId, true);
    }, this.maxMatchDurationMs);
    if (allocation.watchdog.unref) allocation.watchdog.unref();

    this.activeByPort.set(port, allocation);
    this.activeByMatchId.set(matchId, allocation);
    return allocation;
  }

  getAllocation(matchId) {
    return this.activeByMatchId.get(matchId) || null;
  }

  releaseMatch(matchId, killProcess = false) {
    const alloc = this.activeByMatchId.get(matchId);
    if (!alloc) return false;

    if (alloc.watchdog) {
      clearTimeout(alloc.watchdog);
      alloc.watchdog = null;
    }

    this.activeByMatchId.delete(matchId);
    this.activeByPort.delete(alloc.port);

    if (killProcess && alloc.child && !alloc.child.killed) {
      try {
        alloc.child.kill('SIGTERM');
      } catch (_) {
        // Ignore already-exited child
      }
    }
    return true;
  }

  shutdownAll() {
    for (const matchId of Array.from(this.activeByMatchId.keys())) {
      this.releaseMatch(matchId, true);
    }
  }
}

module.exports = { DedicatedServerPool };
