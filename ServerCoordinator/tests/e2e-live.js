'use strict';

const assert = require('node:assert/strict');
const { spawn } = require('node:child_process');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { createCoordinatorServer } = require('../server');

const REPO_ROOT = path.resolve(__dirname, '../..');
const DEFAULT_BIN = process.platform === 'win32'
  ? path.join(REPO_ROOT, 'Builds', 'Windows', 'SunnySettlers.exe')
  : path.join(REPO_ROOT, 'Builds', 'Server', 'SunnySettlers.x86_64');

const GAME_BIN = process.env.GAME_SERVER_BIN || DEFAULT_BIN;

function spawnHeadlessClient(label, extraArgs) {
  const args = ['-batchmode', '-nographics', '-logFile', '-', ...extraArgs];
  const proc = spawn(GAME_BIN, args, { stdio: ['ignore', 'pipe', 'pipe'] });
  const lines = [];
  proc.stdout.on('data', (chunk) => {
    for (const raw of chunk.toString().split(/\r?\n/)) {
      const line = raw.trim();
      if (!line) continue;
      lines.push(line);
      if (line.includes('E2E_CLIENT') || line.includes('[E2EClient]') || line.includes('Error')) {
        console.log(`[${label}] ${line}`);
      }
    }
  });
  proc.stderr.on('data', (chunk) => {
    const line = chunk.toString().trim();
    if (line) console.error(`[${label} ERR] ${line}`);
  });
  const exitPromise = new Promise((resolve) => {
    proc.on('exit', (code, signal) => resolve({ code, signal, lines }));
  });
  return { proc, exitPromise, lines };
}

(async () => {
  if (!fs.existsSync(GAME_BIN)) {
    throw new Error(`Game binary not found at ${GAME_BIN}. Build SunnySettlers first.`);
  }

  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'ss-e2e-'));
  const coord = createCoordinatorServer({
    port: 0,
    dataPath: path.join(tmpDir, 'rankings.json'),
    publicHost: '127.0.0.1',
    udpPortStart: 7794,
    maxConcurrentMatches: 1,
    gameServerBin: GAME_BIN,
    noShowTimeoutSeconds: 25,
    mockServerMode: false
  });

  const addr = await coord.listen(0, '127.0.0.1');
  const coordUrl = `http://127.0.0.1:${addr.port}`;
  console.log(`[E2E] Coordinator live at ${coordUrl} using binary ${GAME_BIN}`);

  let cBuilder = null;
  let cForfeiter = null;

  try {
    cBuilder = spawnHeadlessClient('BuilderClient', [
      '-matchmaking-url', coordUrl,
      '-e2e-client',
      '-e2e-player-id', 'e2e_builder',
      '-e2e-name', 'E2EBuilder',
      '-e2e-queue', 'ranked',
      '-e2e-role', 'builder'
    ]);

    cForfeiter = spawnHeadlessClient('ForfeitClient', [
      '-matchmaking-url', coordUrl,
      '-e2e-client',
      '-e2e-player-id', 'e2e_forfeiter',
      '-e2e-name', 'E2EForfeiter',
      '-e2e-queue', 'ranked',
      '-e2e-role', 'forfeiter'
    ]);

    const timeoutPromise = new Promise((_, reject) =>
      setTimeout(() => reject(new Error('Global 55s E2E test timeout')), 55000));

    const [resBuilder, resForfeiter] = await Promise.race([
      Promise.all([cBuilder.exitPromise, cForfeiter.exitPromise]),
      timeoutPromise
    ]);

    assert.equal(resBuilder.code, 0, `Builder client exited ${resBuilder.code}`);
    assert.equal(resForfeiter.code, 0, `Forfeiter client exited ${resForfeiter.code}`);

    const builderPassLine = resBuilder.lines.find((l) => l.includes('E2E_CLIENT_PASS|'));
    const forfeiterLine = resForfeiter.lines.find((l) => l.includes('E2E_CLIENT_FORFEITING|'));
    assert.ok(builderPassLine, 'Missing E2E_CLIENT_PASS log from builder client');
    assert.ok(forfeiterLine, 'Missing E2E_CLIENT_FORFEITING log from forfeiter client');

    const expectedVer = coord.store.filePath ? JSON.parse(fs.readFileSync(path.join(__dirname, '../version.json'), 'utf8')).serverVersion : '';
    assert.ok(builderPassLine.includes(`serverVersion=${expectedVer}`), `Expected serverVersion=${expectedVer} in ${builderPassLine}`);
    assert.ok(builderPassLine.includes('eloAfter=1016'), `Expected winner eloAfter=1016 in ${builderPassLine}`);

    // Wait briefly for dedicated server to finish shutting down and port release
    const releaseDeadline = Date.now() + 8000;
    while (coord.pool.activeByMatchId.size > 0 && Date.now() < releaseDeadline) {
      await new Promise((r) => setTimeout(r, 200));
    }
    assert.equal(coord.pool.activeByMatchId.size, 0, 'Dedicated server port should be released after match end');

    const lb = await fetch(`${coordUrl}/api/leaderboard?limit=10`).then((r) => r.json());
    assert.equal(lb.entries.length, 2);
    assert.equal(lb.entries[0].playerId, 'e2e_builder');
    assert.equal(lb.entries[0].elo, 1016);
    assert.equal(lb.entries[0].rankedWins, 1);
    assert.equal(lb.entries[1].playerId, 'e2e_forfeiter');
    assert.equal(lb.entries[1].elo, 984);
    assert.equal(lb.entries[1].rankedLosses, 1);

    console.log(`[E2E] PASS! Ranked leaderboard verified: ${lb.entries[0].displayName} (${lb.entries[0].elo}) > ${lb.entries[1].displayName} (${lb.entries[1].elo})`);
  } finally {
    if (cBuilder && cBuilder.proc.exitCode === null) cBuilder.proc.kill('SIGKILL');
    if (cForfeiter && cForfeiter.proc.exitCode === null) cForfeiter.proc.kill('SIGKILL');
    await coord.close();
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
})().catch((err) => {
  console.error('[E2E] FAIL:', err);
  process.exit(1);
});
