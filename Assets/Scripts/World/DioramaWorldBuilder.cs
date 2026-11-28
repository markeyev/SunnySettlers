using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.World
{
    public struct BridgeInfo
    {
        public Vector3 Center;
        public Vector3 BlueBankEntry;
        public Vector3 RedBankEntry;
        public Vector3 CrossDir;
        public Vector3 RiverDir;
        public float HalfWidth;
        public float HalfLength;
    }

    /// <summary>
    /// Builds the 5x5 handcrafted wooden-toy diorama island featuring varied biomes,
    /// a winding turquoise river with 5 arched wooden bridges, rocky highlands with finite
    /// non-respawning stone deposits (16-30 per rocky zone), outlying coastal islets,
    /// animated sailboats, forest glades, meadows, and roaming toy deer.
    /// </summary>
    public class DioramaWorldBuilder : MonoBehaviour
    {
        public GameObject GroundObject { get; private set; }
        public readonly List<ResourceNode> ResourceNodes = new List<ResourceNode>();
        public readonly List<WildlifeAgent> Wildlife = new List<WildlifeAgent>();
        public readonly List<BridgeInfo> Bridges = new List<BridgeInfo>();

        // (x, z, radius, kind: 1=river, 2=cliff)
        public readonly List<Vector4> BlockedLandmarks = new List<Vector4>();
        public readonly Dictionary<Vector2Int, int> InitialStoneByZone = new Dictionary<Vector2Int, int>();

        private Transform _seaPlane;
        private Transform _shallowPlane;
        private readonly List<Transform> _sailboats = new List<Transform>();
        private readonly List<Vector3> _sailboatBasePos = new List<Vector3>();
        private readonly List<float> _sailboatPhases = new List<float>();
        private float _seaPhase;

        public void BuildWorld()
        {
            Random.InitState(20261128);

            var worldRoot = new GameObject("SunnyDioramaWorld").transform;
            worldRoot.SetParent(transform, false);

            // Playable meadow plateau (148m x 148m top face with BoxCollider for mouse raycasting)
            Material grassMat = Palette.GetLit("MeadowGrass", Palette.MeadowGrass, 0.12f, 0f, "grass");
            GroundObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GroundObject.name = "IslandMeadowGround";
            GroundObject.transform.SetParent(worldRoot, false);
            GroundObject.transform.position = new Vector3(0f, -0.50f, 0f);
            GroundObject.transform.localScale = new Vector3(GameConfig.IslandHalfExtent * 2f, 1.0f, GameConfig.IslandHalfExtent * 2f);
            GroundObject.GetComponent<Renderer>().sharedMaterial = grassMat;

            // Warm sandy beach apron, coastal coves & deep wooden tabletop diorama plinth
            Material sandMat = Palette.GetLit("SandCoast", Palette.SandCoast, 0.15f, 0f, "stone");
            ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "SandShelf", new Vector3(0f, -0.88f, 0f), new Vector3(158f, 0.65f, 158f), Vector3.zero, sandMat);

            Material rimWood = Palette.GetLit("DioramaBoxWood", Palette.TimberDark, 0.28f, 0f, "wood");
            ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "DioramaPlinth", new Vector3(0f, -3.6f, 0f), new Vector3(162f, 4.8f, 162f), Vector3.zero, rimWood);

            // Sparkling shallow coastal shelf + deep surrounding ocean
            Material shallowMat = Palette.GetLit("WaterShallow", Palette.WaterShallow, 0.72f, 0.05f);
            var shallow = ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "ShallowWater", new Vector3(0f, -1.08f, 0f), new Vector3(192f, 0.24f, 192f), Vector3.zero, shallowMat);
            _shallowPlane = shallow.transform;

            Material deepSeaMat = Palette.GetLit("WaterDeep", Palette.WaterDeep, 0.76f, 0.08f);
            var sea = ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "OceanWater", new Vector3(0f, -1.24f, 0f), new Vector3(480f, 0.25f, 480f), Vector3.zero, deepSeaMat);
            _seaPlane = sea.transform;

            BuildCoastalCovesAndIslets(worldRoot, sandMat);
            BuildRiverAndBridges(worldRoot);
            BuildBiomeReliefAndTrails(worldRoot);
            BuildFiniteStoneDeposits(worldRoot);
            BuildForestsAndDecor(worldRoot);
            BuildWildlife(worldRoot);
        }

        private void Update()
        {
            _seaPhase += Time.deltaTime;
            if (_seaPlane != null)
            {
                _seaPlane.position = new Vector3(0f, -1.25f + Mathf.Sin(_seaPhase * 1.1f) * 0.05f, 0f);
            }
            if (_shallowPlane != null)
            {
                _shallowPlane.position = new Vector3(0f, -1.08f + Mathf.Sin(_seaPhase * 1.45f) * 0.05f, 0f);
            }

            for (int i = 0; i < _sailboats.Count; i++)
            {
                Transform boat = _sailboats[i];
                if (boat == null) continue;
                float p = _seaPhase + _sailboatPhases[i];
                Vector3 basePos = _sailboatBasePos[i];
                Vector3 orbitOffset = new Vector3(Mathf.Sin(p * 0.22f) * 4.5f, Mathf.Sin(p * 2.1f) * 0.08f, Mathf.Cos(p * 0.18f) * 4.5f);
                boat.position = basePos + orbitOffset;
                boat.rotation = Quaternion.Euler(Mathf.Sin(p * 1.8f) * 3.5f, _sailboatPhases[i] * 50f + p * 8f, Mathf.Cos(p * 1.5f) * 2.5f);
            }
        }

        private static readonly Vector3 RiverPerp = new Vector3(0.70710678f, 0f, 0.70710678f);

        public float GetRiverSignedDistance(Vector3 pos)
        {
            float s = (pos.x - pos.z) * 0.5f;
            float u = (pos.x + pos.z) * 0.70710678f;
            float riverU = 7.4f + Mathf.Cos(s * 0.055f) * 2.4f;
            return u - riverU;
        }

        public bool IsOnBridge(Vector3 pos, out float deckY, out BridgeInfo bridgeOut)
        {
            for (int i = 0; i < Bridges.Count; i++)
            {
                BridgeInfo b = Bridges[i];
                Vector3 d = pos - b.Center;
                d.y = 0f;
                float along = Vector3.Dot(d, b.CrossDir);
                float side = Vector3.Dot(d, b.RiverDir);
                if (Mathf.Abs(along) <= b.HalfLength && Mathf.Abs(side) <= b.HalfWidth)
                {
                    float t = Mathf.Clamp01(1f - (along * along) / (b.HalfLength * b.HalfLength));
                    deckY = t * 0.72f;
                    bridgeOut = b;
                    return true;
                }
            }
            deckY = 0f;
            bridgeOut = default;
            return false;
        }

        public bool IsInRiverWater(Vector3 pos)
        {
            return Mathf.Abs(GetRiverSignedDistance(pos)) < 2.25f && !IsOnBridge(pos, out _, out _);
        }

        public Vector3 ClampOutOfRiverWater(Vector3 candidate, float preferredSideSign)
        {
            if (!IsInRiverWater(candidate)) return candidate;
            float signedDist = GetRiverSignedDistance(candidate);
            float safeSigned = preferredSideSign >= 0f ? 2.45f : -2.45f;
            candidate += RiverPerp * (safeSigned - signedDist);
            candidate.x = Mathf.Clamp(candidate.x, -GameConfig.PlayableHalfExtent, GameConfig.PlayableHalfExtent);
            candidate.z = Mathf.Clamp(candidate.z, -GameConfig.PlayableHalfExtent, GameConfig.PlayableHalfExtent);
            return candidate;
        }

        public BridgeInfo FindBestBridge(Vector3 fromPos, Vector3 toPos)
        {
            if (Bridges.Count == 0) return default;
            BridgeInfo best = Bridges[0];
            float bestScore = float.MaxValue;
            for (int i = 0; i < Bridges.Count; i++)
            {
                float score = Vector3.Distance(fromPos, Bridges[i].Center) + Vector3.Distance(Bridges[i].Center, toPos);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = Bridges[i];
                }
            }
            return best;
        }

        public bool IsBlockedByLandmark(Vector3 pos, float footprintRadius, out string reason)
        {
            reason = "";
            for (int i = 0; i < BlockedLandmarks.Count; i++)
            {
                Vector4 lm = BlockedLandmarks[i];
                float dx = pos.x - lm.x;
                float dz = pos.z - lm.y;
                float minDist = lm.z + footprintRadius;
                if (dx * dx + dz * dz < minDist * minDist)
                {
                    reason = lm.w > 1.5f ? "Blocked by rocky highland cliff!" : "Cannot build inside the river!";
                    return true;
                }
            }
            return false;
        }

        private void BuildCoastalCovesAndIslets(Transform parent, Material sandMat)
        {
            Material rockLight = Palette.GetLit("CoastRockLight", Palette.StoneLight, 0.2f, 0f, "stone");
            Material rockDark = Palette.GetLit("CoastRockDark", Palette.StoneDark, 0.18f, 0f, "stone");
            Material pineMat = Palette.GetLit("IsletPine", Palette.FoliageDeep, 0.22f, 0f);
            Material trunkMat = Palette.GetLit("IsletTrunk", Palette.BarkBrown, 0.18f, 0f, "wood");

            // Rounded sandbars and coastal rocks hugging the island edges
            Vector3[] coves =
            {
                new Vector3(-76f, -0.78f, -38f),
                new Vector3(-76f, -0.78f, 24f),
                new Vector3(76f, -0.78f, -26f),
                new Vector3(76f, -0.78f, 40f),
                new Vector3(-34f, -0.78f, 76f),
                new Vector3(36f, -0.78f, -76f)
            };
            for (int i = 0; i < coves.Length; i++)
            {
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, $"SandCove_{i}", coves[i], new Vector3(18f, 0.24f, 14f), new Vector3(0f, i * 28f, 0f), sandMat);
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cube, $"CoastBoulder_{i}", coves[i] + new Vector3(2.5f, 0.55f, 1.2f), new Vector3(2.8f, 1.4f, 2.4f), new Vector3(6f, i * 35f, -5f), i % 2 == 0 ? rockLight : rockDark);
            }

            // 1. Southwest Lighthouse Islet (rich coastal landmark)
            Vector3 lhPos = new Vector3(-96f, -0.65f, -84f);
            ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "LighthouseIsletSand", lhPos, new Vector3(17f, 0.7f, 16f), Vector3.zero, sandMat);
            ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "LighthouseRock", lhPos + new Vector3(0f, 0.75f, 0f), new Vector3(11f, 1.1f, 10.5f), Vector3.zero, rockDark);
            Material lhCream = Palette.GetLit("LighthouseCream", Palette.LighthouseCream, 0.35f, 0f);
            Material lhRed = Palette.GetLit("LighthouseRed", Palette.RoofTerracotta, 0.32f, 0f);
            Material lhGlow = Palette.GetLit("LighthouseGlow", Palette.WindowWarm, 0.6f, 0f, null, Palette.WindowWarm * 1.4f);
            ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "LH_Base", lhPos + new Vector3(0f, 2.5f, 0f), new Vector3(2.8f, 1.6f, 2.8f), Vector3.zero, lhCream);
            ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "LH_Stripe", lhPos + new Vector3(0f, 4.6f, 0f), new Vector3(2.4f, 0.95f, 2.4f), Vector3.zero, lhRed);
            ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "LH_Top", lhPos + new Vector3(0f, 6.2f, 0f), new Vector3(2.1f, 0.85f, 2.1f), Vector3.zero, lhCream);
            ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "LH_Lantern", lhPos + new Vector3(0f, 7.6f, 0f), new Vector3(1.55f, 0.65f, 1.55f), Vector3.zero, lhGlow);
            ToyBuildingFactory.AddPart(parent, PrimitiveType.Sphere, "LH_Dome", lhPos + new Vector3(0f, 8.35f, 0f), new Vector3(1.9f, 1.1f, 1.9f), Vector3.zero, lhRed);
            ToyBuildingFactory.AddPart(parent, PrimitiveType.Cube, "LH_Dock", lhPos + new Vector3(6.5f, 0.4f, 3.0f), new Vector3(5.0f, 0.35f, 2.2f), new Vector3(0f, 22f, 0f), trunkMat);

            // 2. Three additional scenic pine & rock islets in surrounding ocean
            Vector3[] islets =
            {
                new Vector3(95f, -0.7f, 88f),
                new Vector3(-92f, -0.7f, 86f),
                new Vector3(96f, -0.7f, -88f)
            };
            for (int i = 0; i < islets.Length; i++)
            {
                Vector3 ip = islets[i];
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, $"IsletBase_{i}", ip, new Vector3(15f, 0.65f, 13f), Vector3.zero, sandMat);
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, $"IsletKnoll_{i}", ip + new Vector3(0f, 0.6f, 0f), new Vector3(10f, 0.8f, 9f), Vector3.zero, Palette.GetLit("IsletGrass", Palette.MeadowAlt, 0.14f, 0f, "grass"));
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, $"IsletTrunk_{i}", ip + new Vector3(-1.2f, 1.6f, 0.8f), new Vector3(0.45f, 1.0f, 0.45f), Vector3.zero, trunkMat);
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Sphere, $"IsletCrown_{i}", ip + new Vector3(-1.2f, 3.0f, 0.8f), new Vector3(2.4f, 2.1f, 2.4f), Vector3.zero, pineMat);
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cube, $"IsletBoulder_{i}", ip + new Vector3(2.4f, 0.95f, -1.5f), new Vector3(2.6f, 1.5f, 2.2f), new Vector3(8f, 30f * i, 4f), rockLight);
            }

            // 3. Miniature animated toy sailboats cruising around the island
            Vector3[] boatSpots =
            {
                new Vector3(-90f, -0.92f, -10f),
                new Vector3(92f, -0.92f, 18f),
                new Vector3(12f, -0.92f, -94f)
            };
            Material hullMat = Palette.GetLit("SailHull", Palette.RoofCedar, 0.3f, 0f, "wood");
            Material sailMat = Palette.GetLit("SailWhite", Palette.SailWhite, 0.25f, 0f, "cloth");
            for (int i = 0; i < boatSpots.Length; i++)
            {
                var boat = new GameObject($"ToySailboat_{i}").transform;
                boat.SetParent(parent, false);
                boat.position = boatSpots[i];
                ToyBuildingFactory.AddPart(boat, PrimitiveType.Cube, "Hull", new Vector3(0f, 0.22f, 0f), new Vector3(1.5f, 0.55f, 3.6f), Vector3.zero, hullMat);
                ToyBuildingFactory.AddPart(boat, PrimitiveType.Cylinder, "Mast", new Vector3(0f, 1.65f, 0f), new Vector3(0.14f, 1.35f, 0.14f), Vector3.zero, trunkMat);
                ToyBuildingFactory.AddPart(boat, PrimitiveType.Cube, "MainSail", new Vector3(0f, 1.85f, 0.28f), new Vector3(0.10f, 1.85f, 1.55f), new Vector3(0f, 12f, 0f), sailMat);
                _sailboats.Add(boat);
                _sailboatBasePos.Add(boatSpots[i]);
                _sailboatPhases.Add(i * 2.1f);
            }
        }

        private void BuildRiverAndBridges(Transform parent)
        {
            var riverRoot = new GameObject("WindingRiver").transform;
            riverRoot.SetParent(parent, false);

            Material riverMat = Palette.GetLit("RiverWater", Palette.RiverTurquoise, 0.80f, 0.05f);
            Material foamMat = Palette.GetLit("RiverFoam", Palette.WaterFoam, 0.55f, 0f);
            Material bankMat = Palette.GetLit("RiverBankSand", Palette.SandCoast, 0.18f, 0f, "stone");
            Material reedMat = Palette.GetLit("RiverReed", Palette.FoliageDeep, 0.22f, 0f);
            Material plankMat = Palette.GetLit("BridgeWood", Palette.TimberLight, 0.24f, 0f, "wood");
            Material railMat = Palette.GetLit("BridgeRail", Palette.TimberDark, 0.26f, 0f, "wood");
            Material stoneMat = Palette.GetLit("BridgeStone", Palette.StoneDark, 0.22f, 0f, "stone");

            // Smooth river ribbon from NW coast to SE coast, gently offset so all 25 zone centers stay open
            Vector3 perp = new Vector3(0.7071f, 0f, 0.7071f);
            int segments = 88;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float s = Mathf.Lerp(-74f, 74f, t);
                float lat = 7.4f + Mathf.Cos(s * 0.055f) * 2.4f;
                Vector3 pos = new Vector3(s, 0f, -s) + perp * lat;

                float sNext = s + 1.5f;
                float latNext = 7.4f + Mathf.Cos(sNext * 0.055f) * 2.4f;
                Vector3 nextPos = new Vector3(sNext, 0f, -sNext) + perp * latNext;
                float yaw = Quaternion.LookRotation((nextPos - pos).normalized).eulerAngles.y;

                // Continuous sand bank ribbon + smooth turquoise stream + foam highlights
                ToyBuildingFactory.AddPart(riverRoot, PrimitiveType.Cube, $"Bank_{i}", pos + Vector3.up * 0.008f, new Vector3(5.6f, 0.036f, 3.2f), new Vector3(0f, yaw, 0f), bankMat);
                ToyBuildingFactory.AddPart(riverRoot, PrimitiveType.Cube, $"Stream_{i}", pos + Vector3.up * 0.034f, new Vector3(3.9f, 0.052f, 3.0f), new Vector3(0f, yaw, 0f), riverMat);

                if (i % 5 == 0)
                {
                    Vector3 foamOff = Quaternion.Euler(0f, yaw, 0f) * new Vector3((i % 2 == 0 ? 1.25f : -1.25f), 0.07f, 0f);
                    ToyBuildingFactory.AddPart(riverRoot, PrimitiveType.Cube, $"Foam_{i}", pos + foamOff, new Vector3(0.24f, 0.03f, 1.4f), new Vector3(0f, yaw, 0f), foamMat);
                }
                if (i % 7 == 2)
                {
                    Vector3 reedOff = Quaternion.Euler(0f, yaw, 0f) * new Vector3(2.35f, 0.35f, 0.4f);
                    ToyBuildingFactory.AddPart(riverRoot, PrimitiveType.Cylinder, $"Reed_{i}", pos + reedOff, new Vector3(0.10f, 0.42f, 0.10f), new Vector3(8f, yaw, 12f), reedMat);
                }

                if (i % 2 == 0 && Mathf.Abs(pos.x) <= GameConfig.PlayableHalfExtent && Mathf.Abs(pos.z) <= GameConfig.PlayableHalfExtent)
                {
                    BlockedLandmarks.Add(new Vector4(pos.x, pos.z, 2.5f, 1f));
                }
            }

            // 5 Handcrafted Wooden Arch Bridges spanning across the river
            Bridges.Clear();
            float[] bridgeS = { -52f, -26f, 0f, 26f, 52f };
            for (int b = 0; b < bridgeS.Length; b++)
            {
                float s = bridgeS[b];
                float lat = 7.4f + Mathf.Cos(s * 0.055f) * 2.4f;
                Vector3 center = new Vector3(s, 0f, -s) + perp * lat;
                float sNext = s + 1.5f;
                float latNext = 7.4f + Mathf.Cos(sNext * 0.055f) * 2.4f;
                Vector3 riverDir = (new Vector3(sNext, 0f, -sNext) + perp * latNext - center).normalized;
                Vector3 crossDir = Vector3.Cross(Vector3.up, riverDir).normalized;
                if (Vector3.Dot(crossDir, RiverPerp) < 0f) crossDir = -crossDir;
                float crossYaw = Quaternion.LookRotation(crossDir).eulerAngles.y;

                Bridges.Add(new BridgeInfo
                {
                    Center = center,
                    BlueBankEntry = center - crossDir * 4.2f,
                    RedBankEntry = center + crossDir * 4.2f,
                    CrossDir = crossDir,
                    RiverDir = riverDir,
                    HalfWidth = 1.65f,
                    HalfLength = 3.65f
                });

                var bridge = new GameObject($"WoodenBridge_{b}").transform;
                bridge.SetParent(riverRoot, false);
                bridge.position = center;
                bridge.rotation = Quaternion.Euler(0f, crossYaw, 0f);

                // Stone abutments at both banks
                ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, "AbutmentL", new Vector3(0f, 0.25f, -3.1f), new Vector3(3.1f, 0.55f, 0.9f), Vector3.zero, stoneMat);
                ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, "AbutmentR", new Vector3(0f, 0.25f, 3.1f), new Vector3(3.1f, 0.55f, 0.9f), Vector3.zero, stoneMat);

                // Arched plank deck across 7 slats
                for (int k = -3; k <= 3; k++)
                {
                    float z = k * 0.85f;
                    float arch = 0.24f + (1f - (k * k) / 10.5f) * 0.42f;
                    ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, $"Plank_{k}", new Vector3(0f, arch, z), new Vector3(2.85f, 0.16f, 0.72f), new Vector3(k * -4.5f, 0f, 0f), plankMat);
                }

                // Side posts & wooden handrails
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * 1.32f;
                    ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, $"Rail_{side}", new Vector3(x, 0.95f, 0f), new Vector3(0.14f, 0.14f, 5.8f), Vector3.zero, railMat);
                    for (int p = -2; p <= 2; p += 2)
                    {
                        ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cylinder, $"Post_{side}_{p}", new Vector3(x, 0.62f, p * 1.25f), new Vector3(0.16f, 0.42f, 0.16f), Vector3.zero, railMat);
                    }
                }
            }
        }

        private void BuildBiomeReliefAndTrails(Transform parent)
        {
            Material altGrass = Palette.GetLit("MeadowAlt", Palette.MeadowAlt, 0.12f, 0f, "grass");
            Material highGrass = Palette.GetLit("MeadowHigh", Palette.MeadowHighlight, 0.12f, 0f, "grass");
            Material highlandMat = Palette.GetLit("HighlandGrass", Palette.HighlandGrass, 0.12f, 0f, "grass");
            Material dirtMat = Palette.GetLit("DirtTrail", Palette.DirtTrail, 0.10f, 0f, "stone");
            Material clayMat = Palette.GetLit("ClayPath", Palette.ClayPath, 0.12f, 0f, "stone");
            Material cliffDark = Palette.GetLit("CliffDark", Palette.StoneDark, 0.18f, 0f, "stone");
            Material cliffLime = Palette.GetLit("CliffLime", Palette.LimestoneSlab, 0.20f, 0f, "stone");

            // Stepping-stone highway connecting Blue Hall -> (1,1) -> Center Bridge -> (3,3) -> Red Hall
            int pathSteps = 30;
            for (int i = 0; i <= pathSteps; i++)
            {
                float t = i / (float)pathSteps;
                Vector3 pt = Vector3.Lerp(GameConfig.BlueTownHallPos, GameConfig.RedTownHallPos, t);
                pt.x += Mathf.Sin(t * 7.5f) * 3.4f;
                pt.y = 0.015f;
                if (IsNearRiver(pt, 3.6f)) continue;
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, $"MainTrail_{i}", pt, new Vector3(3.1f, 0.03f, 2.4f), new Vector3(0f, i * 19f, 0f), i % 3 == 0 ? clayMat : dirtMat);
            }

            // Branch trails to adjacent early expansion zones
            Vector3[] branchTargets =
            {
                new Vector3(-26f, 0f, -52f), // (1,0)
                new Vector3(-52f, 0f, 0f),   // (0,2)
                new Vector3(26f, 0f, 52f),   // (3,4)
                new Vector3(52f, 0f, 0f)     // (4,2)
            };
            foreach (var target in branchTargets)
            {
                Vector3 start = Vector3.Distance(target, GameConfig.BlueTownHallPos) < Vector3.Distance(target, GameConfig.RedTownHallPos)
                    ? GameConfig.BlueTownHallPos
                    : GameConfig.RedTownHallPos;
                for (int s = 1; s <= 6; s++)
                {
                    Vector3 pt = Vector3.Lerp(start, target, s / 7f);
                    pt.y = 0.014f;
                    ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "BranchTrail", pt, new Vector3(2.2f, 0.025f, 1.9f), new Vector3(0f, s * 25f, 0f), dirtMat);
                }
            }

            // Rocky Highland biomes & stepped cliff mounds on all 9 stone-rich neutral zones
            Vector2Int[] rockyZones = GetRockyNeutralZones();
            for (int i = 0; i < rockyZones.Length; i++)
            {
                Vector2Int z = rockyZones[i];
                Vector3 c = ZoneCenter(z);
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, $"HighlandApron_{z.x}_{z.y}", c + Vector3.up * 0.028f, new Vector3(22.5f, 0.036f, 18.5f), new Vector3(0f, i * 37f, 0f), highlandMat);
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, $"LimestoneShelf_{z.x}_{z.y}", c + new Vector3(2f, 0.048f, -2f), new Vector3(11.5f, 0.032f, 8.8f), new Vector3(0f, i * 29f, 0f), cliffLime);

                // Stepped miniature rocky cliff mound tucked cleanly into a corner away from center and river
                Vector3[] cornerCandidates =
                {
                    c + new Vector3(8.5f, 0f, 8.5f),
                    c + new Vector3(-8.5f, 0f, -8.5f),
                    c + new Vector3(-8.5f, 0f, 8.5f),
                    c + new Vector3(8.5f, 0f, -8.5f)
                };
                Vector3 cliffPos = cornerCandidates[0];
                for (int k = 0; k < cornerCandidates.Length; k++)
                {
                    if (!IsNearRiver(cornerCandidates[k], 5.0f))
                    {
                        cliffPos = cornerCandidates[k];
                        break;
                    }
                }

                float scaleH = z == new Vector2Int(2, 2) ? 1.35f : 1.0f;
                var mound = new GameObject($"RockyCliff_{z.x}_{z.y}").transform;
                mound.SetParent(parent, false);
                mound.position = cliffPos;
                ToyBuildingFactory.AddPart(mound, PrimitiveType.Cylinder, "CliffTier1", new Vector3(0f, 0.45f * scaleH, 0f), new Vector3(6.6f, 0.9f * scaleH, 6.0f), new Vector3(0f, i * 31f, 0f), cliffDark);
                ToyBuildingFactory.AddPart(mound, PrimitiveType.Cylinder, "CliffTier2", new Vector3(-0.35f, 1.35f * scaleH, 0.25f), new Vector3(4.6f, 0.85f * scaleH, 4.3f), new Vector3(0f, i * 19f, 0f), cliffLime);
                ToyBuildingFactory.AddPart(mound, PrimitiveType.Cube, "CliffPeak", new Vector3(0.25f, 2.25f * scaleH, -0.15f), new Vector3(2.4f, 1.3f * scaleH, 2.1f), new Vector3(4f, 22f, -3f), cliffDark);
                BlockedLandmarks.Add(new Vector4(cliffPos.x, cliffPos.z, 3.8f, 2f));
            }

            // Lush grass knolls & colorful wildflower patches across meadows
            for (int i = 0; i < 42; i++)
            {
                Vector3 pos = new Vector3(Random.Range(-61f, 61f), 0.02f, Random.Range(-61f, 61f));
                if (Vector3.Distance(pos, GameConfig.BlueTownHallPos) < 9f || Vector3.Distance(pos, GameConfig.RedTownHallPos) < 9f) continue;
                if (IsNearRiver(pos, 3.8f)) continue;

                float r = Random.Range(4.2f, 8.8f);
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, $"GrassKnoll_{i}", pos, new Vector3(r, 0.05f, r), Vector3.zero, i % 3 == 0 ? highGrass : altGrass);

                if (i % 2 == 0)
                {
                    AddFlowerCluster(parent, pos + new Vector3(Random.Range(-1.8f, 1.8f), 0.04f, Random.Range(-1.8f, 1.8f)));
                }
            }
        }

        private void AddFlowerCluster(Transform parent, Vector3 pos)
        {
            Material stemMat = Palette.GetLit("Stem", Palette.FoliageDeep, 0.2f, 0f);
            Material pink = Palette.GetLit("FlowerPink", Palette.FlowerPink, 0.2f, 0f);
            Material yellow = Palette.GetLit("FlowerYellow", Palette.FlowerYellow, 0.2f, 0f);
            Material lavender = Palette.GetLit("FlowerLavender", Palette.FlowerLavender, 0.2f, 0f);
            for (int f = 0; f < 5; f++)
            {
                Vector3 off = new Vector3(Random.Range(-1.0f, 1.0f), 0f, Random.Range(-1.0f, 1.0f));
                Material bloom = f % 3 == 0 ? pink : (f % 3 == 1 ? yellow : lavender);
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "Stem", pos + off + Vector3.up * 0.08f, new Vector3(0.04f, 0.09f, 0.04f), Vector3.zero, stemMat);
                ToyBuildingFactory.AddPart(parent, PrimitiveType.Sphere, "Bloom", pos + off + Vector3.up * 0.19f, Vector3.one * 0.17f, Vector3.zero, bloom);
            }
        }

        private static Vector2Int[] GetRockyNeutralZones() => new[]
        {
            new Vector2Int(1, 0),
            new Vector2Int(3, 4),
            new Vector2Int(0, 2),
            new Vector2Int(4, 2),
            new Vector2Int(2, 1),
            new Vector2Int(2, 3),
            new Vector2Int(2, 2),
            new Vector2Int(0, 4),
            new Vector2Int(4, 0)
        };

        private void BuildFiniteStoneDeposits(Transform parent)
        {
            var stoneRoot = new GameObject("FiniteStoneDeposits").transform;
            stoneRoot.SetParent(parent, false);

            // Deterministic per-zone finite stone budgets (20-30 in stone zones, 0 everywhere else, NEVER respawns)
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(0, 0), new[] { 8, 8, 8 });       // Blue Heartland: 24
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(4, 4), new[] { 8, 8, 8 });       // Red Heartland: 24
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(1, 0), new[] { 7, 7, 6 });       // West Foothills: 20
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(3, 4), new[] { 7, 7, 6 });       // North Ridge: 20
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(0, 2), new[] { 8, 8, 8 });       // Emerald Crag: 24
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(4, 2), new[] { 8, 8, 8 });       // East Quarries: 24
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(2, 1), new[] { 8, 7, 7 });       // South Highs: 22
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(2, 3), new[] { 8, 7, 7 });       // North Highs: 22
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(2, 2), new[] { 8, 8, 7, 7 });    // Heartstone Peak: 30
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(0, 4), new[] { 7, 7, 7, 7 });    // NW Granite Peak: 28
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(4, 0), new[] { 7, 7, 7, 7 });    // SE Granite Peak: 28
        }

        private void PlaceZoneStoneBudget(Transform parent, Vector2Int zone, int[] nodeAmounts)
        {
            Vector3 center = ZoneCenter(zone);
            int total = 0;
            for (int i = 0; i < nodeAmounts.Length; i++) total += nodeAmounts[i];
            InitialStoneByZone[zone] = total;

            Vector3[] candidateOffsets =
            {
                new Vector3(6.8f, 0f, -5.2f),
                new Vector3(-6.8f, 0f, 6.2f),
                new Vector3(-7.4f, 0f, -6.4f),
                new Vector3(6.4f, 0f, 6.4f),
                new Vector3(0f, 0f, 8.8f),
                new Vector3(8.6f, 0f, 0f),
                new Vector3(-8.6f, 0f, 0f),
                new Vector3(0f, 0f, -8.8f)
            };

            int placed = 0;
            for (int k = 0; k < candidateOffsets.Length && placed < nodeAmounts.Length; k++)
            {
                Vector3 pos = center + candidateOffsets[(k + zone.x * 2 + zone.y * 3) % candidateOffsets.Length];
                if (!IsSpotClearForNode(pos, 3.6f)) continue;
                SpawnStone(parent, pos, nodeAmounts[placed]);
                placed++;
            }
        }

        private void BuildForestsAndDecor(Transform parent)
        {
            var nodesRoot = new GameObject("ForestResources").transform;
            nodesRoot.SetParent(parent, false);

            // Guarantee starter forests cleanly inside both Heartland zones (-52,-52) and (+52,+52)
            Vector3[] starterTrees =
            {
                GameConfig.BlueTownHallPos + new Vector3(-8.5f, 0f, 4.5f),
                GameConfig.BlueTownHallPos + new Vector3(-9.0f, 0f, -3.5f),
                GameConfig.BlueTownHallPos + new Vector3(-3.5f, 0f, 8.5f),
                GameConfig.BlueTownHallPos + new Vector3(5.5f, 0f, -8.5f),
                GameConfig.BlueTownHallPos + new Vector3(-8.0f, 0f, -8.5f),
                GameConfig.BlueTownHallPos + new Vector3(8.5f, 0f, 3.0f),
                GameConfig.RedTownHallPos + new Vector3(8.5f, 0f, -4.5f),
                GameConfig.RedTownHallPos + new Vector3(9.0f, 0f, 3.5f),
                GameConfig.RedTownHallPos + new Vector3(3.5f, 0f, -8.5f),
                GameConfig.RedTownHallPos + new Vector3(-5.5f, 0f, 8.5f),
                GameConfig.RedTownHallPos + new Vector3(8.0f, 0f, 8.5f),
                GameConfig.RedTownHallPos + new Vector3(-8.5f, 0f, -3.0f)
            };
            foreach (Vector3 pos in starterTrees)
            {
                if (IsSpotClearForNode(pos, 2.8f)) SpawnTree(nodesRoot, pos);
            }

            // Organic forest groves across all 25 zones (~105 scenic trees with occasional autumn oaks)
            int attempts = 0;
            int groves = 0;
            while (groves < 22 && attempts < 140)
            {
                attempts++;
                Vector3 groveCenter = new Vector3(Random.Range(-61f, 61f), 0f, Random.Range(-61f, 61f));
                if (!IsSpotClearForNode(groveCenter, 4.5f)) continue;

                int count = Random.Range(4, 7);
                for (int c = 0; c < count; c++)
                {
                    Vector2 off = Random.insideUnitCircle * Random.Range(2.5f, 6.8f);
                    Vector3 candidate = groveCenter + new Vector3(off.x, 0f, off.y);
                    if (Mathf.Abs(candidate.x) > GameConfig.PlayableHalfExtent - 2f || Mathf.Abs(candidate.z) > GameConfig.PlayableHalfExtent - 2f) continue;
                    if (!IsSpotClearForNode(candidate, 3.1f)) continue;
                    SpawnTree(nodesRoot, candidate);
                }
                groves++;
            }

            // Scatter scenic berry bushes, fallen logs & red-cap toy mushrooms for rich detail
            Material bushMat = Palette.GetLit("BerryBush", Palette.BushGreen, 0.22f, 0f);
            Material capMat = Palette.GetLit("MushCap", Palette.MushroomRed, 0.3f, 0f);
            Material stalkMat = Palette.GetLit("MushStalk", Palette.PlasterCream, 0.2f, 0f);
            Material hayMat = Palette.GetLit("HayBale", Palette.StrawGold, 0.16f, 0f, "wood");
            Material logMat = Palette.GetLit("FallenLog", Palette.BarkBrown, 0.20f, 0f, "wood");

            int decorCount = 0;
            attempts = 0;
            while (decorCount < 38 && attempts < 200)
            {
                attempts++;
                Vector3 p = new Vector3(Random.Range(-62f, 62f), 0f, Random.Range(-62f, 62f));
                if (!IsSpotClearForNode(p, 2.4f)) continue;

                int kind = decorCount % 4;
                if (kind == 0)
                {
                    ToyBuildingFactory.AddPart(parent, PrimitiveType.Sphere, "ToyBush", p + Vector3.up * 0.36f, new Vector3(0.95f, 0.72f, 0.90f), Vector3.zero, bushMat);
                }
                else if (kind == 1)
                {
                    ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "MushroomStalk", p + Vector3.up * 0.14f, new Vector3(0.14f, 0.15f, 0.14f), Vector3.zero, stalkMat);
                    ToyBuildingFactory.AddPart(parent, PrimitiveType.Sphere, "MushroomCap", p + Vector3.up * 0.30f, new Vector3(0.36f, 0.22f, 0.36f), Vector3.zero, capMat);
                }
                else if (kind == 2)
                {
                    ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "HayBale", p + Vector3.up * 0.28f, new Vector3(0.62f, 0.44f, 0.62f), new Vector3(90f, decorCount * 35f, 0f), hayMat);
                }
                else
                {
                    ToyBuildingFactory.AddPart(parent, PrimitiveType.Cylinder, "MossLog", p + Vector3.up * 0.18f, new Vector3(0.28f, 0.75f, 0.28f), new Vector3(90f, decorCount * 42f, 0f), logMat);
                }
                decorCount++;
            }
        }

        private bool IsNearRiver(Vector3 pos, float clearance)
        {
            for (int i = 0; i < BlockedLandmarks.Count; i++)
            {
                Vector4 lm = BlockedLandmarks[i];
                if (lm.w > 1.5f) continue;
                float dx = pos.x - lm.x;
                float dz = pos.z - lm.y;
                float r = lm.z + clearance;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        private bool IsSpotClearForNode(Vector3 pos, float minSpacing)
        {
            if (Vector3.Distance(pos, GameConfig.BlueTownHallPos) < 7.8f) return false;
            if (Vector3.Distance(pos, GameConfig.RedTownHallPos) < 7.8f) return false;
            if (IsBlockedByLandmark(pos, 1.8f, out _)) return false;

            // Keep exact zone centers clear so Defense Towers and Houses snap neatly
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector3 zc = ZoneCenter(new Vector2Int(gx, gz));
                    if (Vector3.Distance(pos, zc) < 3.4f) return false;
                }
            }

            for (int i = 0; i < ResourceNodes.Count; i++)
            {
                if (Vector3.Distance(pos, ResourceNodes[i].transform.position) < minSpacing) return false;
            }
            return true;
        }

        private static Vector3 ZoneCenter(Vector2Int zone)
        {
            float cx = GameConfig.ZoneOrigin + (zone.x + 0.5f) * GameConfig.ZoneSize;
            float cz = GameConfig.ZoneOrigin + (zone.y + 0.5f) * GameConfig.ZoneSize;
            return new Vector3(cx, 0f, cz);
        }

        private void SpawnTree(Transform parent, Vector3 pos)
        {
            var go = new GameObject("TreeNode");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var node = go.AddComponent<ResourceNode>();
            bool isPine = Random.value > 0.42f;
            bool isAutumn = !isPine && Random.value > 0.68f;
            node.InitializeTree(isPine, Random.Range(0.90f, 1.24f), isAutumn);
            ResourceNodes.Add(node);
        }

        private void SpawnStone(Transform parent, Vector3 pos, int stoneAmount)
        {
            var go = new GameObject("StoneOutcrop");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var node = go.AddComponent<ResourceNode>();
            node.InitializeStone(stoneAmount, Random.Range(0.94f, 1.15f));
            ResourceNodes.Add(node);
        }

        private void BuildWildlife(Transform parent)
        {
            var deerRoot = new GameObject("Wildlife").transform;
            deerRoot.SetParent(parent, false);

            Vector3[] glades =
            {
                new Vector3(-57f, 0f, -46f), // Blue Heartland Zone (0,0) starter deer #1
                new Vector3(-46f, 0f, -58f), // Blue Heartland Zone (0,0) starter deer #2
                new Vector3(57f, 0f, 46f),   // Red Heartland Zone (4,4) starter deer #1
                new Vector3(46f, 0f, 58f),   // Red Heartland Zone (4,4) starter deer #2
                new Vector3(-52f, 0f, -26f), // Zone (0,1)
                new Vector3(-26f, 0f, -52f), // Zone (1,0)
                new Vector3(-52f, 0f, 2f),   // Zone (0,2)
                new Vector3(-2f, 0f, -52f),  // Zone (2,0)
                new Vector3(-52f, 0f, 28f),  // Zone (0,3)
                new Vector3(28f, 0f, -52f),  // Zone (3,0)
                new Vector3(-24f, 0f, -24f), // Zone (1,1)
                new Vector3(-26f, 0f, 2f),   // Zone (1,2)
                new Vector3(2f, 0f, -26f),   // Zone (2,1)
                new Vector3(-3f, 0f, -4f),   // Center Zone (2,2)
                new Vector3(26f, 0f, 2f),    // Zone (3,2)
                new Vector3(2f, 0f, 26f),    // Zone (2,3)
                new Vector3(24f, 0f, 28f),   // Zone (3,3)
                new Vector3(52f, 0f, -24f),  // Zone (4,1)
                new Vector3(52f, 0f, 24f),   // Zone (4,3)
                new Vector3(28f, 0f, 52f),   // Zone (3,4)
                new Vector3(-26f, 0f, 52f),  // Zone (1,4)
                new Vector3(52f, 0f, -2f)    // Zone (4,2)
            };

            for (int i = 0; i < glades.Length; i++)
            {
                var go = new GameObject($"ToyDeer_{i}");
                go.transform.SetParent(deerRoot, false);
                var deer = go.AddComponent<WildlifeAgent>();
                deer.Initialize(glades[i], this);
                Wildlife.Add(deer);
            }
        }
    }
}
