'use strict';

const fs = require('fs');
const path = require('path');
const { STARTING_ELO, getRankTier, calculateEloUpdate } = require('./elo');

function sanitizeDisplayName(raw) {
  if (typeof raw !== 'string') return 'Settler';
  const cleaned = raw
    .replace(/[\u0000-\u001F\u007F]/g, ' ')
    .replace(/\s+/g, ' ')
    .trim()
    .slice(0, 18);
  return cleaned.length > 0 ? cleaned : 'Settler';
}

class DataStore {
  constructor(filePath) {
    this.filePath = filePath;
    this.players = {};
    this.matches = {};
    this._load();
  }

  _load() {
    try {
      if (this.filePath && fs.existsSync(this.filePath)) {
        const raw = fs.readFileSync(this.filePath, 'utf8');
        const parsed = JSON.parse(raw);
        if (parsed && typeof parsed === 'object') {
          this.players = parsed.players || {};
          this.matches = parsed.matches || {};
        }
      }
    } catch (err) {
      console.warn(`[DataStore] Could not load ${this.filePath}: ${err.message}`);
    }
  }

  _save() {
    if (!this.filePath) return;
    const dir = path.dirname(this.filePath);
    fs.mkdirSync(dir, { recursive: true });
    const tmpPath = `${this.filePath}.tmp`;
    const payload = JSON.stringify({ players: this.players, matches: this.matches }, null, 2);
    fs.writeFileSync(tmpPath, payload, 'utf8');
    fs.renameSync(tmpPath, this.filePath);
  }

  getOrCreatePlayer(playerId, displayName) {
    const cleanId = String(playerId || '').trim();
    if (!cleanId) throw new Error('playerId is required');

    const cleanName = sanitizeDisplayName(displayName);
    let p = this.players[cleanId];
    if (!p) {
      p = {
        playerId: cleanId,
        displayName: cleanName,
        elo: STARTING_ELO,
        rankedWins: 0,
        rankedLosses: 0,
        casualWins: 0,
        casualLosses: 0,
        updatedAt: new Date().toISOString()
      };
      this.players[cleanId] = p;
      this._save();
    } else if (displayName && displayName.trim().length > 0 && p.displayName !== cleanName) {
      p.displayName = cleanName;
      p.updatedAt = new Date().toISOString();
      this._save();
    }

    return this._formatProfile(p);
  }

  getProfile(playerId) {
    const cleanId = String(playerId || '').trim();
    const existing = cleanId ? this.players[cleanId] : null;
    if (existing) {
      return this._formatProfile(existing);
    }
    return {
      playerId: cleanId || 'unknown',
      displayName: 'Settler',
      elo: STARTING_ELO,
      tier: getRankTier(STARTING_ELO),
      rankedWins: 0,
      rankedLosses: 0,
      casualWins: 0,
      casualLosses: 0
    };
  }

  _formatProfile(p) {
    return {
      playerId: p.playerId,
      displayName: p.displayName,
      elo: p.elo,
      tier: getRankTier(p.elo),
      rankedWins: p.rankedWins,
      rankedLosses: p.rankedLosses,
      casualWins: p.casualWins,
      casualLosses: p.casualLosses
    };
  }

  createMatch(matchRecord) {
    this.matches[matchRecord.matchId] = {
      ...matchRecord,
      status: 'active',
      result: null,
      createdAt: new Date().toISOString()
    };
    this._save();
    return this.matches[matchRecord.matchId];
  }

  getMatch(matchId) {
    return this.matches[matchId] || null;
  }

  settleMatch(matchId, { winnerFaction, winnerTeamId, reason = 'conquest', durationSeconds = 0 }) {
    const match = this.matches[matchId];
    if (!match) {
      const err = new Error('Match not found');
      err.statusCode = 404;
      throw err;
    }

    // Idempotent settlement: return already-computed result without double-counting
    if (match.status === 'settled' && match.result) {
      return match.result;
    }

    const validFactions = ['Blue', 'Red', 'Gold', 'Purple'];
    const winnerSide = validFactions.includes(winnerFaction) ? winnerFaction : 'Blue';
    const blue = this._ensureRawPlayer(match.bluePlayerId, match.blueName);
    const red = this._ensureRawPlayer(match.redPlayerId, match.redName);

    let result;
    if (match.queue === 'ranked') {
      const winnerRec = winnerSide === 'Blue' ? blue : red;
      const loserRec = winnerSide === 'Blue' ? red : blue;
      const eloDelta = calculateEloUpdate(winnerRec.elo, loserRec.elo);

      const blueBefore = blue.elo;
      const redBefore = red.elo;

      winnerRec.elo = eloDelta.winnerAfter;
      winnerRec.rankedWins += 1;
      loserRec.elo = eloDelta.loserAfter;
      loserRec.rankedLosses += 1;

      const nowIso = new Date().toISOString();
      blue.updatedAt = nowIso;
      red.updatedAt = nowIso;

      result = {
        ok: true,
        isRanked: true,
        matchId,
        winnerFaction: winnerSide,
        blueBefore,
        blueAfter: blue.elo,
        blueDelta: blue.elo - blueBefore,
        redBefore,
        redAfter: red.elo,
        redDelta: red.elo - redBefore,
        reason,
        durationSeconds
      };
    } else if (Array.isArray(match.players) && match.players.length >= 3) {
      const winnerEntry = match.players.find((p) => p.faction === winnerSide);
      const resolvedTeam = (typeof winnerTeamId === 'number' && Number.isFinite(winnerTeamId))
        ? winnerTeamId
        : (winnerEntry ? winnerEntry.teamId : -1);
      const nowIso = new Date().toISOString();

      for (const seat of match.players) {
        const rec = this._ensureRawPlayer(seat.playerId, seat.displayName);
        const isWinner = resolvedTeam >= 0 ? seat.teamId === resolvedTeam : seat.faction === winnerSide;
        if (isWinner) rec.casualWins += 1;
        else rec.casualLosses += 1;
        rec.updatedAt = nowIso;
      }

      result = {
        ok: true,
        isRanked: false,
        matchId,
        format: match.format || 'ffa3p',
        playerCount: match.players.length,
        winnerFaction: winnerSide,
        winnerTeamId: resolvedTeam,
        blueBefore: blue.elo,
        blueAfter: blue.elo,
        blueDelta: 0,
        redBefore: red.elo,
        redAfter: red.elo,
        redDelta: 0,
        reason,
        durationSeconds
      };
    } else {
      if (winnerSide === 'Blue') {
        blue.casualWins += 1;
        red.casualLosses += 1;
      } else {
        red.casualWins += 1;
        blue.casualLosses += 1;
      }
      result = {
        ok: true,
        isRanked: false,
        matchId,
        winnerFaction: winnerSide,
        blueBefore: blue.elo,
        blueAfter: blue.elo,
        blueDelta: 0,
        redBefore: red.elo,
        redAfter: red.elo,
        redDelta: 0,
        reason,
        durationSeconds
      };
    }

    match.status = 'settled';
    match.result = result;
    match.settledAt = new Date().toISOString();
    this._save();
    return result;
  }

  abortMatch(matchId, reason = 'noshow') {
    const match = this.matches[matchId];
    if (!match) return null;
    if (match.status === 'settled') return match.result;
    match.status = 'aborted';
    match.abortReason = reason;
    match.settledAt = new Date().toISOString();
    this._save();
    return { ok: true, status: 'aborted', reason };
  }

  getLeaderboard(limit = 10) {
    const maxCount = Math.max(1, Math.min(50, Number(limit) || 10));
    const eligible = Object.values(this.players)
      .filter((p) => (p.rankedWins + p.rankedLosses) > 0)
      .sort((a, b) => {
        if (b.elo !== a.elo) return b.elo - a.elo;
        if (b.rankedWins !== a.rankedWins) return b.rankedWins - a.rankedWins;
        return a.displayName.localeCompare(b.displayName);
      })
      .slice(0, maxCount);

    return eligible.map((p, idx) => ({
      rank: idx + 1,
      playerId: p.playerId,
      displayName: p.displayName,
      elo: p.elo,
      tier: getRankTier(p.elo),
      rankedWins: p.rankedWins,
      rankedLosses: p.rankedLosses
    }));
  }

  _ensureRawPlayer(playerId, displayName) {
    if (!this.players[playerId]) {
      this.players[playerId] = {
        playerId,
        displayName: sanitizeDisplayName(displayName),
        elo: STARTING_ELO,
        rankedWins: 0,
        rankedLosses: 0,
        casualWins: 0,
        casualLosses: 0,
        updatedAt: new Date().toISOString()
      };
    }
    return this.players[playerId];
  }
}

module.exports = {
  DataStore,
  sanitizeDisplayName
};
