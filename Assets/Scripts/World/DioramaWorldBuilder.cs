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

        private Transform _oceanSurfaceTransform;
        private Transform _oceanShimmerTransform;
        private Transform _coastalFoamTransform;
        private Material _riverSurfaceMat;
        private Material _riverShimmerMat;
        private Material _oceanSurfaceMat;
        private Material _oceanShimmerMat;
        private Material _coastalFoamMat;
        private readonly List<Transform> _sailboats = new List<Transform>();
        private readonly List<Vector3> _sailboatBasePos = new List<Vector3>();
        private readonly List<float> _sailboatPhases = new List<float>();
        private readonly List<Vector3> _roadSamples = new List<Vector3>();
        private float _seaPhase;

        public void BuildWorld()
        {
            Random.InitState(20261128);

            var worldRoot = new GameObject("SunnyDioramaWorld").transform;
            worldRoot.SetParent(transform, false);

            // Playable meadow plateau (148m x 148m top face with BoxCollider for mouse raycasting)
            Material grassMat = Palette.GetLit("MeadowGrass", Palette.MeadowGrass, 0.12f, 0f, "grass", null, new Vector2(28f, 28f));
            GroundObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GroundObject.name = "IslandMeadowGround";
            GroundObject.transform.SetParent(worldRoot, false);
            GroundObject.transform.position = new Vector3(0f, -0.50f, 0f);
            GroundObject.transform.localScale = new Vector3(GameConfig.IslandHalfExtent * 2f, 1.0f, GameConfig.IslandHalfExtent * 2f);
            GroundObject.GetComponent<Renderer>().sharedMaterial = grassMat;

            // Warm sandy beach apron, submerged shallow sandy shoal & deep seabed beneath translucent ocean
            Material sandMat = Palette.GetLit("SandCoast", Palette.SandCoast, 0.15f, 0f, "gravel", null, new Vector2(22f, 22f));
            ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "SandShelf", new Vector3(0f, -0.88f, 0f), new Vector3(158f, 0.65f, 158f), Vector3.zero, sandMat);
            ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "ShallowShoal", new Vector3(0f, -1.32f, 0f), new Vector3(178f, 0.18f, 178f), Vector3.zero, sandMat);

            Material seabedMat = Palette.GetLit("OceanSeabed", Palette.OceanDeepRich, 0.10f, 0f);
            ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "OceanSeabed", new Vector3(0f, -1.72f, 0f), new Vector3(480f, 0.25f, 480f), Vector3.zero, seabedMat);

            Material rimWood = Palette.GetLit("DioramaBoxWood", Palette.TimberDark, 0.28f, 0f, "wood");
            ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "DioramaPlinth", new Vector3(0f, -3.6f, 0f), new Vector3(162f, 4.8f, 162f), Vector3.zero, rimWood);

            // Layered animated translucent ocean surface + caustic shimmer + coastal surf foam
            _oceanSurfaceMat = Palette.GetTransparent("OceanSurface", new Color(0.14f, 0.58f, 0.78f, 0.80f), 0.92f, "water_surface", null, 0);
            Mesh oceanMesh = ToyTerrainMeshFactory.CreateWaterPlaneMesh(480f, 480f, 32, 32, 28f);
            _oceanSurfaceTransform = ToyTerrainMeshFactory.CreateMeshObject(worldRoot, "OceanSurface", oceanMesh, new Vector3(0f, -1.04f, 0f), Quaternion.identity, _oceanSurfaceMat).transform;

            _oceanShimmerMat = Palette.GetTransparent("OceanShimmer", new Color(0.70f, 0.94f, 1.0f, 0.24f), 0.95f, "water_surface", null, 1);
            Mesh shimmerMesh = ToyTerrainMeshFactory.CreateWaterPlaneMesh(480f, 480f, 20, 20, 19f);
            _oceanShimmerTransform = ToyTerrainMeshFactory.CreateMeshObject(worldRoot, "OceanShimmer", shimmerMesh, new Vector3(0f, -0.99f, 0f), Quaternion.identity, _oceanShimmerMat).transform;

            _coastalFoamMat = Palette.GetTransparent("CoastalFoam", new Color(0.96f, 0.99f, 1.0f, 0.65f), 0.45f, "water_foam", null, 2);
            Mesh foamMesh = ToyTerrainMeshFactory.CreateCoastalFoamMesh(80.3f, 2.8f, 0.02f, 32);
            _coastalFoamTransform = ToyTerrainMeshFactory.CreateMeshObject(worldRoot, "CoastalFoam", foamMesh, new Vector3(0f, -0.97f, 0f), Quaternion.identity, _coastalFoamMat).transform;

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
            float swell = Mathf.Sin(_seaPhase * 1.15f) * 0.035f;
            if (_oceanSurfaceTransform != null)
            {
                _oceanSurfaceTransform.position = new Vector3(0f, -1.04f + swell, 0f);
            }
            if (_oceanShimmerTransform != null)
            {
                _oceanShimmerTransform.position = new Vector3(0f, -0.99f + swell * 1.1f, 0f);
            }
            if (_coastalFoamTransform != null)
            {
                float breath = 1f + Mathf.Sin(_seaPhase * 1.35f) * 0.003f;
                _coastalFoamTransform.localScale = new Vector3(breath, 1f, breath);
                _coastalFoamTransform.position = new Vector3(0f, -0.97f + swell * 0.9f, 0f);
            }

            if (_riverSurfaceMat != null)
            {
                _riverSurfaceMat.SetTextureOffset("_BaseMap", new Vector2(0f, -_seaPhase * 0.24f));
            }
            if (_riverShimmerMat != null)
            {
                _riverShimmerMat.SetTextureOffset("_BaseMap", new Vector2(Mathf.Sin(_seaPhase * 0.45f) * 0.05f, -_seaPhase * 0.36f));
            }
            if (_oceanSurfaceMat != null)
            {
                _oceanSurfaceMat.SetTextureOffset("_BaseMap", new Vector2(_seaPhase * 0.032f, _seaPhase * 0.020f));
            }
            if (_oceanShimmerMat != null)
            {
                _oceanShimmerMat.SetTextureOffset("_BaseMap", new Vector2(-_seaPhase * 0.024f, _seaPhase * 0.038f));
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
            Material rockLight = Palette.GetLit("CoastRockLight", Palette.GraniteLight, 0.2f, 0f, "rock");
            Material rockDark = Palette.GetLit("CoastRockDark", Palette.GraniteDark, 0.18f, 0f, "rock");
            Material trunkMat = Palette.GetLit("IsletTrunk", Palette.BarkBrown, 0.18f, 0f, "wood");
            Material patchSandMat = Palette.GetLit("CoveSand", Palette.SandCoast, 0.15f, 0f, "gravel", null, new Vector2(3f, 3f));

            // Organic sculpted sandbars and craggy coastal rocks hugging the island edges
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
                Mesh coveMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(500 + i, 9.2f, 7.2f, 0.22f, -0.22f, 20);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"SandCove_{i}", coveMesh, coves[i], Quaternion.Euler(0f, i * 28f, 0f), patchSandMat);

                Mesh boulderMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(520 + i, 1.55f, 1.25f, 1.35f, 0.24f, 0.32f);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"CoastBoulder_{i}", boulderMesh, coves[i] + new Vector3(2.4f, 0.10f, 1.1f), Quaternion.Euler(0f, i * 37f, 0f), i % 2 == 0 ? rockLight : rockDark);
            }

            // 1. Southwest Lighthouse Islet (sculpted crag & sandbar)
            Vector3 lhPos = new Vector3(-96f, -0.65f, -84f);
            Mesh lhSandMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(540, 9.2f, 8.6f, 0.56f, -0.35f, 24);
            ToyTerrainMeshFactory.CreateMeshObject(parent, "LighthouseIsletSand", lhSandMesh, lhPos, Quaternion.identity, patchSandMat);
            Mesh lhRockMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(541, 5.2f, 1.85f, 4.9f, 0.22f, 0.28f);
            ToyTerrainMeshFactory.CreateMeshObject(parent, "LighthouseRock", lhRockMesh, lhPos + new Vector3(0f, 0.05f, 0f), Quaternion.Euler(0f, 22f, 0f), rockDark);
            for (int r = 0; r < 3; r++)
            {
                float a = r * 2.1f + 0.5f;
                Mesh spur = ToyTerrainMeshFactory.CreateFacetedRockMesh(550 + r, 1.8f, 1.15f, 1.6f, 0.25f, 0.34f);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"LighthouseSpur_{r}", spur, lhPos + new Vector3(Mathf.Cos(a) * 4.4f, 0.05f, Mathf.Sin(a) * 4.2f), Quaternion.Euler(0f, r * 48f, 0f), rockLight);
            }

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
            Material pineDeep = Palette.GetLit("IsletPineDeep", Palette.PineDeep, 0.20f, 0f, "needles");
            Material pineMid = Palette.GetLit("IsletPineMid", Palette.PineMid, 0.22f, 0f, "needles");
            Material isletBark = Palette.GetLit("IsletBark", Palette.BarkDeep, 0.16f, 0f, "bark");
            Material isletGrassMat = Palette.GetLit("IsletGrass", Palette.MeadowAlt, 0.14f, 0f, "grass", null, new Vector2(2f, 2f));
            Material foamMat = _coastalFoamMat != null ? _coastalFoamMat : Palette.GetTransparent("IsletFoam", new Color(0.96f, 0.99f, 1.0f, 0.6f), 0.45f, "water_foam", null, 2);

            Mesh lhFoam = ToyTerrainMeshFactory.CreateHollowRingMesh(7.6f, 9.8f, 0f, 32);
            ToyTerrainMeshFactory.CreateMeshObject(parent, "LighthouseSurfFoam", lhFoam, new Vector3(lhPos.x, -0.96f, lhPos.z), Quaternion.identity, foamMat);

            for (int i = 0; i < islets.Length; i++)
            {
                Vector3 ip = islets[i];
                Mesh baseMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(560 + i, 7.8f, 6.8f, 0.45f, -0.35f, 22);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"IsletBase_{i}", baseMesh, ip, Quaternion.Euler(0f, i * 42f, 0f), patchSandMat);

                Mesh knollMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(570 + i, 5.2f, 4.6f, 0.68f, -0.15f, 20);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"IsletKnoll_{i}", knollMesh, ip + new Vector3(0f, 0.25f, 0f), Quaternion.Euler(0f, i * 31f, 0f), isletGrassMat);

                Mesh isoFoam = ToyTerrainMeshFactory.CreateHollowRingMesh(6.2f, 8.4f, 0f, 28);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"IsletSurfFoam_{i}", isoFoam, new Vector3(ip.x, -0.96f, ip.z), Quaternion.Euler(0f, i * 42f, 0f), foamMat);

                // Sculpted coastal pine duo per islet
                Vector3 pBase = ip + new Vector3(-1.3f, 0.65f, 0.9f);
                Mesh trA = ToyTerrainMeshFactory.CreateTaperedTrunkMesh(590 + i, 0.20f, 0.05f, 2.75f, 8, 5, 0.10f, 1.55f);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"IsletPineTrunkA_{i}", trA, pBase, Quaternion.identity, isletBark);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"IsletPineBoughA0_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(591 + i, 1.32f, 1.0f, 9, 0.24f), pBase + Vector3.up * 0.95f, Quaternion.Euler(0f, i * 45f, 0f), pineDeep);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"IsletPineBoughA1_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(592 + i, 1.02f, 0.90f, 8, 0.20f), pBase + Vector3.up * 1.62f, Quaternion.Euler(0f, i * 85f, 0f), pineMid);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"IsletPineBoughA2_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(593 + i, 0.64f, 0.88f, 7, 0.14f), pBase + Vector3.up * 2.24f, Quaternion.Euler(0f, i * 25f, 0f), pineMid);

                Vector3 pBase2 = ip + new Vector3(0.4f, 0.60f, 1.9f);
                Mesh trB = ToyTerrainMeshFactory.CreateTaperedTrunkMesh(595 + i, 0.15f, 0.04f, 2.0f, 7, 4, 0.08f, 1.45f);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"IsletPineTrunkB_{i}", trB, pBase2, Quaternion.identity, isletBark);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"IsletPineBoughB0_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(596 + i, 0.96f, 0.80f, 8, 0.20f), pBase2 + Vector3.up * 0.72f, Quaternion.Euler(0f, i * 60f, 0f), pineDeep);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"IsletPineBoughB1_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(597 + i, 0.60f, 0.78f, 7, 0.15f), pBase2 + Vector3.up * 1.28f, Quaternion.Euler(0f, i * 15f, 0f), pineMid);

                Mesh iBoulder = ToyTerrainMeshFactory.CreateFacetedRockMesh(580 + i, 1.45f, 1.35f, 1.25f, 0.24f, 0.33f);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"IsletBoulder_{i}", iBoulder, ip + new Vector3(2.4f, 0.55f, -1.5f), Quaternion.Euler(0f, 30f * i, 0f), rockLight);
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

            Material riverBedMat = Palette.GetLit("RiverBed", Palette.PureWhitePreserve, 0.14f, 0f, "riverbed");
            _riverSurfaceMat = Palette.GetTransparent("RiverSurface", new Color(0.22f, 0.74f, 0.86f, 0.78f), 0.90f, "river_surface", null, 0);
            _riverShimmerMat = Palette.GetTransparent("RiverShimmer", new Color(0.78f, 0.97f, 1.0f, 0.24f), 0.94f, "water_surface", null, 1);
            Material reedMat = Palette.GetLit("RiverReed", Palette.ReedGreen, 0.20f, 0f, "foliage");
            Material cattailMat = Palette.GetLit("RiverCattail", Palette.CattailBrown, 0.16f, 0f, "bark");
            Material wetRockMat = Palette.GetLit("RiverPebble", Palette.GraniteDark, 0.35f, 0f, "rock");
            Material plankMat = Palette.GetLit("BridgeWood", Palette.TimberLight, 0.24f, 0f, "wood");
            Material railMat = Palette.GetLit("BridgeRail", Palette.TimberDark, 0.26f, 0f, "wood");
            Material stoneMat = Palette.GetLit("BridgeStone", Palette.GraniteDark, 0.20f, 0f, "stone", null, new Vector2(1.4f, 1.0f));
            Material stoneCapMat = Palette.GetLit("BridgeStoneCap", Palette.GraniteLight, 0.22f, 0f, "stone", null, new Vector2(1.4f, 1.0f));

            // Sample continuous centerline from NW coast to SE coast, gently offset so all 25 zone centers stay open
            Vector3 perp = new Vector3(0.7071f, 0f, 0.7071f);
            int segments = 96;
            Vector3[] riverPoints = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float s = Mathf.Lerp(-76f, 76f, t);
                float lat = 7.4f + Mathf.Cos(s * 0.055f) * 2.4f;
                Vector3 pos = new Vector3(s, 0f, -s) + perp * lat;
                riverPoints[i] = pos;

                if (i % 2 == 0 && Mathf.Abs(pos.x) <= GameConfig.PlayableHalfExtent && Mathf.Abs(pos.z) <= GameConfig.PlayableHalfExtent)
                {
                    BlockedLandmarks.Add(new Vector4(pos.x, pos.z, 2.5f, 1f));
                }
            }

            // 1. Continuous sandy banks & stony river channel bed (opaque)
            Mesh bedMesh = ToyTerrainMeshFactory.CreateRiverChannelMesh(riverPoints, 3.30f, 2.55f, 1.85f, 0.026f, -0.045f);
            ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverBed", bedMesh, Vector3.zero, Quaternion.identity, riverBedMat);

            // 2. Translucent animated flowing river water & specular caustic shimmer overlay
            Mesh surfaceMesh = ToyTerrainMeshFactory.CreateRiverWaterMesh(riverPoints, 2.26f, 0.048f, 0.014f, 0.20f);
            ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverSurface", surfaceMesh, Vector3.zero, Quaternion.identity, _riverSurfaceMat);

            Mesh shimmerMesh = ToyTerrainMeshFactory.CreateRiverWaterMesh(riverPoints, 1.92f, 0.056f, 0.020f, 0.15f);
            ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverShimmer", shimmerMesh, Vector3.zero, Quaternion.identity, _riverShimmerMat);

            // 5 Handcrafted Wooden Arch Bridges spanning across the river (compute exact Bridges before shore props)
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

                // Dressed stone masonry abutments, capstones, wing-walls, corner bollards & bank boulders
                for (int end = -1; end <= 1; end += 2)
                {
                    float zEnd = end * 3.12f;
                    string tag = end < 0 ? "L" : "R";
                    ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, $"Abutment{tag}", new Vector3(0f, 0.24f, zEnd), new Vector3(3.30f, 0.56f, 0.96f), Vector3.zero, stoneMat);
                    ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, $"AbutmentCap{tag}", new Vector3(0f, 0.53f, zEnd), new Vector3(3.48f, 0.12f, 1.10f), Vector3.zero, stoneCapMat);
                    ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, $"ApproachRamp{tag}", new Vector3(0f, 0.10f, zEnd + end * 0.45f), new Vector3(2.85f, 0.20f, 0.56f), Vector3.zero, stoneCapMat);

                    for (int side = -1; side <= 1; side += 2)
                    {
                        float xSide = side * 1.62f;
                        ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, $"WingWall_{tag}_{side}", new Vector3(xSide + side * 0.34f, 0.22f, zEnd + end * 0.48f), new Vector3(0.44f, 0.46f, 1.10f), new Vector3(0f, end * side * 28f, 0f), stoneMat);
                        ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, $"Bollard_{tag}_{side}", new Vector3(side * 1.48f, 0.72f, zEnd + end * 0.22f), new Vector3(0.32f, 0.46f, 0.32f), Vector3.zero, stoneCapMat);
                        ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, $"BollardCap_{tag}_{side}", new Vector3(side * 1.48f, 0.98f, zEnd + end * 0.22f), new Vector3(0.38f, 0.10f, 0.38f), Vector3.zero, stoneMat);
                    }
                }
                ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, "ArchHaunchL", new Vector3(0f, 0.14f, -1.75f), new Vector3(2.65f, 0.38f, 0.52f), Vector3.zero, stoneMat);
                ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, "ArchHaunchR", new Vector3(0f, 0.14f, 1.75f), new Vector3(2.65f, 0.38f, 0.52f), Vector3.zero, stoneMat);

                Mesh bRockA = ToyTerrainMeshFactory.CreateFacetedRockMesh(600 + b * 2, 0.52f, 0.38f, 0.46f, 0.25f, 0.32f);
                Mesh bRockB = ToyTerrainMeshFactory.CreateFacetedRockMesh(601 + b * 2, 0.44f, 0.32f, 0.42f, 0.25f, 0.32f);
                ToyTerrainMeshFactory.CreateMeshObject(bridge, "BankRockA", bRockA, new Vector3(2.25f, 0f, -2.55f), Quaternion.Euler(0f, 35f * b, 0f), stoneMat);
                ToyTerrainMeshFactory.CreateMeshObject(bridge, "BankRockB", bRockB, new Vector3(-2.15f, 0f, 2.45f), Quaternion.Euler(0f, -40f * b, 0f), stoneCapMat);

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

            // 3. Natural riverbank reed tufts, cattails & wet stream stones (kept clear of all bridges)
            for (int i = 4; i < segments - 4; i += 4)
            {
                Vector3 c = riverPoints[i];
                bool nearBridge = false;
                for (int b = 0; b < Bridges.Count; b++)
                {
                    if (Vector3.Distance(c, Bridges[b].Center) < 5.6f) { nearBridge = true; break; }
                }
                if (nearBridge) continue;

                Vector3 tan = (riverPoints[i + 1] - riverPoints[i - 1]).normalized;
                Vector3 sideVec = new Vector3(tan.z, 0f, -tan.x);
                float sideSign = (i % 8 == 0) ? 1f : -1f;
                Vector3 bankSpot = c + sideVec * (sideSign * 2.42f);

                Mesh reedMesh = ToyTerrainMeshFactory.CreateReedClumpMesh(820 + i, 0.34f, 0.78f, 7);
                ToyTerrainMeshFactory.CreateMeshObject(riverRoot, $"ReedClump_{i}", reedMesh, bankSpot, Quaternion.Euler(0f, i * 47f, 0f), reedMat);
                if (i % 8 == 4)
                {
                    ToyBuildingFactory.AddPart(riverRoot, PrimitiveType.Capsule, $"Cattail_{i}", bankSpot + new Vector3(0.12f, 0.68f, -0.08f), new Vector3(0.08f, 0.14f, 0.08f), new Vector3(8f, i * 22f, -6f), cattailMat);
                }
                if (i % 12 == 0)
                {
                    Mesh wetStone = ToyTerrainMeshFactory.CreateFacetedRockMesh(840 + i, 0.34f, 0.22f, 0.30f, 0.28f, 0.30f);
                    ToyTerrainMeshFactory.CreateMeshObject(riverRoot, $"RiverStone_{i}", wetStone, c - sideVec * (sideSign * 2.08f), Quaternion.Euler(0f, i * 33f, 0f), wetRockMat);
                }
            }
        }

        private void BuildBiomeReliefAndTrails(Transform parent)
        {
            Material altGrass = Palette.GetLit("MeadowAlt", Palette.MeadowAlt, 0.12f, 0f, "grass", null, new Vector2(2.4f, 2.4f));
            Material highGrass = Palette.GetLit("MeadowHigh", Palette.MeadowHighlight, 0.12f, 0f, "grass", null, new Vector2(2.4f, 2.4f));
            Material highlandMat = Palette.GetLit("HighlandGrass", Palette.HighlandGrass, 0.12f, 0f, "grass", null, new Vector2(3.5f, 3.5f));
            Material cobbleRoadMat = Palette.GetLit("RoadCobble", Palette.RoadCobble, 0.16f, 0f, "road_cobble");
            Material dirtRoadMat = Palette.GetLit("RoadDirt", Palette.RoadDirt, 0.12f, 0f, "road_dirt");
            Material cobblePadMat = Palette.GetLit("TownPlazaCobble", Palette.RoadCobble, 0.16f, 0f, "stone", null, new Vector2(2.4f, 2.4f));
            Material cliffDark = Palette.GetLit("CliffDark", Palette.GraniteDark, 0.18f, 0f, "rock");
            Material cliffMid = Palette.GetLit("CliffMid", Palette.GraniteMid, 0.20f, 0f, "rock");
            Material cliffSand = Palette.GetLit("CliffSandstone", Palette.SandstoneWarm, 0.20f, 0f, "rock");
            Material cliffMoss = Palette.GetLit("CliffMoss", Palette.GraniteMoss, 0.16f, 0f, "rock");
            Material signWood = Palette.GetLit("SignpostWood", Palette.TimberDark, 0.24f, 0f, "wood");
            Material signBoard = Palette.GetLit("SignpostBoard", Palette.TimberLight, 0.26f, 0f, "wood");

            // Continuous Spline-Extruded Road Network (zero stepping-stone cylinders)
            var roadRoot = new GameObject("RoadNetwork").transform;
            roadRoot.SetParent(parent, false);

            BridgeInfo westBridge = Bridges[1];
            BridgeInfo centerBridge = Bridges[2];
            BridgeInfo eastBridge = Bridges[3];

            // Main cobblestone King's Highway linking Blue & Red Heartlands via the Central Arch Bridge
            _roadSamples.Clear();
            Vector3[] kingsWest =
            {
                new Vector3(-52f, 0f, -55.2f),
                new Vector3(-38f, 0f, -42f),
                new Vector3(-22f, 0f, -28f),
                new Vector3(-10f, 0f, -14f),
                centerBridge.Center - centerBridge.CrossDir * 6.0f,
                centerBridge.Center - centerBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_KingsHighway_West", kingsWest, 2.45f, 0.056f, 0.55f, cobbleRoadMat);

            Vector3[] kingsEast =
            {
                centerBridge.Center + centerBridge.CrossDir * 2.95f,
                centerBridge.Center + centerBridge.CrossDir * 6.0f,
                new Vector3(16f, 0f, 15f),
                new Vector3(29f, 0f, 23f),
                new Vector3(40f, 0f, 38f),
                new Vector3(52f, 0f, 48.8f)
            };
            CreateRoadRibbon(roadRoot, "Road_KingsHighway_East", kingsEast, 2.45f, 0.056f, 0.55f, cobbleRoadMat);

            // Country dirt frontier & quarry cart tracks feeding outlying bridges
            Vector3[] blueQuarry =
            {
                new Vector3(-52f, 0f, -55.2f),
                new Vector3(-38f, 0f, -55.5f),
                new Vector3(-22f, 0f, -54.0f),
                new Vector3(-9f, 0f, -42f),
                new Vector3(5f, 0f, -30f),
                eastBridge.Center - eastBridge.CrossDir * 6.0f,
                eastBridge.Center - eastBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_BlueQuarry", blueQuarry, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            Vector3[] blueForest =
            {
                new Vector3(-52f, 0f, -55.2f),
                new Vector3(-56f, 0f, -40f),
                new Vector3(-55.5f, 0f, -24f),
                new Vector3(-55.5f, 0f, -2f),
                new Vector3(-42f, 0f, 16f),
                westBridge.Center - westBridge.CrossDir * 6.0f,
                westBridge.Center - westBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_BlueForest", blueForest, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            Vector3[] redQuarry =
            {
                new Vector3(52f, 0f, 48.8f),
                new Vector3(38f, 0f, 54.5f),
                new Vector3(22f, 0f, 54.0f),
                new Vector3(9f, 0f, 43f),
                new Vector3(-4f, 0f, 34f),
                westBridge.Center + westBridge.CrossDir * 6.0f,
                westBridge.Center + westBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_RedQuarry", redQuarry, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            Vector3[] redForest =
            {
                new Vector3(52f, 0f, 48.8f),
                new Vector3(56f, 0f, 38f),
                new Vector3(55.5f, 0f, 24f),
                new Vector3(55.5f, 0f, -1f),
                new Vector3(42f, 0f, -13f),
                eastBridge.Center + eastBridge.CrossDir * 6.0f,
                eastBridge.Center + eastBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_RedForest", redForest, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            // Organic cobblestone plazas under Blue & Red Town Hall approaches
            Mesh bluePlaza = ToyTerrainMeshFactory.CreateOrganicPatchMesh(310, 4.6f, 3.8f, 0.046f, -0.02f, 20);
            ToyTerrainMeshFactory.CreateMeshObject(roadRoot, "BlueTownPlaza", bluePlaza, GameConfig.BlueTownHallPos + new Vector3(0f, 0f, -1.6f), Quaternion.identity, cobblePadMat);
            Mesh redPlaza = ToyTerrainMeshFactory.CreateOrganicPatchMesh(311, 4.6f, 3.8f, 0.046f, -0.02f, 20);
            ToyTerrainMeshFactory.CreateMeshObject(roadRoot, "RedTownPlaza", redPlaza, GameConfig.RedTownHallPos + new Vector3(0f, 0f, -1.6f), Quaternion.identity, cobblePadMat);

            // Handcrafted roadside milestones & wooden signposts
            AddRoadSignpost(roadRoot, new Vector3(-20.5f, 0f, -30.2f), 38f, signWood, signBoard, cliffMid);
            AddRoadSignpost(roadRoot, new Vector3(31.0f, 0f, 21.2f), -142f, signWood, signBoard, cliffMid);
            Vector3[] milestones =
            {
                new Vector3(-36.5f, 0f, -43.5f),
                new Vector3(0.5f, 0f, 1.2f),
                new Vector3(38.5f, 0f, 39.5f),
                new Vector3(-22f, 0f, -55.8f),
                new Vector3(22f, 0f, 55.8f)
            };
            for (int m = 0; m < milestones.Length; m++)
            {
                Mesh stonePost = ToyTerrainMeshFactory.CreateFacetedRockMesh(320 + m, 0.22f, 0.56f, 0.20f, 0.22f, 0.25f);
                ToyTerrainMeshFactory.CreateMeshObject(roadRoot, $"RoadMilestone_{m}", stonePost, milestones[m], Quaternion.Euler(0f, m * 42f, 0f), m % 2 == 0 ? cliffMid : cliffSand);
            }

            // Sculpted organic Rocky Highland plateaus & craggy multi-peak granite cliffs on all 9 stone-rich neutral zones
            Vector2Int[] rockyZones = GetRockyNeutralZones();
            for (int i = 0; i < rockyZones.Length; i++)
            {
                Vector2Int z = rockyZones[i];
                Vector3 c = ZoneCenter(z);
                int zSeed = 100 + z.x * 13 + z.y * 29;

                Mesh apronMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(zSeed, 11.4f, 9.6f, 0.024f, -0.025f, 24);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"HighlandApron_{z.x}_{z.y}", apronMesh, c, Quaternion.Euler(0f, i * 37f, 0f), highlandMat);

                Mesh shelfMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(zSeed + 7, 5.8f, 4.6f, 0.042f, -0.022f, 20);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"LimestoneShelf_{z.x}_{z.y}", shelfMesh, c + new Vector3(2f, 0f, -2f), Quaternion.Euler(0f, i * 29f, 0f), cliffSand);

                // Craggy rocky cliff formation tucked cleanly into a corner away from zone center and river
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

                float scaleH = z == new Vector2Int(2, 2) ? 1.32f : 1.0f;
                var mound = new GameObject($"RockyCliff_{z.x}_{z.y}").transform;
                mound.SetParent(parent, false);
                mound.position = cliffPos;

                Mesh mainPeak = ToyTerrainMeshFactory.CreateFacetedRockMesh(zSeed + 1, 2.35f, 2.95f * scaleH, 2.05f, 0.22f, 0.34f);
                ToyTerrainMeshFactory.CreateMeshObject(mound, "CliffPeakMain", mainPeak, Vector3.zero, Quaternion.Euler(0f, i * 31f, 0f), cliffDark);

                Mesh shoulderW = ToyTerrainMeshFactory.CreateFacetedRockMesh(zSeed + 2, 1.75f, 2.05f * scaleH, 1.55f, 0.24f, 0.32f);
                ToyTerrainMeshFactory.CreateMeshObject(mound, "CliffShoulderW", shoulderW, new Vector3(-1.35f, 0f, 0.55f), Quaternion.Euler(4f, i * 53f, -5f), cliffMid);

                Mesh shoulderE = ToyTerrainMeshFactory.CreateFacetedRockMesh(zSeed + 3, 1.60f, 1.75f * scaleH, 1.48f, 0.24f, 0.30f);
                ToyTerrainMeshFactory.CreateMeshObject(mound, "CliffShoulderE", shoulderE, new Vector3(1.28f, 0f, -0.62f), Quaternion.Euler(-4f, i * 19f, 6f), cliffSand);

                Mesh buttressN = ToyTerrainMeshFactory.CreateFacetedRockMesh(zSeed + 4, 1.40f, 1.22f * scaleH, 1.32f, 0.26f, 0.33f);
                ToyTerrainMeshFactory.CreateMeshObject(mound, "CliffMossButtress", buttressN, new Vector3(-0.35f, 0f, -1.45f), Quaternion.Euler(0f, 72f + i * 17f, 0f), cliffMoss);

                for (int sc = 0; sc < 5; sc++)
                {
                    float ang = (sc / 5f) * Mathf.PI * 2f + i * 0.4f;
                    float dist = 2.15f + (sc % 2) * 0.55f;
                    Mesh scree = ToyTerrainMeshFactory.CreateFacetedRockMesh(zSeed + 20 + sc, 0.58f, 0.44f, 0.50f, 0.26f, 0.34f);
                    ToyTerrainMeshFactory.CreateMeshObject(
                        mound,
                        $"TalusBoulder_{sc}",
                        scree,
                        new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist),
                        Quaternion.Euler(0f, sc * 64f, 0f),
                        sc % 2 == 0 ? cliffMid : cliffDark);
                }

                BlockedLandmarks.Add(new Vector4(cliffPos.x, cliffPos.z, 3.8f, 2f));
            }

            // Organic undulating meadow patches & wildflower clusters (no circular polka-dot pads)
            for (int i = 0; i < 42; i++)
            {
                Vector3 pos = new Vector3(Random.Range(-61f, 61f), 0f, Random.Range(-61f, 61f));
                if (Vector3.Distance(pos, GameConfig.BlueTownHallPos) < 9f || Vector3.Distance(pos, GameConfig.RedTownHallPos) < 9f) continue;
                if (IsNearRiver(pos, 3.8f)) continue;

                float r = Random.Range(2.4f, 4.8f);
                Mesh knollMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(700 + i, r, r * 0.84f, 0.022f, -0.02f, 18);
                ToyTerrainMeshFactory.CreateMeshObject(parent, $"GrassKnoll_{i}", knollMesh, pos, Quaternion.Euler(0f, i * 29f, 0f), i % 3 == 0 ? highGrass : altGrass);

                if (i % 2 == 0)
                {
                    AddFlowerCluster(parent, pos + new Vector3(Random.Range(-1.8f, 1.8f), 0.02f, Random.Range(-1.8f, 1.8f)));
                }
            }
        }

        private void CreateRoadRibbon(Transform roadRoot, string name, Vector3[] waypoints, float width, float crown, float verge, Material mat)
        {
            Mesh mesh = ToyTerrainMeshFactory.CreateRoadRibbonMesh(waypoints, width, crown, verge, 7);
            ToyTerrainMeshFactory.CreateMeshObject(roadRoot, name, mesh, Vector3.zero, Quaternion.identity, mat);
            Vector3[] verts = mesh.vertices;
            for (int i = 2; i < verts.Length; i += 5)
            {
                _roadSamples.Add(verts[i]);
            }
        }

        private bool IsNearRoad(Vector3 pos, float clearance)
        {
            float rSq = clearance * clearance;
            for (int i = 0; i < _roadSamples.Count; i++)
            {
                float dx = pos.x - _roadSamples[i].x;
                float dz = pos.z - _roadSamples[i].z;
                if (dx * dx + dz * dz < rSq) return true;
            }
            return false;
        }

        private static void AddRoadSignpost(Transform parent, Vector3 pos, float yaw, Material postMat, Material boardMat, Material baseRockMat)
        {
            var root = new GameObject("RoadSignpost").transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            Mesh rockMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(390, 0.34f, 0.24f, 0.30f, 0.25f, 0.30f);
            ToyTerrainMeshFactory.CreateMeshObject(root, "SignBaseRock", rockMesh, Vector3.zero, Quaternion.identity, baseRockMat);
            ToyBuildingFactory.AddPart(root, PrimitiveType.Cylinder, "Post", new Vector3(0f, 0.72f, 0f), new Vector3(0.11f, 0.68f, 0.11f), Vector3.zero, postMat);
            ToyBuildingFactory.AddPart(root, PrimitiveType.Cube, "ArmA", new Vector3(0.24f, 1.24f, 0f), new Vector3(0.58f, 0.14f, 0.06f), new Vector3(0f, 12f, 0f), boardMat);
            ToyBuildingFactory.AddPart(root, PrimitiveType.Cube, "ArmB", new Vector3(-0.20f, 1.02f, 0f), new Vector3(0.50f, 0.14f, 0.06f), new Vector3(0f, -24f, 0f), boardMat);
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
                    if (!IsSpotClearForNode(candidate, 3.1f) || IsNearRoad(candidate, 2.35f)) continue;
                    SpawnTree(nodesRoot, candidate);
                }
                groves++;
            }

            // Scatter scenic sculpted berry shrubs, fallen logs & red-cap toy mushrooms for rich detail
            Material bushMat = Palette.GetLit("BerryBush", Palette.BushGreen, 0.22f, 0f, "foliage");
            Material bushDeepMat = Palette.GetLit("BerryBushDeep", Palette.OakDeep, 0.20f, 0f, "foliage");
            Material capMat = Palette.GetLit("MushCap", Palette.MushroomRed, 0.3f, 0f);
            Material stalkMat = Palette.GetLit("MushStalk", Palette.PlasterCream, 0.2f, 0f);
            Material hayMat = Palette.GetLit("HayBale", Palette.StrawGold, 0.16f, 0f, "wood");
            Material logMat = Palette.GetLit("FallenLog", Palette.BarkBrown, 0.20f, 0f, "bark");

            int decorCount = 0;
            attempts = 0;
            while (decorCount < 38 && attempts < 200)
            {
                attempts++;
                Vector3 p = new Vector3(Random.Range(-62f, 62f), 0f, Random.Range(-62f, 62f));
                if (!IsSpotClearForNode(p, 2.4f) || IsNearRoad(p, 2.2f)) continue;

                int kind = decorCount % 4;
                if (kind == 0)
                {
                    var shrub = new GameObject("BerryShrub").transform;
                    shrub.SetParent(parent, false);
                    shrub.position = p;
                    shrub.rotation = Quaternion.Euler(0f, decorCount * 47f, 0f);
                    ToyTerrainMeshFactory.CreateMeshObject(shrub, "ShrubA", ToyTerrainMeshFactory.CreateCanopyClusterMesh(900 + decorCount, 0.48f, 0.38f, 0.46f, 0.26f), Vector3.up * 0.24f, Quaternion.identity, bushMat);
                    ToyTerrainMeshFactory.CreateMeshObject(shrub, "ShrubB", ToyTerrainMeshFactory.CreateCanopyClusterMesh(950 + decorCount, 0.34f, 0.28f, 0.34f, 0.26f), new Vector3(0.28f, 0.18f, 0.18f), Quaternion.Euler(0f, 60f, 0f), bushDeepMat);
                    ToyBuildingFactory.AddPart(shrub, PrimitiveType.Sphere, "Berry0", new Vector3(0.18f, 0.44f, -0.24f), Vector3.one * 0.09f, Vector3.zero, capMat);
                    ToyBuildingFactory.AddPart(shrub, PrimitiveType.Sphere, "Berry1", new Vector3(-0.22f, 0.36f, 0.20f), Vector3.one * 0.08f, Vector3.zero, capMat);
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
