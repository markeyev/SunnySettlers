using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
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
        public int CurrentSeed { get; private set; }
        public Vector2Int BlueInnerRockyZone { get; private set; }
        public Vector2Int RedInnerRockyZone { get; private set; }
        public readonly List<ResourceNode> ResourceNodes = new List<ResourceNode>();
        public readonly List<WildlifeAgent> Wildlife = new List<WildlifeAgent>();
        public readonly List<FishShoalNode> FishShoals = new List<FishShoalNode>();
        public readonly List<FertileFieldNode> FertileFields = new List<FertileFieldNode>();
        public readonly List<BridgeInfo> Bridges = new List<BridgeInfo>();

        // (x, z, radius, kind: 1=river, 2=cliff, 3=fertile_field)
        public readonly List<Vector4> BlockedLandmarks = new List<Vector4>();
        public readonly Dictionary<Vector2Int, int> InitialStoneByZone = new Dictionary<Vector2Int, int>();

        private static int _lastSeed;
        private Transform _worldRoot;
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
        private readonly List<Vector3> _riverSamples = new List<Vector3>();
        private readonly List<Vector2Int> _rockyNeutralZones = new List<Vector2Int>();
        private float _seaPhase;
        private GameConfig.MapResourceBudget _budget;

        // Procedural river & layout parameters per seed
        private float _riverSideSign = 1f;
        private float _riverBaseLat = 8.4f;
        private float _riverAmp1 = 2.0f;
        private float _riverFreq1 = 0.055f;
        private float _riverPhase1;
        private float _riverAmp2 = 0.65f;
        private float _riverFreq2 = 0.11f;
        private float _riverPhase2;

        public void BuildWorld(int? overrideSeed = null)
        {
            ClearWorldState();

            int seed;
            if (overrideSeed.HasValue)
            {
                seed = Mathf.Max(1, Mathf.Abs(overrideSeed.Value));
            }
            else
            {
                seed = Mathf.Abs(System.Guid.NewGuid().GetHashCode());
                if (seed == 0 || seed == _lastSeed) seed = ((_lastSeed + 104729) & 0x7FFFFFFF) | 1;
            }
            CurrentSeed = seed;
            _lastSeed = seed;
            Random.InitState(CurrentSeed);

            // Procedural river curve & mirrored biome selections
            _riverSideSign = Random.value < 0.5f ? 1f : -1f;
            _riverBaseLat = Random.Range(7.5f, 9.6f);
            _riverAmp1 = Random.Range(1.4f, 2.4f);
            _riverFreq1 = Random.Range(0.046f, 0.066f);
            _riverPhase1 = Random.Range(0f, Mathf.PI * 2f);
            _riverAmp2 = Random.Range(0.35f, 0.95f);
            _riverFreq2 = Random.Range(0.095f, 0.125f);
            _riverPhase2 = Random.Range(0f, Mathf.PI * 2f);

            _budget = GameConfig.ComputeMapResourceBudget();
            SelectProceduralRockyZones();

            var worldRoot = new GameObject("SunnyDioramaWorld").transform;
            worldRoot.SetParent(transform, false);
            _worldRoot = worldRoot;

            // Playable meadow plateau (148m x 148m top face with BoxCollider for mouse raycasting)
            Material grassMat = Palette.GetLit("MeadowGrass", Palette.MeadowGrass, 0.10f, 0f, "grass", null, new Vector2(30f, 30f));
            GroundObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GroundObject.name = "IslandMeadowGround";
            GroundObject.transform.SetParent(worldRoot, false);
            GroundObject.transform.position = new Vector3(0f, -0.50f, 0f);
            GroundObject.transform.localScale = new Vector3(GameConfig.IslandHalfExtent * 2f, 1.0f, GameConfig.IslandHalfExtent * 2f);
            Renderer groundRen = GroundObject.GetComponent<Renderer>();
            groundRen.sharedMaterial = grassMat;
            groundRen.shadowCastingMode = ShadowCastingMode.Off;

            // Warm sandy beach apron, submerged shallow sandy shoal & deep seabed beneath translucent ocean
            var islandStatic = new GameObject("IslandPlinthStatic").transform;
            islandStatic.SetParent(worldRoot, false);
            Material sandMat = Palette.GetLit("SandCoast", Palette.SandCoast, 0.15f, 0f, "gravel", null, new Vector2(22f, 22f));
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(islandStatic, PrimitiveType.Cube, "SandShelf", new Vector3(0f, -0.88f, 0f), new Vector3(158f, 0.65f, 158f), Vector3.zero, sandMat), ShadowCastingMode.Off, true);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(islandStatic, PrimitiveType.Cube, "ShallowShoal", new Vector3(0f, -1.32f, 0f), new Vector3(178f, 0.18f, 178f), Vector3.zero, sandMat), ShadowCastingMode.Off, false);

            Material seabedMat = Palette.GetLit("OceanSeabed", Palette.OceanDeepRich, 0.10f, 0f);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "OceanSeabed", new Vector3(0f, -1.72f, 0f), new Vector3(480f, 0.25f, 480f), Vector3.zero, seabedMat), ShadowCastingMode.Off, false);

            Material rimWood = Palette.GetLit("DioramaBoxWood", Palette.TimberDark, 0.28f, 0f, "wood");
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "DioramaPlinth", new Vector3(0f, -3.6f, 0f), new Vector3(162f, 4.8f, 162f), Vector3.zero, rimWood), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.CombineStaticHierarchy(islandStatic);

            // Layered animated translucent ocean surface + caustic shimmer + coastal surf foam
            _oceanSurfaceMat = Palette.GetTransparent("OceanSurface", new Color(0.12f, 0.48f, 0.62f, 0.84f), 0.92f, "water_surface", null, 0);
            Mesh oceanMesh = ToyTerrainMeshFactory.CreateWaterPlaneMesh(480f, 480f, 32, 32, 28f);
            _oceanSurfaceTransform = ToyTerrainMeshFactory.CreateMeshObject(worldRoot, "OceanSurface", oceanMesh, new Vector3(0f, -1.04f, 0f), Quaternion.identity, _oceanSurfaceMat).transform;
            ProceduralMeshCombiner.SetShadowMode(_oceanSurfaceTransform.gameObject, ShadowCastingMode.Off, false);

            _oceanShimmerMat = Palette.GetTransparent("OceanShimmer", new Color(0.68f, 0.90f, 0.94f, 0.22f), 0.95f, "water_surface", null, 1);
            Mesh shimmerMesh = ToyTerrainMeshFactory.CreateWaterPlaneMesh(480f, 480f, 20, 20, 19f);
            _oceanShimmerTransform = ToyTerrainMeshFactory.CreateMeshObject(worldRoot, "OceanShimmer", shimmerMesh, new Vector3(0f, -0.99f, 0f), Quaternion.identity, _oceanShimmerMat).transform;
            ProceduralMeshCombiner.SetShadowMode(_oceanShimmerTransform.gameObject, ShadowCastingMode.Off, false);

            _coastalFoamMat = Palette.GetTransparent("CoastalFoam", new Color(0.96f, 0.99f, 1.0f, 0.62f), 0.45f, "water_foam", null, 2);
            Mesh foamMesh = ToyTerrainMeshFactory.CreateCoastalFoamMesh(80.3f, 2.8f, 0.02f, 32);
            _coastalFoamTransform = ToyTerrainMeshFactory.CreateMeshObject(worldRoot, "CoastalFoam", foamMesh, new Vector3(0f, -0.97f, 0f), Quaternion.identity, _coastalFoamMat).transform;
            ProceduralMeshCombiner.SetShadowMode(_coastalFoamTransform.gameObject, ShadowCastingMode.Off, false);

            BuildCoastalCovesAndIslets(worldRoot, sandMat);
            BuildRiverAndBridges(worldRoot);
            BuildBiomeReliefAndTrails(worldRoot);
            BuildFiniteStoneDeposits(worldRoot);
            BuildFishShoals(worldRoot);
            BuildFertileFields(worldRoot);
            BuildForestsAndDecor(worldRoot);
            BuildGrassField(worldRoot);
            BuildWildlife(worldRoot);
        }

        private void ClearWorldState()
        {
            if (_worldRoot != null)
            {
                _worldRoot.name = "OldDioramaWorld";
                if (Application.isPlaying)
                {
                    _worldRoot.SetParent(null, false);
                    Destroy(_worldRoot.gameObject);
                }
                else
                {
                    DestroyImmediate(_worldRoot.gameObject);
                }
                _worldRoot = null;
            }
            GroundObject = null;
            ResourceNodes.Clear();
            Wildlife.Clear();
            FishShoals.Clear();
            FertileFields.Clear();
            Bridges.Clear();
            BlockedLandmarks.Clear();
            InitialStoneByZone.Clear();
            _sailboats.Clear();
            _sailboatBasePos.Clear();
            _sailboatPhases.Clear();
            _roadSamples.Clear();
            _riverSamples.Clear();
            _rockyNeutralZones.Clear();
        }

        private void SelectProceduralRockyZones()
        {
            _rockyNeutralZones.Clear();
            // Resource scarcity: only 2 mirrored neutral pairs + Center Peak (7 rocky zones total incl. Heartlands)
            Vector2Int[] flankOptions = { new Vector2Int(1, 1), new Vector2Int(0, 2), new Vector2Int(2, 0), new Vector2Int(1, 0), new Vector2Int(0, 1) };
            Vector2Int[] frontierOptions = { new Vector2Int(2, 1), new Vector2Int(1, 2), new Vector2Int(0, 3), new Vector2Int(3, 0) };

            Vector2Int flank = flankOptions[Random.Range(0, flankOptions.Length)];
            Vector2Int frontier = frontierOptions[Random.Range(0, frontierOptions.Length)];

            BlueInnerRockyZone = flank;
            RedInnerRockyZone = MirrorZone(flank);

            _rockyNeutralZones.Add(flank);
            _rockyNeutralZones.Add(MirrorZone(flank));
            _rockyNeutralZones.Add(frontier);
            _rockyNeutralZones.Add(MirrorZone(frontier));
            _rockyNeutralZones.Add(new Vector2Int(2, 2));
        }

        private static Vector2Int MirrorZone(Vector2Int z) => new Vector2Int(GameConfig.ZoneGridCount - 1 - z.x, GameConfig.ZoneGridCount - 1 - z.y);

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

        private float SampleRiverLat(float s)
        {
            float raw = _riverBaseLat
                + Mathf.Cos(s * _riverFreq1 + _riverPhase1) * _riverAmp1
                + Mathf.Sin(s * _riverFreq2 + _riverPhase2) * _riverAmp2;
            return Mathf.Clamp(raw, 6.0f, 12.2f) * _riverSideSign;
        }

        public float GetRiverSignedDistance(Vector3 pos)
        {
            float s = (pos.x - pos.z) * 0.5f;
            float u = (pos.x + pos.z) * 0.70710678f;
            float riverU = SampleRiverLat(s);
            return u - riverU;
        }

        private Vector3 KeepOnSideOfRiver(Vector3 candidate, float sideSign, float bankMargin)
        {
            float signed = GetRiverSignedDistance(candidate);
            if (sideSign < 0f && signed > -bankMargin)
            {
                candidate -= RiverPerp * (signed + bankMargin);
            }
            else if (sideSign > 0f && signed < bankMargin)
            {
                candidate += RiverPerp * (bankMargin - signed);
            }
            candidate.x = Mathf.Clamp(candidate.x, -GameConfig.PlayableHalfExtent + 2f, GameConfig.PlayableHalfExtent - 2f);
            candidate.z = Mathf.Clamp(candidate.z, -GameConfig.PlayableHalfExtent + 2f, GameConfig.PlayableHalfExtent - 2f);
            return candidate;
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
                    reason = lm.w > 2.5f
                        ? "Keep fertile crop field clear!"
                        : (lm.w > 1.5f ? "Blocked by rocky highland cliff!" : "Cannot build inside the river!");
                    return true;
                }
            }
            return false;
        }

        public static Vector2Int WorldToZoneCoord(Vector3 pos)
        {
            int gx = Mathf.Clamp(Mathf.FloorToInt((pos.x - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
            int gz = Mathf.Clamp(Mathf.FloorToInt((pos.z - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
            return new Vector2Int(gx, gz);
        }

        public bool HasRiverInZone(Vector2Int zone)
        {
            Vector3 center = ZoneCenter(zone);
            float bound = GameConfig.ZoneSize * 0.5f + 1.8f;
            for (int i = 0; i < _riverSamples.Count; i++)
            {
                Vector3 p = _riverSamples[i];
                if (Mathf.Abs(p.x - center.x) <= bound && Mathf.Abs(p.z - center.z) <= bound)
                {
                    return true;
                }
            }
            return false;
        }

        public bool HasBridgeInZone(Vector2Int zone)
        {
            for (int i = 0; i < Bridges.Count; i++)
            {
                if (WorldToZoneCoord(Bridges[i].Center) == zone) return true;
            }
            return false;
        }

        public int CountFishShoalsInZone(Vector2Int zone)
        {
            int count = 0;
            for (int i = 0; i < FishShoals.Count; i++)
            {
                if (FishShoals[i] != null && FishShoals[i].ZoneCoord == zone) count++;
            }
            return count;
        }

        public FishShoalNode GetFishShoalInZone(Vector2Int zone)
        {
            for (int i = 0; i < FishShoals.Count; i++)
            {
                if (FishShoals[i] != null && FishShoals[i].ZoneCoord == zone) return FishShoals[i];
            }
            return null;
        }

        public int CountFertileFieldsInZone(Vector2Int zone)
        {
            int count = 0;
            for (int i = 0; i < FertileFields.Count; i++)
            {
                if (FertileFields[i] != null && FertileFields[i].ZoneCoord == zone) count++;
            }
            return count;
        }

        public FertileFieldNode GetFertileFieldInZone(Vector2Int zone)
        {
            for (int i = 0; i < FertileFields.Count; i++)
            {
                if (FertileFields[i] != null && FertileFields[i].ZoneCoord == zone) return FertileFields[i];
            }
            return null;
        }

        public Vector3 FindNearestRiverPoint(Vector3 pos)
        {
            if (_riverSamples.Count == 0) return Vector3.zero;
            Vector3 best = _riverSamples[0];
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _riverSamples.Count; i++)
            {
                Vector3 p = _riverSamples[i];
                float dx = p.x - pos.x;
                float dz = p.z - pos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = p;
                }
            }
            return best;
        }

        public bool TryFindNearestTreePoint(Vector3 pos, out Vector3 nearestTree, out int treesWithin18m)
        {
            nearestTree = Vector3.zero;
            treesWithin18m = 0;
            float bestDistSq = float.MaxValue;
            const float radiusSq = 18f * 18f;
            bool found = false;

            for (int i = 0; i < ResourceNodes.Count; i++)
            {
                ResourceNode node = ResourceNodes[i];
                if (node == null || node.Type != ResourceType.Wood || !node.IsAvailable) continue;
                Vector3 p = node.transform.position;
                float dx = p.x - pos.x;
                float dz = p.z - pos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq <= radiusSq) treesWithin18m++;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearestTree = p;
                    found = true;
                }
            }
            return found;
        }

        private void BuildCoastalCovesAndIslets(Transform parent, Material sandMat)
        {
            var coastalStatic = new GameObject("CoastalStatic").transform;
            coastalStatic.SetParent(parent, false);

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
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"SandCove_{i}", coveMesh, coves[i], Quaternion.Euler(0f, i * 28f, 0f), patchSandMat), ShadowCastingMode.Off, true);

                Mesh boulderMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(520 + i, 1.55f, 1.25f, 1.35f, 0.24f, 0.32f);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"CoastBoulder_{i}", boulderMesh, coves[i] + new Vector3(2.4f, 0.10f, 1.1f), Quaternion.Euler(0f, i * 37f, 0f), i % 2 == 0 ? rockLight : rockDark);
            }

            // 1. Southwest Lighthouse Islet (sculpted crag & sandbar)
            Vector3 lhPos = new Vector3(-96f, -0.65f, -84f);
            Mesh lhSandMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(540, 9.2f, 8.6f, 0.56f, -0.35f, 24);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, "LighthouseIsletSand", lhSandMesh, lhPos, Quaternion.identity, patchSandMat), ShadowCastingMode.Off, true);
            Mesh lhRockMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(541, 5.2f, 1.85f, 4.9f, 0.22f, 0.28f);
            ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, "LighthouseRock", lhRockMesh, lhPos + new Vector3(0f, 0.05f, 0f), Quaternion.Euler(0f, 22f, 0f), rockDark);
            for (int r = 0; r < 3; r++)
            {
                float a = r * 2.1f + 0.5f;
                Mesh spur = ToyTerrainMeshFactory.CreateFacetedRockMesh(550 + r, 1.8f, 1.15f, 1.6f, 0.25f, 0.34f);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"LighthouseSpur_{r}", spur, lhPos + new Vector3(Mathf.Cos(a) * 4.4f, 0.05f, Mathf.Sin(a) * 4.2f), Quaternion.Euler(0f, r * 48f, 0f), rockLight);
            }

            Material lhCream = Palette.GetLit("LighthouseCream", Palette.LighthouseCream, 0.35f, 0f);
            Material lhRed = Palette.GetLit("LighthouseRed", Palette.RoofTerracotta, 0.32f, 0f);
            Material lhGlow = Palette.GetLit("LighthouseGlow", Palette.WindowWarm, 0.6f, 0f, null, Palette.WindowWarm * 1.4f);
            ToyBuildingFactory.AddPart(coastalStatic, PrimitiveType.Cylinder, "LH_Base", lhPos + new Vector3(0f, 2.5f, 0f), new Vector3(2.8f, 1.6f, 2.8f), Vector3.zero, lhCream);
            ToyBuildingFactory.AddPart(coastalStatic, PrimitiveType.Cylinder, "LH_Stripe", lhPos + new Vector3(0f, 4.6f, 0f), new Vector3(2.4f, 0.95f, 2.4f), Vector3.zero, lhRed);
            ToyBuildingFactory.AddPart(coastalStatic, PrimitiveType.Cylinder, "LH_Top", lhPos + new Vector3(0f, 6.2f, 0f), new Vector3(2.1f, 0.85f, 2.1f), Vector3.zero, lhCream);
            ToyBuildingFactory.AddPart(coastalStatic, PrimitiveType.Cylinder, "LH_Lantern", lhPos + new Vector3(0f, 7.6f, 0f), new Vector3(1.55f, 0.65f, 1.55f), Vector3.zero, lhGlow);
            ToyBuildingFactory.AddPart(coastalStatic, PrimitiveType.Sphere, "LH_Dome", lhPos + new Vector3(0f, 8.35f, 0f), new Vector3(1.9f, 1.1f, 1.9f), Vector3.zero, lhRed);
            ToyBuildingFactory.AddPart(coastalStatic, PrimitiveType.Cube, "LH_Dock", lhPos + new Vector3(6.5f, 0.4f, 3.0f), new Vector3(5.0f, 0.35f, 2.2f), new Vector3(0f, 22f, 0f), trunkMat);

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
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, "LighthouseSurfFoam", lhFoam, new Vector3(lhPos.x, -0.96f, lhPos.z), Quaternion.identity, foamMat), ShadowCastingMode.Off, false);

            for (int i = 0; i < islets.Length; i++)
            {
                Vector3 ip = islets[i];
                Mesh baseMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(560 + i, 7.8f, 6.8f, 0.45f, -0.35f, 22);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletBase_{i}", baseMesh, ip, Quaternion.Euler(0f, i * 42f, 0f), patchSandMat), ShadowCastingMode.Off, true);

                Mesh knollMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(570 + i, 5.2f, 4.6f, 0.68f, -0.15f, 20);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletKnoll_{i}", knollMesh, ip + new Vector3(0f, 0.25f, 0f), Quaternion.Euler(0f, i * 31f, 0f), isletGrassMat), ShadowCastingMode.Off, true);

                Mesh isoFoam = ToyTerrainMeshFactory.CreateHollowRingMesh(6.2f, 8.4f, 0f, 28);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletSurfFoam_{i}", isoFoam, new Vector3(ip.x, -0.96f, ip.z), Quaternion.Euler(0f, i * 42f, 0f), foamMat), ShadowCastingMode.Off, false);

                // Sculpted coastal pine duo per islet
                Vector3 pBase = ip + new Vector3(-1.3f, 0.65f, 0.9f);
                Mesh trA = ToyTerrainMeshFactory.CreateTaperedTrunkMesh(590 + i, 0.20f, 0.05f, 2.75f, 8, 5, 0.10f, 1.55f);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineTrunkA_{i}", trA, pBase, Quaternion.identity, isletBark);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineBoughA0_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(591 + i, 1.32f, 1.0f, 9, 0.24f), pBase + Vector3.up * 0.95f, Quaternion.Euler(0f, i * 45f, 0f), pineDeep);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineBoughA1_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(592 + i, 1.02f, 0.90f, 8, 0.20f), pBase + Vector3.up * 1.62f, Quaternion.Euler(0f, i * 85f, 0f), pineMid);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineBoughA2_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(593 + i, 0.64f, 0.88f, 7, 0.14f), pBase + Vector3.up * 2.24f, Quaternion.Euler(0f, i * 25f, 0f), pineMid);

                Vector3 pBase2 = ip + new Vector3(0.4f, 0.60f, 1.9f);
                Mesh trB = ToyTerrainMeshFactory.CreateTaperedTrunkMesh(595 + i, 0.15f, 0.04f, 2.0f, 7, 4, 0.08f, 1.45f);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineTrunkB_{i}", trB, pBase2, Quaternion.identity, isletBark);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineBoughB0_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(596 + i, 0.96f, 0.80f, 8, 0.20f), pBase2 + Vector3.up * 0.72f, Quaternion.Euler(0f, i * 60f, 0f), pineDeep);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineBoughB1_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(597 + i, 0.60f, 0.78f, 7, 0.15f), pBase2 + Vector3.up * 1.28f, Quaternion.Euler(0f, i * 15f, 0f), pineMid);

                Mesh iBoulder = ToyTerrainMeshFactory.CreateFacetedRockMesh(580 + i, 1.45f, 1.35f, 1.25f, 0.24f, 0.33f);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletBoulder_{i}", iBoulder, ip + new Vector3(2.4f, 0.55f, -1.5f), Quaternion.Euler(0f, 30f * i, 0f), rockLight);
            }

            ProceduralMeshCombiner.CombineStaticHierarchy(coastalStatic);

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
            _riverSurfaceMat = Palette.GetTransparent("RiverSurface", new Color(0.18f, 0.58f, 0.66f, 0.82f), 0.24f, "river_surface", null, 0);
            _riverSurfaceMat.SetFloat("_SpecularHighlights", 0f);
            _riverSurfaceMat.SetFloat("_EnvironmentReflections", 0f);
            _riverSurfaceMat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            _riverSurfaceMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            _riverSurfaceMat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

            _riverShimmerMat = Palette.GetTransparent("RiverShimmer", new Color(0.74f, 0.92f, 0.94f, 0.16f), 0.24f, "water_surface", null, 1);
            _riverShimmerMat.SetFloat("_SpecularHighlights", 0f);
            _riverShimmerMat.SetFloat("_EnvironmentReflections", 0f);
            _riverShimmerMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            _riverShimmerMat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            Material reedMat = Palette.GetLit("RiverReed", Palette.ReedGreen, 0.20f, 0f, "foliage");
            Material cattailMat = Palette.GetLit("RiverCattail", Palette.CattailBrown, 0.16f, 0f, "bark");
            Material wetRockMat = Palette.GetLit("RiverPebble", Palette.GraniteDark, 0.35f, 0f, "rock");
            Material plankMat = Palette.GetLit("BridgeWood", Palette.TimberLight, 0.24f, 0f, "wood");
            Material railMat = Palette.GetLit("BridgeRail", Palette.TimberDark, 0.26f, 0f, "wood");
            Material stoneMat = Palette.GetLit("BridgeStone", Palette.GraniteDark, 0.20f, 0f, "stone", null, new Vector2(1.4f, 1.0f));
            Material stoneCapMat = Palette.GetLit("BridgeStoneCap", Palette.GraniteLight, 0.22f, 0f, "stone", null, new Vector2(1.4f, 1.0f));

            // Sample continuous procedural centerline from NW coast to SE coast, gently offset so all 25 zone centers stay open
            Vector3 perp = RiverPerp;
            int segments = 96;
            Vector3[] riverPoints = new Vector3[segments + 1];
            _riverSamples.Clear();
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float s = Mathf.Lerp(-76f, 76f, t);
                float lat = SampleRiverLat(s);
                Vector3 pos = new Vector3(s, 0f, -s) + perp * lat;
                riverPoints[i] = pos;
                if (Mathf.Abs(pos.x) <= GameConfig.PlayableHalfExtent && Mathf.Abs(pos.z) <= GameConfig.PlayableHalfExtent)
                {
                    _riverSamples.Add(pos);
                }

                if (i % 2 == 0 && Mathf.Abs(pos.x) <= GameConfig.PlayableHalfExtent && Mathf.Abs(pos.z) <= GameConfig.PlayableHalfExtent)
                {
                    BlockedLandmarks.Add(new Vector4(pos.x, pos.z, 2.5f, 1f));
                }
            }

            // 1. Continuous sandy banks & stony river channel bed (opaque)
            Mesh bedMesh = ToyTerrainMeshFactory.CreateRiverChannelMesh(riverPoints, 3.30f, 2.55f, 1.85f, 0.026f, -0.045f);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverBed", bedMesh, Vector3.zero, Quaternion.identity, riverBedMat), ShadowCastingMode.Off, true);

            // 2. Translucent animated flowing river water & specular caustic shimmer overlay
            Mesh surfaceMesh = ToyTerrainMeshFactory.CreateRiverWaterMesh(riverPoints, 2.26f, 0.048f, 0.014f, 0.20f);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverSurface", surfaceMesh, Vector3.zero, Quaternion.identity, _riverSurfaceMat), ShadowCastingMode.Off, false);

            Mesh shimmerMesh = ToyTerrainMeshFactory.CreateRiverWaterMesh(riverPoints, 1.92f, 0.056f, 0.020f, 0.15f);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverShimmer", shimmerMesh, Vector3.zero, Quaternion.identity, _riverShimmerMat), ShadowCastingMode.Off, false);

            // 5 Handcrafted Wooden Arch Bridges placed dynamically within each corridor with >= 16m spacing
            Bridges.Clear();
            float[] bridgeS =
            {
                -52f + Random.Range(-3.5f, 3.5f),
                -26f + Random.Range(-4.0f, 4.0f),
                Random.Range(-5.0f, 5.0f),
                26f + Random.Range(-4.0f, 4.0f),
                52f + Random.Range(-3.5f, 3.5f)
            };
            for (int b = 0; b < bridgeS.Length; b++)
            {
                float s = bridgeS[b];
                float lat = SampleRiverLat(s);
                Vector3 center = new Vector3(s, 0f, -s) + perp * lat;
                float sNext = s + 1.5f;
                float latNext = SampleRiverLat(sNext);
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

                Mesh reedMesh = ToyTerrainMeshFactory.CreateReedClumpMesh(820 + (i % 6), 0.34f, 0.78f, 7);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, $"ReedClump_{i}", reedMesh, bankSpot, Quaternion.Euler(0f, i * 47f, 0f), reedMat), ShadowCastingMode.Off, true);
                if (i % 8 == 4)
                {
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(riverRoot, PrimitiveType.Capsule, $"Cattail_{i}", bankSpot + new Vector3(0.12f, 0.68f, -0.08f), new Vector3(0.08f, 0.14f, 0.08f), new Vector3(8f, i * 22f, -6f), cattailMat), ShadowCastingMode.Off, false);
                }
                if (i % 12 == 0)
                {
                    Mesh wetStone = ToyTerrainMeshFactory.CreateFacetedRockMesh(840 + (i % 4), 0.34f, 0.22f, 0.30f, 0.28f, 0.30f);
                    ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, $"RiverStone_{i}", wetStone, c - sideVec * (sideSign * 2.08f), Quaternion.Euler(0f, i * 33f, 0f), wetRockMat), ShadowCastingMode.Off, true);
                }
            }

            ProceduralMeshCombiner.CombineStaticHierarchy(riverRoot);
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

            // Main cobblestone King's Highway linking Blue & Red Heartlands via the randomized Center Bridge
            _roadSamples.Clear();
            float wobA = Random.Range(-3.2f, 3.2f);
            float wobB = Random.Range(-3.2f, 3.2f);
            Vector3 cbBlue = centerBridge.Center - centerBridge.CrossDir * 2.95f;
            Vector3 cbBluePre = KeepOnSideOfRiver(centerBridge.Center - centerBridge.CrossDir * 6.0f, -1f, 4.4f);
            Vector3 cbRed = centerBridge.Center + centerBridge.CrossDir * 2.95f;
            Vector3 cbRedPre = KeepOnSideOfRiver(centerBridge.Center + centerBridge.CrossDir * 6.0f, 1f, 4.4f);

            Vector3[] kingsWest =
            {
                new Vector3(-52f, 0f, -55.2f),
                KeepOnSideOfRiver(new Vector3(-38f + wobA * 0.6f, 0f, -42f - wobA * 0.4f), -1f, 4.8f),
                KeepOnSideOfRiver(new Vector3(-22f - wobB * 0.7f, 0f, -29f + wobB * 0.6f), -1f, 4.8f),
                KeepOnSideOfRiver(Vector3.Lerp(new Vector3(-22f, 0f, -28f), cbBluePre, 0.55f) + new Vector3(wobA * 0.5f, 0f, -wobA * 0.5f), -1f, 4.8f),
                cbBluePre,
                cbBlue
            };
            CreateRoadRibbon(roadRoot, "Road_KingsHighway_West", kingsWest, 2.45f, 0.056f, 0.55f, cobbleRoadMat);

            Vector3[] kingsEast =
            {
                cbRed,
                cbRedPre,
                KeepOnSideOfRiver(Vector3.Lerp(cbRedPre, new Vector3(29f, 0f, 23f), 0.48f) + new Vector3(-wobB * 0.5f, 0f, wobB * 0.5f), 1f, 4.8f),
                KeepOnSideOfRiver(new Vector3(29f + wobA * 0.7f, 0f, 23f - wobA * 0.6f), 1f, 4.8f),
                KeepOnSideOfRiver(new Vector3(40f - wobB * 0.6f, 0f, 38f + wobB * 0.4f), 1f, 4.8f),
                new Vector3(52f, 0f, 48.8f)
            };
            CreateRoadRibbon(roadRoot, "Road_KingsHighway_East", kingsEast, 2.45f, 0.056f, 0.55f, cobbleRoadMat);

            // Dynamic country dirt frontier & quarry cart tracks feeding outlying flank bridges
            Vector3 ebPre = KeepOnSideOfRiver(eastBridge.Center - eastBridge.CrossDir * 6.0f, -1f, 4.4f);
            Vector3[] blueQuarry =
            {
                new Vector3(-52f, 0f, -55.2f),
                KeepOnSideOfRiver(new Vector3(-38f, 0f, -55.5f + Random.Range(-2f, 2f)), -1f, 4.8f),
                KeepOnSideOfRiver(new Vector3(-22f, 0f, -54.0f + Random.Range(-2.5f, 2.5f)), -1f, 4.8f),
                KeepOnSideOfRiver(new Vector3(-8f + wobA, 0f, -41f + wobB), -1f, 4.8f),
                KeepOnSideOfRiver(Vector3.Lerp(new Vector3(2f, 0f, -32f), ebPre, 0.5f), -1f, 4.8f),
                ebPre,
                eastBridge.Center - eastBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_BlueQuarry", blueQuarry, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            Vector3 wbPre = KeepOnSideOfRiver(westBridge.Center - westBridge.CrossDir * 6.0f, -1f, 4.4f);
            Vector3[] blueForest =
            {
                new Vector3(-52f, 0f, -55.2f),
                KeepOnSideOfRiver(new Vector3(-56f + Random.Range(-2f, 2f), 0f, -40f), -1f, 4.8f),
                KeepOnSideOfRiver(new Vector3(-55.5f + Random.Range(-2.5f, 2.5f), 0f, -24f), -1f, 4.8f),
                KeepOnSideOfRiver(new Vector3(-54.5f + wobB, 0f, -1f + wobA), -1f, 4.8f),
                KeepOnSideOfRiver(Vector3.Lerp(new Vector3(-42f, 0f, 15f), wbPre, 0.5f), -1f, 4.8f),
                wbPre,
                westBridge.Center - westBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_BlueForest", blueForest, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            Vector3 wbRedPre = KeepOnSideOfRiver(westBridge.Center + westBridge.CrossDir * 6.0f, 1f, 4.4f);
            Vector3[] redQuarry =
            {
                new Vector3(52f, 0f, 48.8f),
                KeepOnSideOfRiver(new Vector3(38f, 0f, 54.5f + Random.Range(-2f, 2f)), 1f, 4.8f),
                KeepOnSideOfRiver(new Vector3(22f, 0f, 54.0f + Random.Range(-2.5f, 2.5f)), 1f, 4.8f),
                KeepOnSideOfRiver(new Vector3(8f - wobA, 0f, 42f - wobB), 1f, 4.8f),
                KeepOnSideOfRiver(Vector3.Lerp(new Vector3(-3f, 0f, 34f), wbRedPre, 0.5f), 1f, 4.8f),
                wbRedPre,
                westBridge.Center + westBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_RedQuarry", redQuarry, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            Vector3 ebRedPre = KeepOnSideOfRiver(eastBridge.Center + eastBridge.CrossDir * 6.0f, 1f, 4.4f);
            Vector3[] redForest =
            {
                new Vector3(52f, 0f, 48.8f),
                KeepOnSideOfRiver(new Vector3(56f + Random.Range(-2f, 2f), 0f, 38f), 1f, 4.8f),
                KeepOnSideOfRiver(new Vector3(55.5f + Random.Range(-2.5f, 2.5f), 0f, 24f), 1f, 4.8f),
                KeepOnSideOfRiver(new Vector3(54.5f - wobB, 0f, -1f - wobA), 1f, 4.8f),
                KeepOnSideOfRiver(Vector3.Lerp(new Vector3(42f, 0f, -13f), ebRedPre, 0.5f), 1f, 4.8f),
                ebRedPre,
                eastBridge.Center + eastBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_RedForest", redForest, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            // Organic cobblestone plazas under Blue & Red Town Hall approaches
            Mesh bluePlaza = ToyTerrainMeshFactory.CreateOrganicPatchMesh(310, 4.6f, 3.8f, 0.046f, -0.02f, 20);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(roadRoot, "BlueTownPlaza", bluePlaza, GameConfig.BlueTownHallPos + new Vector3(0f, 0f, -1.6f), Quaternion.identity, cobblePadMat), ShadowCastingMode.Off, true);
            Mesh redPlaza = ToyTerrainMeshFactory.CreateOrganicPatchMesh(311, 4.6f, 3.8f, 0.046f, -0.02f, 20);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(roadRoot, "RedTownPlaza", redPlaza, GameConfig.RedTownHallPos + new Vector3(0f, 0f, -1.6f), Quaternion.identity, cobblePadMat), ShadowCastingMode.Off, true);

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

            // Sculpted organic Rocky Highland plateaus & craggy multi-peak granite cliffs on all neutral rocky zones
            Vector2Int[] rockyZones = GetRockyNeutralZones();
            for (int i = 0; i < rockyZones.Length; i++)
            {
                Vector2Int z = rockyZones[i];
                Vector3 c = ZoneCenter(z);
                int zSeed = 100 + z.x * 13 + z.y * 29;

                Mesh apronMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(zSeed, 11.4f, 9.6f, 0.024f, -0.025f, 24);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(roadRoot, $"HighlandApron_{z.x}_{z.y}", apronMesh, c, Quaternion.Euler(0f, i * 37f, 0f), highlandMat), ShadowCastingMode.Off, true);

                Mesh shelfMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(zSeed + 7, 5.8f, 4.6f, 0.042f, -0.022f, 20);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(roadRoot, $"LimestoneShelf_{z.x}_{z.y}", shelfMesh, c + new Vector3(2f, 0f, -2f), Quaternion.Euler(0f, i * 29f, 0f), cliffSand), ShadowCastingMode.Off, true);

                // Craggy rocky cliff formation tucked cleanly into a safe corner away from zone center, river, and roads
                int cornerShift = Random.Range(0, 4);
                Vector3[] cornerCandidates =
                {
                    c + new Vector3(8.6f, 0f, 8.6f),
                    c + new Vector3(-8.6f, 0f, -8.6f),
                    c + new Vector3(-8.6f, 0f, 8.6f),
                    c + new Vector3(8.6f, 0f, -8.6f)
                };
                Vector3 cliffPos = cornerCandidates[cornerShift];
                for (int k = 0; k < cornerCandidates.Length; k++)
                {
                    Vector3 cand = cornerCandidates[(k + cornerShift) % cornerCandidates.Length];
                    if (!IsNearRiver(cand, 5.4f) && !IsNearRoad(cand, 4.4f))
                    {
                        cliffPos = cand;
                        break;
                    }
                }

                float scaleH = z == new Vector2Int(2, 2) ? 1.32f : 1.0f;
                var mound = new GameObject($"RockyCliff_{z.x}_{z.y}").transform;
                mound.SetParent(roadRoot, false);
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
                Mesh knollMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(700 + (i % 10), r, r * 0.84f, 0.022f, -0.02f, 18);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(roadRoot, $"GrassKnoll_{i}", knollMesh, pos, Quaternion.Euler(0f, i * 29f, 0f), i % 3 == 0 ? highGrass : altGrass), ShadowCastingMode.Off, true);

                if (i % 2 == 0)
                {
                    AddFlowerCluster(roadRoot, pos + new Vector3(Random.Range(-1.8f, 1.8f), 0.02f, Random.Range(-1.8f, 1.8f)));
                }
            }

            ProceduralMeshCombiner.CombineStaticHierarchy(roadRoot);
        }

        private void CreateRoadRibbon(Transform roadRoot, string name, Vector3[] waypoints, float width, float crown, float verge, Material mat)
        {
            Mesh mesh = ToyTerrainMeshFactory.CreateRoadRibbonMesh(waypoints, width, crown, verge, 7);
            Vector3[] verts = mesh.vertices;
            int rowCount = verts.Length / 5;
            if (rowCount >= 4)
            {
                float bridgeSideSign = GetRiverSignedDistance(verts[2]) >= 0f ? 1f : -1f;
                for (int r = 0; r < rowCount; r++)
                {
                    Vector3 c = verts[r * 5 + 2];
                    if (IsOnBridge(c, out _, out _) || !IsInRiverWater(c)) continue;

                    // Nudge any curving non-bridge sample cleanly onto dry riverbank away from water
                    Vector3 nudged = KeepOnSideOfRiver(c, bridgeSideSign, 3.2f);
                    Vector3 shift = nudged - c;
                    shift.y = 0f;
                    for (int k = 0; k < 5; k++)
                    {
                        verts[r * 5 + k] += shift;
                    }
                }
                mesh.vertices = verts;
                mesh.RecalculateBounds();
            }

            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(roadRoot, name, mesh, Vector3.zero, Quaternion.identity, mat), ShadowCastingMode.Off, true);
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
            Material pink = Palette.GetLit("FlowerPink", Palette.FlowerPink, 0.2f, 0f);
            Material yellow = Palette.GetLit("FlowerYellow", Palette.FlowerYellow, 0.2f, 0f);
            Material lavender = Palette.GetLit("FlowerLavender", Palette.FlowerLavender, 0.2f, 0f);
            Material tuftMat = Palette.GetLit("FlowerTuftGrass", Palette.GrassTuftLush, 0.14f, 0f, "grass_blade");

            Mesh grassBase = ToyTerrainMeshFactory.CreateReedClumpMesh(Mathf.Abs(Mathf.RoundToInt(pos.x * 19 + pos.z * 31)) % 6, 0.28f, 0.26f, 6);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(parent, "FlowerGrassBase", grassBase, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), tuftMat), ShadowCastingMode.Off, false);

            for (int f = 0; f < 5; f++)
            {
                Vector3 off = new Vector3(Random.Range(-0.95f, 0.95f), 0f, Random.Range(-0.95f, 0.95f));
                Material bloom = f % 3 == 0 ? pink : (f % 3 == 1 ? yellow : lavender);
                ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(parent, PrimitiveType.Cube, "Bloom", pos + off + Vector3.up * 0.16f, Vector3.one * 0.14f, new Vector3(35f, f * 72f, 25f), bloom), ShadowCastingMode.Off, false);
            }
        }

        private IEnumerable<Vector2Int> GetRockyNeutralZonesEnumerable() => _rockyNeutralZones;

        private Vector2Int[] GetRockyNeutralZones() => _rockyNeutralZones.ToArray();

        private void BuildFiniteStoneDeposits(Transform parent)
        {
            var stoneRoot = new GameObject("FiniteStoneDeposits").transform;
            stoneRoot.SetParent(parent, false);

            // Strict 180-degree mirrored scarcity budget (BlueSideStone == RedSideStone, Total in [108, 118])
            int hHalf = _budget.HeartlandStone / 2;
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(0, 0), new[] { hHalf, _budget.HeartlandStone - hHalf }); // Blue Heartland: 10
            PlaceZoneStoneBudget(stoneRoot, new Vector2Int(4, 4), new[] { hHalf, _budget.HeartlandStone - hHalf }); // Red Heartland: 10

            // Indices: (0,1)=mid flank pair, (2,3)=frontier river pair, (4)=center peak (2,2)
            int[] flankBudget = Random.value < 0.5f ? new[] { 7, 7 } : new[] { 8, 8 };         // 14 or 16
            int[] frontierBudget = Random.value < 0.5f ? new[] { 6, 6, 6 } : new[] { 7, 7, 6 }; // 18 or 20
            int[] centerBudget = Random.value < 0.5f ? new[] { 8, 8, 8 } : new[] { 9, 9, 8 };   // 24 or 26

            PlaceZoneStoneBudget(stoneRoot, _rockyNeutralZones[0], flankBudget);
            PlaceZoneStoneBudget(stoneRoot, _rockyNeutralZones[1], flankBudget);
            PlaceZoneStoneBudget(stoneRoot, _rockyNeutralZones[2], frontierBudget);
            PlaceZoneStoneBudget(stoneRoot, _rockyNeutralZones[3], frontierBudget);
            PlaceZoneStoneBudget(stoneRoot, _rockyNeutralZones[4], centerBudget);
        }

        private void PlaceZoneStoneBudget(Transform parent, Vector2Int zone, int[] nodeAmounts)
        {
            Vector3 center = ZoneCenter(zone);
            int total = 0;
            for (int i = 0; i < nodeAmounts.Length; i++) total += nodeAmounts[i];
            InitialStoneByZone[zone] = total;

            var candidates = new List<Vector3>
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

            // Shuffle candidate offsets per zone while preserving 100% node placement via ring fallback
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                Vector3 tmp = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = tmp;
            }

            int placed = 0;
            for (int k = 0; k < candidates.Count && placed < nodeAmounts.Length; k++)
            {
                Vector3 pos = center + candidates[k] + new Vector3(Random.Range(-1.0f, 1.0f), 0f, Random.Range(-1.0f, 1.0f));
                if (!IsSpotClearForNode(pos, 3.6f) || IsNearRoad(pos, 2.1f)) continue;
                SpawnStone(parent, pos, nodeAmounts[placed]);
                placed++;
            }

            // Ring fallback guarantees every planned stone node always spawns on valid dry ground
            for (int ring = 0; ring < 36 && placed < nodeAmounts.Length; ring++)
            {
                float ang = (ring / 18f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                float rad = 5.4f + (ring / 18) * 3.6f;
                Vector3 pos = center + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                if (!IsSpotClearForNode(pos, 3.4f)) continue;
                SpawnStone(parent, pos, nodeAmounts[placed]);
                placed++;
            }
        }

        private void BuildForestsAndDecor(Transform parent)
        {
            var nodesRoot = new GameObject("ForestResources").transform;
            nodesRoot.SetParent(parent, false);

            // Scarce mirrored starter trees in Heartlands (0,0) & (4,4) so forest expansion stays rewarding
            int blueStarter = 0;
            int starterAttempts = 0;
            int targetStarterTrees = Mathf.Max(2, _budget.HeartlandTrees);
            while (blueStarter < targetStarterTrees && starterAttempts < 80)
            {
                starterAttempts++;
                float ang = (blueStarter / (float)targetStarterTrees) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f);
                float rad = Random.Range(7.9f, 11.2f);
                Vector3 off = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                Vector3 bluePos = GameConfig.BlueTownHallPos + off;
                Vector3 redPos = GameConfig.RedTownHallPos - off;

                if (bluePos.x > -40.5f || bluePos.z > -40.5f) continue;
                if (!IsSpotClearForNode(bluePos, 2.8f) || IsNearRoad(bluePos, 2.1f)) continue;
                if (!IsSpotClearForNode(redPos, 2.8f) || IsNearRoad(redPos, 2.1f)) continue;

                bool isPine = Random.value > 0.42f;
                bool isAutumn = !isPine && Random.value > 0.70f;
                float treeScale = Random.Range(0.92f, 1.22f);
                SpawnTree(nodesRoot, bluePos, isPine, isAutumn, treeScale);
                SpawnTree(nodesRoot, redPos, isPine, isAutumn, treeScale);
                blueStarter++;
            }

            // Budget-driven mirrored forest grove pairs (~6 pairs -> ~60 trees total on 5x5; some tight lush groves vs sunny open plains)
            int grovePairs = 0;
            int targetGrovePairs = Mathf.Max(2, _budget.ForestGrovePairCount);
            int totalTreesPlaced = blueStarter * 2;
            int attempts = 0;
            while (grovePairs < targetGrovePairs && attempts < 260)
            {
                attempts++;
                Vector3 centerA = new Vector3(Random.Range(-60f, 52f), 0f, Random.Range(-60f, 52f));
                if (centerA.x + centerA.z > -10f) continue; // Keep grove cleanly on Blue half before 180-deg mirror
                if (centerA.x < -38f && centerA.z < -38f) continue; // Keep Heartland zone exact at starter budget
                if (!IsSpotClearForNode(centerA, 3.6f)) continue;

                Vector3 centerB = -centerA;
                if (!IsSpotClearForNode(centerB, 3.6f)) continue;

                bool denseGrove = grovePairs < 2;
                int groveTarget = denseGrove ? 6 : Random.Range(3, 5);
                float maxSpread = denseGrove ? 6.4f : 7.6f;
                float minSpacing = denseGrove ? 2.45f : 2.55f;

                int placedInGrove = 0;
                int tries = 0;
                while (placedInGrove < groveTarget && tries < 36)
                {
                    tries++;
                    Vector2 off = Random.insideUnitCircle * Random.Range(2.0f, maxSpread);
                    Vector3 delta = new Vector3(off.x, 0f, off.y);
                    Vector3 candA = centerA + delta;
                    Vector3 candB = centerB - delta;

                    if (candA.x < -39f && candA.z < -39f) continue;
                    if (candA.x + candA.z >= -2.5f) continue;
                    if (Mathf.Abs(candA.x) > GameConfig.PlayableHalfExtent - 2f || Mathf.Abs(candA.z) > GameConfig.PlayableHalfExtent - 2f) continue;
                    if (Mathf.Abs(candB.x) > GameConfig.PlayableHalfExtent - 2f || Mathf.Abs(candB.z) > GameConfig.PlayableHalfExtent - 2f) continue;

                    if (IsSpotClearForNode(candA, minSpacing) && !IsNearRoad(candA, 2.25f) &&
                        IsSpotClearForNode(candB, minSpacing) && !IsNearRoad(candB, 2.25f))
                    {
                        bool isPine = Random.value > 0.40f;
                        bool isAutumn = !isPine && Random.value > 0.68f;
                        float treeScale = Random.Range(0.90f, 1.24f);
                        SpawnTree(nodesRoot, candA, isPine, isAutumn, treeScale);
                        SpawnTree(nodesRoot, candB, isPine, isAutumn, treeScale);
                        placedInGrove++;
                        totalTreesPlaced += 2;
                    }
                }
                if (placedInGrove > 0) grovePairs++;
            }

            // Mirrored pair top-up so every procedural seed hits the target map-size timber budget (~60 trees)
            int topUpAttempts = 0;
            while (totalTreesPlaced < _budget.TargetTotalTrees && topUpAttempts < 160)
            {
                topUpAttempts++;
                Vector3 candA = new Vector3(Random.Range(-61f, 55f), 0f, Random.Range(-61f, 55f));
                if (candA.x + candA.z >= -3.0f) continue;
                if (candA.x < -39f && candA.z < -39f) continue;
                Vector3 candB = -candA;

                if (IsSpotClearForNode(candA, 2.6f) && !IsNearRoad(candA, 2.2f) &&
                    IsSpotClearForNode(candB, 2.6f) && !IsNearRoad(candB, 2.2f))
                {
                    bool isPine = Random.value > 0.40f;
                    bool isAutumn = !isPine && Random.value > 0.68f;
                    float treeScale = Random.Range(0.90f, 1.24f);
                    SpawnTree(nodesRoot, candA, isPine, isAutumn, treeScale);
                    SpawnTree(nodesRoot, candB, isPine, isAutumn, treeScale);
                    totalTreesPlaced += 2;
                }
            }

            // Scatter scenic sculpted berry shrubs, fallen logs & red-cap toy mushrooms in a batched static container
            var decorStatic = new GameObject("ForestDecorStatic").transform;
            decorStatic.SetParent(parent, false);
            Material bushMat = Palette.GetLit("BerryBush", Palette.BushGreen, 0.22f, 0f, "foliage");
            Material bushDeepMat = Palette.GetLit("BerryBushDeep", Palette.OakDeep, 0.20f, 0f, "foliage");
            Material capMat = Palette.GetLit("MushCap", Palette.MushroomRed, 0.3f, 0f);
            Material stalkMat = Palette.GetLit("MushStalk", Palette.PlasterCream, 0.2f, 0f);
            Material hayMat = Palette.GetLit("HayBale", Palette.StrawGold, 0.16f, 0f, "wood");
            Material logMat = Palette.GetLit("FallenLog", Palette.BarkBrown, 0.20f, 0f, "bark");

            int decorCount = 0;
            int decorAttempts = 0;
            while (decorCount < 38 && decorAttempts < 200)
            {
                decorAttempts++;
                Vector3 p = new Vector3(Random.Range(-62f, 62f), 0f, Random.Range(-62f, 62f));
                if (!IsSpotClearForNode(p, 2.4f) || IsNearRoad(p, 2.2f)) continue;

                int kind = decorCount % 4;
                if (kind == 0)
                {
                    var shrub = new GameObject("BerryShrub").transform;
                    shrub.SetParent(decorStatic, false);
                    shrub.position = p;
                    shrub.rotation = Quaternion.Euler(0f, decorCount * 47f, 0f);
                    ToyTerrainMeshFactory.CreateMeshObject(shrub, "ShrubA", ToyTerrainMeshFactory.CreateCanopyClusterMesh(900 + (decorCount % 6), 0.48f, 0.38f, 0.46f, 0.26f), Vector3.up * 0.24f, Quaternion.identity, bushMat);
                    ToyTerrainMeshFactory.CreateMeshObject(shrub, "ShrubB", ToyTerrainMeshFactory.CreateCanopyClusterMesh(950 + (decorCount % 6), 0.34f, 0.28f, 0.34f, 0.26f), new Vector3(0.28f, 0.18f, 0.18f), Quaternion.Euler(0f, 60f, 0f), bushDeepMat);
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(shrub, PrimitiveType.Cube, "Berry0", new Vector3(0.18f, 0.44f, -0.24f), Vector3.one * 0.08f, new Vector3(35f, 45f, 0f), capMat), ShadowCastingMode.Off, false);
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(shrub, PrimitiveType.Cube, "Berry1", new Vector3(-0.22f, 0.36f, 0.20f), Vector3.one * 0.075f, new Vector3(35f, 45f, 0f), capMat), ShadowCastingMode.Off, false);
                }
                else if (kind == 1)
                {
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(decorStatic, PrimitiveType.Cylinder, "MushroomStalk", p + Vector3.up * 0.14f, new Vector3(0.14f, 0.15f, 0.14f), Vector3.zero, stalkMat), ShadowCastingMode.Off, false);
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(decorStatic, PrimitiveType.Sphere, "MushroomCap", p + Vector3.up * 0.30f, new Vector3(0.36f, 0.22f, 0.36f), Vector3.zero, capMat), ShadowCastingMode.Off, false);
                }
                else if (kind == 2)
                {
                    ToyBuildingFactory.AddPart(decorStatic, PrimitiveType.Cylinder, "HayBale", p + Vector3.up * 0.28f, new Vector3(0.62f, 0.44f, 0.62f), new Vector3(90f, decorCount * 35f, 0f), hayMat);
                }
                else
                {
                    ToyBuildingFactory.AddPart(decorStatic, PrimitiveType.Cylinder, "MossLog", p + Vector3.up * 0.18f, new Vector3(0.28f, 0.75f, 0.28f), new Vector3(90f, decorCount * 42f, 0f), logMat);
                }
                decorCount++;
            }

            ProceduralMeshCombiner.CombineStaticHierarchy(decorStatic);
        }

        private void BuildGrassField(Transform parent)
        {
            var grassRoot = new GameObject("MeadowGrassField").transform;
            grassRoot.SetParent(parent, false);

            var lushPos = new List<Vector3>(520);
            var lushScale = new List<float>(520);
            var lushYaw = new List<float>(520);

            var sunlitPos = new List<Vector3>(480);
            var sunlitScale = new List<float>(480);
            var sunlitYaw = new List<float>(480);

            var dryPos = new List<Vector3>(260);
            var dryScale = new List<float>(260);
            var dryYaw = new List<float>(260);

            int targetTufts = 1180;
            int placed = 0;
            int attempts = 0;
            while (placed < targetTufts && attempts < 5500)
            {
                attempts++;
                Vector3 p = new Vector3(Random.Range(-69.5f, 69.5f), 0f, Random.Range(-69.5f, 69.5f));
                if (Mathf.Abs(GetRiverSignedDistance(p)) < 3.15f) continue;
                if (IsNearRoad(p, 1.75f)) continue;
                if (Vector3.Distance(p, GameConfig.BlueTownHallPos + new Vector3(0f, 0f, -1.2f)) < 5.2f) continue;
                if (Vector3.Distance(p, GameConfig.RedTownHallPos + new Vector3(0f, 0f, -1.2f)) < 5.2f) continue;
                if (IsBlockedByLandmark(p, 0.9f, out _)) continue;

                // Natural organic meadow clumpiness (dense pastoral drifts + lighter open grass)
                float drift = 0.5f + 0.5f * Mathf.Sin(p.x * 0.14f + Mathf.Cos(p.z * 0.12f) * 2.1f);
                if (Random.value > 0.35f + drift * 0.65f) continue;

                float sc = Random.Range(0.75f, 1.38f);
                float yaw = Random.Range(0f, Mathf.PI * 2f);

                float huePick = drift * 0.55f + Random.value * 0.45f;
                if (huePick < 0.46f)
                {
                    lushPos.Add(p); lushScale.Add(sc); lushYaw.Add(yaw);
                }
                else if (huePick < 0.80f)
                {
                    sunlitPos.Add(p); sunlitScale.Add(sc); sunlitYaw.Add(yaw);
                }
                else
                {
                    dryPos.Add(p); dryScale.Add(sc * 0.92f); dryYaw.Add(yaw);
                }
                placed++;
            }

            CreateBatchedGrassObject(
                grassRoot,
                "MeadowGrassTufts_Lush",
                ToyTerrainMeshFactory.CreateBatchedGrassFieldMesh(lushPos, lushScale, lushYaw, CurrentSeed + 101, 5),
                Palette.GetLit("GrassTuftLush", Palette.GrassTuftLush, 0.14f, 0f, "grass_blade"));

            CreateBatchedGrassObject(
                grassRoot,
                "MeadowGrassTufts_Sunlit",
                ToyTerrainMeshFactory.CreateBatchedGrassFieldMesh(sunlitPos, sunlitScale, sunlitYaw, CurrentSeed + 202, 5),
                Palette.GetLit("GrassTuftSunlit", Palette.GrassTuftSunlit, 0.16f, 0f, "grass_blade"));

            CreateBatchedGrassObject(
                grassRoot,
                "MeadowGrassTufts_Dry",
                ToyTerrainMeshFactory.CreateBatchedGrassFieldMesh(dryPos, dryScale, dryYaw, CurrentSeed + 303, 5),
                Palette.GetLit("GrassTuftDry", Palette.GrassTuftDry, 0.14f, 0f, "grass_blade"));
        }

        private static void CreateBatchedGrassObject(Transform parent, string name, Mesh mesh, Material mat)
        {
            GameObject go = ToyTerrainMeshFactory.CreateMeshObject(parent, name, mesh, Vector3.zero, Quaternion.identity, mat);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
        }

        private bool IsNearRiver(Vector3 pos, float clearance)
        {
            if (Mathf.Abs(GetRiverSignedDistance(pos)) < 2.25f + clearance) return true;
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
            if (IsNearRiver(pos, 1.8f)) return false;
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

        public int CountTotalTreesInZone(Vector2Int zone)
        {
            int count = 0;
            for (int i = 0; i < ResourceNodes.Count; i++)
            {
                ResourceNode node = ResourceNodes[i];
                if (node == null || node.Type != ResourceType.Wood) continue;
                Vector3 pos = node.transform.position;
                int gx = Mathf.Clamp(Mathf.FloorToInt((pos.x - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
                int gz = Mathf.Clamp(Mathf.FloorToInt((pos.z - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
                if (gx == zone.x && gz == zone.y) count++;
            }
            return count;
        }

        private static Vector3 ZoneCenter(Vector2Int zone)
        {
            float cx = GameConfig.ZoneOrigin + (zone.x + 0.5f) * GameConfig.ZoneSize;
            float cz = GameConfig.ZoneOrigin + (zone.y + 0.5f) * GameConfig.ZoneSize;
            return new Vector3(cx, 0f, cz);
        }

        private void SpawnTree(Transform parent, Vector3 pos, bool isPine, bool isAutumn, float scale)
        {
            var go = new GameObject("TreeNode");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var node = go.AddComponent<ResourceNode>();
            node.InitializeTree(isPine, scale, isAutumn);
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

        private void BuildFishShoals(Transform parent)
        {
            var fishRoot = new GameObject("RiverFishShoals").transform;
            fishRoot.SetParent(parent, false);

            var quietCandidates = new Dictionary<Vector2Int, List<int>>();
            var bridgedCandidates = new Dictionary<Vector2Int, List<int>>();

            for (int i = 2; i < _riverSamples.Count - 2; i++)
            {
                Vector3 p = _riverSamples[i];
                Vector2Int zone = WorldToZoneCoord(p);
                if ((zone.x == 0 && zone.y == 0) || (zone.x == 4 && zone.y == 4)) continue;

                Vector3 center = ZoneCenter(zone);
                float halfInner = GameConfig.ZoneSize * 0.5f - 2.2f;
                if (Mathf.Abs(p.x - center.x) > halfInner || Mathf.Abs(p.z - center.z) > halfInner) continue;

                bool nearBridge = false;
                for (int b = 0; b < Bridges.Count; b++)
                {
                    if (Vector3.Distance(p, Bridges[b].Center) < 4.4f)
                    {
                        nearBridge = true;
                        break;
                    }
                }
                if (nearBridge) continue;

                var targetDict = HasBridgeInZone(zone) ? bridgedCandidates : quietCandidates;
                if (!targetDict.TryGetValue(zone, out var list))
                {
                    list = new List<int>();
                    targetDict[zone] = list;
                }
                list.Add(i);
            }

            var chosen = new List<Vector2Int>();
            var quietZones = new List<Vector2Int>(quietCandidates.Keys);
            var bridgedZones = new List<Vector2Int>(bridgedCandidates.Keys);
            ShuffleList(quietZones);
            ShuffleList(bridgedZones);

            bool allowRareBridgeFish = bridgedZones.Count > 0 && Random.value < GameConfig.BridgeFishRareChance;
            bool extraQuietCenter = quietCandidates.ContainsKey(new Vector2Int(2, 2)) && Random.value < 0.35f;
            int targetCount = _budget.FishShoalCount;
            if (allowRareBridgeFish || extraQuietCenter)
            {
                targetCount = Mathf.Min(3, _budget.FishShoalCount + 1);
            }

            // Always prioritize calm unbridged river zones; spawn at most 1 bridge-debuffed fish zone as a rare (~15%) case
            if (allowRareBridgeFish)
            {
                Vector2Int centerZ = new Vector2Int(2, 2);
                chosen.Add(bridgedCandidates.ContainsKey(centerZ) ? centerZ : bridgedZones[0]);
            }

            if (TryPickSymmetricPair(quietZones, out Vector2Int qA, out Vector2Int qB))
            {
                if (!chosen.Contains(qA) && chosen.Count < targetCount) chosen.Add(qA);
                if (!chosen.Contains(qB) && chosen.Count < targetCount) chosen.Add(qB);
            }

            foreach (Vector2Int q in quietZones)
            {
                if (chosen.Count >= targetCount) break;
                if (!chosen.Contains(q)) chosen.Add(q);
            }

            // Only fall back to bridged zones if fewer quiet zones exist than targetCount
            foreach (Vector2Int bz in bridgedZones)
            {
                if (chosen.Count >= targetCount) break;
                if (!chosen.Contains(bz)) chosen.Add(bz);
            }

            for (int c = 0; c < chosen.Count; c++)
            {
                Vector2Int zone = chosen[c];
                bool hasBridge = HasBridgeInZone(zone);
                List<int> sampleIndices = hasBridge ? bridgedCandidates[zone] : quietCandidates[zone];
                int sampleIdx = sampleIndices[sampleIndices.Count / 2];

                Vector3 waterCenter = _riverSamples[sampleIdx];
                Vector3 prev = _riverSamples[Mathf.Max(0, sampleIdx - 1)];
                Vector3 next = _riverSamples[Mathf.Min(_riverSamples.Count - 1, sampleIdx + 1)];
                Vector3 riverDir = (next - prev);
                riverDir.y = 0f;
                riverDir = riverDir.sqrMagnitude > 0.001f ? riverDir.normalized : new Vector3(0.707f, 0f, -0.707f);
                Vector3 crossDir = Vector3.Cross(Vector3.up, riverDir).normalized;

                Vector3 bankA = ComputeSafeFishBankSpot(waterCenter, -crossDir, -1f, zone);
                Vector3 bankB = ComputeSafeFishBankSpot(waterCenter, crossDir, 1f, zone);

                var go = new GameObject($"FishShoal_{zone.x}_{zone.y}");
                go.transform.SetParent(fishRoot, false);
                var shoal = go.AddComponent<FishShoalNode>();
                shoal.Initialize(zone, waterCenter, riverDir, bankA, bankB, hasBridge);
                FishShoals.Add(shoal);
            }
        }

        private Vector3 ComputeSafeFishBankSpot(Vector3 waterCenter, Vector3 dirFromRiver, float preferredSideSign, Vector2Int zone)
        {
            Vector3 center = ZoneCenter(zone);
            float margin = GameConfig.ZoneSize * 0.5f - 1.6f;
            Vector3 cand = waterCenter + dirFromRiver * 2.95f;
            cand.x = Mathf.Clamp(cand.x, center.x - margin, center.x + margin);
            cand.z = Mathf.Clamp(cand.z, center.z - margin, center.z + margin);
            cand = ClampOutOfRiverWater(cand, preferredSideSign);
            cand.y = 0f;
            return cand;
        }

        private static bool TryPickSymmetricPair(List<Vector2Int> candidates, out Vector2Int first, out Vector2Int second)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                Vector2Int a = candidates[i];
                Vector2Int mirrored = MirrorZone(a);
                if (mirrored != a && candidates.Contains(mirrored))
                {
                    first = a;
                    second = mirrored;
                    return true;
                }
                Vector2Int transposed = new Vector2Int(a.y, a.x);
                if (transposed != a && candidates.Contains(transposed))
                {
                    first = a;
                    second = transposed;
                    return true;
                }
            }
            first = default;
            second = default;
            return false;
        }

        private static void ShuffleList<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        private void BuildFertileFields(Transform parent)
        {
            var fieldsRoot = new GameObject("FertileFields").transform;
            fieldsRoot.SetParent(parent, false);

            var eligiblePairs = new List<(Vector2Int, Vector2Int)>();
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int a = new Vector2Int(gx, gz);
                    Vector2Int b = MirrorZone(a);
                    if (a.x * 5 + a.y >= b.x * 5 + b.y) continue;
                    if (a.x == 0 && a.y == 0) continue;
                    if (InitialStoneByZone.ContainsKey(a) || InitialStoneByZone.ContainsKey(b)) continue;
                    if (HasRiverInZone(a) || HasRiverInZone(b)) continue;
                    eligiblePairs.Add((a, b));
                }
            }

            if (eligiblePairs.Count == 0) return;

            ShuffleList(eligiblePairs);
            int targetPairs = Mathf.Clamp(_budget.FertileFieldPairs, 1, eligiblePairs.Count); // Scarce: 1 mirrored pair (2 zones) on 5x5

            int placedPairs = 0;
            for (int i = 0; i < eligiblePairs.Count && placedPairs < targetPairs; i++)
            {
                Vector2Int zA = eligiblePairs[i].Item1;
                Vector2Int zB = eligiblePairs[i].Item2;

                if (TryPlaceSingleFertileField(fieldsRoot, zA, CurrentSeed + 8100 + i * 17) &&
                    TryPlaceSingleFertileField(fieldsRoot, zB, CurrentSeed + 8900 + i * 17))
                {
                    placedPairs++;
                }
            }
        }

        private bool TryPlaceSingleFertileField(Transform root, Vector2Int zone, int seed)
        {
            Vector3 center = ZoneCenter(zone);
            float startAng = Random.Range(0f, Mathf.PI * 2f);
            float[] radii = { 6.6f, 7.6f, 5.8f, 8.4f };

            for (int ri = 0; ri < radii.Length; ri++)
            {
                for (int step = 0; step < 16; step++)
                {
                    float ang = startAng + (step / 16f) * Mathf.PI * 2f;
                    Vector3 pos = center + new Vector3(Mathf.Cos(ang) * radii[ri], 0f, Mathf.Sin(ang) * radii[ri]);
                    if (Mathf.Abs(pos.x - center.x) > GameConfig.ZoneSize * 0.5f - 4.0f) continue;
                    if (Mathf.Abs(pos.z - center.z) > GameConfig.ZoneSize * 0.5f - 4.0f) continue;
                    if (!IsSpotClearForNode(pos, 3.6f) || IsNearRoad(pos, 3.3f)) continue;

                    SpawnFertileField(root, zone, pos, ang * Mathf.Rad2Deg, seed);
                    return true;
                }
            }

            // Relaxed road margin fallback if zone roads cut close
            for (int step = 0; step < 24; step++)
            {
                float ang = startAng + (step / 24f) * Mathf.PI * 2f;
                Vector3 pos = center + new Vector3(Mathf.Cos(ang) * 6.8f, 0f, Mathf.Sin(ang) * 6.8f);
                if (!IsSpotClearForNode(pos, 3.3f)) continue;
                SpawnFertileField(root, zone, pos, ang * Mathf.Rad2Deg, seed);
                return true;
            }
            return false;
        }

        private void SpawnFertileField(Transform root, Vector2Int zone, Vector3 pos, float yawDeg, int seed)
        {
            var go = new GameObject($"FertileField_{zone.x}_{zone.y}");
            go.transform.SetParent(root, false);
            var field = go.AddComponent<FertileFieldNode>();
            field.Initialize(zone, pos, yawDeg, seed);
            FertileFields.Add(field);
            BlockedLandmarks.Add(new Vector4(pos.x, pos.z, 3.1f, 3f));
        }

        private void BuildWildlife(Transform parent)
        {
            var deerRoot = new GameObject("Wildlife").transform;
            deerRoot.SetParent(parent, false);

            // Scarce mirrored starter deer per Heartland (2 in (0,0) and 2 in (4,4))
            int hDeer = Mathf.Max(1, _budget.HeartlandDeer);
            for (int i = 0; i < hDeer; i++)
            {
                Vector3 off = new Vector3((i % 2 == 0 ? -5.5f : 5.5f) + Random.Range(-1.8f, 1.8f), 0f, (i % 2 == 0 ? 5.8f : -5.8f) + Random.Range(-1.8f, 1.8f));
                SpawnDeer(deerRoot, GameConfig.BlueTownHallPos + off, -1f);
                SpawnDeer(deerRoot, GameConfig.RedTownHallPos - off, 1f);
            }

            // Sparse neutral wildlife: budget-driven mirrored neutral deer zones
            int targetExtraZones = Mathf.Clamp(_budget.NeutralDeerZoneCount, 2, 4);
            var pairCandidates = new List<(Vector2Int, Vector2Int)>();
            var fallbackPairs = new List<(Vector2Int, Vector2Int)>();

            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int a = new Vector2Int(gx, gz);
                    Vector2Int b = MirrorZone(a);
                    if (a.x * 5 + a.y >= b.x * 5 + b.y) continue;
                    if (a.x == 0 && a.y == 0) continue;

                    // Prefer spreading wildlife into non-field zones first for diverse map identity
                    if (CountFertileFieldsInZone(a) == 0 && CountFertileFieldsInZone(b) == 0)
                        pairCandidates.Add((a, b));
                    else
                        fallbackPairs.Add((a, b));
                }
            }

            ShuffleList(pairCandidates);
            ShuffleList(fallbackPairs);
            pairCandidates.AddRange(fallbackPairs);

            int pairCount = targetExtraZones == 4 ? 2 : 1;
            for (int i = 0; i < pairCount && i < pairCandidates.Count; i++)
            {
                Vector2Int zBlue = pairCandidates[i].Item1;
                Vector2Int zRed = pairCandidates[i].Item2;
                SpawnNeutralDeerPairInZone(deerRoot, zBlue, zRed);
            }

            if (targetExtraZones == 3)
            {
                // Place one center-zone deer on the Blue river bank and one on the Red river bank (always 1:1 parity)
                float lat0 = SampleRiverLat(0f);
                Vector3 riverCenter22 = RiverPerp * lat0;
                Vector3 cBlueBank = ClampToPlayableAndZone(riverCenter22 - RiverPerp * 4.2f, new Vector2Int(2, 2));
                Vector3 cRedBank = ClampToPlayableAndZone(riverCenter22 + RiverPerp * 4.2f, new Vector2Int(2, 2));
                SpawnDeer(deerRoot, cBlueBank, -1f);
                SpawnDeer(deerRoot, cRedBank, 1f);
            }
        }

        private static Vector3 ClampToPlayableAndZone(Vector3 pos, Vector2Int zone)
        {
            Vector3 c = ZoneCenter(zone);
            float margin = GameConfig.ZoneSize * 0.5f - 2.0f;
            pos.x = Mathf.Clamp(pos.x, c.x - margin, c.x + margin);
            pos.z = Mathf.Clamp(pos.z, c.z - margin, c.z + margin);
            pos.y = 0f;
            return pos;
        }

        private void SpawnNeutralDeerPairInZone(Transform deerRoot, Vector2Int zA, Vector2Int zB)
        {
            for (int d = 0; d < 2; d++)
            {
                Vector3 jitter = new Vector3(
                    (d == 0 ? -4.8f : 4.8f) + Random.Range(-2.2f, 2.2f),
                    0f,
                    (d == 0 ? 4.2f : -4.2f) + Random.Range(-2.2f, 2.2f));
                Vector3 pA = ZoneCenter(zA) + jitter;
                Vector3 pB = ZoneCenter(zB) - jitter;
                SpawnDeer(deerRoot, pA, GetRiverSignedDistance(pA) >= 0f ? 1f : -1f);
                SpawnDeer(deerRoot, pB, GetRiverSignedDistance(pB) >= 0f ? 1f : -1f);
            }
        }

        private void SpawnDeer(Transform root, Vector3 pos, float preferredBank)
        {
            pos = ClampOutOfRiverWater(pos, preferredBank);
            var go = new GameObject($"ToyDeer_{Wildlife.Count}");
            go.transform.SetParent(root, false);
            var deer = go.AddComponent<WildlifeAgent>();
            deer.Initialize(pos, this);
            Wildlife.Add(deer);
        }
    }
}
