using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.Visuals;

namespace SunnySettlers.World
{
    /// <summary>
    /// Owns the 42x42 territory grid, renders wooden border posts & glowing perimeter bands,
    /// and validates placement rules including enemy-land Defense Tower assaults.
    /// </summary>
    public class TerritorySystem : MonoBehaviour
    {
        private readonly Faction[,] _grid = new Faction[GameConfig.TerritoryGridCount, GameConfig.TerritoryGridCount];
        private Transform _borderVisualRoot;

        public float BluePercent { get; private set; }
        public float RedPercent { get; private set; }

        public void Initialize()
        {
            _borderVisualRoot = new GameObject("TerritoryBorders").transform;
            _borderVisualRoot.SetParent(transform, false);
        }

        public void Recalculate(IReadOnlyList<BuildingInstance> buildings)
        {
            int n = GameConfig.TerritoryGridCount;
            float cell = GameConfig.TerritoryCellSize;
            float origin = -GameConfig.IslandHalfExtent;

            int blueCount = 0;
            int redCount = 0;

            for (int gx = 0; gx < n; gx++)
            {
                for (int gz = 0; gz < n; gz++)
                {
                    float wx = origin + (gx + 0.5f) * cell;
                    float wz = origin + (gz + 0.5f) * cell;
                    Vector3 pos = new Vector3(wx, 0f, wz);

                    // Outside playable island grass plateau stays None
                    if (Mathf.Abs(wx) > GameConfig.PlayableHalfExtent + 1f || Mathf.Abs(wz) > GameConfig.PlayableHalfExtent + 1f)
                    {
                        _grid[gx, gz] = Faction.None;
                        continue;
                    }

                    Faction bestFaction = Faction.None;
                    float bestScore = float.MinValue;

                    for (int i = 0; i < buildings.Count; i++)
                    {
                        BuildingInstance b = buildings[i];
                        if (b == null || b.State != BuildingState.Complete) continue;

                        BuildingSpec spec = GameConfig.GetSpec(b.Type);
                        if (spec.TerritoryRadius <= 0f) continue;

                        float dist = Vector3.Distance(pos, b.transform.position);
                        if (dist <= spec.TerritoryRadius)
                        {
                            // Tie-break closer/newer territory sources cleanly
                            float score = (spec.TerritoryRadius - dist) + (b.Type == BuildingType.DefenseTower ? 0.25f : 0f);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestFaction = b.Owner;
                            }
                        }
                    }

                    _grid[gx, gz] = bestFaction;
                    if (bestFaction == Faction.Blue) blueCount++;
                    else if (bestFaction == Faction.Red) redCount++;
                }
            }

            float totalPlayable = Mathf.Max(1, (n - 4) * (n - 4));
            BluePercent = (blueCount / totalPlayable) * 100f;
            RedPercent = (redCount / totalPlayable) * 100f;

            RebuildBorderMarkers();
        }

        public Faction GetOwnerAt(Vector3 worldPos)
        {
            int gx = Mathf.FloorToInt((worldPos.x + GameConfig.IslandHalfExtent) / GameConfig.TerritoryCellSize);
            int gz = Mathf.FloorToInt((worldPos.z + GameConfig.IslandHalfExtent) / GameConfig.TerritoryCellSize);
            if (gx < 0 || gz < 0 || gx >= GameConfig.TerritoryGridCount || gz >= GameConfig.TerritoryGridCount)
            {
                return Faction.None;
            }
            return _grid[gx, gz];
        }

        public bool IsValidBuildSpot(
            BuildingType type,
            Faction builderFaction,
            Vector3 worldPos,
            IReadOnlyList<BuildingInstance> buildings,
            out bool isEnemyLandAssault,
            out string reason)
        {
            isEnemyLandAssault = false;
            reason = "";

            BuildingSpec spec = GameConfig.GetSpec(type);
            float bound = GameConfig.PlayableHalfExtent - spec.FootprintRadius;
            if (Mathf.Abs(worldPos.x) > bound || Mathf.Abs(worldPos.z) > bound)
            {
                reason = "Too close to island coast!";
                return false;
            }

            // Clearance against existing buildings
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingInstance b = buildings[i];
                if (b == null) continue;
                float minDist = spec.FootprintRadius + GameConfig.GetSpec(b.Type).FootprintRadius + 1.1f;
                Vector3 delta = worldPos - b.transform.position;
                delta.y = 0f;
                if (delta.magnitude < minDist)
                {
                    reason = "Too close to another building!";
                    return false;
                }
            }

            Faction landOwner = GetOwnerAt(worldPos);
            Faction enemyFaction = builderFaction == Faction.Blue ? Faction.Red : Faction.Blue;

            if (landOwner == builderFaction)
            {
                return true;
            }

            if (type == BuildingType.DefenseTower && landOwner == enemyFaction)
            {
                isEnemyLandAssault = true;
                return true;
            }

            if (type == BuildingType.DefenseTower && landOwner == Faction.None)
            {
                // Allow Defense Tower to expand into neutral frontier if within 11m of friendly territory
                for (int i = 0; i < buildings.Count; i++)
                {
                    BuildingInstance b = buildings[i];
                    if (b == null || b.Owner != builderFaction || b.State != BuildingState.Complete) continue;
                    BuildingSpec bSpec = GameConfig.GetSpec(b.Type);
                    if (bSpec.TerritoryRadius <= 0f) continue;
                    if (Vector3.Distance(worldPos, b.transform.position) <= bSpec.TerritoryRadius + 8.5f)
                    {
                        return true;
                    }
                }
                reason = "Place Watchtower near your border or on Enemy Land to attack!";
                return false;
            }

            reason = landOwner == enemyFaction
                ? "Enemy land! Only a Defense Tower can invade enemy land."
                : "Must build inside your kingdom's border!";
            return false;
        }

        private void RebuildBorderMarkers()
        {
            if (_borderVisualRoot == null) return;
            for (int i = _borderVisualRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(_borderVisualRoot.GetChild(i).gameObject);
            }

            int n = GameConfig.TerritoryGridCount;
            float cell = GameConfig.TerritoryCellSize;
            float origin = -GameConfig.IslandHalfExtent;

            Material blueBand = Palette.GetUnlit("BlueBorder", Palette.TeamBlue);
            Material redBand = Palette.GetUnlit("RedBorder", Palette.TeamRed);
            Material postMat = Palette.GetLit("BorderPost", Palette.TimberDark, 0.2f, 0f, "wood");

            int postCounter = 0;
            for (int gx = 0; gx < n; gx++)
            {
                for (int gz = 0; gz < n; gz++)
                {
                    Faction owner = _grid[gx, gz];
                    if (owner == Faction.None) continue;

                    Material bandMat = owner == Faction.Blue ? blueBand : redBand;
                    float cx = origin + (gx + 0.5f) * cell;
                    float cz = origin + (gz + 0.5f) * cell;

                    bool edgeN = gz + 1 >= n || _grid[gx, gz + 1] != owner;
                    bool edgeS = gz - 1 < 0 || _grid[gx, gz - 1] != owner;
                    bool edgeE = gx + 1 >= n || _grid[gx + 1, gz] != owner;
                    bool edgeW = gx - 1 < 0 || _grid[gx - 1, gz] != owner;

                    if (edgeN) AddBorderEdge(new Vector3(cx, 0.08f, cz + cell * 0.48f), new Vector3(cell + 0.1f, 0.10f, 0.18f), bandMat, postMat, ++postCounter);
                    if (edgeS) AddBorderEdge(new Vector3(cx, 0.08f, cz - cell * 0.48f), new Vector3(cell + 0.1f, 0.10f, 0.18f), bandMat, postMat, ++postCounter);
                    if (edgeE) AddBorderEdge(new Vector3(cx + cell * 0.48f, 0.08f, cz), new Vector3(0.18f, 0.10f, cell + 0.1f), bandMat, postMat, ++postCounter);
                    if (edgeW) AddBorderEdge(new Vector3(cx - cell * 0.48f, 0.08f, cz), new Vector3(0.18f, 0.10f, cell + 0.1f), bandMat, postMat, ++postCounter);
                }
            }
        }

        private void AddBorderEdge(Vector3 pos, Vector3 scale, Material bandMat, Material postMat, int index)
        {
            ToyBuildingFactory.AddPart(_borderVisualRoot, PrimitiveType.Cube, "BorderBand", pos, scale, Vector3.zero, bandMat);
            if (index % 3 == 0)
            {
                ToyBuildingFactory.AddPart(_borderVisualRoot, PrimitiveType.Cylinder, "BorderPost", pos + Vector3.up * 0.28f, new Vector3(0.16f, 0.30f, 0.16f), Vector3.zero, postMat);
                ToyBuildingFactory.AddPart(_borderVisualRoot, PrimitiveType.Sphere, "BorderCap", pos + Vector3.up * 0.62f, Vector3.one * 0.22f, Vector3.zero, bandMat);
            }
        }
    }
}
