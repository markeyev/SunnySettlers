'use strict';

const http = require('http');
const fs = require('fs');
const path = require('path');
const { URL } = require('url');
const { DataStore } = require('./store');
const { MatchmakingQueue, QUEUE_SPECS, normalizeQueueName } = require('./matchmaker');
const { DedicatedServerPool } = require('./serverPool');

function readVersionConfigFromDisk() {
  try {
    const versionFile = path.join(__dirname, 'version.json');
    if (fs.existsSync(versionFile)) {
      const parsed = JSON.parse(fs.readFileSync(versionFile, 'utf8'));
      if (parsed && typeof parsed === 'object') {
        const sv = typeof parsed.serverVersion === 'string' && parsed.serverVersion.trim()
          ? parsed.serverVersion.trim()
          : require('./package.json').version;
        const mcv = typeof parsed.minClientVersion === 'string' ? parsed.minClientVersion.trim() : '';
        return { serverVersion: sv, minClientVersion: mcv };
      }
    }
  } catch (_) {
    // Fallback below
  }
  return { serverVersion: require('./package.json').version, minClientVersion: '' };
}

function compareSemver(a, b) {
  const parse = (v) => String(v || '').trim().replace(/^v/i, '').split('.').slice(0, 3).map((n) => {
    const num = parseInt(n, 10);
    return Number.isFinite(num) ? num : 0;
  });
  const pa = parse(a);
  const pb = parse(b);
  for (let i = 0; i < 3; i++) {
    const da = pa[i] || 0;
    const db = pb[i] || 0;
    if (da > db) return 1;
    if (da < db) return -1;
  }
  return 0;
}

const MAX_BODY_BYTES = 64 * 1024;

function sendJson(res, statusCode, payload) {
  const body = JSON.stringify(payload);
  res.writeHead(statusCode, {
    'Content-Type': 'application/json; charset=utf-8',
    'Access-Control-Allow-Origin': '*',
    'Access-Control-Allow-Methods': 'GET, POST, DELETE, OPTIONS',
    'Access-Control-Allow-Headers': 'Content-Type, X-Server-Secret',
    'Cache-Control': 'no-store'
  });
  res.end(body);
}

function readJsonBody(req) {
  return new Promise((resolve, reject) => {
    let total = 0;
    const chunks = [];
    req.on('data', (chunk) => {
      total += chunk.length;
      if (total > MAX_BODY_BYTES) {
        const err = new Error('Request body too large');
        err.statusCode = 413;
        reject(err);
        req.destroy();
        return;
      }
      chunks.push(chunk);
    });
    req.on('end', () => {
      if (chunks.length === 0) return resolve({});
      try {
        resolve(JSON.parse(Buffer.concat(chunks).toString('utf8')));
      } catch (_) {
        const err = new Error('Invalid JSON payload');
        err.statusCode = 400;
        reject(err);
      }
    });
    req.on('error', reject);
  });
}

function inferHostFromRequest(req) {
  const hostHeader = req && req.headers ? req.headers.host : '';
  if (!hostHeader) return '127.0.0.1';
  const bracketEnd = hostHeader.indexOf(']');
  if (hostHeader.startsWith('[') && bracketEnd > 0) {
    return hostHeader.slice(1, bracketEnd);
  }
  const colonIdx = hostHeader.indexOf(':');
  return colonIdx > 0 ? hostHeader.slice(0, colonIdx) : hostHeader;
}

function createCoordinatorServer(options = {}) {
  const port = Number(options.port ?? process.env.PORT ?? 8080);
  const dataPath = options.dataPath || process.env.DATA_PATH || path.join(__dirname, 'data', 'rankings.json');
  const publicHost = options.publicHost ?? process.env.PUBLIC_HOST ?? '';
  const coordinatorInternalUrl = options.coordinatorInternalUrl || process.env.COORDINATOR_INTERNAL_URL || `http://127.0.0.1:${port}`;
  const udpPortStart = Number(options.udpPortStart ?? process.env.UDP_PORT_START ?? 7777);
  const maxConcurrentMatches = Number(options.maxConcurrentMatches ?? process.env.MAX_CONCURRENT_MATCHES ?? 4);
  const gameServerBin = options.gameServerBin ?? process.env.GAME_SERVER_BIN ?? '';
  const mockServerMode = Boolean(options.mockServerMode ?? (process.env.MOCK_SERVER_MODE === 'true'));
  const noShowTimeoutSeconds = Number(options.noShowTimeoutSeconds ?? process.env.NOSHOW_TIMEOUT_SECONDS ?? 45);
  const ticketTtlMs = Number(options.ticketTtlMs ?? 30000);
  const diskVersionConfig = readVersionConfigFromDisk();
  const serverVersion = String(options.serverVersion || process.env.SERVER_VERSION || diskVersionConfig.serverVersion);
  const minClientVersion = String(options.minClientVersion ?? process.env.MIN_CLIENT_VERSION ?? diskVersionConfig.minClientVersion ?? '');
  const rateLimitPerMinute = Number(options.rateLimitPerMinute ?? process.env.RATE_LIMIT_PER_MINUTE ?? 30);
  const joinBucketsByIp = new Map();

  function getClientIp(req) {
    const xff = req && req.headers ? req.headers['x-forwarded-for'] : '';
    if (typeof xff === 'string' && xff.trim()) {
      return xff.split(',')[0].trim();
    }
    return (req && req.socket && req.socket.remoteAddress) || 'unknown';
  }

  function isJoinRateLimited(ip, nowMs) {
    if (!(rateLimitPerMinute > 0)) return false;
    const windowMs = 60000;
    const prev = joinBucketsByIp.get(ip) || [];
    const recent = prev.filter((ts) => nowMs - ts < windowMs);
    if (recent.length >= rateLimitPerMinute) {
      joinBucketsByIp.set(ip, recent);
      return true;
    }
    recent.push(nowMs);
    joinBucketsByIp.set(ip, recent);
    return false;
  }

  const store = new DataStore(dataPath);
  const matchmaker = new MatchmakingQueue({ ticketTtlMs });
  const pool = new DedicatedServerPool({
    gameServerBin,
    publicHost,
    coordinatorInternalUrl,
    udpPortStart,
    maxConcurrentMatches,
    noShowTimeoutSeconds,
    serverVersion,
    mockServerMode,
    onMatchProcessExited: (matchId, code) => {
      const match = store.getMatch(matchId);
      if (match && match.status === 'active') {
        console.warn(`[Coordinator] Dedicated server ${matchId} exited unexpectedly (code=${code}); marking aborted.`);
        store.abortMatch(matchId, 'process_exit');
      }
    }
  });

  function pumpMatches(fallbackHost = '127.0.0.1') {
    const now = Date.now();
    for (const queueName of Object.keys(QUEUE_SPECS)) {
      const spec = QUEUE_SPECS[queueName];
      while (pool.hasFreeSlot()) {
        const group = matchmaker.findGroup(queueName, now);
        if (!group) break;

        // Shuffle seats randomly across factions so start corners stay fair
        const shuffled = group.slice();
        for (let i = shuffled.length - 1; i > 0; i--) {
          const j = Math.floor(Math.random() * (i + 1));
          const tmp = shuffled[i];
          shuffled[i] = shuffled[j];
          shuffled[j] = tmp;
        }

        const players = shuffled.map((ticket, idx) => ({
          faction: spec.factions[idx],
          teamId: spec.teams[idx],
          playerId: ticket.playerId,
          displayName: ticket.displayName,
          elo: ticket.elo
        }));

        const alloc = pool.allocateMatch({
          queue: queueName,
          format: spec.format,
          players
        });
        if (!alloc) break;

        const blueSeat = players.find((p) => p.faction === 'Blue') || players[0];
        const redSeat = players.find((p) => p.faction === 'Red') || players[1];

        store.createMatch({
          matchId: alloc.matchId,
          queue: queueName,
          format: spec.format,
          playerCount: spec.playerCount,
          players,
          port: alloc.port,
          seed: alloc.seed,
          serverSecret: alloc.serverSecret,
          bluePlayerId: blueSeat.playerId,
          blueName: blueSeat.displayName,
          blueElo: blueSeat.elo,
          redPlayerId: redSeat.playerId,
          redName: redSeat.displayName,
          redElo: redSeat.elo
        });

        const hostForClients = alloc.serverHost || fallbackHost;
        const assignments = shuffled.map((ticket, idx) => {
          const seat = players[idx];
          const enemies = players.filter((other) => other.teamId !== seat.teamId);
          const enemyNames = enemies.map((e) => e.displayName).join(', ');
          const avgEnemyElo = enemies.length > 0
            ? Math.round(enemies.reduce((acc, e) => acc + e.elo, 0) / enemies.length)
            : seat.elo;
          return {
            matchId: alloc.matchId,
            queue: queueName,
            format: spec.format,
            playerCount: spec.playerCount,
            serverHost: hostForClients,
            serverPort: alloc.port,
            joinToken: alloc.tokensByFaction[seat.faction],
            faction: seat.faction,
            teamId: seat.teamId,
            opponentName: enemyNames,
            opponentElo: avgEnemyElo,
            seed: alloc.seed,
            serverVersion
          };
        });

        matchmaker.markMatchedGroup(shuffled, assignments, now);
      }
    }
  }

  const pumpTimer = setInterval(() => {
    try {
      pumpMatches(publicHost || '127.0.0.1');
    } catch (err) {
      console.error(`[Coordinator] Matchmaking tick error: ${err.message}`);
    }
  }, 500);
  if (pumpTimer.unref) pumpTimer.unref();

  const server = http.createServer(async (req, res) => {
    if (req.method === 'OPTIONS') {
      return sendJson(res, 204, {});
    }

    const reqUrl = new URL(req.url, 'http://localhost');
    const pathname = reqUrl.pathname;

    try {
      if (req.method === 'GET' && pathname === '/health') {
        return sendJson(res, 200, {
          ok: true,
          serverVersion,
          minClientVersion,
          activeMatches: pool.activeByMatchId.size,
          maxConcurrentMatches: pool.maxConcurrentMatches,
          rankedQueueSize: matchmaker.waiting.ranked.length,
          casualQueueSize: matchmaker.waiting.casual.length,
          public3pQueueSize: matchmaker.waiting.public_3p.length,
          public4p2v2QueueSize: matchmaker.waiting.public_4p_2v2.length,
          public4pFfaQueueSize: matchmaker.waiting.public_4p_ffa.length
        });
      }

      if (req.method === 'POST' && pathname === '/api/queue/join') {
        if (isJoinRateLimited(getClientIp(req), Date.now())) {
          return sendJson(res, 429, {
            error: 'Too many matchmaking requests. Please wait a moment.',
            code: 'RATE_LIMITED',
            serverVersion
          });
        }
        const body = await readJsonBody(req);
        const clientVersion = typeof body.clientVersion === 'string' ? body.clientVersion.trim() : '';
        if (minClientVersion && clientVersion && compareSemver(clientVersion, minClientVersion) < 0) {
          return sendJson(res, 426, {
            error: `Client update required (minimum v${minClientVersion}). Please download the latest Sunny Settlers build.`,
            code: 'UPDATE_REQUIRED',
            minClientVersion,
            serverVersion
          });
        }
        const playerId = String(body.playerId || '').trim();
        if (!playerId) {
          return sendJson(res, 400, { error: 'playerId is required' });
        }
        const profile = store.getOrCreatePlayer(playerId, body.displayName);
        const queue = normalizeQueueName(body.queue);
        const ticket = matchmaker.join({
          playerId: profile.playerId,
          displayName: profile.displayName,
          elo: profile.elo,
          queue
        });

        pumpMatches(publicHost || inferHostFromRequest(req));
        const currentStatus = matchmaker.getStatus(ticket.ticketId);
        return sendJson(res, 200, {
          ticketId: ticket.ticketId,
          status: currentStatus.status,
          elo: profile.elo,
          tier: profile.tier,
          serverVersion
        });
      }

      if (req.method === 'GET' && pathname.startsWith('/api/queue/status/')) {
        const ticketId = decodeURIComponent(pathname.slice('/api/queue/status/'.length));
        pumpMatches(publicHost || inferHostFromRequest(req));
        const status = matchmaker.getStatus(ticketId);
        return sendJson(res, 200, {
          serverVersion,
          ...status
        });
      }

      if (req.method === 'DELETE' && pathname.startsWith('/api/queue/')) {
        const ticketId = decodeURIComponent(pathname.slice('/api/queue/'.length));
        const cancelled = matchmaker.cancel(ticketId);
        return sendJson(res, 200, { ok: cancelled });
      }

      if (req.method === 'GET' && pathname.startsWith('/api/profile/')) {
        const playerId = decodeURIComponent(pathname.slice('/api/profile/'.length));
        return sendJson(res, 200, store.getProfile(playerId));
      }

      if (req.method === 'GET' && pathname === '/api/leaderboard') {
        const limit = Number(reqUrl.searchParams.get('limit') || 10);
        return sendJson(res, 200, { entries: store.getLeaderboard(limit) });
      }

      if (req.method === 'GET' && pathname.startsWith('/api/matches/')) {
        const matchId = decodeURIComponent(pathname.slice('/api/matches/'.length));
        const match = store.getMatch(matchId);
        if (!match) return sendJson(res, 404, { error: 'Match not found' });
        const { serverSecret, ...safeMatch } = match;
        return sendJson(res, 200, safeMatch);
      }

      if (req.method === 'POST' && pathname.startsWith('/internal/matches/') && pathname.endsWith('/result')) {
        const matchId = decodeURIComponent(pathname.slice('/internal/matches/'.length, -'/result'.length));
        const match = store.getMatch(matchId);
        if (!match) return sendJson(res, 404, { error: 'Match not found' });

        const providedSecret = String(req.headers['x-server-secret'] || '');
        if (!providedSecret || providedSecret !== match.serverSecret) {
          return sendJson(res, 403, { error: 'Forbidden: invalid server secret' });
        }

        const body = await readJsonBody(req);
        if (!['Blue', 'Red', 'Gold', 'Purple'].includes(body.winnerFaction)) {
          return sendJson(res, 400, { error: 'winnerFaction must be Blue, Red, Gold, or Purple' });
        }

        const result = store.settleMatch(matchId, {
          winnerFaction: body.winnerFaction,
          winnerTeamId: typeof body.winnerTeamId === 'number' ? body.winnerTeamId : undefined,
          reason: body.reason || 'conquest',
          durationSeconds: Number(body.durationSeconds || 0)
        });
        pool.releaseMatch(matchId, false);
        return sendJson(res, 200, result);
      }

      if (req.method === 'POST' && pathname.startsWith('/internal/matches/') && pathname.endsWith('/aborted')) {
        const matchId = decodeURIComponent(pathname.slice('/internal/matches/'.length, -'/aborted'.length));
        const match = store.getMatch(matchId);
        if (!match) return sendJson(res, 404, { error: 'Match not found' });

        const providedSecret = String(req.headers['x-server-secret'] || '');
        if (!providedSecret || providedSecret !== match.serverSecret) {
          return sendJson(res, 403, { error: 'Forbidden: invalid server secret' });
        }

        const body = await readJsonBody(req);
        const aborted = store.abortMatch(matchId, body.reason || 'noshow');
        pool.releaseMatch(matchId, false);
        return sendJson(res, 200, aborted);
      }

      return sendJson(res, 404, { error: 'Not found' });
    } catch (err) {
      const code = err.statusCode || 500;
      return sendJson(res, code, { error: err.message || 'Internal error' });
    }
  });

  function listen(listenPort = port, host = '0.0.0.0') {
    return new Promise((resolve) => {
      server.listen(listenPort, host, () => {
        const addr = server.address();
        const boundPort = addr && typeof addr === 'object' ? addr.port : listenPort;
        pool.coordinatorInternalUrl = `http://127.0.0.1:${boundPort}`;
        resolve(addr);
      });
    });
  }

  function close() {
    clearInterval(pumpTimer);
    pool.shutdownAll();
    return new Promise((resolve) => server.close(() => resolve()));
  }

  return {
    server,
    listen,
    close,
    store,
    matchmaker,
    pool,
    pumpMatches
  };
}

if (require.main === module) {
  const coordinator = createCoordinatorServer();
  coordinator.listen().then((addr) => {
    console.log(`[Coordinator] Listening on http://0.0.0.0:${addr.port} | mock=${process.env.MOCK_SERVER_MODE === 'true'} | udpStart=${coordinator.pool.udpPortStart} | slots=${coordinator.pool.maxConcurrentMatches}`);
  });

  const shutdown = () => {
    coordinator.close().then(() => process.exit(0));
  };
  process.on('SIGINT', shutdown);
  process.on('SIGTERM', shutdown);
}

module.exports = { createCoordinatorServer };
