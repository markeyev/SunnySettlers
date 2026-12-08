'use strict';

const crypto = require('crypto');

class MatchmakingQueue {
  constructor({ ticketTtlMs = 30000, matchedRetentionMs = 120000 } = {}) {
    this.ticketTtlMs = ticketTtlMs;
    this.matchedRetentionMs = matchedRetentionMs;
    this.waiting = {
      ranked: [],
      casual: []
    };
    this.tickets = new Map();
  }

  computeAllowedEloWindow(waitMs) {
    if (waitMs >= 45000) return Infinity;
    return 100 + Math.floor(Math.max(0, waitMs) / 10000) * 50;
  }

  join({ playerId, displayName, elo, queue, now = Date.now() }) {
    const cleanQueue = queue === 'ranked' ? 'ranked' : 'casual';
    this.pruneExpired(now);

    // Replace any pre-existing waiting ticket for the same player so they cannot double-queue
    for (const qName of ['ranked', 'casual']) {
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
    for (const qName of ['ranked', 'casual']) {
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

  findPair(queue, now = Date.now()) {
    this.pruneExpired(now);
    const list = this.waiting[queue];
    if (!list || list.length < 2) return null;

    for (let i = 0; i < list.length; i++) {
      const a = list[i];
      for (let j = i + 1; j < list.length; j++) {
        const b = list[j];
        if (a.playerId === b.playerId) continue;

        if (queue === 'casual') {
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

  markMatched(ticketA, ticketB, assignmentA, assignmentB, now = Date.now()) {
    const list = this.waiting[ticketA.queue];
    for (const target of [ticketA, ticketB]) {
      const idx = list.indexOf(target);
      if (idx >= 0) list.splice(idx, 1);
    }

    ticketA.status = 'matched';
    ticketA.lastSeenAt = now;
    ticketA.assignment = assignmentA;

    ticketB.status = 'matched';
    ticketB.lastSeenAt = now;
    ticketB.assignment = assignmentB;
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
      return {
        ticketId: ticket.ticketId,
        status: 'waiting',
        queueSize: this.waiting[ticket.queue].length,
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

module.exports = { MatchmakingQueue };
