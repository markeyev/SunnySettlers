'use strict';

const crypto = require('crypto');

const QUEUE_SPECS = {
  ranked: { playerCount: 2, format: 'duel1v1', isRanked: true, factions: ['Blue', 'Red'], teams: [0, 1] },
  casual: { playerCount: 2, format: 'duel1v1', isRanked: false, factions: ['Blue', 'Red'], teams: [0, 1] },
  public_3p: { playerCount: 3, format: 'ffa3p', isRanked: false, factions: ['Blue', 'Red', 'Gold'], teams: [0, 1, 2] },
  public_4p_2v2: { playerCount: 4, format: 'teams2v2', isRanked: false, factions: ['Blue', 'Gold', 'Red', 'Purple'], teams: [0, 0, 1, 1] },
  public_4p_ffa: { playerCount: 4, format: 'ffa4p', isRanked: false, factions: ['Blue', 'Red', 'Gold', 'Purple'], teams: [0, 1, 2, 3] }
};

function normalizeQueueName(raw) {
  const key = String(raw || '').trim().toLowerCase();
  return Object.prototype.hasOwnProperty.call(QUEUE_SPECS, key) ? key : 'casual';
}

class MatchmakingQueue {
  constructor({ ticketTtlMs = 30000, matchedRetentionMs = 120000 } = {}) {
    this.ticketTtlMs = ticketTtlMs;
    this.matchedRetentionMs = matchedRetentionMs;
    this.waiting = {};
    for (const qName of Object.keys(QUEUE_SPECS)) {
      this.waiting[qName] = [];
    }
    this.tickets = new Map();
  }

  computeAllowedEloWindow(waitMs) {
    if (waitMs >= 45000) return Infinity;
    return 100 + Math.floor(Math.max(0, waitMs) / 10000) * 50;
  }

  join({ playerId, displayName, elo, queue, now = Date.now() }) {
    const cleanQueue = normalizeQueueName(queue);
    this.pruneExpired(now);

    // Replace any pre-existing waiting ticket for the same player so they cannot double-queue
    for (const qName of Object.keys(QUEUE_SPECS)) {
      const list = this.waiting[qName];
      for (let i = list.length - 1; i >= 0; i--) {
        if (list[i].playerId === playerId) {
          this.tickets.delete(list[i].ticketId);
          list.splice(i, 1);
        }
      }
    }

    const ticket = {
      ticketId: crypto.randomBytes(8).toString('hex'),
      playerId,
      displayName,
      elo,
      queue: cleanQueue,
      status: 'waiting',
      createdAt: now,
      lastSeenAt: now,
      assignment: null
    };

    this.waiting[cleanQueue].push(ticket);
    this.tickets.set(ticket.ticketId, ticket);
    return ticket;
  }

  cancel(ticketId) {
    const ticket = this.tickets.get(ticketId);
    if (!ticket) return false;
    if (ticket.status === 'waiting') {
      const list = this.waiting[ticket.queue];
      const idx = list.indexOf(ticket);
      if (idx >= 0) list.splice(idx, 1);
      ticket.status = 'cancelled';
      return true;
    }
    return false;
  }

  pruneExpired(now = Date.now()) {
    for (const qName of Object.keys(QUEUE_SPECS)) {
      const list = this.waiting[qName];
      for (let i = list.length - 1; i >= 0; i--) {
        const t = list[i];
        if (now - t.lastSeenAt > this.ticketTtlMs) {
          t.status = 'expired';
          list.splice(i, 1);
        }
      }
    }

    for (const [id, ticket] of this.tickets.entries()) {
      const age = now - ticket.lastSeenAt;
      if ((ticket.status === 'expired' || ticket.status === 'cancelled' || ticket.status === 'error') && age > this.matchedRetentionMs) {
        this.tickets.delete(id);
      } else if (ticket.status === 'matched' && age > this.matchedRetentionMs) {
        this.tickets.delete(id);
      }
    }
  }

  findGroup(queue, now = Date.now()) {
    this.pruneExpired(now);
    const spec = QUEUE_SPECS[queue];
    const list = this.waiting[queue];
    if (!spec || !list || list.length < spec.playerCount) return null;

    if (spec.playerCount === 2) {
      for (let i = 0; i < list.length; i++) {
        const a = list[i];
        for (let j = i + 1; j < list.length; j++) {
          const b = list[j];
          if (a.playerId === b.playerId) continue;

          if (!spec.isRanked) {
            return [a, b];
          }

          const maxWait = Math.max(now - a.createdAt, now - b.createdAt);
          const allowedDiff = this.computeAllowedEloWindow(maxWait);
          if (Math.abs(a.elo - b.elo) <= allowedDiff) {
            return [a, b];
          }
        }
      }
      return null;
    }

    const picked = [];
    const seenPlayers = new Set();
    for (let i = 0; i < list.length && picked.length < spec.playerCount; i++) {
      const t = list[i];
      if (seenPlayers.has(t.playerId)) continue;
      seenPlayers.add(t.playerId);
      picked.push(t);
    }
    return picked.length === spec.playerCount ? picked : null;
  }

  findPair(queue, now = Date.now()) {
    return this.findGroup(queue, now);
  }

  markMatchedGroup(tickets, assignments, now = Date.now()) {
    if (!tickets || tickets.length === 0) return;
    const list = this.waiting[tickets[0].queue];
    for (let i = 0; i < tickets.length; i++) {
      const target = tickets[i];
      if (list) {
        const idx = list.indexOf(target);
        if (idx >= 0) list.splice(idx, 1);
      }
      target.status = 'matched';
      target.lastSeenAt = now;
      target.assignment = assignments[i];
    }
  }

  markMatched(ticketA, ticketB, assignmentA, assignmentB, now = Date.now()) {
    this.markMatchedGroup([ticketA, ticketB], [assignmentA, assignmentB], now);
  }

  getStatus(ticketId, now = Date.now()) {
    this.pruneExpired(now);
    const ticket = this.tickets.get(ticketId);
    if (!ticket) {
      return { ticketId, status: 'expired', error: 'Ticket not found or expired.' };
    }

    if (ticket.status === 'waiting') {
      ticket.lastSeenAt = now;
      const win = this.computeAllowedEloWindow(now - ticket.createdAt);
      const spec = QUEUE_SPECS[ticket.queue];
      return {
        ticketId: ticket.ticketId,
        status: 'waiting',
        queueSize: this.waiting[ticket.queue].length,
        requiredPlayers: spec ? spec.playerCount : 2,
        searchWindowElo: Number.isFinite(win) ? win : 0
      };
    }

    if (ticket.status === 'matched' && ticket.assignment) {
      ticket.lastSeenAt = now;
      return {
        ticketId: ticket.ticketId,
        status: 'matched',
        ...ticket.assignment
      };
    }

    return {
      ticketId: ticket.ticketId,
      status: ticket.status,
      error: ticket.error || ''
    };
  }
}

module.exports = { MatchmakingQueue, QUEUE_SPECS, normalizeQueueName };
