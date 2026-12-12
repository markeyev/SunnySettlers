# Sunny Settlers — Quality Improvement Proposal

## Overview
This document outlines strategic, technical, and platform-level improvements to transition **Sunny Settlers** from a high-fidelity prototype to a competitive, long-term live-service RTS.

---

## 1. Gameplay & Strategic Depth
*Goal: Mitigate mid-game stagnation and reward complex decision-making.*

### 1.1 Dynamic Economic Scaling
*   **Current State**: Hard storage caps (`min(80, 20 + 5 * occupiedZones)`) create a resource ceiling.
*   **Proposal**: Introduce **"Logistics Buildings"** (e.g., *Granary*, *Warehouse*) that provide specialized storage bonuses or "Resource Overflow" mechanics, incentivizing territorial expansion for economic efficiency rather than just survival.

### 1.2 AI Archetype System
*   **Current State**: `EnemyAIController` uses a uniform decision-making weight.
*   **Proposal**: Implement **"Personality Traits"** assigned at match start (e.g., *Aggressor*, *Expansionist*, *Turtle*). This modifies how the AI weights `AIActionKind` (e.g., Aggressor weighs `AssaultOperation` higher; Turtle weighs `DefenseTower` higher).

### 1.3 Tactical Terrain Interaction
*   **Current State**: Terrain (Fourier hills) is purely aesthetic/grounding.
*   **Proposal**: Implement **"High-Ground Advantage"**. Units positioned on higher elevation (detected via `SampleHeight`) receive modifiers to attack range or accuracy, rewarding players for utilizing the procedural topography.

---

## 2. Technical Observability & Tooling
*Goal: Improve debugging efficiency and competitive integrity.*

### 2.1 Deterministic Match Replays
*   **Proposal**: Leverage the existing `WorldSeed` architecture to implement a lightweight replay system. By recording only the `WorldSeed` and the sequence of `RPC` calls/user inputs, matches can be perfectly reconstructed for ELO dispute resolution and player education.

### 2.2 AI Decision Visualizer (Debug Overlay)
*   **Proposal**: A developer-only `PlayMode` overlay that renders the current `AIActionKind` or decision weights as floating text above the AI's Town Hall, reducing the "black box" debugging time for AI behavior.

### 2.3 Automated Visual Regression (CI/CD)
*   **Proposal**: Integrate `Tier 3 — Visual Snapshot Script` into the GitHub Actions workflow. Any changes to `Shaders` or `MeshFactories` must pass a pixel-diff threshold against the master baseline to prevent visual regressions.

---

## 3. Platform & UX Readiness
*Goal: Complete the professional "Steam-ready" lifecycle.*

### 3.1 Steam Services Integration
*   **Proposal**: Finalize `SteamPlatformService` to enable:
    *   **Steam Cloud**: For seamless cross-device progress.
    *   **Steam Workshop**: Allowing users to share specific `WorldSeed` combinations as "Community Maps."
    *   **Achievements**: Implementing the `FIRST_CONQUEST` and other milestone triggers.

### 3.2 Predictive HUD Elements
*   **Current State**: Alerts are reactive (e.g., "Low Food!").
*   **Proposal**: Add **"Resource Trajectory"** indicators. Show a "Projected Depletion" timer (e.g., *"Food reaches 0 in ~40s"*) to transition the player from reactive survival to proactive planning.

---

## Implementation Priority
1.  **P0**: Steam Services & Visual Regression (Launch Readiness)
2.  **P1**: AI Archetypes & Deterministic Replays (Competitive Foundation)
3.  **P2**: Logistics Buildings & Tactical Terrain (Mid-game Depth)
