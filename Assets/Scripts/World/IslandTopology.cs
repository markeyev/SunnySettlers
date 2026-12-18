using System;
using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.World
{
    /// <summary>
    /// Procedural 180-degree point-symmetric organic island contour and 25-zone Voronoi partitioning.
    /// Ensures non-square coastlines and organic polygon zones while preserving exact Blue vs Red balance
    /// in zone areas, frontier adjacency hop distances, and landmass symmetry.
    /// </summary>
    public class IslandTopology
    {
        public struct SharedBorderEdge
        {
            public Vector2 A;
            public Vector2 B;
            public Vector2 Mid;
            public Vector2 InwardNormal;
        }

        private class ZoneCellData
        {
            public Vector2Int Coord;
            public Vector2 SiteXZ;
            public Vector2 CentroidXZ;
            public float Area;
            public int Sector = -1;
            public readonly List<Vector2> PolygonXZ = new List<Vector2>(24);
            public readonly List<Vector2Int> Neighbors = new List<Vector2Int>(8);
            public readonly Dictionary<Vector2Int, SharedBorderEdge> SharedEdges = new Dictionary<Vector2Int, SharedBorderEdge>();
            public int HopBlue = 99;
            public int HopRed = 99;
            public readonly int[] Hops = { 99, 99, 99, 99 };
        }

        public int PlayerCount { get; }
        public int TotalZones { get; }
        public float TerrainHalfExtent { get; }
        public float Sector0CenterAngle { get; }
        public Vector2 AxisDir { get; }
        public Vector2 RiverDir { get; }
        public float BasePlayableRadius { get; }
        public float MaxPlayableRadius { get; private set; }
        public float MinPlayableRadius { get; private set; }

        private readonly float _c2a, _c2b, _c4a, _c4b, _c6a, _c6b, _c8a, _c8b;
        private readonly ZoneCellData[,] _cells = new ZoneCellData[GameConfig.MaxZoneGridCount, GameConfig.MaxZoneGridCount];
        private readonly Vector2Int[] _allCoords;
        private readonly Dictionary<Vector2Int, int> _coordToIndex = new Dictionary<Vector2Int, int>(GameConfig.MaxTotalZones);

        public IReadOnlyList<Vector2Int> AllZoneCoords => _allCoords;

        public IslandTopology(int seed, Func<float, float> sampleRiverLat)
            : this(seed, sampleRiverLat, 2)
        {
        }

        public IslandTopology(int seed, Func<float, float> sampleRiverLat, int playerCount)
        {
            PlayerCount = Mathf.Clamp(playerCount, 2, FactionUtility.MaxPlayableFactions);
            TotalZones = PlayerCount == 2 ? GameConfig.TotalZones : (1 + 10 * PlayerCount);
            TerrainHalfExtent = GameConfig.GetTerrainHalfExtent(PlayerCount);
            BasePlayableRadius = PlayerCount == 2 ? 67.5f : (PlayerCount == 3 ? 86.0f : 96.0f);
            _allCoords = new Vector2Int[TotalZones];

            var prevState = UnityEngine.Random.state;
            int topoSeed = PlayerCount == 2 ? (seed ^ 0x4F2A91B) : (seed ^ (0x4F2A91B + PlayerCount * 7919));
            UnityEngine.Random.InitState(topoSeed);

            if (PlayerCount == 2)
            {
                float axisOffset = UnityEngine.Random.Range(-0.36f, 0.36f);
                float axisAngle = Mathf.PI * 0.25f + axisOffset;
                AxisDir = new Vector2(Mathf.Cos(axisAngle), Mathf.Sin(axisAngle)).normalized;
                RiverDir = new Vector2(-AxisDir.y, AxisDir.x).normalized;
                Sector0CenterAngle = Mathf.Atan2(-AxisDir.y, -AxisDir.x);

                // Even Fourier harmonics guarantee r(theta + PI) == r(theta) identically
                _c2a = UnityEngine.Random.Range(-7.8f, 7.8f);
                _c2b = UnityEngine.Random.Range(-7.8f, 7.8f);
                _c4a = UnityEngine.Random.Range(-5.2f, 5.2f);
                _c4b = UnityEngine.Random.Range(-5.2f, 5.2f);
                _c6a = UnityEngine.Random.Range(-2.8f, 2.8f);
                _c6b = UnityEngine.Random.Range(-2.8f, 2.8f);
                _c8a = UnityEngine.Random.Range(-1.4f, 1.4f);
                _c8b = UnityEngine.Random.Range(-1.4f, 1.4f);

                ScanCoastExtremes();
                float span = MaxPlayableRadius - MinPlayableRadius;
                if (span < 15.0f)
                {
                    float boost = 15.5f / Mathf.Max(0.5f, span);
                    _c2a *= boost; _c2b *= boost;
                    _c4a *= boost; _c4b *= boost;
                    _c6a *= boost; _c6b *= boost;
                    _c8a *= boost; _c8b *= boost;
                    ScanCoastExtremes();
                }

                int idx = 0;
                for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
                {
                    for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                    {
                        var z = new Vector2Int(gx, gz);
                        _allCoords[idx] = z;
                        _coordToIndex[z] = idx;
                        _cells[gx, gz] = new ZoneCellData { Coord = z };
                        idx++;
                    }
                }

                SeedSymmetricSites(sampleRiverLat);
                RunSymmetricLloydRelaxation(4, sampleRiverLat);
                RebuildPolygonsAndAdjacency();
                ComputeHopDistances();
            }
            else
            {
                float rotOffset = UnityEngine.Random.Range(-0.22f, 0.22f);
                Sector0CenterAngle = -Mathf.PI * 0.75f + rotOffset;
                AxisDir = new Vector2(-Mathf.Cos(Sector0CenterAngle), -Mathf.Sin(Sector0CenterAngle)).normalized;
                RiverDir = new Vector2(-AxisDir.y, AxisDir.x).normalized;

                // N-fold Fourier harmonics guarantee exact 2*PI/N rotational symmetry across all sectors
                float ampScale = PlayerCount == 3 ? 1.15f : 1.25f;
                _c2a = UnityEngine.Random.Range(-7.2f, 7.2f) * ampScale;
                _c2b = UnityEngine.Random.Range(-7.2f, 7.2f) * ampScale;
                _c4a = UnityEngine.Random.Range(-4.4f, 4.4f) * ampScale;
                _c4b = UnityEngine.Random.Range(-4.4f, 4.4f) * ampScale;
                _c6a = UnityEngine.Random.Range(-2.2f, 2.2f) * ampScale;
                _c6b = UnityEngine.Random.Range(-2.2f, 2.2f) * ampScale;
                _c8a = UnityEngine.Random.Range(-1.1f, 1.1f) * ampScale;
                _c8b = UnityEngine.Random.Range(-1.1f, 1.1f) * ampScale;

                ScanCoastExtremes();
                float span = MaxPlayableRadius - MinPlayableRadius;
                if (span < 14.0f)
                {
                    float boost = 14.5f / Mathf.Max(0.5f, span);
                    _c2a *= boost; _c2b *= boost;
                    _c4a *= boost; _c4b *= boost;
                    _c6a *= boost; _c6b *= boost;
                    _c8a *= boost; _c8b *= boost;
                    ScanCoastExtremes();
                }

                for (int idx = 0; idx < TotalZones; idx++)
                {
                    var z = new Vector2Int(idx / GameConfig.MaxZoneGridCount, idx % GameConfig.MaxZoneGridCount);
                    int sector = idx == 0 ? -1 : ((idx - 1) / 10);
                    _allCoords[idx] = z;
                    _coordToIndex[z] = idx;
                    _cells[z.x, z.y] = new ZoneCellData { Coord = z, Sector = sector };
                }

                SeedNFoldSites();
                RunNFoldLloydRelaxation(4);
                RebuildPolygonsAndAdjacency();
                ComputeHopDistances();
            }

            UnityEngine.Random.state = prevState;
        }

        public int GetSectorIndexForFaction(Faction faction)
        {
            if (PlayerCount == 2)
                return faction == Faction.Red ? 1 : 0;
            if (PlayerCount == 3)
            {
                if (faction == Faction.Red) return 1;
                if (faction == Faction.Gold) return 2;
                return 0;
            }
            // 4P order places 2v2 allies adjacent around the island: Blue(0) - Gold(1) vs Red(2) - Purple(3)
            switch (faction)
            {
                case Faction.Gold: return 1;
                case Faction.Red: return 2;
                case Faction.Purple: return 3;
                default: return 0;
            }
        }

        public Faction GetFactionForSector(int sectorIndex)
        {
            int s = ((sectorIndex % PlayerCount) + PlayerCount) % PlayerCount;
            if (PlayerCount == 2) return s == 1 ? Faction.Red : Faction.Blue;
            if (PlayerCount == 3) return s == 0 ? Faction.Blue : (s == 1 ? Faction.Red : Faction.Gold);
            switch (s)
            {
                case 1: return Faction.Gold;
                case 2: return Faction.Red;
                case 3: return Faction.Purple;
                default: return Faction.Blue;
            }
        }

        public Vector2Int GetCenterZoneCoord() => PlayerCount == 2 ? new Vector2Int(2, 2) : Vector2Int.zero;

        public Vector2Int GetHomeZoneCoord(Faction faction)
        {
            if (PlayerCount == 2)
                return faction == Faction.Red ? new Vector2Int(4, 4) : Vector2Int.zero;

            int sector = GetSectorIndexForFaction(faction);
            int idx = 1 + sector * 10;
            return _allCoords[idx];
        }

        public int GetZoneIndex(Vector2Int coord) => _coordToIndex.TryGetValue(coord, out int idx) ? idx : -1;

        public int GetZoneSector(Vector2Int coord) => IsValidCoord(coord) ? _cells[coord.x, coord.y].Sector : -1;

        public float GetRiverArmAngle(int armIndex)
        {
            float sectorSpan = (Mathf.PI * 2f) / PlayerCount;
            return Sector0CenterAngle + (armIndex + 0.5f) * sectorSpan;
        }

        public int GetSectorForPosition(Vector3 worldPos)
        {
            if (PlayerCount == 2)
                return Vector2.Dot(new Vector2(worldPos.x, worldPos.z), AxisDir) >= 0f ? 1 : 0;

            float ang = Mathf.Atan2(worldPos.z, worldPos.x);
            float sectorSpan = (Mathf.PI * 2f) / PlayerCount;
            float rel = ang - (Sector0CenterAngle - sectorSpan * 0.5f);
            rel = Mathf.Repeat(rel, Mathf.PI * 2f);
            return Mathf.Clamp(Mathf.FloorToInt(rel / sectorSpan), 0, PlayerCount - 1);
        }

        private static Vector2 RotateXZ(Vector2 p, float angleRad)
        {
            float c = Mathf.Cos(angleRad);
            float s = Mathf.Sin(angleRad);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }

        private Vector2 ReflectAcrossSector0Bisector(Vector2 p)
        {
            Vector2 axis = new Vector2(Mathf.Cos(Sector0CenterAngle), Mathf.Sin(Sector0CenterAngle));
            return 2f * Vector2.Dot(p, axis) * axis - p;
        }

        private void GetSector0WedgeOutwardNormals(out Vector2 normalCW, out Vector2 normalCCW)
        {
            float sectorHalf = Mathf.PI / PlayerCount;
            Vector2 sectorDir = new Vector2(Mathf.Cos(Sector0CenterAngle), Mathf.Sin(Sector0CenterAngle));

            float armCW = Sector0CenterAngle - sectorHalf;
            Vector2 dirCW = new Vector2(Mathf.Cos(armCW), Mathf.Sin(armCW));
            normalCW = new Vector2(dirCW.y, -dirCW.x);
            if (Vector2.Dot(normalCW, sectorDir) > 0f) normalCW = -normalCW;

            float armCCW = Sector0CenterAngle + sectorHalf;
            Vector2 dirCCW = new Vector2(Mathf.Cos(armCCW), Mathf.Sin(armCCW));
            normalCCW = new Vector2(-dirCCW.y, dirCCW.x);
            if (Vector2.Dot(normalCCW, sectorDir) > 0f) normalCCW = -normalCCW;
        }

        private void ScanCoastExtremes()
        {
            MinPlayableRadius = float.MaxValue;
            MaxPlayableRadius = float.MinValue;
            for (int i = 0; i < 128; i++)
            {
                float r = SamplePlayableRadius((i / 128f) * Mathf.PI * 2f);
                if (r < MinPlayableRadius) MinPlayableRadius = r;
                if (r > MaxPlayableRadius) MaxPlayableRadius = r;
            }
        }

        private float GetMinDistanceToSectorArms(Vector2 p)
        {
            float minDist = p.magnitude;
            for (int k = 0; k < PlayerCount; k++)
            {
                float a = GetRiverArmAngle(k);
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float along = Vector2.Dot(p, dir);
                float d = along <= 0f ? p.magnitude : Mathf.Abs(p.x * (-dir.y) + p.y * dir.x);
                if (d < minDist) minDist = d;
            }
            return minDist;
        }

        private Vector2 ClampIntoSector0(Vector2 p, float coastMargin, float armClearance)
        {
            float sectorHalf = Mathf.PI / PlayerCount;
            float r = Mathf.Clamp(p.magnitude, 14f, MaxPlayableRadius);
            float rel = Mathf.DeltaAngle(Sector0CenterAngle * Mathf.Rad2Deg, Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            float maxRel = Mathf.Max(0.08f, sectorHalf - (armClearance / Mathf.Max(14f, r)));
            rel = Mathf.Clamp(rel, -maxRel, maxRel);
            float ang = Sector0CenterAngle + rel;
            float maxR = Mathf.Max(16f, SamplePlayableRadius(ang) - coastMargin);
            r = Mathf.Clamp(r, 15f, maxR);
            return new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
        }

        private void SeedNFoldSites()
        {
            _cells[_allCoords[0].x, _allCoords[0].y].SiteXZ = Vector2.zero;

            float sectorSpan = (Mathf.PI * 2f) / PlayerCount;
            float sectorHalf = sectorSpan * 0.5f;

            // Slot 0 = Home Heartland near outer-middle bisector of Sector 0
            float homeAng = Sector0CenterAngle + UnityEngine.Random.Range(-0.10f, 0.10f);
            float homeR = SamplePlayableRadius(homeAng) * UnityEngine.Random.Range(0.70f, 0.76f);
            Vector2 homePos = ClampIntoSector0(new Vector2(Mathf.Cos(homeAng), Mathf.Sin(homeAng)) * homeR, 10f, 8.5f);

            var sector0Sites = new List<Vector2>(10) { homePos };

            // Slots 1..9: 3 inner-ring + 6 mid/outer-ring stratified sites inside Sector 0
            float[] ringMin = { 0.25f, 0.25f, 0.25f, 0.45f, 0.45f, 0.45f, 0.68f, 0.68f, 0.68f };
            float[] ringMax = { 0.42f, 0.42f, 0.42f, 0.66f, 0.66f, 0.66f, 0.86f, 0.86f, 0.86f };
            float[] angBias = { -0.58f, 0.0f, 0.58f, -0.68f, 0.0f, 0.68f, -0.72f, -0.24f, 0.66f };

            for (int slot = 1; slot <= 9; slot++)
            {
                Vector2 bestCand = ClampIntoSector0(
                    new Vector2(Mathf.Cos(Sector0CenterAngle + angBias[slot - 1] * sectorHalf), Mathf.Sin(Sector0CenterAngle + angBias[slot - 1] * sectorHalf)) * (BasePlayableRadius * 0.55f),
                    8f, 6.5f);
                float bestScore = float.MinValue;

                for (int attempt = 0; attempt < 60; attempt++)
                {
                    float relFrac = Mathf.Clamp(angBias[slot - 1] + UnityEngine.Random.Range(-0.24f, 0.24f), -0.84f, 0.84f);
                    float ang = Sector0CenterAngle + relFrac * sectorHalf;
                    float coastR = SamplePlayableRadius(ang);
                    float r = coastR * UnityEngine.Random.Range(ringMin[slot - 1], ringMax[slot - 1]);
                    Vector2 cand = ClampIntoSector0(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r, 7.5f, 6.2f);
                    if (GetMinDistanceToSectorArms(cand) < 5.5f) continue;

                    float minDist = cand.magnitude;
                    for (int j = 0; j < sector0Sites.Count; j++)
                    {
                        float d = Vector2.Distance(cand, sector0Sites[j]);
                        if (d < minDist) minDist = d;
                    }
                    if (minDist > bestScore)
                    {
                        bestScore = minDist;
                        bestCand = cand;
                    }
                }
                sector0Sites.Add(bestCand);
            }

            // Mirror the inner river-flank pair (slot 1 & slot 3) across Sector 0's bisector
            // so river-arm vertices and CenterZone seams align cleanly across all sectors.
            sector0Sites[3] = ReflectAcrossSector0Bisector(sector0Sites[1]);
            float max3R = Mathf.Max(16f, SamplePlayableRadius(Mathf.Atan2(sector0Sites[3].y, sector0Sites[3].x)) - 7.5f);
            if (sector0Sites[3].magnitude > max3R)
            {
                sector0Sites[3] = sector0Sites[3].normalized * max3R;
                sector0Sites[1] = ReflectAcrossSector0Bisector(sector0Sites[3]);
            }

            for (int s = 0; s < PlayerCount; s++)
            {
                float rot = s * sectorSpan;
                for (int slot = 0; slot < 10; slot++)
                {
                    Vector2Int coord = _allCoords[1 + s * 10 + slot];
                    _cells[coord.x, coord.y].SiteXZ = RotateXZ(sector0Sites[slot], rot);
                }
            }
        }

        private void RunNFoldLloydRelaxation(int passes)
        {
            float sectorSpan = (Mathf.PI * 2f) / PlayerCount;
            for (int p = 0; p < passes; p++)
            {
                RebuildPolygonsOnly();

                var targets = new Vector2[10];
                for (int slot = 0; slot < 10; slot++)
                {
                    Vector2Int coord0 = _allCoords[1 + slot];
                    ZoneCellData cell = _cells[coord0.x, coord0.y];
                    Vector2 target = Vector2.Lerp(cell.SiteXZ, cell.CentroidXZ, 0.55f);
                    targets[slot] = slot == 0 ? ClampIntoSector0(target, 10.0f, 8.0f) : ClampIntoSector0(target, 7.8f, 6.0f);
                }

                Vector2 sym13 = 0.5f * (targets[1] + ReflectAcrossSector0Bisector(targets[3]));
                sym13 = ClampIntoSector0(sym13, 7.8f, 6.0f);
                targets[1] = sym13;
                targets[3] = ReflectAcrossSector0Bisector(sym13);

                for (int slot = 0; slot < 10; slot++)
                {
                    for (int s = 0; s < PlayerCount; s++)
                    {
                        Vector2Int cRot = _allCoords[1 + s * 10 + slot];
                        _cells[cRot.x, cRot.y].SiteXZ = RotateXZ(targets[slot], s * sectorSpan);
                    }
                }
                _cells[_allCoords[0].x, _allCoords[0].y].SiteXZ = Vector2.zero;
            }
        }

        public static Vector2Int MirrorZone(Vector2Int z) =>
            new Vector2Int(GameConfig.ZoneGridCount - 1 - z.x, GameConfig.ZoneGridCount - 1 - z.y);

        public float SamplePlayableRadius(float angleRad)
        {
            if (PlayerCount == 2)
            {
                float mod =
                    _c2a * Mathf.Cos(2f * angleRad) + _c2b * Mathf.Sin(2f * angleRad) +
                    _c4a * Mathf.Cos(4f * angleRad) + _c4b * Mathf.Sin(4f * angleRad) +
                    _c6a * Mathf.Cos(6f * angleRad) + _c6b * Mathf.Sin(6f * angleRad) +
                    _c8a * Mathf.Cos(8f * angleRad) + _c8b * Mathf.Sin(8f * angleRad);
                return Mathf.Clamp(BasePlayableRadius + mod, 50f, 80f);
            }

            float n = PlayerCount;
            float relAngle = angleRad - Sector0CenterAngle;
            float nMod =
                _c2a * Mathf.Cos(1f * n * relAngle) + _c2b * Mathf.Sin(1f * n * relAngle) +
                _c4a * Mathf.Cos(2f * n * relAngle) + _c4b * Mathf.Sin(2f * n * relAngle) +
                _c6a * Mathf.Cos(3f * n * relAngle) + _c6b * Mathf.Sin(3f * n * relAngle) +
                _c8a * Mathf.Cos(4f * n * relAngle) + _c8b * Mathf.Sin(4f * n * relAngle);
            float minR = PlayerCount == 3 ? 68f : 76f;
            float maxR = PlayerCount == 3 ? 102f : 114f;
            return Mathf.Clamp(BasePlayableRadius + nMod, minR, maxR);
        }

        public float SampleBeachRadius(float angleRad) => SamplePlayableRadius(angleRad) + 6.5f;
        public float SampleShoalRadius(float angleRad) => SamplePlayableRadius(angleRad) + 15.0f;

        public bool IsInsidePlayableIsland(Vector3 worldPos, float margin = 0f)
        {
            float r = Mathf.Sqrt(worldPos.x * worldPos.x + worldPos.z * worldPos.z);
            if (r < 0.001f) return true;
            float ang = Mathf.Atan2(worldPos.z, worldPos.x);
            return r <= SamplePlayableRadius(ang) - margin;
        }

        public Vector3 ClampInsidePlayableIsland(Vector3 pos, float margin = 1.4f)
        {
            float r = Mathf.Sqrt(pos.x * pos.x + pos.z * pos.z);
            if (r < 0.001f) return new Vector3(0f, pos.y, 0f);
            float ang = Mathf.Atan2(pos.z, pos.x);
            float maxR = Mathf.Max(4f, SamplePlayableRadius(ang) - margin);
            if (r > maxR)
            {
                float scale = maxR / r;
                pos.x *= scale;
                pos.z *= scale;
            }
            return pos;
        }

        public float GetRiverSignedDistance(Vector2 pXZ, Func<float, float> sampleRiverLat)
        {
            float s = Vector2.Dot(pXZ, RiverDir);
            float lat = Vector2.Dot(pXZ, AxisDir);
            return lat - (sampleRiverLat != null ? sampleRiverLat(s) : 8.2f);
        }

        private void SeedSymmetricSites(Func<float, float> sampleRiverLat)
        {
            // Center zone (2,2) stays anchored at (0,0)
            _cells[2, 2].SiteXZ = Vector2.zero;

            // Blue Heartland (0,0) placed deep inside the SW organic lobe away from river
            float blueAxisAng = Mathf.Atan2(-AxisDir.y, -AxisDir.x) + UnityEngine.Random.Range(-0.26f, 0.26f);
            float hRad = SamplePlayableRadius(blueAxisAng) * UnityEngine.Random.Range(0.68f, 0.75f);
            Vector2 blueHome = new Vector2(Mathf.Cos(blueAxisAng), Mathf.Sin(blueAxisAng)) * hRad;
            blueHome = PushOffRiver(blueHome, -1f, 8.5f, sampleRiverLat);
            blueHome = ClampXZToCoast(blueHome, 9.0f);
            _cells[0, 0].SiteXZ = blueHome;
            _cells[4, 4].SiteXZ = -blueHome;

            var placedBlueHalf = new List<Vector2>(13) { Vector2.zero, blueHome };

            // Distribute remaining 11 Blue-half zone pairs symmetrically across inner & outer frontier rings
            for (int idx = 1; idx <= 11; idx++)
            {
                int gx = idx / GameConfig.ZoneGridCount;
                int gz = idx % GameConfig.ZoneGridCount;
                var z = new Vector2Int(gx, gz);
                var mz = MirrorZone(z);

                Vector2 bestCand = -AxisDir * (22f + idx * 2.5f);
                float bestScore = float.MinValue;

                // Stratified angular band spanning Blue side around -AxisDir
                float centerAng = Mathf.Atan2(-AxisDir.y, -AxisDir.x);
                for (int attempt = 0; attempt < 90; attempt++)
                {
                    float spread = idx <= 4 ? UnityEngine.Random.Range(-1.25f, 1.25f) : UnityEngine.Random.Range(-1.62f, 1.62f);
                    float ang = centerAng + spread;
                    float coastR = SamplePlayableRadius(ang);
                    float minFrac = idx <= 4 ? 0.30f : 0.46f;
                    float maxFrac = idx <= 4 ? 0.56f : 0.84f;
                    float r = coastR * UnityEngine.Random.Range(minFrac, maxFrac);

                    Vector2 cand = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                    if (Vector2.Dot(cand, -AxisDir) < 4.5f) continue;

                    cand = ClampXZToCoast(cand, 6.5f);
                    float riverDist = Mathf.Abs(GetRiverSignedDistance(cand, sampleRiverLat));
                    if (riverDist < 5.0f) continue;

                    float minDist = float.MaxValue;
                    for (int j = 0; j < placedBlueHalf.Count; j++)
                    {
                        float d1 = Vector2.Distance(cand, placedBlueHalf[j]);
                        float d2 = Vector2.Distance(cand, -placedBlueHalf[j]);
                        minDist = Mathf.Min(minDist, Mathf.Min(d1, d2));
                    }
                    // Also keep clear of its own 180-deg twin
                    minDist = Mathf.Min(minDist, cand.magnitude * 2f);

                    float targetIdeal = idx <= 4 ? 26f : 44f;
                    float ringBias = -Mathf.Abs(cand.magnitude - targetIdeal) * 0.25f;
                    float score = minDist + ringBias;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestCand = cand;
                    }
                }

                placedBlueHalf.Add(bestCand);
                _cells[gx, gz].SiteXZ = bestCand;
                _cells[mz.x, mz.y].SiteXZ = -bestCand;
            }
        }

        private void RunSymmetricLloydRelaxation(int passes, Func<float, float> sampleRiverLat)
        {
            for (int p = 0; p < passes; p++)
            {
                RebuildPolygonsOnly();

                for (int idx = 0; idx < 12; idx++)
                {
                    int gx = idx / GameConfig.ZoneGridCount;
                    int gz = idx % GameConfig.ZoneGridCount;
                    var z = new Vector2Int(gx, gz);
                    var mz = MirrorZone(z);
                    ZoneCellData cell = _cells[gx, gz];

                    Vector2 target = Vector2.Lerp(cell.SiteXZ, cell.CentroidXZ, 0.60f);
                    if (idx == 0)
                    {
                        target = PushOffRiver(target, -1f, 8.5f, sampleRiverLat);
                        target = ClampXZToCoast(target, 9.2f);
                    }
                    else
                    {
                        if (Vector2.Dot(target, -AxisDir) < 4.5f)
                        {
                            target = Vector2.Lerp(target, cell.SiteXZ, 0.7f);
                        }
                        float rSign = GetRiverSignedDistance(target, sampleRiverLat) >= 0f ? 1f : -1f;
                        target = PushOffRiver(target, rSign, 6.0f, sampleRiverLat);
                        target = ClampXZToCoast(target, 8.0f);
                    }

                    cell.SiteXZ = target;
                    _cells[mz.x, mz.y].SiteXZ = -target;
                }
                _cells[2, 2].SiteXZ = Vector2.zero;
            }
        }

        private Vector2 ClampXZToCoast(Vector2 p, float margin)
        {
            float r = p.magnitude;
            if (r < 0.001f) return p;
            float ang = Mathf.Atan2(p.y, p.x);
            float maxR = Mathf.Max(6f, SamplePlayableRadius(ang) - margin);
            return r > maxR ? p * (maxR / r) : p;
        }

        private Vector2 PushOffRiver(Vector2 p, float preferredSign, float minClear, Func<float, float> sampleRiverLat)
        {
            float sd = GetRiverSignedDistance(p, sampleRiverLat);
            if (sd * preferredSign < minClear)
            {
                float s = Vector2.Dot(p, RiverDir);
                float lat = (sampleRiverLat != null ? sampleRiverLat(s) : 8.2f) + preferredSign * minClear;
                return RiverDir * s + AxisDir * lat;
            }
            return p;
        }

        private void RebuildPolygonsOnly()
        {
            var work = new List<Vector2>(32);
            var clipped = new List<Vector2>(32);
            float bound = TerrainHalfExtent + 28f;

            // Compute Voronoi cells + curved coast rounding only for master wedge (+ center), then clone symmetrically
            if (PlayerCount == 2)
            {
                for (int i = 0; i <= 12; i++)
                {
                    Vector2Int c = _allCoords[i];
                    ZoneCellData cell = _cells[c.x, c.y];
                    Vector2 site = cell.SiteXZ;

                    work.Clear();
                    work.Add(new Vector2(-bound, -bound));
                    work.Add(new Vector2( bound, -bound));
                    work.Add(new Vector2( bound,  bound));
                    work.Add(new Vector2(-bound,  bound));

                    for (int j = 0; j < _allCoords.Length; j++)
                    {
                        if (i == j) continue;
                        Vector2 other = _cells[_allCoords[j].x, _allCoords[j].y].SiteXZ;
                        Vector2 mid = 0.5f * (site + other);
                        Vector2 diff = other - site;
                        if (diff.sqrMagnitude < 0.0001f) continue;
                        Vector2 outwardNormal = diff.normalized;

                        ClipPolygonAgainstHalfPlane(work, mid, outwardNormal, clipped);
                        work.Clear();
                        work.AddRange(clipped);
                        if (work.Count < 3) break;
                    }

                    // Subdivide & project outer segments cleanly onto the organic curved coastline
                    RoundPolygonToCoast(work, cell.PolygonXZ);
                    ComputeCentroidAndArea(cell.PolygonXZ, site, out cell.CentroidXZ, out cell.Area);
                }
            }
            else
            {
                GetSector0WedgeOutwardNormals(out Vector2 wedgeNormalCW, out Vector2 wedgeNormalCCW);

                // Clip every Sector 0 cell strictly against the CW/CCW river arms first so no zone
                // can ever leak across a river arm as a thin unusable sliver.
                for (int i = 1; i <= 10; i++)
                {
                    Vector2Int c = _allCoords[i];
                    ZoneCellData cell = _cells[c.x, c.y];
                    Vector2 site = cell.SiteXZ;

                    work.Clear();
                    work.Add(new Vector2(-bound, -bound));
                    work.Add(new Vector2( bound, -bound));
                    work.Add(new Vector2( bound,  bound));
                    work.Add(new Vector2(-bound,  bound));

                    ClipPolygonAgainstHalfPlane(work, Vector2.zero, wedgeNormalCW, clipped);
                    work.Clear();
                    work.AddRange(clipped);
                    if (work.Count >= 3)
                    {
                        ClipPolygonAgainstHalfPlane(work, Vector2.zero, wedgeNormalCCW, clipped);
                        work.Clear();
                        work.AddRange(clipped);
                    }

                    for (int j = 0; j <= 10; j++)
                    {
                        if (i == j || work.Count < 3) continue;
                        Vector2 other = _cells[_allCoords[j].x, _allCoords[j].y].SiteXZ;
                        Vector2 mid = 0.5f * (site + other);
                        Vector2 diff = other - site;
                        if (diff.sqrMagnitude < 0.0001f) continue;
                        Vector2 outwardNormal = diff.normalized;

                        ClipPolygonAgainstHalfPlane(work, mid, outwardNormal, clipped);
                        work.Clear();
                        work.AddRange(clipped);
                    }

                    RoundPolygonToCoast(work, cell.PolygonXZ);
                    ComputeCentroidAndArea(cell.PolygonXZ, site, out cell.CentroidXZ, out cell.Area);
                }

                // Reconstruct CenterZone polygon symmetrically from its Sector 0 Voronoi wedge
                work.Clear();
                work.Add(new Vector2(-bound, -bound));
                work.Add(new Vector2( bound, -bound));
                work.Add(new Vector2( bound,  bound));
                work.Add(new Vector2(-bound,  bound));

                ClipPolygonAgainstHalfPlane(work, Vector2.zero, wedgeNormalCW, clipped);
                work.Clear();
                work.AddRange(clipped);
                if (work.Count >= 3)
                {
                    ClipPolygonAgainstHalfPlane(work, Vector2.zero, wedgeNormalCCW, clipped);
                    work.Clear();
                    work.AddRange(clipped);
                }
                for (int j = 1; j <= 10; j++)
                {
                    if (work.Count < 3) break;
                    Vector2 other = _cells[_allCoords[j].x, _allCoords[j].y].SiteXZ;
                    Vector2 mid = 0.5f * other;
                    if (other.sqrMagnitude < 0.0001f) continue;
                    ClipPolygonAgainstHalfPlane(work, mid, other.normalized, clipped);
                    work.Clear();
                    work.AddRange(clipped);
                }

                Vector2Int centerC = _allCoords[0];
                ZoneCellData centerCell = _cells[centerC.x, centerC.y];
                centerCell.PolygonXZ.Clear();

                int originIdx = -1;
                float bestOriginSq = 0.04f;
                for (int v = 0; v < work.Count; v++)
                {
                    float sq = work[v].sqrMagnitude;
                    if (sq < bestOriginSq)
                    {
                        bestOriginSq = sq;
                        originIdx = v;
                    }
                }

                if (originIdx >= 0 && work.Count >= 3)
                {
                    var chain = new List<Vector2>(work.Count);
                    for (int stepIdx = 1; stepIdx < work.Count; stepIdx++)
                    {
                        chain.Add(work[(originIdx + stepIdx) % work.Count]);
                    }

                    float sectorSpanN = (Mathf.PI * 2f) / PlayerCount;
                    for (int s = 0; s < PlayerCount; s++)
                    {
                        float rot = s * sectorSpanN;
                        for (int k = 0; k < chain.Count; k++)
                        {
                            Vector2 pt = RotateXZ(chain[k], rot);
                            if (centerCell.PolygonXZ.Count == 0 || (centerCell.PolygonXZ[centerCell.PolygonXZ.Count - 1] - pt).sqrMagnitude > 0.0025f)
                            {
                                centerCell.PolygonXZ.Add(pt);
                            }
                        }
                    }
                    if (centerCell.PolygonXZ.Count >= 2 && (centerCell.PolygonXZ[centerCell.PolygonXZ.Count - 1] - centerCell.PolygonXZ[0]).sqrMagnitude <= 0.0025f)
                    {
                        centerCell.PolygonXZ.RemoveAt(centerCell.PolygonXZ.Count - 1);
                    }
                    ComputeCentroidAndArea(centerCell.PolygonXZ, Vector2.zero, out _, out centerCell.Area);
                }
                else
                {
                    RoundPolygonToCoast(work, centerCell.PolygonXZ);
                    ComputeCentroidAndArea(centerCell.PolygonXZ, Vector2.zero, out _, out centerCell.Area);
                }
            }

            Vector2Int centerCoord = GetCenterZoneCoord();
            _cells[centerCoord.x, centerCoord.y].CentroidXZ = Vector2.zero;

            if (PlayerCount == 2)
            {
                // Mirror Red logical half cells (idx 13..24) directly via exact 180-deg reflection (-pt preserves CCW winding)
                for (int i = 0; i < 12; i++)
                {
                    Vector2Int z = _allCoords[i];
                    Vector2Int mz = MirrorZone(z);
                    ZoneCellData src = _cells[z.x, z.y];
                    ZoneCellData dst = _cells[mz.x, mz.y];
                    dst.PolygonXZ.Clear();
                    for (int v = 0; v < src.PolygonXZ.Count; v++)
                    {
                        dst.PolygonXZ.Add(-src.PolygonXZ[v]);
                    }
                    dst.CentroidXZ = -src.CentroidXZ;
                    dst.Area = src.Area;
                }
            }
            else
            {
                float sectorSpan = (Mathf.PI * 2f) / PlayerCount;
                for (int s = 1; s < PlayerCount; s++)
                {
                    float rot = s * sectorSpan;
                    for (int slot = 0; slot < 10; slot++)
                    {
                        Vector2Int srcC = _allCoords[1 + slot];
                        Vector2Int dstC = _allCoords[1 + s * 10 + slot];
                        ZoneCellData src = _cells[srcC.x, srcC.y];
                        ZoneCellData dst = _cells[dstC.x, dstC.y];
                        dst.PolygonXZ.Clear();
                        for (int v = 0; v < src.PolygonXZ.Count; v++)
                        {
                            dst.PolygonXZ.Add(RotateXZ(src.PolygonXZ[v], rot));
                        }
                        dst.CentroidXZ = RotateXZ(src.CentroidXZ, rot);
                        dst.Area = src.Area;
                    }
                }
            }
        }

        private void RebuildPolygonsAndAdjacency()
        {
            RebuildPolygonsOnly();

            for (int i = 0; i < _allCoords.Length; i++)
            {
                ZoneCellData cell = _cells[_allCoords[i].x, _allCoords[i].y];
                cell.Neighbors.Clear();
                cell.SharedEdges.Clear();
            }

            // Detect shared interior Voronoi borders symmetrically
            for (int i = 0; i < _allCoords.Length; i++)
            {
                Vector2Int aCoord = _allCoords[i];
                ZoneCellData a = _cells[aCoord.x, aCoord.y];
                for (int j = i + 1; j < _allCoords.Length; j++)
                {
                    Vector2Int bCoord = _allCoords[j];
                    ZoneCellData b = _cells[bCoord.x, bCoord.y];

                    if (TryExtractSharedSegment(a.PolygonXZ, b.PolygonXZ, a.CentroidXZ, b.CentroidXZ, out Vector2 segA, out Vector2 segB))
                    {
                        Vector2 mid = 0.5f * (segA + segB);
                        Vector2 dirAB = (b.SiteXZ - a.SiteXZ).normalized;

                        a.Neighbors.Add(bCoord);
                        a.SharedEdges[bCoord] = new SharedBorderEdge
                        {
                            A = segA,
                            B = segB,
                            Mid = mid,
                            InwardNormal = -dirAB
                        };

                        b.Neighbors.Add(aCoord);
                        b.SharedEdges[aCoord] = new SharedBorderEdge
                        {
                            A = segB,
                            B = segA,
                            Mid = mid,
                            InwardNormal = dirAB
                        };
                    }
                }
            }
        }

        private static bool TryExtractSharedSegment(
            List<Vector2> polyA,
            List<Vector2> polyB,
            Vector2 centA,
            Vector2 centB,
            out Vector2 bestA,
            out Vector2 bestB)
        {
            bestA = default;
            bestB = default;
            float bestLen = 0f;

            for (int ia = 0; ia < polyA.Count; ia++)
            {
                Vector2 a0 = polyA[ia];
                Vector2 a1 = polyA[(ia + 1) % polyA.Count];
                Vector2 aDir = a1 - a0;
                float aLen = aDir.magnitude;
                if (aLen < 1.5f) continue;

                for (int ib = 0; ib < polyB.Count; ib++)
                {
                    Vector2 b0 = polyB[ib];
                    Vector2 b1 = polyB[(ib + 1) % polyB.Count];
                    float bLen = (b1 - b0).magnitude;
                    if (bLen < 1.5f) continue;

                    // Check midpoint distance & collinearity/overlap
                    Vector2 bDir = (b1 - b0) / bLen;
                    Vector2 aUnit = aDir / aLen;
                    if (Mathf.Abs(Vector2.Dot(aUnit, bDir)) < 0.96f) continue;

                    float distLine = DistPointToInfiniteLine(b0, a0, aUnit);
                    if (distLine > 0.35f) continue;

                    float tB0 = Vector2.Dot(b0 - a0, aUnit);
                    float tB1 = Vector2.Dot(b1 - a0, aUnit);
                    float minOverlap = Mathf.Max(0f, Mathf.Min(tB0, tB1));
                    float maxOverlap = Mathf.Min(aLen, Mathf.Max(tB0, tB1));
                    float overlapLen = maxOverlap - minOverlap;

                    if (overlapLen >= 2.2f && overlapLen > bestLen)
                    {
                        bestLen = overlapLen;
                        bestA = a0 + aUnit * minOverlap;
                        bestB = a0 + aUnit * maxOverlap;
                    }
                }
            }

            if (bestLen >= 2.2f)
            {
                // Order consistently around centroid A
                Vector2 edgeMid = 0.5f * (bestA + bestB);
                if (Vector2.Dot(centB - centA, edgeMid - centA) < 0f)
                {
                    Vector2 tmp = bestA; bestA = bestB; bestB = tmp;
                }
                return true;
            }
            return false;
        }

        private static float DistPointToInfiniteLine(Vector2 p, Vector2 lineOrigin, Vector2 unitDir)
        {
            Vector2 rel = p - lineOrigin;
            Vector2 proj = unitDir * Vector2.Dot(rel, unitDir);
            return (rel - proj).magnitude;
        }

        private void ComputeHopDistances()
        {
            for (int i = 0; i < _allCoords.Length; i++)
            {
                ZoneCellData c = _cells[_allCoords[i].x, _allCoords[i].y];
                c.HopBlue = 99;
                c.HopRed = 99;
                for (int f = 0; f < 4; f++) c.Hops[f] = 99;
            }

            for (int s = 0; s < PlayerCount; s++)
            {
                Faction fac = GetFactionForSector(s);
                int fIdx = FactionUtility.ToIndex(fac);
                if (fIdx >= 0) RunBfs(GetHomeZoneCoord(fac), fIdx);
            }
        }

        private void RunBfs(Vector2Int start, int factionIdx)
        {
            var q = new Queue<Vector2Int>(TotalZones);
            ZoneCellData startCell = _cells[start.x, start.y];
            startCell.Hops[factionIdx] = 0;
            if (factionIdx == 0) startCell.HopBlue = 0;
            else if (factionIdx == 1) startCell.HopRed = 0;
            q.Enqueue(start);

            while (q.Count > 0)
            {
                Vector2Int cur = q.Dequeue();
                ZoneCellData curCell = _cells[cur.x, cur.y];
                int nextHop = curCell.Hops[factionIdx] + 1;

                for (int k = 0; k < curCell.Neighbors.Count; k++)
                {
                    Vector2Int nb = curCell.Neighbors[k];
                    ZoneCellData nbCell = _cells[nb.x, nb.y];
                    if (nextHop < nbCell.Hops[factionIdx])
                    {
                        nbCell.Hops[factionIdx] = nextHop;
                        if (factionIdx == 0) nbCell.HopBlue = nextHop;
                        else if (factionIdx == 1) nbCell.HopRed = nextHop;
                        q.Enqueue(nb);
                    }
                }
            }
        }

        private static void ClipPolygonAgainstHalfPlane(List<Vector2> poly, Vector2 planePt, Vector2 outwardNormal, List<Vector2> output)
        {
            output.Clear();
            if (poly.Count == 0) return;

            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                float da = Vector2.Dot(a - planePt, outwardNormal);
                float db = Vector2.Dot(b - planePt, outwardNormal);
                bool insideA = da <= 0f;
                bool insideB = db <= 0f;

                if (insideA && insideB)
                {
                    output.Add(b);
                }
                else if (insideA && !insideB)
                {
                    float t = (-da) / Mathf.Max(0.00001f, db - da);
                    output.Add(Vector2.Lerp(a, b, t));
                }
                else if (!insideA && insideB)
                {
                    float t = da / Mathf.Max(0.00001f, da - db);
                    output.Add(Vector2.Lerp(a, b, t));
                    output.Add(b);
                }
            }
        }

        private void RoundPolygonToCoast(List<Vector2> poly, List<Vector2> outPoly)
        {
            outPoly.Clear();
            if (poly.Count < 3) return;

            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                float len = (b - a).magnitude;
                float rA = a.magnitude;
                float rB = b.magnitude;
                float maxRA = rA > 0.001f ? SamplePlayableRadius(Mathf.Atan2(a.y, a.x)) : 100f;
                float maxRB = rB > 0.001f ? SamplePlayableRadius(Mathf.Atan2(b.y, b.x)) : 100f;
                Vector2 midPt = 0.5f * (a + b);
                float rM = midPt.magnitude;
                float maxRM = rM > 0.001f ? SamplePlayableRadius(Mathf.Atan2(midPt.y, midPt.x)) : 100f;
                bool clipsCoast = (rA > maxRA - 0.05f) || (rB > maxRB - 0.05f) || (rM > maxRM - 0.05f);
                int steps = clipsCoast ? Mathf.Clamp(Mathf.CeilToInt(len / 3.5f), 3, 14) : 1;

                for (int s = 0; s < steps; s++)
                {
                    Vector2 pt = Vector2.Lerp(a, b, s / (float)steps);
                    float r = pt.magnitude;
                    if (r > 0.001f)
                    {
                        float maxR = SamplePlayableRadius(Mathf.Atan2(pt.y, pt.x));
                        if (r > maxR) pt *= maxR / r;
                    }
                    if (outPoly.Count == 0 || (outPoly[outPoly.Count - 1] - pt).sqrMagnitude > 0.04f)
                    {
                        outPoly.Add(pt);
                    }
                }
            }

            if (outPoly.Count >= 2 && (outPoly[outPoly.Count - 1] - outPoly[0]).sqrMagnitude < 0.04f)
            {
                outPoly.RemoveAt(outPoly.Count - 1);
            }
        }

        private static void ComputeCentroidAndArea(List<Vector2> poly, Vector2 fallback, out Vector2 centroid, out float area)
        {
            area = 0f;
            centroid = Vector2.zero;
            if (poly.Count < 3)
            {
                centroid = fallback;
                return;
            }

            float signedArea = 0f;
            Vector2 c = Vector2.zero;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 p0 = poly[i];
                Vector2 p1 = poly[(i + 1) % poly.Count];
                float cross = p0.x * p1.y - p1.x * p0.y;
                signedArea += cross;
                c += (p0 + p1) * cross;
            }

            signedArea *= 0.5f;
            area = Mathf.Abs(signedArea);
            if (Mathf.Abs(signedArea) < 0.01f)
            {
                centroid = fallback;
                return;
            }
            centroid = c / (6f * signedArea);
        }

        public Vector2Int WorldToZone(Vector3 worldPos)
        {
            Vector2 p = new Vector2(worldPos.x, worldPos.z);
            if (PlayerCount >= 3)
            {
                int sec = GetSectorForPosition(worldPos);
                Vector2Int bestSecZone = _allCoords[0];
                float bestSq = p.sqrMagnitude;
                int startIdx = 1 + sec * 10;
                int endIdx = startIdx + 10;
                for (int i = startIdx; i < endIdx && i < _allCoords.Length; i++)
                {
                    Vector2Int c = _allCoords[i];
                    float dSq = (_cells[c.x, c.y].SiteXZ - p).sqrMagnitude;
                    if (dSq < bestSq)
                    {
                        bestSq = dSq;
                        bestSecZone = c;
                    }
                }
                return bestSecZone;
            }

            Vector2Int best = default;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _allCoords.Length; i++)
            {
                Vector2Int c = _allCoords[i];
                float dSq = (_cells[c.x, c.y].SiteXZ - p).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = c;
                }
            }
            return best;
        }

        public Vector2 GetZoneCentroidXZ(Vector2Int zone) => IsValidCoord(zone) ? _cells[zone.x, zone.y].CentroidXZ : Vector2.zero;
        public Vector2 GetZoneSiteXZ(Vector2Int zone) => IsValidCoord(zone) ? _cells[zone.x, zone.y].SiteXZ : Vector2.zero;
        public float GetZoneArea(Vector2Int zone) => IsValidCoord(zone) ? _cells[zone.x, zone.y].Area : 0f;
        public IReadOnlyList<Vector2> GetZonePolygon(Vector2Int zone) => IsValidCoord(zone) ? _cells[zone.x, zone.y].PolygonXZ : null;
        public IReadOnlyList<Vector2Int> GetNeighbors(Vector2Int zone) => IsValidCoord(zone) ? _cells[zone.x, zone.y].Neighbors : null;
        public int GetHopFromBlue(Vector2Int zone) => IsValidCoord(zone) ? _cells[zone.x, zone.y].HopBlue : 99;
        public int GetHopFromRed(Vector2Int zone) => IsValidCoord(zone) ? _cells[zone.x, zone.y].HopRed : 99;
        public int GetHopDistance(Faction faction, Vector2Int zone)
        {
            int idx = FactionUtility.ToIndex(faction);
            return (idx >= 0 && IsValidCoord(zone)) ? _cells[zone.x, zone.y].Hops[idx] : 99;
        }

        public bool AreNeighbors(Vector2Int a, Vector2Int b)
        {
            if (!IsValidCoord(a) || !IsValidCoord(b)) return false;
            return _cells[a.x, a.y].SharedEdges.ContainsKey(b);
        }

        public bool TryGetSharedEdge(
            Vector2Int fromZone,
            Vector2Int toZone,
            out Vector3 mid,
            out Vector3 inwardNormal,
            out Vector3 edgeA,
            out Vector3 edgeB)
        {
            mid = default;
            inwardNormal = default;
            edgeA = default;
            edgeB = default;
            if (!IsValidCoord(fromZone) || !IsValidCoord(toZone)) return false;

            if (_cells[fromZone.x, fromZone.y].SharedEdges.TryGetValue(toZone, out SharedBorderEdge e))
            {
                mid = new Vector3(e.Mid.x, 0f, e.Mid.y);
                inwardNormal = new Vector3(e.InwardNormal.x, 0f, e.InwardNormal.y).normalized;
                edgeA = new Vector3(e.A.x, 0f, e.A.y);
                edgeB = new Vector3(e.B.x, 0f, e.B.y);
                return true;
            }
            return false;
        }

        public float GetDistanceToZoneBorder(Vector2Int zone, Vector3 worldPos)
        {
            if (!IsValidCoord(zone)) return 0f;
            List<Vector2> poly = _cells[zone.x, zone.y].PolygonXZ;
            if (poly.Count < 3) return 0f;

            Vector2 p = new Vector2(worldPos.x, worldPos.z);
            float minDist = float.MaxValue;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                float d = DistancePointToSegment(p, a, b);
                if (d < minDist) minDist = d;
            }
            return minDist;
        }

        public Vector3 ClampInsideZone(Vector3 pos, Vector2Int zone, float margin = 1.6f)
        {
            if (!IsValidCoord(zone)) return pos;
            ZoneCellData cell = _cells[zone.x, zone.y];
            List<Vector2> poly = cell.PolygonXZ;
            if (poly.Count < 3) return pos;

            Vector2 c = cell.CentroidXZ;
            Vector2 p = new Vector2(pos.x, pos.z);
            Vector2 ray = p - c;
            float rayLen = ray.magnitude;
            if (rayLen < 0.05f) return new Vector3(c.x, pos.y, c.y);

            Vector2 rayDir = ray / rayLen;
            float bestHitDist = float.MaxValue;
            bool hitBoundary = false;

            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                Vector2 edge = b - a;
                float denom = rayDir.x * edge.y - rayDir.y * edge.x;
                if (Mathf.Abs(denom) < 0.00001f) continue;

                Vector2 ac = a - c;
                float t = (ac.x * edge.y - ac.y * edge.x) / denom;
                float u = (ac.x * rayDir.y - ac.y * rayDir.x) / denom;
                if (t > 0.0001f && u >= -0.001f && u <= 1.001f && t < bestHitDist)
                {
                    bestHitDist = t;
                    hitBoundary = true;
                }
            }

            float clampedDist = hitBoundary
                ? Mathf.Min(rayLen, Mathf.Max(0f, bestHitDist - margin))
                : rayLen;
            Vector2 clamped = c + rayDir * clampedDist;

            if (margin > 0f && clampedDist > 0.05f)
            {
                for (int iter = 0; iter < 6; iter++)
                {
                    float borderDist = GetDistanceToZoneBorder(zone, new Vector3(clamped.x, pos.y, clamped.y));
                    if (borderDist >= margin - 0.05f) break;
                    float deficit = margin - borderDist;
                    clampedDist = Mathf.Max(0f, clampedDist - Mathf.Max(deficit, 0.35f));
                    clamped = c + rayDir * clampedDist;
                    if (clampedDist <= 0.05f) break;
                }
            }

            return new Vector3(clamped.x, pos.y, clamped.y);
        }

        private static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        public bool IsValidCoord(Vector2Int z) => _coordToIndex.ContainsKey(z);
    }
}
