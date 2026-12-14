using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.World
{
    public struct BuildingObstacle
    {
        public Vector2 CenterXZ;
        public float Radius;
    }

    public sealed class ZoneFenceData
    {
        public Vector2Int Zone;
        public float CooldownRemaining;
        public bool UnderSiege;
    }

    /// <summary>
    /// Tracks per-zone Citizen Militia Reserve rebuild cooldowns and provides building footprint
    /// avoidance & collision math without any physical border walls or gate obstacles.
    /// </summary>
    public class ZoneFenceSystem : MonoBehaviour
    {
        private readonly ZoneFenceData[,] _zones = new ZoneFenceData[GameConfig.MaxZoneGridCount, GameConfig.MaxZoneGridCount];
        private readonly List<ZoneFenceData> _allZoneList = new List<ZoneFenceData>(GameConfig.MaxTotalZones);

        public IReadOnlyList<ZoneFenceData> AllZones => _allZoneList;

        public void Initialize(DioramaWorldBuilder world, TerritorySystem territory, FogOfWarSystem fog)
        {
            _allZoneList.Clear();
            for (int x = 0; x < GameConfig.MaxZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.MaxZoneGridCount; z++)
                {
                    var data = new ZoneFenceData
                    {
                        Zone = new Vector2Int(x, z),
                        CooldownRemaining = 0f,
                        UnderSiege = false
                    };
                    _zones[x, z] = data;
                    if (world != null && world.Topology != null)
                    {
                        if (world.Topology.IsValidCoord(data.Zone)) _allZoneList.Add(data);
                    }
                    else if (x < GameConfig.ZoneGridCount && z < GameConfig.ZoneGridCount)
                    {
                        _allZoneList.Add(data);
                    }
                }
            }
        }

        public void SetViewerFaction(Faction viewerFaction) { }
        public void RefreshFogVisibility() { }

        public ZoneFenceData GetZoneData(Vector2Int zone)
        {
            if (zone.x < 0 || zone.y < 0 || zone.x >= GameConfig.MaxZoneGridCount || zone.y >= GameConfig.MaxZoneGridCount)
                return null;
            return _zones[zone.x, zone.y];
        }

        public float GetCooldownRemaining(Vector2Int zone)
        {
            ZoneFenceData d = GetZoneData(zone);
            return d != null ? Mathf.Max(0f, d.CooldownRemaining) : 0f;
        }

        public void StartCooldown(Vector2Int zone, float seconds = GameConfig.MilitiaRebuildCooldownSeconds)
        {
            ZoneFenceData d = GetZoneData(zone);
            if (d != null)
            {
                d.CooldownRemaining = Mathf.Max(d.CooldownRemaining, Mathf.Max(0f, seconds));
            }
        }

        public void SetZoneUnderSiege(Vector2Int zone, bool underSiege)
        {
            ZoneFenceData d = GetZoneData(zone);
            if (d != null) d.UnderSiege = underSiege;
        }

        public void TickCooldownsAndState(float dt)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < _allZoneList.Count; i++)
            {
                ZoneFenceData d = _allZoneList[i];
                if (d.CooldownRemaining > 0f)
                {
                    d.CooldownRemaining = Mathf.Max(0f, d.CooldownRemaining - dt);
                }
            }
        }

        public void ApplyNetworkSnapshot(Vector2Int zone, bool underSiege, float cooldownRemaining)
        {
            ZoneFenceData d = GetZoneData(zone);
            if (d == null) return;
            d.UnderSiege = underSiege;
            d.CooldownRemaining = Mathf.Max(0f, cooldownRemaining);
        }

        // =========================================================================
        // BUILDING OBSTACLE AVOIDANCE & COLLISION HELPERS
        // =========================================================================

        public static Vector2 ComputeBuildingAvoidDirection(
            Vector2 prevXZ,
            Vector2 desiredDirXZ,
            Vector2 targetXZ,
            IReadOnlyList<BuildingObstacle> obstacles,
            float preferredSideSign = 1f)
        {
            if (obstacles == null || obstacles.Count == 0 || desiredDirXZ.sqrMagnitude < 0.0001f)
                return desiredDirXZ;

            Vector2 dir = desiredDirXZ.normalized;
            float distToTarget = Vector2.Distance(prevXZ, targetXZ);
            float lookAhead = Mathf.Min(distToTarget, 6.0f);
            if (lookAhead < 0.35f) return dir;

            BuildingObstacle hitObs = default;
            float bestProj = float.MaxValue;
            bool found = false;

            for (int i = 0; i < obstacles.Count; i++)
            {
                BuildingObstacle obs = obstacles[i];
                if (obs.Radius <= 0.1f) continue;
                // Do not steer away from an obstacle whose center contains the destination itself
                if (Vector2.Distance(targetXZ, obs.CenterXZ) < obs.Radius - 0.15f) continue;

                Vector2 rel = obs.CenterXZ - prevXZ;
                float proj = Vector2.Dot(rel, dir);
                if (proj < -0.15f || proj > lookAhead + obs.Radius) continue;

                Vector2 closestAlongRay = prevXZ + dir * Mathf.Clamp(proj, 0f, lookAhead);
                float perpDist = Vector2.Distance(closestAlongRay, obs.CenterXZ);
                if (perpDist < obs.Radius + 0.28f && proj < bestProj)
                {
                    bestProj = proj;
                    hitObs = obs;
                    found = true;
                }
            }

            if (!found) return dir;

            Vector2 relObs = hitObs.CenterXZ - prevXZ;
            float sideCross = dir.x * relObs.y - dir.y * relObs.x;
            float chooseSign = Mathf.Abs(sideCross) >= 0.45f
                ? (sideCross >= 0f ? 1f : -1f)
                : (preferredSideSign >= 0f ? 1f : -1f);
            Vector2 tangent = chooseSign >= 0f ? new Vector2(dir.y, -dir.x) : new Vector2(-dir.y, dir.x);
            Vector2 radialOut = relObs.sqrMagnitude > 0.0001f ? -relObs.normalized : tangent;
            float distToCenter = relObs.magnitude;
            float urgency = Mathf.Clamp01(1.35f - (distToCenter - hitObs.Radius) * 0.35f);
            float pushOutWeight = distToCenter < hitObs.Radius + 0.35f ? 0.55f : 0f;
            Vector2 blended = dir * (1f - urgency * 0.65f) + tangent * (0.85f + urgency * 0.75f) + radialOut * pushOutWeight;
            return blended.sqrMagnitude > 0.0001f ? blended.normalized : tangent;
        }

        public static bool ResolveBuildingCollision(
            Vector2 prevXZ,
            Vector2 nextXZ,
            IReadOnlyList<BuildingObstacle> obstacles,
            out Vector2 resolvedXZ)
        {
            resolvedXZ = nextXZ;
            if (obstacles == null || obstacles.Count == 0) return false;

            bool blockedAny = false;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < obstacles.Count; i++)
                {
                    BuildingObstacle obs = obstacles[i];
                    if (obs.Radius <= 0.1f) continue;
                    Vector2 delta = resolvedXZ - obs.CenterXZ;
                    float distSq = delta.sqrMagnitude;
                    float minR = obs.Radius;
                    if (distSq < minR * minR)
                    {
                        Vector2 pushDir;
                        if (distSq > 0.00001f)
                        {
                            pushDir = delta / Mathf.Sqrt(distSq);
                        }
                        else
                        {
                            Vector2 prevDelta = prevXZ - obs.CenterXZ;
                            pushDir = prevDelta.sqrMagnitude > 0.00001f ? prevDelta.normalized : Vector2.up;
                        }
                        resolvedXZ = obs.CenterXZ + pushDir * (minR + 0.02f);
                        blockedAny = true;
                    }
                }
            }
            return blockedAny;
        }

        public static bool IsPointInsideAnyBuilding(Vector2 ptXZ, IReadOnlyList<BuildingObstacle> obstacles, float extraMargin = 0.1f)
        {
            if (obstacles == null) return false;
            for (int i = 0; i < obstacles.Count; i++)
            {
                BuildingObstacle obs = obstacles[i];
                float r = obs.Radius + extraMargin;
                if ((ptXZ - obs.CenterXZ).sqrMagnitude < r * r) return true;
            }
            return false;
        }

        public static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b) =>
            DistancePointToSegment(p, a, b, out _);

        public static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b, out Vector2 closest)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.00001f)
            {
                closest = a;
                return Vector2.Distance(p, a);
            }
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            closest = a + ab * t;
            return Vector2.Distance(p, closest);
        }
    }
}
