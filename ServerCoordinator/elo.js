'use strict';

const STARTING_ELO = 1000;
const K_FACTOR = 32;
const MIN_ELO = 100;

function getRankTier(elo) {
  if (elo < 900) return 'Wood';
  if (elo < 1100) return 'Bronze';
  if (elo < 1300) return 'Silver';
  if (elo < 1500) return 'Gold';
  if (elo < 1700) return 'Platinum';
  return 'Crown';
}

function calculateEloUpdate(winnerElo, loserElo, kFactor = K_FACTOR) {
  const expectedWinner = 1.0 / (1.0 + Math.pow(10.0, (loserElo - winnerElo) / 400.0));
  const delta = Math.max(1, Math.round(kFactor * (1.0 - expectedWinner)));

  const winnerAfter = winnerElo + delta;
  const loserAfter = Math.max(MIN_ELO, loserElo - delta);

  return {
    winnerBefore: winnerElo,
    winnerAfter,
    winnerDelta: winnerAfter - winnerElo,
    loserBefore: loserElo,
    loserAfter,
    loserDelta: loserAfter - loserElo
  };
}

module.exports = {
  STARTING_ELO,
  K_FACTOR,
  MIN_ELO,
  getRankTier,
  calculateEloUpdate
};
