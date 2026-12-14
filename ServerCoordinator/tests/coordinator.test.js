'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');

const { STARTING_ELO, getRankTier, calculateEloUpdate } = require('../elo');
const { DataStore } = require('../store');
const { MatchmakingQueue } = require('../matchmaker');
const { createCoordinatorServer } = require('../server');
const versionConfig = require('../version.json');
const expectedServerVersion = versionConfig.serverVersion;
const expectedMinClientVersion = versionConfig.minClientVersion;

function makeTempDataPath() {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'sunnysettlers-coord-'));
  return { dir, file: path.join(dir, 'rankings.json') };
}

test('ELO calculations and tiers match specification', () => {
  assert.equal(STARTING_ELO, 1000);
  assert.equal(getRankTier(850), 'Wood');
  assert.equal(getRankTier(1000), 'Bronze');
  assert.equal(getRankTier(1150), 'Silver');
  assert.equal(getRankTier(1350), 'Gold');
  assert.equal(getRankTier(1550), 'Platinum');
  assert.equal(getRankTier(1750), 'Crown');

  const equal = calculateEloUpdate(1000, 1000);
  assert.equal(equal.winnerDelta, 16);
  assert.equal(equal.loserDelta, -16);
  assert.equal(equal.winnerAfter, 1016);
  assert.equal(equal.loserAfter, 984);

  const upset = calculateEloUpdate(900, 1200);
  const expected = calculateEloUpdate(1200, 900);
  assert.ok(upset.winnerDelta > expected.winnerDelta);
  assert.ok(expected.winnerDelta >= 1);

  const floored = calculateEloUpdate(100, 101);
  assert.equal(floored.loserAfter, 100);
  assert.equal(floored.loserDelta, -1);
});

test('MatchmakingQueue pairs casual immediately and widens ranked window over time', () => {
  const mm = new MatchmakingQueue({ ticketTtlMs: 30000 });
  const t0 = 100000;

  const a = mm.join({ playerId: 'p1', displayName: 'Alice', elo: 1000, queue: 'ranked', now: t0 });
  const b = mm.join({ playerId: 'p2', displayName: 'Bob', elo: 1250, queue: 'ranked', now: t0 });

  // Initially +/-100 ELO window should NOT match 1000 vs 1250
  assert.equal(mm.findPair('ranked', t0), null);

  // After 30s wait: window is 100 + 3*50 = 250 -> matches cleanly!
  const pair = mm.findPair('ranked', t0 + 30000);
  assert.ok(pair);
  assert.equal(pair.length, 2);

  // Same player cannot duplicate queue or match themselves
  const c1 = mm.join({ playerId: 'self1', displayName: 'Solo', elo: 1000, queue: 'casual', now: t0 });
  const c2 = mm.join({ playerId: 'self1', displayName: 'Solo', elo: 1000, queue: 'casual', now: t0 + 100 });
  assert.equal(mm.findPair('casual', t0 + 200), null);
  assert.ok(mm.cancel(c2.ticketId));
  assert.equal(mm.getStatus(c1.ticketId, t0 + 200).status, 'expired');
});

test('Coordinator server rejects forged ELO reports, settles ranked atomically, and persists leaderboard', async () => {
  const { dir, file } = makeTempDataPath();
  const coord = createCoordinatorServer({
    port: 0,
    dataPath: file,
    publicHost: '127.0.0.1',
    udpPortStart: 7810,
    maxConcurrentMatches: 2,
    mockServerMode: true
  });

  const addr = await coord.listen(0, '127.0.0.1');
  const baseUrl = `http://127.0.0.1:${addr.port}`;

  try {
    const r1 = await fetch(`${baseUrl}/api/queue/join`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'alpha', displayName: 'KingAlpha', queue: 'ranked' })
    }).then((r) => r.json());
    assert.ok(r1.ticketId);

    const r2 = await fetch(`${baseUrl}/api/queue/join`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'beta', displayName: 'LordBeta', queue: 'ranked' })
    }).then((r) => r.json());
    assert.ok(r2.ticketId);

    const s1 = await fetch(`${baseUrl}/api/queue/status/${r1.ticketId}`).then((r) => r.json());
    const s2 = await fetch(`${baseUrl}/api/queue/status/${r2.ticketId}`).then((r) => r.json());

    assert.equal(s1.status, 'matched');
    assert.equal(s2.status, 'matched');
    assert.equal(s1.matchId, s2.matchId);
    assert.equal(s1.serverPort, 7810);
    assert.notEqual(s1.faction, s2.faction);
    assert.notEqual(s1.joinToken, s2.joinToken);

    // Client / unauthenticated caller must get 403 Forbidden
    const unauth = await fetch(`${baseUrl}/internal/matches/${s1.matchId}/result`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ winnerFaction: 'Blue', reason: 'conquest' })
    });
    assert.equal(unauth.status, 403);

    const alloc = coord.store.getMatch(s1.matchId);
    const blueId = alloc.bluePlayerId;
    const redId = alloc.redPlayerId;

    // Authorized Dedicated Server reports Blue forfeit win -> settle & release slot
    const settleRes = await fetch(`${baseUrl}/internal/matches/${s1.matchId}/result`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'X-Server-Secret': alloc.serverSecret
      },
      body: JSON.stringify({ winnerFaction: 'Blue', reason: 'forfeit', durationSeconds: 95 })
    }).then((r) => r.json());

    assert.equal(settleRes.ok, true);
    assert.equal(settleRes.isRanked, true);
    assert.equal(settleRes.blueAfter, 1016);
    assert.equal(settleRes.redAfter, 984);

    // Duplicate POST must be idempotent (no second +16/-16)
    const dupRes = await fetch(`${baseUrl}/internal/matches/${s1.matchId}/result`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'X-Server-Secret': alloc.serverSecret
      },
      body: JSON.stringify({ winnerFaction: 'Blue', reason: 'forfeit', durationSeconds: 95 })
    }).then((r) => r.json());
    assert.equal(dupRes.blueAfter, 1016);

    const lb = await fetch(`${baseUrl}/api/leaderboard?limit=10`).then((r) => r.json());
    assert.equal(lb.entries.length, 2);
    assert.equal(lb.entries[0].playerId, blueId);
    assert.equal(lb.entries[0].elo, 1016);
    assert.equal(lb.entries[1].playerId, redId);
    assert.equal(lb.entries[1].elo, 984);

    // Reload store from disk and verify persistence
    const reloaded = new DataStore(file);
    assert.equal(reloaded.getProfile(blueId).elo, 1016);
    assert.equal(reloaded.getProfile(redId).rankedLosses, 1);

    // Health endpoint exposes serverVersion and freed slot
    const health = await fetch(`${baseUrl}/health`).then((r) => r.json());
    assert.equal(health.ok, true);
    assert.equal(health.serverVersion, expectedServerVersion);
    assert.equal(health.activeMatches, 0);
  } finally {
    await coord.close();
    fs.rmSync(dir, { recursive: true, force: true });
  }
});

test('Port saturation queues extra players, casual skips ELO, aborted requires secret, and tickets expire', async () => {
  const { dir, file } = makeTempDataPath();
  const coord = createCoordinatorServer({
    port: 0,
    dataPath: file,
    publicHost: '127.0.0.1',
    udpPortStart: 7820,
    maxConcurrentMatches: 1,
    serverVersion: expectedServerVersion,
    ticketTtlMs: 250,
    mockServerMode: true
  });

  const addr = await coord.listen(0, '127.0.0.1');
  const baseUrl = `http://127.0.0.1:${addr.port}`;

  try {
    // 1. Fill single port slot with first casual pair
    const c1 = await fetch(`${baseUrl}/api/queue/join`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'cas1', displayName: 'CasOne', queue: 'casual' })
    }).then((r) => r.json());
    const c2 = await fetch(`${baseUrl}/api/queue/join`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'cas2', displayName: 'CasTwo', queue: 'casual' })
    }).then((r) => r.json());
    const cs1 = await fetch(`${baseUrl}/api/queue/status/${c1.ticketId}`).then((r) => r.json());
    assert.equal(cs1.status, 'matched');
    assert.equal(cs1.serverPort, 7820);
    assert.equal(cs1.serverVersion, expectedServerVersion);

    // 2. Second pair waits while maxConcurrentMatches=1 is saturated
    const w1 = await fetch(`${baseUrl}/api/queue/join`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'cas3', displayName: 'WaitOne', queue: 'casual' })
    }).then((r) => r.json());
    const w2 = await fetch(`${baseUrl}/api/queue/join`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'cas4', displayName: 'WaitTwo', queue: 'casual' })
    }).then((r) => r.json());
    const ws1Before = await fetch(`${baseUrl}/api/queue/status/${w1.ticketId}`).then((r) => r.json());
    assert.equal(ws1Before.status, 'waiting');

    // 3. Settle first casual match -> ELO unchanged, port 7820 freed for waiting pair!
    const match1 = coord.store.getMatch(cs1.matchId);
    const casResult = await fetch(`${baseUrl}/internal/matches/${cs1.matchId}/result`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-Server-Secret': match1.serverSecret },
      body: JSON.stringify({ winnerFaction: 'Red', reason: 'conquest', durationSeconds: 120 })
    }).then((r) => r.json());
    assert.equal(casResult.isRanked, false);
    assert.equal(casResult.blueDelta, 0);
    assert.equal(casResult.redDelta, 0);

    const cas1Prof = await fetch(`${baseUrl}/api/profile/cas1`).then((r) => r.json());
    assert.equal(cas1Prof.elo, 1000);
    assert.equal(cas1Prof.casualWins + cas1Prof.casualLosses, 1);

    // Waiting pair now automatically gets slot 7820
    const ws1After = await fetch(`${baseUrl}/api/queue/status/${w1.ticketId}`).then((r) => r.json());
    const ws2After = await fetch(`${baseUrl}/api/queue/status/${w2.ticketId}`).then((r) => r.json());
    assert.equal(ws1After.status, 'matched');
    assert.equal(ws2After.status, 'matched');
    assert.equal(ws1After.serverPort, 7820);

    // 4. Aborted endpoint requires valid secret and frees slot
    const badAbort = await fetch(`${baseUrl}/internal/matches/${ws1After.matchId}/aborted`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-Server-Secret': 'wrong' },
      body: JSON.stringify({ reason: 'noshow' })
    });
    assert.equal(badAbort.status, 403);

    const match2 = coord.store.getMatch(ws1After.matchId);
    const goodAbort = await fetch(`${baseUrl}/internal/matches/${ws1After.matchId}/aborted`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-Server-Secret': match2.serverSecret },
      body: JSON.stringify({ reason: 'noshow' })
    }).then((r) => r.json());
    assert.equal(goodAbort.status, 'aborted');

    // 5. Stale waiting ticket expires after ticketTtlMs
    const stale = await fetch(`${baseUrl}/api/queue/join`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'stale1', displayName: 'Stale', queue: 'ranked' })
    }).then((r) => r.json());
    await new Promise((r) => setTimeout(r, 320));
    const staleStatus = await fetch(`${baseUrl}/api/queue/status/${stale.ticketId}`).then((r) => r.json());
    assert.equal(staleStatus.status, 'expired');
  } finally {
    await coord.close();
    fs.rmSync(dir, { recursive: true, force: true });
  }
});

test('Coordinator enforces minClientVersion (426), sanitizes display names, exposes health metadata, and rate-limits spam (429)', async () => {
  const { dir, file } = makeTempDataPath();
  const coord = createCoordinatorServer({
    port: 0,
    dataPath: file,
    publicHost: '127.0.0.1',
    minClientVersion: expectedMinClientVersion,
    rateLimitPerMinute: 3,
    mockServerMode: true
  });

  const addr = await coord.listen(0, '127.0.0.1');
  const baseUrl = `http://127.0.0.1:${addr.port}`;

  try {
    const health = await fetch(`${baseUrl}/health`).then((r) => r.json());
    assert.equal(health.minClientVersion, expectedMinClientVersion);
    assert.equal(health.serverVersion, expectedServerVersion);
    assert.ok(expectedMinClientVersion.length > 0);

    // 1. Outdated client rejected with 426 UPDATE_REQUIRED
    const outdatedRes = await fetch(`${baseUrl}/api/queue/join`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'old1', displayName: 'OldClient', queue: 'ranked', clientVersion: '0.28.1' })
    });
    assert.equal(outdatedRes.status, 426);
    const outdatedBody = await outdatedRes.json();
    assert.equal(outdatedBody.code, 'UPDATE_REQUIRED');
    assert.ok(outdatedBody.error.includes(`v${expectedMinClientVersion}`));

    // 2. Compatible client accepted and displayName control chars/length sanitized
    const okRes = await fetch(`${baseUrl}/api/queue/join`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        playerId: 'ok1',
        displayName: "  King\n\tArthurOfCamelotTheGreat  ",
        queue: 'casual',
        clientVersion: expectedMinClientVersion
      })
    });
    assert.equal(okRes.status, 200);
    const prof = await fetch(`${baseUrl}/api/profile/ok1`).then((r) => r.json());
    assert.equal(prof.displayName, 'King ArthurOfCamel');

    // 3. 3rd join succeeds, 4th within 60s returns 429 RATE_LIMITED
    const res3 = await fetch(`${baseUrl}/api/queue/join`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'ok2', displayName: 'Two', queue: 'casual', clientVersion: expectedServerVersion })
    });
    assert.equal(res3.status, 200);

    const res4 = await fetch(`${baseUrl}/api/queue/join`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'ok3', displayName: 'Three', queue: 'casual', clientVersion: expectedServerVersion })
    });
    assert.equal(res4.status, 429);
    const body4 = await res4.json();
    assert.equal(body4.code, 'RATE_LIMITED');
  } finally {
    await coord.close();
    fs.rmSync(dir, { recursive: true, force: true });
  }
});

test('Public 3P FFA, 4P 2v2 Teams, and 4P FFA queues match N players with unique tokens and settle winners accurately', async () => {
  const { dir, file } = makeTempDataPath();
  const coord = createCoordinatorServer({
    port: 0,
    dataPath: file,
    publicHost: '127.0.0.1',
    udpPortStart: 7850,
    maxConcurrentMatches: 4,
    rateLimitPerMinute: 100,
    mockServerMode: true
  });

  const addr = await coord.listen(0, '127.0.0.1');
  const baseUrl = `http://127.0.0.1:${addr.port}`;

  try {
    // 1. Public 3P FFA waits at 1/3 and 2/3, matches at 3/3 with Blue/Red/Gold
    const join = (playerId, displayName, queue) =>
      fetch(`${baseUrl}/api/queue/join`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ playerId, displayName, queue })
      }).then((r) => r.json());

    const status = (ticketId) => fetch(`${baseUrl}/api/queue/status/${ticketId}`).then((r) => r.json());

    const t3a = await join('p3_a', 'ThreeA', 'public_3p');
    const t3b = await join('p3_b', 'ThreeB', 'public_3p');
    const s3aWait = await status(t3a.ticketId);
    assert.equal(s3aWait.status, 'waiting');
    assert.equal(s3aWait.requiredPlayers, 3);
    assert.equal(s3aWait.queueSize, 2);

    const t3c = await join('p3_c', 'ThreeC', 'public_3p');
    const [s3a, s3b, s3c] = await Promise.all([status(t3a.ticketId), status(t3b.ticketId), status(t3c.ticketId)]);
    for (const s of [s3a, s3b, s3c]) {
      assert.equal(s.status, 'matched');
      assert.equal(s.format, 'ffa3p');
      assert.equal(s.playerCount, 3);
      assert.equal(s.matchId, s3a.matchId);
    }
    assert.deepEqual(new Set([s3a.faction, s3b.faction, s3c.faction]), new Set(['Blue', 'Red', 'Gold']));
    assert.equal(new Set([s3a.joinToken, s3b.joinToken, s3c.joinToken]).size, 3);

    // 2. Public 4P 2v2 Teams matches 4 players into Team 0 (Blue+Gold) vs Team 1 (Red+Purple)
    const t22 = await Promise.all([
      join('p22_1', 'Team1', 'public_4p_2v2'),
      join('p22_2', 'Team2', 'public_4p_2v2'),
      join('p22_3', 'Team3', 'public_4p_2v2'),
      join('p22_4', 'Team4', 'public_4p_2v2')
    ]);
    const s22 = await Promise.all(t22.map((t) => status(t.ticketId)));
    const match22Id = s22[0].matchId;
    for (const s of s22) {
      assert.equal(s.status, 'matched');
      assert.equal(s.format, 'teams2v2');
      assert.equal(s.playerCount, 4);
      assert.equal(s.matchId, match22Id);
    }
    assert.deepEqual(new Set(s22.map((s) => s.faction)), new Set(['Blue', 'Gold', 'Red', 'Purple']));
    assert.equal(new Set(s22.map((s) => s.joinToken)).size, 4);

    // Settling 4P 2v2 with winnerFaction='Gold' credits casualWins to BOTH Blue & Gold (team 0)
    const alloc22 = coord.store.getMatch(match22Id);
    const settle22 = await fetch(`${baseUrl}/internal/matches/${match22Id}/result`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-Server-Secret': alloc22.serverSecret },
      body: JSON.stringify({ winnerFaction: 'Gold', reason: 'conquest', durationSeconds: 240 })
    }).then((r) => r.json());
    assert.equal(settle22.ok, true);
    assert.equal(settle22.winnerFaction, 'Gold');
    assert.equal(settle22.winnerTeamId, 0);

    // Duplicate POST must be idempotent
    const dup22 = await fetch(`${baseUrl}/internal/matches/${match22Id}/result`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-Server-Secret': alloc22.serverSecret },
      body: JSON.stringify({ winnerFaction: 'Gold', reason: 'conquest', durationSeconds: 240 })
    }).then((r) => r.json());
    assert.equal(dup22.winnerFaction, 'Gold');

    for (const s of s22) {
      const prof = await fetch(`${baseUrl}/api/profile/${s.playerId || alloc22.players.find((p) => p.faction === s.faction).playerId}`).then((r) => r.json());
      if (s.faction === 'Blue' || s.faction === 'Gold') {
        assert.equal(prof.casualWins, 1);
        assert.equal(prof.casualLosses, 0);
      } else {
        assert.equal(prof.casualWins, 0);
        assert.equal(prof.casualLosses, 1);
      }
    }

    // 3. Public 4P FFA settles single winning player (Purple)
    const tFfa = await Promise.all([
      join('p4f_1', 'Ffa1', 'public_4p_ffa'),
      join('p4f_2', 'Ffa2', 'public_4p_ffa'),
      join('p4f_3', 'Ffa3', 'public_4p_ffa'),
      join('p4f_4', 'Ffa4', 'public_4p_ffa')
    ]);
    const sFfa = await Promise.all(tFfa.map((t) => status(t.ticketId)));
    const matchFfaId = sFfa[0].matchId;
    const allocFfa = coord.store.getMatch(matchFfaId);
    const settleFfa = await fetch(`${baseUrl}/internal/matches/${matchFfaId}/result`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-Server-Secret': allocFfa.serverSecret },
      body: JSON.stringify({ winnerFaction: 'Purple', reason: 'conquest', durationSeconds: 300 })
    }).then((r) => r.json());
    assert.equal(settleFfa.ok, true);
    assert.equal(settleFfa.winnerFaction, 'Purple');

    for (const p of allocFfa.players) {
      const prof = await fetch(`${baseUrl}/api/profile/${p.playerId}`).then((r) => r.json());
      if (p.faction === 'Purple') {
        assert.equal(prof.casualWins, 1);
        assert.equal(prof.casualLosses, 0);
      } else {
        assert.equal(prof.casualWins, 0);
        assert.equal(prof.casualLosses, 1);
      }
    }

    const health = await fetch(`${baseUrl}/health`).then((r) => r.json());
    assert.equal(health.public3pQueueSize, 0);
    assert.equal(health.public4p2v2QueueSize, 0);
    assert.equal(health.public4pFfaQueueSize, 0);
  } finally {
    await coord.close();
    fs.rmSync(dir, { recursive: true, force: true });
  }
});
