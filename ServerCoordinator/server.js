'use strict';

const http = require('http');
const fs = require('fs');
const path = require('path');
const { URL } = require('url');
const { DataStore } = require('./store');
const { MatchmakingQueue } = require('./matchmaker');
const { DedicatedServerPool } = require('./serverPool');

function readServerVersionFromDisk() {
  try {
    const versionFile = path.join(__dirname, 'version.json');
    if (fs.existsSync(versionFile)) {
      const parsed = JSON.parse(fs.readFileSync(versionFile, 'utf8'));
      if (parsed && typeof parsed.serverVersion === 'string' && parsed.serverVersion.trim()) {
        return parsed.serverVersion.trim();
      }
    }
  } catch (_) {
    // Fallback below
  }
  return require('./package.json').version;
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
  const serverVersion = String(options.serverVersion || process.env.SERVER_VERSION || readServerVersionFromDisk());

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
    for (const queueName of ['ranked', 'casual']) {
      while (pool.hasFreeSlot()) {
        const pair = matchmaker.findPair(queueName, now);
        if (!pair) break;

        const [tA, tB] = pair;
        const flip = Math.random() < 0.5;
        const blueTicket = flip ? tA : tB;
        const redTicket = flip ? tB : tA;

        const alloc = pool.allocateMatch({
          queue: queueName,
          bluePlayer: blueTicket,
          redPlayer: redTicket
        });
        if (!alloc) break;

        store.createMatch({
          matchId: alloc.matchId,
          queue: queueName,
          port: alloc.port,
          seed: alloc.seed,
          serverSecret: alloc.serverSecret,
          bluePlayerId: blueTicket.playerId,
          blueName: blueTicket.displayName,
          blueElo: blueTicket.elo,
          redPlayerId: redTicket.playerId,
          redName: redTicket.displayName,
          redElo: redTicket.elo
        });

        const hostForClients = alloc.serverHost || fallbackHost;
        const blueAssignment = {
          matchId: alloc.matchId,
          queue: queueName,
          serverHost: hostForClients,
          serverPort: alloc.port,
          joinToken: alloc.blueToken,
          faction: 'Blue',
          opponentName: redTicket.displayName,
          opponentElo: redTicket.elo,
          seed: alloc.seed,
          serverVersion
        };
        const redAssignment = {
          matchId: alloc.matchId,
          queue: queueName,
          serverHost: hostForClients,
          serverPort: alloc.port,
          joinToken: alloc.redToken,
          faction: 'Red',
          opponentName: blueTicket.displayName,
          opponentElo: blueTicket.elo,
          seed: alloc.seed,
          serverVersion
        };

        if (blueTicket === tA) {
          matchmaker.markMatched(tA, tB, blueAssignment, redAssignment, now);
        } else {
          matchmaker.markMatched(tA, tB, redAssignment, blueAssignment, now);
        }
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
          activeMatches: pool.activeByMatchId.size,
          maxConcurrentMatches: pool.maxConcurrentMatches,
          rankedQueueSize: matchmaker.waiting.ranked.length,
          casualQueueSize: matchmaker.waiting.casual.length
        });
      }

      if (req.method === 'POST' && pathname === '/api/queue/join') {
        const body = await readJsonBody(req);
        const playerId = String(body.playerId || '').trim();
        if (!playerId) {
          return sendJson(res, 400, { error: 'playerId is required' });
        }
        const profile = store.getOrCreatePlayer(playerId, body.displayName);
        const queue = body.queue === 'ranked' ? 'ranked' : 'casual';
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
        if (body.winnerFaction !== 'Blue' && body.winnerFaction !== 'Red') {
          return sendJson(res, 400, { error: 'winnerFaction must be Blue or Red' });
        }

        const result = store.settleMatch(matchId, {
          winnerFaction: body.winnerFaction,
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
