using System;
using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Audio;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.Visuals;

namespace SunnySettlers.World
{
    public struct BuildingObstacle
    {
        public Vector2 CenterXZ;
        public float Radius;
    }

    public struct FenceGate
    {
        public Vector2 CenterXZ;
        public Vector2 OutwardNormalXZ;
        public Vector2 TangentXZ;
        public float HalfWidth;
        public Vector3 OutsideEntry;
        public Vector3 InsideEntry;
        public Vector2Int NeighborZone;
    }

    public struct FenceSegment
    {
        public Vector2 A;
        public Vector2 B;
        public Vector2 OutwardNormal;
        public bool IsGateSegment;
    }

    public sealed class ZoneFenceData
    {
        public Vector2Int Zone;
        public Faction Owner;
        public bool HasFence;
        public float CurrentHp;
        public float MaxHp;
        public float CooldownRemaining;
        public bool UnderSiege;
        public float SiegeDpsWindowAccum;
        public float SiegeDpsWindowTimer;
        public Vector2 CentroidXZ;
        public readonly List<Vector2> InsetPolygonXZ = new List<Vector2>(16);
        public readonly List<Vector2> ExteriorOffsetRingXZ = new List<Vector2>(16);
        public readonly List<Vector2> InteriorOffsetRingXZ = new List<Vector2>(16);
        public readonly List<FenceGate> Gates = new List<FenceGate>(8);
        public readonly List<FenceSegment> SolidSegments = new List<FenceSegment>(24);
        public readonly List<FenceSegment> AllSegments = new List<FenceSegment>(16);

        public GameObject VisualRoot;
        public GameObject HpBarRoot;
        public Transform HpBarFill;
    }

    /// <summary>
    /// Owns per-zone wooden protection fences with arched gates, 3-cycle post-attack rebuild cooldowns,
    /// deterministic perimeter cost, fence & gate collision math, and building footprint obstacle resolution.
    /// </summary>
    public class ZoneFenceSystem : MonoBehaviour
    {
        private readonly ZoneFenceData[,] _fences = new ZoneFenceData[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];
        private readonly List<ZoneFenceData> _activeFences = new List<ZoneFenceData>(25);
        private readonly List<ZoneFenceData> _allFenceList = new List<ZoneFenceData>(25);
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>();

        private DioramaWorldBuilder _world;
        private TerritorySystem _territory;
        private FogOfWarSystem _fog;
        private Transform _visualsRoot;
        private Faction _viewerFaction = Faction.Blue;
        private float _siegeEffectTimer;
        private static Mesh s_vikingLogShaftMesh;
        private static Mesh s_vikingLogTipMesh;

        public IReadOnlyList<ZoneFenceData> AllFences => _allFenceList;
        public IReadOnlyList<ZoneFenceData> ActiveFences => _activeFences;

        public void Initialize(DioramaWorldBuilder world, TerritorySystem territory, FogOfWarSystem fog)
        {
            _world = world;
            _territory = territory;
            _fog = fog;

            if (_visualsRoot != null)
            {
                ProceduralMeshCombiner.DestroyOwnedMeshes(_ownedMeshes);
                if (Application.isPlaying) Destroy(_visualsRoot.gameObject);
                else DestroyImmediate(_visualsRoot.gameObject);
                _visualsRoot = null;
            }

            _visualsRoot = new GameObject("ZoneFences").transform;
            _visualsRoot.SetParent(transform, false);

            _activeFences.Clear();
            _allFenceList.Clear();
            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    var coord = new Vector2Int(x, z);
                    var data = new ZoneFenceData
                    {
                        Zone = coord,
                        Owner = Faction.None,
                        MaxHp = GameConfig.ZoneFenceMaxHp
                    };
                    _fences[x, z] = data;
                    _allFenceList.Add(data);
                }
            }
        }

        private void OnDestroy()
        {
            ProceduralMeshCombiner.DestroyOwnedMeshes(_ownedMeshes);
        }

        public void SetViewerFaction(Faction viewerFaction)
        {
            _viewerFaction = viewerFaction == Faction.None ? Faction.Blue : viewerFaction;
            RefreshFogVisibility();
        }

        public ZoneFenceData GetFenceData(Vector2Int zone)
        {
            if (zone.x < 0 || zone.y < 0 || zone.x >= GameConfig.ZoneGridCount || zone.y >= GameConfig.ZoneGridCount)
                return null;
            return _fences[zone.x, zone.y];
        }

        public bool HasFence(Vector2Int zone)
        {
            ZoneFenceData d = GetFenceData(zone);
            return d != null && d.HasFence && d.CurrentHp > 0f;
        }

        public float GetCooldownRemaining(Vector2Int zone)
        {
            ZoneFenceData d = GetFenceData(zone);
            return d != null ? Mathf.Max(0f, d.CooldownRemaining) : 0f;
        }

        public int GetZoneFenceWoodCost(Vector2Int zone)
        {
            float perimeter = 4f * GameConfig.ZoneSize;
            if (_world != null && _world.Topology != null)
            {
                IReadOnlyList<Vector2> poly = _world.Topology.GetZonePolygon(zone);
                if (poly != null && poly.Count >= 3)
                {
                    perimeter = ComputePolygonPerimeter(poly);
                }
            }
            return GameConfig.ComputeZoneFenceWoodCost(perimeter);
        }

        public bool CanBuildFence(Vector2Int zone, Faction faction, IReadOnlyList<AssaultOperation> assaults, out string reason)
        {
            reason = "";
            if (_territory == null || !_territory.IsValidCoordPublic(zone))
            {
                reason = "Invalid zone!";
                return false;
            }
            Faction zoneOwner = _territory.GetZoneOwner(zone);
            if (zoneOwner != faction)
            {
                reason = zoneOwner == Faction.None
                    ? $"Claim Zone ({zone.x},{zone.y}) with a Tower first!"
                    : $"Zone ({zone.x},{zone.y}) belongs to the enemy!";
                return false;
            }

            ZoneFenceData data = GetFenceData(zone);
            if (data == null)
            {
                reason = "Invalid zone!";
                return false;
            }
            if (data.HasFence)
            {
                reason = $"Zone ({zone.x},{zone.y}) already has a Wooden Fence!";
                return false;
            }
            if (data.CooldownRemaining > 0.05f)
            {
                reason = $"Fence cooldown: {Mathf.CeilToInt(data.CooldownRemaining)}s remaining after attack!";
                return false;
            }

            if (assaults != null)
            {
                for (int i = 0; i < assaults.Count; i++)
                {
                    AssaultOperation op = assaults[i];
                    if (op != null && op.TargetZone == zone &&
                        op.State != AssaultState.Completed && op.State != AssaultState.FailedCanceled)
                    {
                        reason = $"Cannot fence Zone ({zone.x},{zone.y}) during an active siege!";
                        return false;
                    }
                }
            }

            return true;
        }

        public bool TryBuildFence(
            Vector2Int zone,
            Faction faction,
            FactionEconomy economy,
            IReadOnlyList<AssaultOperation> assaults,
            IReadOnlyList<SettlerUnit> units,
            out string feedback)
        {
            if (!CanBuildFence(zone, faction, assaults, out feedback))
            {
                return false;
            }

            int woodCost = GetZoneFenceWoodCost(zone);
            if (economy == null || !economy.TryConsumeImmediate(woodCost, 0, 0))
            {
                feedback = $"Need {woodCost} Wood to build Zone ({zone.x},{zone.y}) Fence!";
                return false;
            }

            ZoneFenceData data = GetFenceData(zone);
            ActivateFenceData(data, faction, GameConfig.ZoneFenceMaxHp, GameConfig.ZoneFenceMaxHp, 0f, false);
            PushUnitsClearOfFence(data, units);

            Vector3 center = _territory != null ? _territory.GetZoneCenter(zone) : Vector3.zero;
            FloatingFeedback.SpawnBurst(center + Vector3.up * 1.2f, Palette.TimberLight, 16, 4.5f, 0.22f);
            FloatingFeedback.SpawnText(center + Vector3.up * 2.5f, $"Zone ({zone.x},{zone.y}) Fenced (-{woodCost}W)", Palette.GetFactionColor(faction, true), 1.05f);
            if (ToyAudioManager.Instance != null) ToyAudioManager.Instance.PlayBuildComplete(center);

            feedback = $"Built Wooden Fence around Zone ({zone.x},{zone.y}) (-{woodCost}W)!";
            return true;
        }

        public void ApplyFenceSiegeDamage(Vector2Int zone, float rawDamage, float dt, Vector3 hitPos, out bool justDestroyed)
        {
            justDestroyed = false;
            ZoneFenceData data = GetFenceData(zone);
            if (data == null || !data.HasFence || data.CurrentHp <= 0f) return;

            // Every enemy strike starts/refreshes the 3-cycle (60s) rebuild cooldown
            data.CooldownRemaining = GameConfig.ZoneFenceRebuildCooldownSeconds;
            data.UnderSiege = true;

            float maxFrameDamage = GameConfig.GetMaxEffectiveFenceDps() * Mathf.Max(Time.deltaTime, 0.01f);
            // Accumulate damage against 0.25s cap bucket so large squads stay smoothly capped at MaxEffectiveFenceDps
            data.SiegeDpsWindowTimer += Mathf.Max(0f, dt);
            float windowCap = GameConfig.GetMaxEffectiveFenceDps() * 0.25f;
            if (data.SiegeDpsWindowTimer >= 0.25f)
            {
                data.SiegeDpsWindowTimer %= 0.25f;
                data.SiegeDpsWindowAccum = 0f;
            }

            float remainingCap = Mathf.Max(0f, windowCap - data.SiegeDpsWindowAccum);
            float applied = Mathf.Min(rawDamage, remainingCap);
            if (applied <= 0.001f && data.SiegeDpsWindowAccum <= 0.001f)
            {
                applied = Mathf.Min(rawDamage, maxFrameDamage);
            }
            data.SiegeDpsWindowAccum += applied;

            data.CurrentHp = Mathf.Max(0f, data.CurrentHp - applied);
            UpdateFenceHpBar(data);

            _siegeEffectTimer -= Time.deltaTime;
            if (_siegeEffectTimer <= 0f)
            {
                _siegeEffectTimer = 0.22f;
                FloatingFeedback.SpawnBurst(hitPos + Vector3.up * 0.8f, Palette.TimberLight, 5, 2.8f, 0.14f);
            }

            if (data.CurrentHp <= 0f)
            {
                justDestroyed = true;
                DestroyFenceInternal(data, keepCooldown: true, showFeedback: true);
            }
        }

        public void SetZoneUnderSiege(Vector2Int zone, bool underSiege)
        {
            ZoneFenceData d = GetFenceData(zone);
            if (d != null && d.HasFence)
            {
                d.UnderSiege = underSiege;
            }
        }

        public void TickCooldownsAndState(float dt)
        {
            for (int i = 0; i < _allFenceList.Count; i++)
            {
                ZoneFenceData d = _allFenceList[i];
                if (d == null) continue;

                if (d.CooldownRemaining > 0f && !d.UnderSiege)
                {
                    d.CooldownRemaining = Mathf.Max(0f, d.CooldownRemaining - dt);
                }

                if (d.HasFence && _territory != null && _territory.GetZoneOwner(d.Zone) != d.Owner)
                {
                    DestroyFenceInternal(d, keepCooldown: false, showFeedback: false);
                }

                if (d.HasFence)
                {
                    d.SiegeDpsWindowTimer += dt;
                    if (d.SiegeDpsWindowTimer >= 0.25f)
                    {
                        d.SiegeDpsWindowTimer = 0f;
                        d.SiegeDpsWindowAccum = 0f;
                    }
                }
            }

            RefreshFogVisibility();
        }

        public void RefreshFogVisibility()
        {
            for (int i = 0; i < _activeFences.Count; i++)
            {
                ZoneFenceData d = _activeFences[i];
                if (d == null || d.VisualRoot == null) continue;
                bool visible = _fog == null || d.Owner == _viewerFaction || _fog.IsZoneExplored(_viewerFaction, d.Zone);
                if (d.VisualRoot.activeSelf != visible)
                {
                    d.VisualRoot.SetActive(visible);
                }
                UpdateFenceHpBar(d);
            }
        }

        public void ApplyNetworkSnapshot(
            Vector2Int zone,
            Faction owner,
            bool hasFence,
            bool underSiege,
            float currentHp,
            float maxHp,
            float cooldownRemaining)
        {
            ZoneFenceData data = GetFenceData(zone);
            if (data == null) return;

            if (!hasFence || owner == Faction.None || currentHp <= 0f)
            {
                if (data.HasFence)
                {
                    DestroyFenceInternal(data, keepCooldown: false, showFeedback: false);
                }
                data.Owner = owner;
                data.CooldownRemaining = Mathf.Max(0f, cooldownRemaining);
                data.UnderSiege = underSiege;
                return;
            }

            bool needRebuildVisual = !data.HasFence || data.Owner != owner;
            if (needRebuildVisual)
            {
                ActivateFenceData(data, owner, currentHp, maxHp > 0f ? maxHp : GameConfig.ZoneFenceMaxHp, cooldownRemaining, underSiege);
            }
            else
            {
                data.CurrentHp = currentHp;
                data.MaxHp = maxHp > 0f ? maxHp : GameConfig.ZoneFenceMaxHp;
                data.CooldownRemaining = Mathf.Max(0f, cooldownRemaining);
                data.UnderSiege = underSiege;
                UpdateFenceHpBar(data);
            }
        }

        private bool IsSharedFencedFriendlyNeighbor(Vector2Int zone, Faction owner, Vector2Int neighbor)
        {
            if (owner == Faction.None || neighbor == zone) return false;
            ZoneFenceData nb = GetFenceData(neighbor);
            return nb != null && nb.HasFence && nb.CurrentHp > 0f && nb.Owner == owner;
        }

        private void RebuildAdjacentSameOwnerFences(Vector2Int zone, Faction owner)
        {
            if (owner == Faction.None) return;
            if (_world != null && _world.Topology != null)
            {
                IReadOnlyList<Vector2Int> nbrs = _world.Topology.GetNeighbors(zone);
                if (nbrs != null)
                {
                    for (int i = 0; i < nbrs.Count; i++)
                    {
                        ZoneFenceData nb = GetFenceData(nbrs[i]);
                        if (nb != null && nb.HasFence && nb.CurrentHp > 0f && nb.Owner == owner)
                        {
                            RebuildZoneGeometry(nb);
                            RebuildFenceVisual(nb);
                        }
                    }
                    RefreshFogVisibility();
                    return;
                }
            }

            int[] dx = { -1, 1, 0, 0 };
            int[] dz = { 0, 0, -1, 1 };
            for (int i = 0; i < 4; i++)
            {
                ZoneFenceData nb = GetFenceData(new Vector2Int(zone.x + dx[i], zone.y + dz[i]));
                if (nb != null && nb.HasFence && nb.CurrentHp > 0f && nb.Owner == owner)
                {
                    RebuildZoneGeometry(nb);
                    RebuildFenceVisual(nb);
                }
            }
            RefreshFogVisibility();
        }

        private void ActivateFenceData(ZoneFenceData data, Faction owner, float hp, float maxHp, float cooldown, bool underSiege)
        {
            data.Owner = owner;
            data.HasFence = true;
            data.MaxHp = maxHp;
            data.CurrentHp = Mathf.Clamp(hp, 0f, maxHp);
            data.CooldownRemaining = Mathf.Max(0f, cooldown);
            data.UnderSiege = underSiege;
            data.SiegeDpsWindowAccum = 0f;
            data.SiegeDpsWindowTimer = 0f;

            if (!_activeFences.Contains(data))
            {
                _activeFences.Add(data);
            }
            RebuildZoneGeometry(data);
            RebuildFenceVisual(data);
            RebuildAdjacentSameOwnerFences(data.Zone, owner);
            RefreshFogVisibility();
        }

        private void DestroyFenceInternal(ZoneFenceData data, bool keepCooldown, bool showFeedback)
        {
            Vector3 center = _territory != null ? _territory.GetZoneCenter(data.Zone) : new Vector3(data.CentroidXZ.x, 0f, data.CentroidXZ.y);
            Faction oldOwner = data.Owner;

            data.HasFence = false;
            data.UnderSiege = false;
            data.CurrentHp = 0f;
            data.SiegeDpsWindowAccum = 0f;
            data.SiegeDpsWindowTimer = 0f;
            if (!keepCooldown) data.CooldownRemaining = 0f;
            data.Gates.Clear();
            data.SolidSegments.Clear();
            data.AllSegments.Clear();
            data.InsetPolygonXZ.Clear();
            data.ExteriorOffsetRingXZ.Clear();
            _activeFences.Remove(data);

            if (data.VisualRoot != null)
            {
                if (Application.isPlaying) Destroy(data.VisualRoot);
                else DestroyImmediate(data.VisualRoot);
                data.VisualRoot = null;
                data.HpBarRoot = null;
                data.HpBarFill = null;
            }

            RebuildAdjacentSameOwnerFences(data.Zone, oldOwner);

            if (showFeedback)
            {
                ToyAudioManager.Instance?.PlayBuildingCollapse(center);
                FloatingFeedback.SpawnBurst(center + Vector3.up * 1.4f, Palette.TimberLight, 24, 5.2f, 0.24f);
                FloatingFeedback.SpawnText(center + Vector3.up * 2.8f, $"{FactionUtility.GetDisplayName(oldOwner)} Fence Destroyed!", Palette.AlertCoral, 1.15f);
            }
        }

        private Vector2Int ResolveEdgeNeighborZone(Vector2Int zone, Vector2 edgeA, Vector2 edgeB, Vector2 outNorm, Vector2 centroid)
        {
            Vector2 mid = (edgeA + edgeB) * 0.5f;
            if (_world != null && _world.Topology != null)
            {
                IReadOnlyList<Vector2Int> nbrs = _world.Topology.GetNeighbors(zone);
                if (nbrs != null)
                {
                    Vector2Int bestNb = zone;
                    float bestScore = float.MaxValue;
                    for (int i = 0; i < nbrs.Count; i++)
                    {
                        Vector2Int nb = nbrs[i];
                        if (!_world.Topology.TryGetSharedEdge(zone, nb, out Vector3 sharedMid3, out _, out _, out _)) continue;
                        Vector2 sharedMid = new Vector2(sharedMid3.x, sharedMid3.z);
                        float d = DistancePointToSegment(sharedMid, edgeA, edgeB) + Vector2.Distance(sharedMid, mid) * 0.25f;
                        if (d < bestScore)
                        {
                            bestScore = d;
                            bestNb = nb;
                        }
                    }
                    if (bestNb != zone && bestScore <= 3.0f) return bestNb;
                }
            }

            if (_territory != null)
            {
                Vector2 probe = mid + outNorm * 1.6f;
                Vector2Int zoned = _territory.WorldToZone(new Vector3(probe.x, 0f, probe.y));
                if (zoned != zone && _territory.IsValidCoordPublic(zoned)) return zoned;
            }
            return zone;
        }

        private void RebuildZoneGeometry(ZoneFenceData data)
        {
            data.Gates.Clear();
            data.SolidSegments.Clear();
            data.AllSegments.Clear();
            data.InsetPolygonXZ.Clear();
            data.ExteriorOffsetRingXZ.Clear();

            List<Vector2> rawPoly = new List<Vector2>(24);
            Vector2 centroid;
            const float insetAmount = 0.35f;
            if (_world != null && _world.Topology != null)
            {
                IReadOnlyList<Vector2> srcPoly = _world.Topology.GetZonePolygon(data.Zone);
                centroid = _world.Topology.GetZoneCentroidXZ(data.Zone);
                if (srcPoly != null)
                {
                    for (int i = 0; i < srcPoly.Count; i++)
                    {
                        Vector2 v = srcPoly[i];
                        Vector2 dir = centroid - v;
                        float len = dir.magnitude;
                        rawPoly.Add(len > 0.01f ? v + (dir / len) * insetAmount : v);
                    }
                }
            }
            else
            {
                Vector3 c = _territory != null ? _territory.GetZoneCenter(data.Zone) : Vector3.zero;
                centroid = new Vector2(c.x, c.z);
                float h = GameConfig.ZoneSize * 0.5f - insetAmount;
                rawPoly.Add(centroid + new Vector2(-h, -h));
                rawPoly.Add(centroid + new Vector2(h, -h));
                rawPoly.Add(centroid + new Vector2(h, h));
                rawPoly.Add(centroid + new Vector2(-h, h));
            }

            List<Vector2> poly = SimplifyCollinearPolygonEdges(
                rawPoly,
                centroid,
                (ea, eb, outN) => ResolveEdgeNeighborZone(data.Zone, ea, eb, outN, centroid),
                data.Zone);

            data.CentroidXZ = centroid;
            data.InsetPolygonXZ.AddRange(poly);
            BuildExteriorOffsetRing(poly, centroid, 2.2f, data.ExteriorOffsetRingXZ);
            BuildExteriorOffsetRing(poly, centroid, -1.6f, data.InteriorOffsetRingXZ);

            bool[] skipEdges = new bool[poly.Count];
            var gatedNeighbors = new HashSet<Vector2Int>();

            // Omit shared borders with same-owner fenced neighbors; place at most ONE gate per dry neighbor zone
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                Vector2 ab = b - a;
                float segLen = ab.magnitude;
                if (segLen < 0.25f) continue;

                Vector2 tangent = ab / segLen;
                Vector2 outNorm = new Vector2(tangent.y, -tangent.x);
                if (Vector2.Dot(outNorm, (a + b) * 0.5f - centroid) < 0f) outNorm = -outNorm;

                Vector2Int nb = ResolveEdgeNeighborZone(data.Zone, a, b, outNorm, centroid);
                if (nb != data.Zone && IsSharedFencedFriendlyNeighbor(data.Zone, data.Owner, nb))
                {
                    skipEdges[i] = true;
                    continue;
                }

                if (nb == data.Zone || segLen < 4.5f || gatedNeighbors.Contains(nb)) continue;
                if (!TryFindWalkableGateCenterOnEdge(a, b, centroid, out Vector2 gateCenter)) continue;

                float hw = Mathf.Min(GameConfig.ZoneFenceGateHalfWidth, segLen * 0.22f);
                Vector2 outPt = gateCenter + outNorm * 2.3f;
                Vector2 inPt = gateCenter - outNorm * 2.3f;
                float outY = _world != null ? _world.SampleWalkHeight(outPt.x, outPt.y) : 0f;
                float inY = _world != null ? _world.SampleWalkHeight(inPt.x, inPt.y) : 0f;

                gatedNeighbors.Add(nb);
                data.Gates.Add(new FenceGate
                {
                    CenterXZ = gateCenter,
                    OutwardNormalXZ = outNorm,
                    TangentXZ = tangent,
                    HalfWidth = hw,
                    OutsideEntry = new Vector3(outPt.x, outY, outPt.y),
                    InsideEntry = new Vector3(inPt.x, inY, inPt.y),
                    NeighborZone = nb
                });
            }

            BuildZoneFenceGeometry(poly, centroid, data.Gates, data.SolidSegments, data.AllSegments, skipEdges);
        }

        private bool TryFindWalkableGateCenterOnEdge(Vector2 a, Vector2 b, Vector2 zoneCentroid, out Vector2 gateCenter)
        {
            gateCenter = (a + b) * 0.5f;
            float[] tCandidates = { 0.50f, 0.35f, 0.65f, 0.25f, 0.75f, 0.18f, 0.82f, 0.12f, 0.88f };
            float centroidSide = _world != null ? _world.GetRiverSignedDistance(new Vector3(zoneCentroid.x, 0f, zoneCentroid.y)) : 10f;

            for (int i = 0; i < tCandidates.Length; i++)
            {
                Vector2 pt = Vector2.Lerp(a, b, tCandidates[i]);
                if (_world == null)
                {
                    gateCenter = pt;
                    return true;
                }
                Vector3 pt3 = new Vector3(pt.x, 0f, pt.y);
                if (!_world.IsInsidePlayableIsland(pt3, 2.0f)) continue;
                float rDist = _world.GetRiverSignedDistance(pt3);
                // Keep gate out of river water channel & on matching dry bank
                if (Mathf.Abs(rDist) < 3.1f) continue;
                if (Mathf.Abs(centroidSide) >= 3.4f && rDist * centroidSide < 0f) continue;

                gateCenter = pt;
                return true;
            }
            return false;
        }

        private static Mesh GetOrCreateVikingLogShaftMesh()
        {
            if (s_vikingLogShaftMesh != null) return s_vikingLogShaftMesh;

            const int sides = 6;
            var verts = new List<Vector3>(sides * 4 + sides * 3);
            var uvs = new List<Vector2>(sides * 4 + sides * 3);
            var tris = new List<int>(sides * 6 + sides * 3);

            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                Vector3 t0 = new Vector3(b0.x * 0.94f, 1f, b0.z * 0.94f);
                Vector3 t1 = new Vector3(b1.x * 0.94f, 1f, b1.z * 0.94f);

                int vIdx = verts.Count;
                verts.Add(b0);
                verts.Add(t0);
                verts.Add(t1);
                verts.Add(b1);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(1f, 0f));
                tris.Add(vIdx);
                tris.Add(vIdx + 1);
                tris.Add(vIdx + 2);
                tris.Add(vIdx);
                tris.Add(vIdx + 2);
                tris.Add(vIdx + 3);
            }

            var mesh = new Mesh { name = "VikingLogShaftMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            s_vikingLogShaftMesh = mesh;
            return s_vikingLogShaftMesh;
        }

        private static Mesh GetOrCreateVikingLogTipMesh()
        {
            if (s_vikingLogTipMesh != null) return s_vikingLogTipMesh;

            const int sides = 6;
            var verts = new List<Vector3>(sides * 3);
            var uvs = new List<Vector2>(sides * 3);
            var tris = new List<int>(sides * 3);
            Vector3 apex = new Vector3(0f, 1f, 0f);

            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * 0.47f, 0f, Mathf.Sin(a0) * 0.47f);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * 0.47f, 0f, Mathf.Sin(a1) * 0.47f);

                int vIdx = verts.Count;
                verts.Add(b0);
                verts.Add(apex);
                verts.Add(b1);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(0.5f, 1f));
                uvs.Add(new Vector2(1f, 0f));
                tris.Add(vIdx);
                tris.Add(vIdx + 1);
                tris.Add(vIdx + 2);
            }

            var mesh = new Mesh { name = "VikingLogTipMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            s_vikingLogTipMesh = mesh;
            return s_vikingLogTipMesh;
        }

        private static GameObject AddCustomMeshPart(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 scale, Vector3 eulerDeg, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = eulerDeg;
            go.transform.localScale = scale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        private void RebuildFenceVisual(ZoneFenceData data)
        {
            if (data.VisualRoot != null)
            {
                if (Application.isPlaying) Destroy(data.VisualRoot);
                else DestroyImmediate(data.VisualRoot);
            }
            if (_visualsRoot == null) return;

            var root = new GameObject($"ZoneFence_{data.Zone.x}_{data.Zone.y}");
            root.transform.SetParent(_visualsRoot, false);
            data.VisualRoot = root;

            var staticBatch = new GameObject("PalisadeStatic").transform;
            staticBatch.SetParent(root.transform, false);

            Material barkMat = Palette.GetLit("FenceVikingBark", new Color(0.32f, 0.20f, 0.12f), 0.10f, 0f, "wood");
            Material barkAltMat = Palette.GetLit("FenceVikingBarkAlt", new Color(0.27f, 0.16f, 0.10f), 0.12f, 0f, "wood");
            Material tipMat = Palette.GetLit("FenceVikingCarvedTip", new Color(0.64f, 0.46f, 0.27f), 0.18f, 0f, "wood");
            Material lashMat = Palette.GetLit("FenceVikingCrossbar", new Color(0.22f, 0.13f, 0.08f), 0.12f, 0f, "wood");
            Material trimMat = Palette.GetLit("FenceTrim", Palette.GetFactionColor(data.Owner, true), 0.18f, 0.05f);

            Mesh shaftMesh = GetOrCreateVikingLogShaftMesh();
            Mesh tipMesh = GetOrCreateVikingLogTipMesh();

            // Tightly packed Viking palisade of round timber logs with freshly carved sharpened ends + horizontal binding timber
            for (int i = 0; i < data.SolidSegments.Count; i++)
            {
                FenceSegment seg = data.SolidSegments[i];
                float len = Vector2.Distance(seg.A, seg.B);
                if (len < 0.25f) continue;

                Vector2 dir2 = (seg.B - seg.A) / len;
                Quaternion yaw = Quaternion.LookRotation(new Vector3(dir2.x, 0f, dir2.y), Vector3.up);
                Vector3 euler = yaw.eulerAngles;

                int spanCount = Mathf.Max(1, Mathf.CeilToInt(len / 3.0f));
                for (int s = 0; s < spanCount; s++)
                {
                    Vector2 p0 = Vector2.Lerp(seg.A, seg.B, s / (float)spanCount);
                    Vector2 p1 = Vector2.Lerp(seg.A, seg.B, (s + 1) / (float)spanCount);
                    Vector2 mid = (p0 + p1) * 0.5f;
                    float yMid = _world != null ? _world.SampleHeight(mid.x, mid.y) : 0f;
                    float spanLen = Vector2.Distance(p0, p1);
                    ToyBuildingFactory.AddPart(staticBatch, PrimitiveType.Cube, "PalisadeCrossbar", new Vector3(mid.x, yMid + 0.56f, mid.y), new Vector3(0.38f, 0.13f, spanLen + 0.06f), euler, lashMat);
                }

                int logCount = Mathf.Max(2, Mathf.RoundToInt(len / 0.33f) + 1);
                for (int k = 0; k < logCount; k++)
                {
                    Vector2 p = Vector2.Lerp(seg.A, seg.B, k / (float)(logCount - 1));
                    float y = _world != null ? _world.SampleHeight(p.x, p.y) : 0f;
                    float h1 = Mathf.Abs(Mathf.Sin(i * 37.13f + k * 19.71f));
                    float h2 = Mathf.Abs(Mathf.Cos(i * 11.47f + k * 43.29f));

                    float diam = 0.33f + h1 * 0.04f;
                    float shaftH = 1.05f + h2 * 0.28f;
                    float tipH = 0.34f + ((h1 + h2) * 0.5f) * 0.09f;
                    Vector3 logEuler = new Vector3(0f, euler.y + (h1 - 0.5f) * 28f, 0f);
                    Material curBark = ((k + i) & 1) == 0 ? barkMat : barkAltMat;

                    AddCustomMeshPart(staticBatch, "PalisadeLog", shaftMesh, new Vector3(p.x, y, p.y), new Vector3(diam, shaftH, diam), logEuler, curBark);
                    AddCustomMeshPart(staticBatch, "PalisadeTip", tipMesh, new Vector3(p.x, y + shaftH, p.y), new Vector3(diam, tipH, diam), logEuler, tipMat);
                }
            }

            // Rare Viking timber gateways with stout carved corner log pillars and shield-crested lintel
            for (int i = 0; i < data.Gates.Count; i++)
            {
                FenceGate gate = data.Gates[i];
                Quaternion gateRot = Quaternion.LookRotation(new Vector3(gate.TangentXZ.x, 0f, gate.TangentXZ.y), Vector3.up);
                Vector3 euler = gateRot.eulerAngles;
                Vector2 leftXZ = gate.CenterXZ - gate.TangentXZ * gate.HalfWidth;
                Vector2 rightXZ = gate.CenterXZ + gate.TangentXZ * gate.HalfWidth;
                float yL = _world != null ? _world.SampleHeight(leftXZ.x, leftXZ.y) : 0f;
                float yR = _world != null ? _world.SampleHeight(rightXZ.x, rightXZ.y) : 0f;
                float yC = _world != null ? _world.SampleHeight(gate.CenterXZ.x, gate.CenterXZ.y) : 0f;
                const float pillarH = 1.65f;
                const float pillarTipH = 0.44f;
                float archY = Mathf.Max(yL, Mathf.Max(yR, yC)) + pillarH;

                AddCustomMeshPart(staticBatch, "GateLogL", shaftMesh, new Vector3(leftXZ.x, yL, leftXZ.y), new Vector3(0.46f, pillarH, 0.46f), euler, barkMat);
                AddCustomMeshPart(staticBatch, "GateTipL", tipMesh, new Vector3(leftXZ.x, yL + pillarH, leftXZ.y), new Vector3(0.46f, pillarTipH, 0.46f), euler, tipMat);
                AddCustomMeshPart(staticBatch, "GateLogR", shaftMesh, new Vector3(rightXZ.x, yR, rightXZ.y), new Vector3(0.46f, pillarH, 0.46f), euler, barkMat);
                AddCustomMeshPart(staticBatch, "GateTipR", tipMesh, new Vector3(rightXZ.x, yR + pillarH, rightXZ.y), new Vector3(0.46f, pillarTipH, 0.46f), euler, tipMat);

                ToyBuildingFactory.AddPart(staticBatch, PrimitiveType.Cube, "GateLintel", new Vector3(gate.CenterXZ.x, archY - 0.14f, gate.CenterXZ.y), new Vector3(0.32f, 0.24f, gate.HalfWidth * 2f + 0.68f), euler, lashMat);
                ToyBuildingFactory.AddPart(staticBatch, PrimitiveType.Cube, "GateShield", new Vector3(gate.CenterXZ.x, archY + 0.08f, gate.CenterXZ.y), new Vector3(0.14f, 0.34f, 0.90f), euler, trimMat);
            }

            ProceduralMeshCombiner.CombineStaticHierarchy(staticBatch, null, true, _ownedMeshes);

            // Floating Siege HP Bar anchored above zone edge near centroid/first gate
            Vector3 hpPos = data.Gates.Count > 0
                ? new Vector3(data.Gates[0].CenterXZ.x, (_world != null ? _world.SampleHeight(data.Gates[0].CenterXZ.x, data.Gates[0].CenterXZ.y) : 0f) + 3.2f, data.Gates[0].CenterXZ.y)
                : (_territory != null ? _territory.GetZoneCenter(data.Zone) + Vector3.up * 3.5f : Vector3.up * 3.5f);

            var hpRoot = new GameObject("FenceHpBar");
            hpRoot.transform.SetParent(root.transform, false);
            hpRoot.transform.position = hpPos;
            ToyBuildingFactory.AddPart(hpRoot.transform, PrimitiveType.Cube, "Bg", Vector3.zero, new Vector3(3.2f, 0.28f, 0.12f), Vector3.zero, Palette.GetUnlit("HpBg", Palette.ShadowSlate));
            GameObject fillObj = ToyBuildingFactory.AddPart(hpRoot.transform, PrimitiveType.Cube, "Fill", new Vector3(0f, 0f, -0.02f), new Vector3(3.04f, 0.20f, 0.12f), Vector3.zero, Palette.GetUnlit("HpFill", Palette.GetFactionColor(data.Owner)));
            data.HpBarRoot = hpRoot;
            data.HpBarFill = fillObj.transform;
            UpdateFenceHpBar(data);
        }

        private void UpdateFenceHpBar(ZoneFenceData data)
        {
            if (data == null || data.HpBarRoot == null) return;
            float ratio = Mathf.Clamp01(data.CurrentHp / Mathf.Max(1f, data.MaxHp));
            if (data.HpBarFill != null)
            {
                data.HpBarFill.localScale = new Vector3(Mathf.Max(0.03f, 3.04f * ratio), 0.20f, 0.12f);
                data.HpBarFill.localPosition = new Vector3(-(1f - ratio) * 1.52f, 0f, -0.02f);
            }
            bool fogOk = _fog == null || data.Owner == _viewerFaction || _fog.IsZoneExplored(_viewerFaction, data.Zone);
            data.HpBarRoot.SetActive(fogOk && data.HasFence && ratio < 0.999f);
        }

        private void PushUnitsClearOfFence(ZoneFenceData data, IReadOnlyList<SettlerUnit> units)
        {
            if (units == null || data == null || data.InsetPolygonXZ.Count < 3) return;
            for (int i = 0; i < units.Count; i++)
            {
                SettlerUnit u = units[i];
                if (u == null || !u.IsAlive) continue;
                Vector2 xz = new Vector2(u.transform.position.x, u.transform.position.z);

                if (u.Owner != data.Owner)
                {
                    if (!IsPointInsidePolygon(xz, data.InsetPolygonXZ)) continue;
                    Vector2 pushed = ProjectPointOutsidePolygon(xz, data.InsetPolygonXZ, GameConfig.FenceCollisionClearance + 0.35f);
                    float y = _world != null ? _world.SampleWalkHeight(pushed.x, pushed.y) : u.transform.position.y;
                    u.transform.position = new Vector3(pushed.x, y, pushed.y);
                }
                else
                {
                    if (!IsInsideOwnedGateCorridor(xz, data.Gates))
                    {
                        Vector2 pushed = xz;
                        bool nudged = false;
                        for (int s = 0; s < data.SolidSegments.Count; s++)
                        {
                            FenceSegment seg = data.SolidSegments[s];
                            float d = DistancePointToSegment(pushed, seg.A, seg.B, out Vector2 closest);
                            if (d >= 0.60f) continue;

                            float side = Vector2.Dot(pushed - seg.A, seg.OutwardNormal) >= 0f ? 1f : -1f;
                            pushed = closest + seg.OutwardNormal * (side * 0.65f);
                            nudged = true;
                        }
                        if (nudged)
                        {
                            float y = _world != null ? _world.SampleWalkHeight(pushed.x, pushed.y) : u.transform.position.y;
                            u.transform.position = new Vector3(pushed.x, y, pushed.y);
                        }
                    }
                    u.NotifyFenceChangedAround(data.Zone);
                }
            }
        }

        public bool TryFindBestGateWaypoint(
            Vector3 unitPos,
            Vector3 targetPos,
            Faction unitFaction,
            Vector2Int unitZone,
            Vector2Int targetZone,
            out Vector3 waypoint,
            out bool insideGateAperture)
        {
            waypoint = targetPos;
            insideGateAperture = false;
            return TryFindBestGateWaypointStatic(unitPos, targetPos, unitFaction, unitZone, targetZone, _activeFences, out waypoint, out insideGateAperture);
        }

        public Vector2 ResolveAllCollisions(Vector2 prevXZ, Vector2 nextXZ, Faction unitFaction)
        {
            ResolveFenceCollision(prevXZ, nextXZ, unitFaction, _activeFences, GameConfig.FenceCollisionClearance, out Vector2 resolved);
            return resolved;
        }

        // =========================================================================
        // PURE EDITMODE-TESTABLE GEOMETRY & COLLISION ALGORITHMS
        // =========================================================================

        public static List<Vector2> SimplifyCollinearPolygonEdges(
            IReadOnlyList<Vector2> rawPoly,
            Vector2 centroid,
            System.Func<Vector2, Vector2, Vector2, Vector2Int> resolveNeighbor = null,
            Vector2Int selfZone = default)
        {
            var pts = new List<Vector2>(rawPoly != null ? rawPoly.Count : 0);
            if (rawPoly == null || rawPoly.Count < 3) return pts;
            for (int i = 0; i < rawPoly.Count; i++) pts.Add(rawPoly[i]);

            bool changed;
            do
            {
                changed = false;
                for (int i = 0; i < pts.Count && pts.Count > 3; i++)
                {
                    int prevIdx = (i - 1 + pts.Count) % pts.Count;
                    int nextIdx = (i + 1) % pts.Count;
                    Vector2 e1 = pts[i] - pts[prevIdx];
                    Vector2 e2 = pts[nextIdx] - pts[i];
                    float len1 = e1.magnitude;
                    float len2 = e2.magnitude;
                    if (len1 < 0.01f)
                    {
                        pts.RemoveAt(i);
                        changed = true;
                        break;
                    }
                    if (len2 < 0.01f)
                    {
                        pts.RemoveAt(nextIdx);
                        changed = true;
                        break;
                    }

                    Vector2 d1 = e1 / len1;
                    Vector2 d2 = e2 / len2;
                    if (Vector2.Dot(d1, d2) <= 0.992f) continue;

                    if (resolveNeighbor != null)
                    {
                        Vector2 n1 = new Vector2(d1.y, -d1.x);
                        if (Vector2.Dot(n1, (pts[prevIdx] + pts[i]) * 0.5f - centroid) < 0f) n1 = -n1;
                        Vector2 n2 = new Vector2(d2.y, -d2.x);
                        if (Vector2.Dot(n2, (pts[i] + pts[nextIdx]) * 0.5f - centroid) < 0f) n2 = -n2;
                        Vector2Int nb1 = resolveNeighbor(pts[prevIdx], pts[i], n1);
                        Vector2Int nb2 = resolveNeighbor(pts[i], pts[nextIdx], n2);
                        if (nb1 == selfZone || nb1 != nb2) continue;
                    }

                    pts.RemoveAt(i);
                    changed = true;
                    break;
                }
            }
            while (changed && pts.Count > 3);

            return pts;
        }

        public static void BuildExteriorOffsetRing(IReadOnlyList<Vector2> poly, Vector2 centroid, float offsetDist, List<Vector2> ringOut)
        {
            ringOut.Clear();
            if (poly == null || poly.Count < 3) return;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 prev = poly[(i - 1 + poly.Count) % poly.Count];
                Vector2 cur = poly[i];
                Vector2 next = poly[(i + 1) % poly.Count];
                Vector2 e1 = cur - prev;
                Vector2 e2 = next - cur;
                Vector2 n1 = e1.sqrMagnitude > 0.001f ? new Vector2(e1.y, -e1.x).normalized : Vector2.zero;
                if (Vector2.Dot(n1, (prev + cur) * 0.5f - centroid) < 0f) n1 = -n1;
                Vector2 n2 = e2.sqrMagnitude > 0.001f ? new Vector2(e2.y, -e2.x).normalized : Vector2.zero;
                if (Vector2.Dot(n2, (cur + next) * 0.5f - centroid) < 0f) n2 = -n2;

                Vector2 nAvg = n1 + n2;
                if (nAvg.sqrMagnitude < 0.01f) nAvg = n2.sqrMagnitude > 0.01f ? n2 : (cur - centroid).normalized;
                else nAvg.Normalize();

                float miter = 1f / Mathf.Max(0.55f, Vector2.Dot(nAvg, n2.sqrMagnitude > 0.01f ? n2 : nAvg));
                ringOut.Add(cur + nAvg * (offsetDist * Mathf.Min(miter, 1.8f)));
            }
        }

        private static bool HitsAnySegment(Vector2 a, Vector2 b, IReadOnlyList<FenceSegment> segs)
        {
            if (segs == null) return false;
            for (int i = 0; i < segs.Count; i++)
            {
                if (SegmentsIntersect(a, b, segs[i].A, segs[i].B)) return true;
            }
            return false;
        }

        /// <summary>
        /// Shortest walkable route around a fenced zone's outside: Dijkstra over the exterior offset ring vertices
        /// (edges only where the straight line clears every solid fence segment). Returns the next waypoint to walk to.
        /// </summary>
        public static bool TryFindRingPathWaypoint(Vector2 from, Vector2 goal, ZoneFenceData fence, out Vector2 waypoint)
        {
            return TryFindRingPathWaypoint(from, goal, fence, fence.ExteriorOffsetRingXZ, out waypoint);
        }

        public static bool TryFindRingPathWaypoint(Vector2 from, Vector2 goal, ZoneFenceData fence, IReadOnlyList<Vector2> ring, out Vector2 waypoint)
        {
            waypoint = goal;
            if (ring == null || ring.Count < 3) return false;

            int n = ring.Count;
            int total = n + 2;
            int src = n;
            int dst = n + 1;
            var pts = new Vector2[total];
            for (int i = 0; i < n; i++) pts[i] = ring[i];
            pts[src] = from;
            pts[dst] = goal;

            var dist = new float[total];
            var prev = new int[total];
            var done = new bool[total];
            for (int i = 0; i < total; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            dist[src] = 0f;

            for (int iter = 0; iter < total; iter++)
            {
                int cur = -1;
                float best = float.MaxValue;
                for (int i = 0; i < total; i++)
                {
                    if (!done[i] && dist[i] < best) { best = dist[i]; cur = i; }
                }
                if (cur < 0 || cur == dst) break;
                done[cur] = true;

                for (int j = 0; j < total; j++)
                {
                    if (done[j] || j == cur) continue;
                    float d = Vector2.Distance(pts[cur], pts[j]);
                    if (dist[cur] + d >= dist[j]) continue;
                    if (HitsAnySegment(pts[cur], pts[j], fence.SolidSegments)) continue;
                    dist[j] = dist[cur] + d;
                    prev[j] = cur;
                }
            }

            if (prev[dst] < 0) return false;

            // Walk the path back to the first node after the start that is not already underfoot
            var path = new List<int>(8);
            for (int at = dst; at >= 0; at = prev[at]) path.Add(at);
            path.Reverse();
            for (int k = 1; k < path.Count; k++)
            {
                Vector2 pt = pts[path[k]];
                if (path[k] == dst || Vector2.Distance(from, pt) > 0.9f)
                {
                    waypoint = pt;
                    return path[k] != dst || path.Count > 2;
                }
            }
            return false;
        }

        private static bool TryFindExteriorRingCornerWaypoint(
            Vector2 uXZ,
            Vector2 gateEntryXZ,
            ZoneFenceData fence,
            out Vector2 ringWaypoint)
        {
            ringWaypoint = gateEntryXZ;
            IReadOnlyList<Vector2> ring = fence.ExteriorOffsetRingXZ;
            if (ring == null || ring.Count < 3) return false;

            int count = ring.Count;
            int startIdx = 0;
            int endIdx = 0;
            float bestStart = float.MaxValue;
            float bestEnd = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                float ds = Vector2.Distance(uXZ, ring[i]);
                if (ds < bestStart)
                {
                    bestStart = ds;
                    startIdx = i;
                }
                float de = Vector2.Distance(gateEntryXZ, ring[i]);
                if (de < bestEnd)
                {
                    bestEnd = de;
                    endIdx = i;
                }
            }

            if (startIdx == endIdx) return false;

            // Measure shorter CW vs CCW perimeter arc along the offset ring
            float cwLen = 0f;
            var cwOrder = new List<int>(count);
            for (int idx = startIdx; ; idx = (idx + 1) % count)
            {
                cwOrder.Add(idx);
                if (idx == endIdx) break;
                cwLen += Vector2.Distance(ring[idx], ring[(idx + 1) % count]);
                if (cwOrder.Count > count) break;
            }

            float ccwLen = 0f;
            var ccwOrder = new List<int>(count);
            for (int idx = startIdx; ; idx = (idx - 1 + count) % count)
            {
                ccwOrder.Add(idx);
                if (idx == endIdx) break;
                ccwLen += Vector2.Distance(ring[idx], ring[(idx - 1 + count) % count]);
                if (ccwOrder.Count > count) break;
            }

            List<int> arc = cwLen <= ccwLen ? cwOrder : ccwOrder;
            for (int k = arc.Count - 1; k >= 0; k--)
            {
                Vector2 pt = ring[arc[k]];
                if (Vector2.Distance(uXZ, pt) < 0.75f) continue;
                if (!HitsAnySegment(uXZ, pt, fence.SolidSegments))
                {
                    ringWaypoint = pt;
                    return true;
                }
            }
            return false;
        }

        public static float ComputePolygonPerimeter(IReadOnlyList<Vector2> poly)
        {
            if (poly == null || poly.Count < 3) return 0f;
            float sum = 0f;
            for (int i = 0; i < poly.Count; i++)
            {
                sum += Vector2.Distance(poly[i], poly[(i + 1) % poly.Count]);
            }
            return sum;
        }

        public static void BuildZoneFenceGeometry(
            IReadOnlyList<Vector2> poly,
            Vector2 centroid,
            IReadOnlyList<FenceGate> gates,
            List<FenceSegment> solidOut,
            List<FenceSegment> allOut)
        {
            BuildZoneFenceGeometry(poly, centroid, gates, solidOut, allOut, null);
        }

        public static void BuildZoneFenceGeometry(
            IReadOnlyList<Vector2> poly,
            Vector2 centroid,
            IReadOnlyList<FenceGate> gates,
            List<FenceSegment> solidOut,
            List<FenceSegment> allOut,
            IReadOnlyList<bool> skipEdges)
        {
            solidOut.Clear();
            allOut.Clear();
            if (poly == null || poly.Count < 3) return;

            for (int i = 0; i < poly.Count; i++)
            {
                if (skipEdges != null && i < skipEdges.Count && skipEdges[i]) continue;

                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                Vector2 ab = b - a;
                float segLen = ab.magnitude;
                if (segLen < 0.25f) continue;

                Vector2 dir = ab / segLen;
                Vector2 outNorm = new Vector2(dir.y, -dir.x);
                if (Vector2.Dot(outNorm, (a + b) * 0.5f - centroid) < 0f) outNorm = -outNorm;

                allOut.Add(new FenceSegment { A = a, B = b, OutwardNormal = outNorm, IsGateSegment = false });

                float bestGateDist = float.MaxValue;
                FenceGate matchedGate = default;
                bool hasGate = false;

                if (gates != null)
                {
                    for (int g = 0; g < gates.Count; g++)
                    {
                        FenceGate cand = gates[g];
                        float d = DistancePointToSegment(cand.CenterXZ, a, b);
                        if (d < 0.85f && d < bestGateDist)
                        {
                            bestGateDist = d;
                            matchedGate = cand;
                            hasGate = true;
                        }
                    }
                }

                if (!hasGate || segLen < 2.2f)
                {
                    solidOut.Add(new FenceSegment { A = a, B = b, OutwardNormal = outNorm, IsGateSegment = false });
                    continue;
                }

                float proj = Vector2.Dot(matchedGate.CenterXZ - a, dir);
                float hw = Mathf.Min(matchedGate.HalfWidth, segLen * 0.34f);
                float gapStart = Mathf.Clamp(proj - hw, 0.20f, segLen - 0.20f);
                float gapEnd = Mathf.Clamp(proj + hw, 0.20f, segLen - 0.20f);

                if (gapStart > 0.25f)
                {
                    solidOut.Add(new FenceSegment
                    {
                        A = a,
                        B = a + dir * gapStart,
                        OutwardNormal = outNorm,
                        IsGateSegment = false
                    });
                }
                if (segLen - gapEnd > 0.25f)
                {
                    solidOut.Add(new FenceSegment
                    {
                        A = a + dir * gapEnd,
                        B = b,
                        OutwardNormal = outNorm,
                        IsGateSegment = false
                    });
                }
            }
        }

        public static bool TryFindBestGateWaypointStatic(
            Vector3 unitPos,
            Vector3 targetPos,
            Faction unitFaction,
            Vector2Int unitZone,
            Vector2Int targetZone,
            IReadOnlyList<ZoneFenceData> activeFences,
            out Vector3 waypoint,
            out bool insideGateAperture)
        {
            waypoint = targetPos;
            insideGateAperture = false;
            if (activeFences == null || activeFences.Count == 0) return false;

            Vector2 uXZ = new Vector2(unitPos.x, unitPos.z);
            Vector2 tXZ = new Vector2(targetPos.x, targetPos.z);

            ZoneFenceData fenceToTraverse = null;
            float earliestHitT = float.MaxValue;

            for (int i = 0; i < activeFences.Count; i++)
            {
                ZoneFenceData f = activeFences[i];
                if (f == null || !f.HasFence || f.Owner != unitFaction || f.Gates.Count == 0) continue;

                bool hitsSolid = false;
                float minSolidT = float.MaxValue;
                for (int s = 0; s < f.SolidSegments.Count; s++)
                {
                    if (SegmentsIntersectParam(uXZ, tXZ, f.SolidSegments[s].A, f.SolidSegments[s].B, out float tHit))
                    {
                        hitsSolid = true;
                        if (tHit < minSolidT) minSolidT = tHit;
                    }
                }

                bool uInside = f.InsetPolygonXZ.Count >= 3 && IsPointInsidePolygon(uXZ, f.InsetPolygonXZ);
                bool tInside = f.InsetPolygonXZ.Count >= 3 && IsPointInsidePolygon(tXZ, f.InsetPolygonXZ);
                bool crossesPolygonWithoutOpening = uInside != tInside && !CrossesInsideAnyGateOpening(uXZ, tXZ, f.Gates);

                if ((hitsSolid || crossesPolygonWithoutOpening) && minSolidT < earliestHitT)
                {
                    earliestHitT = hitsSolid ? minSolidT : 0.5f;
                    fenceToTraverse = f;
                }
            }

            if (fenceToTraverse == null || fenceToTraverse.Gates.Count == 0) return false;

            bool exiting = fenceToTraverse.InsetPolygonXZ.Count >= 3
                ? IsPointInsidePolygon(uXZ, fenceToTraverse.InsetPolygonXZ)
                : fenceToTraverse.Zone == unitZone;

            FenceGate bestGate = fenceToTraverse.Gates[0];
            float bestCost = float.MaxValue;
            for (int i = 0; i < fenceToTraverse.Gates.Count; i++)
            {
                FenceGate g = fenceToTraverse.Gates[i];
                Vector3 entry = exiting ? g.InsideEntry : g.OutsideEntry;
                Vector3 exit = exiting ? g.OutsideEntry : g.InsideEntry;
                Vector2 entry2 = new Vector2(entry.x, entry.z);
                Vector2 exit2 = new Vector2(exit.x, exit.z);
                float cost = Vector2.Distance(uXZ, entry2) + Vector2.Distance(exit2, tXZ);
                if (g.NeighborZone == targetZone) cost -= 2.5f;
                if (cost < bestCost)
                {
                    bestCost = cost;
                    bestGate = g;
                }
            }

            Vector3 gateEntry = exiting ? bestGate.InsideEntry : bestGate.OutsideEntry;
            Vector3 gateExit = exiting ? bestGate.OutsideEntry : bestGate.InsideEntry;
            Vector2 gateEntry2 = new Vector2(gateEntry.x, gateEntry.z);
            float signedAlongGateNorm = Vector2.Dot(uXZ - bestGate.CenterXZ, bestGate.OutwardNormalXZ);
            float lateralFromGateCenter = Mathf.Abs(Vector2.Dot(uXZ - bestGate.CenterXZ, bestGate.TangentXZ));
            float entryDist = Vector2.Distance(uXZ, gateEntry2);

            bool alignedInOpening = lateralFromGateCenter <= Mathf.Max(0.35f, bestGate.HalfWidth - 0.15f)
                && Mathf.Abs(signedAlongGateNorm) <= 2.4f;

            if (entryDist <= 0.95f || alignedInOpening)
            {
                waypoint = gateExit;
                insideGateAperture = true;
            }
            else if (HitsAnySegment(uXZ, gateEntry2, fenceToTraverse.SolidSegments))
            {
                if (!exiting && TryFindRingPathWaypoint(uXZ, gateEntry2, fenceToTraverse, out Vector2 ringWp))
                {
                    waypoint = new Vector3(ringWp.x, gateEntry.y, ringWp.y);
                }
                else if (exiting && TryFindRingPathWaypoint(uXZ, gateEntry2, fenceToTraverse, fenceToTraverse.InteriorOffsetRingXZ, out Vector2 inWp))
                {
                    waypoint = new Vector3(inWp.x, gateEntry.y, inWp.y);
                }
                else if (exiting && Vector2.Distance(uXZ, fenceToTraverse.CentroidXZ) > 1.2f && !HitsAnySegment(uXZ, fenceToTraverse.CentroidXZ, fenceToTraverse.SolidSegments))
                {
                    waypoint = new Vector3(fenceToTraverse.CentroidXZ.x, gateEntry.y, fenceToTraverse.CentroidXZ.y);
                }
                else
                {
                    waypoint = gateEntry;
                }
                insideGateAperture = false;
            }
            else
            {
                waypoint = gateEntry;
                insideGateAperture = false;
            }
            return true;
        }

        public static bool IsInsideOwnedGateCorridor(Vector2 ptXZ, IReadOnlyList<FenceGate> gates)
        {
            if (gates == null) return false;
            for (int i = 0; i < gates.Count; i++)
            {
                FenceGate g = gates[i];
                float halfOpen = Mathf.Max(0.35f, g.HalfWidth - 0.10f);
                float lateral = Mathf.Abs(Vector2.Dot(ptXZ - g.CenterXZ, g.TangentXZ));
                float depth = Mathf.Abs(Vector2.Dot(ptXZ - g.CenterXZ, g.OutwardNormalXZ));
                if (lateral <= halfOpen && depth <= 1.25f) return true;
            }
            return false;
        }

        public static bool ResolvePointOffFence(
            Vector2 ptXZ,
            Faction unitFaction,
            IReadOnlyList<ZoneFenceData> activeFences,
            out Vector2 resolvedXZ)
        {
            resolvedXZ = ptXZ;
            if (activeFences == null || activeFences.Count == 0) return false;
            bool changed = false;
            for (int i = 0; i < activeFences.Count; i++)
            {
                ZoneFenceData f = activeFences[i];
                if (f == null || !f.HasFence || f.CurrentHp <= 0f) continue;

                if (unitFaction != f.Owner)
                {
                    if (f.InsetPolygonXZ.Count >= 3 && IsPointInsidePolygon(resolvedXZ, f.InsetPolygonXZ))
                    {
                        resolvedXZ = ProjectPointOutsidePolygon(resolvedXZ, f.InsetPolygonXZ, GameConfig.FenceCollisionClearance + 0.45f);
                        changed = true;
                        continue;
                    }
                    for (int s = 0; s < f.AllSegments.Count; s++)
                    {
                        FenceSegment seg = f.AllSegments[s];
                        float d = DistancePointToSegment(resolvedXZ, seg.A, seg.B, out Vector2 closest);
                        if (d < 0.70f)
                        {
                            resolvedXZ = closest + seg.OutwardNormal * 0.78f;
                            changed = true;
                        }
                    }
                }
                else
                {
                    if (IsInsideOwnedGateCorridor(resolvedXZ, f.Gates)) continue;
                    for (int s = 0; s < f.SolidSegments.Count; s++)
                    {
                        FenceSegment seg = f.SolidSegments[s];
                        float d = DistancePointToSegment(resolvedXZ, seg.A, seg.B, out Vector2 closest);
                        if (d < 0.65f)
                        {
                            float side = Vector2.Dot(resolvedXZ - seg.A, seg.OutwardNormal) >= 0f ? 1f : -1f;
                            resolvedXZ = closest + seg.OutwardNormal * (side * 0.72f);
                            changed = true;
                        }
                    }
                }
            }
            return changed;
        }

        private static bool CrossesInsideAnyGateOpening(Vector2 a, Vector2 b, IReadOnlyList<FenceGate> gates)
        {
            if (gates == null) return false;
            for (int i = 0; i < gates.Count; i++)
            {
                FenceGate g = gates[i];
                float hw = Mathf.Max(0.35f, g.HalfWidth - 0.35f);
                Vector2 gA = g.CenterXZ - g.TangentXZ * hw;
                Vector2 gB = g.CenterXZ + g.TangentXZ * hw;
                if (SegmentsIntersect(a, b, gA, gB)) return true;
            }
            return false;
        }

        private static bool SegmentsIntersectParam(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2, out float tP)
        {
            tP = 0f;
            Vector2 r = p2 - p1;
            Vector2 s = q2 - q1;
            float denom = Cross(r, s);
            if (Mathf.Abs(denom) < 0.00001f) return false;
            Vector2 qp = q1 - p1;
            float t = Cross(qp, s) / denom;
            float u = Cross(qp, r) / denom;
            if (t >= 0f && t <= 1f && u >= 0f && u <= 1f)
            {
                tP = t;
                return true;
            }
            return false;
        }

        public static bool IsBlockedByAnyFence(Vector2 aXZ, Faction aFaction, Vector2 bXZ, Faction bFaction, IReadOnlyList<ZoneFenceData> activeFences)
        {
            if (activeFences == null) return false;
            for (int i = 0; i < activeFences.Count; i++)
            {
                ZoneFenceData f = activeFences[i];
                if (f == null || !f.HasFence || f.CurrentHp <= 0f) continue;
                List<FenceSegment> segs = (aFaction != f.Owner || bFaction != f.Owner) ? f.AllSegments : f.SolidSegments;
                for (int s = 0; s < segs.Count; s++)
                {
                    if (SegmentsIntersect(aXZ, bXZ, segs[s].A, segs[s].B)) return true;
                }
            }
            return false;
        }

        public static bool ResolveFenceCollision(
            Vector2 prevXZ,
            Vector2 nextXZ,
            Faction unitFaction,
            IReadOnlyList<ZoneFenceData> activeFences,
            float clearance,
            out Vector2 resolvedXZ,
            float ownerClearanceOverride = -1f)
        {
            resolvedXZ = nextXZ;
            if (activeFences == null || activeFences.Count == 0) return false;

            bool blockedAny = false;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < activeFences.Count; i++)
                {
                    ZoneFenceData f = activeFences[i];
                    if (f == null || !f.HasFence || f.CurrentHp <= 0f) continue;

                    bool isEnemy = unitFaction != f.Owner;
                    float segClearance = isEnemy
                        ? clearance
                        : (ownerClearanceOverride > 0f ? Mathf.Min(clearance, ownerClearanceOverride) : clearance);

                    if (isEnemy && f.InsetPolygonXZ.Count >= 3 && IsPointInsidePolygon(resolvedXZ, f.InsetPolygonXZ))
                    {
                        resolvedXZ = ProjectPointOutsidePolygon(resolvedXZ, f.InsetPolygonXZ, segClearance);
                        blockedAny = true;
                        continue;
                    }

                    if (!isEnemy && IsInsideOwnedGateCorridor(resolvedXZ, f.Gates))
                    {
                        continue;
                    }

                    List<FenceSegment> segs = isEnemy ? f.AllSegments : f.SolidSegments;
                    for (int s = 0; s < segs.Count; s++)
                    {
                        FenceSegment seg = segs[s];
                        bool crossed = SegmentsIntersect(prevXZ, resolvedXZ, seg.A, seg.B);
                        float dist = DistancePointToSegment(resolvedXZ, seg.A, seg.B, out Vector2 closest);
                        if (!crossed && dist >= segClearance) continue;

                        float sideSign;
                        if (isEnemy)
                        {
                            sideSign = 1f;
                        }
                        else
                        {
                            float prevSigned = Vector2.Dot(prevXZ - seg.A, seg.OutwardNormal);
                            sideSign = prevSigned >= 0f ? 1f : -1f;
                        }

                        // Project onto clamped segment with clearance offset on unit's side
                        Vector2 segVec = seg.B - seg.A;
                        float segLenSq = segVec.sqrMagnitude;
                        Vector2 anchor = closest;
                        if (segLenSq > 0.0001f)
                        {
                            float t = Mathf.Clamp01(Vector2.Dot(resolvedXZ - seg.A, segVec) / segLenSq);
                            anchor = seg.A + segVec * t;
                        }

                        resolvedXZ = anchor + seg.OutwardNormal * (sideSign * segClearance);
                        blockedAny = true;
                    }
                }
            }
            return blockedAny;
        }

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

        public static bool IsPointInsideEnemyFence(Vector2 ptXZ, Faction unitFaction, IReadOnlyList<ZoneFenceData> activeFences)
        {
            if (activeFences == null) return false;
            for (int i = 0; i < activeFences.Count; i++)
            {
                ZoneFenceData f = activeFences[i];
                if (f != null && f.HasFence && f.Owner != unitFaction && f.InsetPolygonXZ.Count >= 3)
                {
                    if (IsPointInsidePolygon(ptXZ, f.InsetPolygonXZ)) return true;
                }
            }
            return false;
        }

        public static bool IsPointInsidePolygon(Vector2 pt, IReadOnlyList<Vector2> poly)
        {
            if (poly == null || poly.Count < 3) return false;
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 pi = poly[i];
                Vector2 pj = poly[j];
                bool intersect = ((pi.y > pt.y) != (pj.y > pt.y))
                    && (pt.x < (pj.x - pi.x) * (pt.y - pi.y) / ((pj.y - pi.y) == 0f ? 0.00001f : (pj.y - pi.y)) + pi.x);
                if (intersect) inside = !inside;
            }
            return inside;
        }

        public static Vector2 ProjectPointOutsidePolygon(Vector2 pt, IReadOnlyList<Vector2> poly, float clearance)
        {
            if (poly == null || poly.Count < 3) return pt;
            Vector2 centroid = Vector2.zero;
            for (int i = 0; i < poly.Count; i++) centroid += poly[i];
            centroid /= poly.Count;

            float bestDist = float.MaxValue;
            Vector2 bestOut = pt;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                Vector2 ab = b - a;
                float segLen = ab.magnitude;
                if (segLen < 0.01f) continue;

                float d = DistancePointToSegment(pt, a, b, out Vector2 closest);
                if (d < bestDist)
                {
                    bestDist = d;
                    Vector2 dir = ab / segLen;
                    Vector2 outNorm = new Vector2(dir.y, -dir.x);
                    if (Vector2.Dot(outNorm, (a + b) * 0.5f - centroid) < 0f) outNorm = -outNorm;
                    bestOut = closest + outNorm * clearance;
                }
            }
            return bestOut;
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

        public static bool SegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
        {
            float d1 = Cross(q2 - q1, p1 - q1);
            float d2 = Cross(q2 - q1, p2 - q1);
            float d3 = Cross(p2 - p1, q1 - p1);
            float d4 = Cross(p2 - p1, q2 - p1);

            if (((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) &&
                ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f)))
            {
                return true;
            }
            return false;
        }

        public static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

        public Vector3 GetNearestPerimeterAttackPoint(Vector2Int zone, Vector3 fromPos, out Vector3 hitPoint)
        {
            hitPoint = fromPos;
            ZoneFenceData data = GetFenceData(zone);
            if (data == null || !data.HasFence || data.AllSegments.Count == 0)
            {
                Vector3 c = _territory != null ? _territory.GetZoneCenter(zone) : fromPos;
                return c;
            }

            Vector2 fromXZ = new Vector2(fromPos.x, fromPos.z);
            float bestDist = float.MaxValue;
            Vector2 bestClosest = data.CentroidXZ;
            Vector2 bestOutNorm = (fromXZ - data.CentroidXZ).sqrMagnitude > 0.01f
                ? (fromXZ - data.CentroidXZ).normalized
                : Vector2.up;

            for (int i = 0; i < data.AllSegments.Count; i++)
            {
                FenceSegment seg = data.AllSegments[i];
                float d = DistancePointToSegment(fromXZ, seg.A, seg.B, out Vector2 closest);
                Vector2 sampleOut = closest + seg.OutwardNormal * (GameConfig.FenceCollisionClearance + 0.55f);
                if (_world != null)
                {
                    if (!_world.IsInsidePlayableIsland(new Vector3(sampleOut.x, 0f, sampleOut.y), 1.4f)) continue;
                }
                if (d < bestDist)
                {
                    bestDist = d;
                    bestClosest = closest;
                    bestOutNorm = seg.OutwardNormal;
                }
            }

            if (bestDist >= float.MaxValue * 0.5f)
            {
                FenceSegment fallback = data.AllSegments[0];
                DistancePointToSegment(fromXZ, fallback.A, fallback.B, out bestClosest);
                bestOutNorm = fallback.OutwardNormal;
            }

            Vector2 standXZ = bestClosest + bestOutNorm * (GameConfig.FenceCollisionClearance + 0.45f);
            float hitY = _world != null ? _world.SampleHeight(bestClosest.x, bestClosest.y) : fromPos.y;
            float standY = _world != null ? _world.SampleWalkHeight(standXZ.x, standXZ.y) : fromPos.y;
            hitPoint = new Vector3(bestClosest.x, hitY, bestClosest.y);
            return new Vector3(standXZ.x, standY, standXZ.y);
        }

        public bool ResolveAllCollisions(
            Vector2 prevXZ,
            Vector2 nextXZ,
            Faction unitFaction,
            IReadOnlyList<BuildingObstacle> obstacles,
            out Vector2 resolvedXZ)
        {
            resolvedXZ = nextXZ;
            bool changed = false;
            for (int pass = 0; pass < 2; pass++)
            {
                if (ResolveBuildingCollision(prevXZ, resolvedXZ, obstacles, out Vector2 afterBldg))
                {
                    resolvedXZ = afterBldg;
                    changed = true;
                }
                if (ResolveFenceCollision(prevXZ, resolvedXZ, unitFaction, _activeFences, GameConfig.FenceCollisionClearance, out Vector2 afterFence, GameConfig.OwnerFenceCollisionClearance))
                {
                    resolvedXZ = afterFence;
                    changed = true;
                }
            }
            return changed;
        }
    }
}
