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
    /// Builds an organic 180-degree point-symmetric diorama island featuring 25 Voronoi territory zones,
    /// 3D rolling meadow hills, sculpted river valley with 5 arched wooden bridges, rocky highland peaks,
    /// outlying coastal islets, animated sailboats, forests, fertile fields, and roaming wildlife.
    /// </summary>
    public class DioramaWorldBuilder : MonoBehaviour
    {
        public GameObject GroundObject { get; private set; }
        public int CurrentSeed { get; private set; }
        public IslandTopology Topology { get; private set; }
        public Vector3 BlueTownHallPos { get; private set; }
        public Vector3 RedTownHallPos { get; private set; }
        public Vector2Int BlueInnerRockyZone { get; private set; }
        public Vector2Int RedInnerRockyZone { get; private set; }
        public readonly List<ResourceNode> ResourceNodes = new List<ResourceNode>();
        public readonly List<ResourceNode> StoneNodes = new List<ResourceNode>();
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
        private Mesh _terrainMesh;
        private Mesh _coastalFoamMesh;
        private Mesh _riverBedMesh;
        private Mesh _riverSurfaceMesh;
        private Mesh _riverShimmerMesh;
        private Texture2D _terrainAlbedoTex;
        private Material _terrainMat;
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
        private static readonly int BaseMapPropId = Shader.PropertyToID("_BaseMap");
        private float _seaPhase;
        private GameConfig.MapResourceBudget _budget;

        // Procedural river & 3D symmetric heightfield parameters per seed
        private float _riverSideSign = 1f;
        private float _riverBaseLat = 8.4f;
        private float _riverAmp1 = 2.0f;
        private float _riverFreq1 = 0.055f;
        private float _riverPhase1;
        private float _riverAmp2 = 0.65f;
        private float _riverFreq2 = 0.11f;
        private float _riverPhase2;
        private Vector2 _hillK1, _hillK2, _hillK3;
        private float _hillAmp1, _hillAmp2, _hillAmp3;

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

            // Procedural river curve & symmetric rolling hill octave vectors
            _riverSideSign = Random.value < 0.5f ? 1f : -1f;
            _riverBaseLat = Random.Range(7.4f, 9.5f);
            _riverAmp1 = Random.Range(1.4f, 2.5f);
            _riverFreq1 = Random.Range(0.046f, 0.066f);
            _riverPhase1 = Random.Range(0f, Mathf.PI * 2f);
            _riverAmp2 = Random.Range(0.35f, 0.95f);
            _riverFreq2 = Random.Range(0.095f, 0.125f);
            _riverPhase2 = Random.Range(0f, Mathf.PI * 2f);

            float hAng1 = Random.Range(0f, Mathf.PI);
            float hAng2 = hAng1 + Random.Range(0.85f, 1.45f);
            float hAng3 = hAng2 + Random.Range(0.75f, 1.35f);
            _hillK1 = new Vector2(Mathf.Cos(hAng1), Mathf.Sin(hAng1)) * Random.Range(0.055f, 0.075f);
            _hillK2 = new Vector2(Mathf.Cos(hAng2), Mathf.Sin(hAng2)) * Random.Range(0.105f, 0.135f);
            _hillK3 = new Vector2(Mathf.Cos(hAng3), Mathf.Sin(hAng3)) * Random.Range(0.17f, 0.22f);
            _hillAmp1 = Random.Range(0.58f, 0.78f);
            _hillAmp2 = Random.Range(0.34f, 0.48f);
            _hillAmp3 = Random.Range(0.16f, 0.26f);

            Topology = new IslandTopology(CurrentSeed, SampleRiverLat);
            _budget = GameConfig.ComputeMapResourceBudget();
            SelectProceduralRockyZones();

            // Set dynamic Town Hall placements at the symmetric Voronoi Heartland centroids
            Vector2 blueHomeXZ = Topology.GetZoneCentroidXZ(new Vector2Int(0, 0));
            Vector2 redHomeXZ = Topology.GetZoneCentroidXZ(new Vector2Int(4, 4));
            float thRadius = GameConfig.GetSpec(BuildingType.TownHall).FootprintRadius;
            float blueHomeY = SampleBuildingBaseHeight(blueHomeXZ.x, blueHomeXZ.y, thRadius);
            float redHomeY = SampleBuildingBaseHeight(redHomeXZ.x, redHomeXZ.y, thRadius);
            BlueTownHallPos = new Vector3(blueHomeXZ.x, blueHomeY, blueHomeXZ.y);
            RedTownHallPos = new Vector3(redHomeXZ.x, redHomeY, redHomeXZ.y);
            GameConfig.BlueTownHallPos = BlueTownHallPos;
            GameConfig.RedTownHallPos = RedTownHallPos;

            var worldRoot = new GameObject("SunnyDioramaWorld").transform;
            worldRoot.SetParent(transform, false);
            _worldRoot = worldRoot;

            // Single seamless sculpted 3D organic island mesh + continuous bilinear blended terrain texture
            Material sandMat = Palette.GetLit("SandCoast", Palette.SandCoast, 0.15f, 0f, "gravel", null, new Vector2(1.0f, 1.0f));

            _terrainMesh = ToyTerrainMeshFactory.CreateOrganicIslandTerrainMesh(
                112,
                96f,
                Topology.SamplePlayableRadius,
                Topology.SampleShoalRadius,
                SampleHeight);
            _terrainAlbedoTex = ToyTerrainMeshFactory.CreateOrganicIslandAlbedoTexture(
                1024,
                96f,
                Topology.SamplePlayableRadius,
                SampleHeight,
                (x, z) => Mathf.Abs(GetRiverSignedDistance(new Vector3(x, 0f, z))),
                CurrentSeed);
            _terrainMat = new Material(Palette.GetLit("OrganicIslandBase", Color.white, 0.10f, 0f));
            _terrainMat.name = "M_OrganicIslandSurface";
            _terrainMat.SetTexture("_BaseMap", _terrainAlbedoTex);

            GroundObject = new GameObject("IslandMeadowGround");
            GroundObject.transform.SetParent(worldRoot, false);
            var groundMf = GroundObject.AddComponent<MeshFilter>();
            groundMf.sharedMesh = _terrainMesh;
            var groundMr = GroundObject.AddComponent<MeshRenderer>();
            groundMr.sharedMaterial = _terrainMat;
            groundMr.shadowCastingMode = ShadowCastingMode.Off;
            groundMr.receiveShadows = true;
            var groundCol = GroundObject.AddComponent<MeshCollider>();
            groundCol.sharedMesh = _terrainMesh;

            Material seabedMat = Palette.GetLit("OceanSeabed", Palette.OceanDeepRich, 0.10f, 0f);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "OceanSeabed", new Vector3(0f, -1.78f, 0f), new Vector3(480f, 0.25f, 480f), Vector3.zero, seabedMat), ShadowCastingMode.Off, false);

            // Layered animated translucent ocean surface + caustic shimmer + organic coastal surf foam
            _oceanSurfaceMat = Palette.GetTransparent("OceanSurface", new Color(0.12f, 0.48f, 0.62f, 0.84f), 0.92f, "water_surface", null, 0);
            Mesh oceanMesh = ToyTerrainMeshFactory.CreateWaterPlaneMesh(480f, 480f, 32, 32, 28f);
            _oceanSurfaceTransform = ToyTerrainMeshFactory.CreateMeshObject(worldRoot, "OceanSurface", oceanMesh, new Vector3(0f, -1.04f, 0f), Quaternion.identity, _oceanSurfaceMat).transform;
            ProceduralMeshCombiner.SetShadowMode(_oceanSurfaceTransform.gameObject, ShadowCastingMode.Off, false);

            _oceanShimmerMat = Palette.GetTransparent("OceanShimmer", new Color(0.68f, 0.90f, 0.94f, 0.22f), 0.95f, "water_surface", null, 1);
            Mesh shimmerMesh = ToyTerrainMeshFactory.CreateWaterPlaneMesh(480f, 480f, 20, 20, 19f);
            _oceanShimmerTransform = ToyTerrainMeshFactory.CreateMeshObject(worldRoot, "OceanShimmer", shimmerMesh, new Vector3(0f, -0.99f, 0f), Quaternion.identity, _oceanShimmerMat).transform;
            ProceduralMeshCombiner.SetShadowMode(_oceanShimmerTransform.gameObject, ShadowCastingMode.Off, false);

            _coastalFoamMat = Palette.GetTransparent("CoastalFoam", new Color(0.96f, 0.99f, 1.0f, 0.62f), 0.45f, "water_foam", null, 2);
            _coastalFoamMesh = ToyTerrainMeshFactory.CreateOrganicCoastalFoamMesh(ang => Topology.SampleBeachRadius(ang) + 2.2f, 2.8f, 0.02f, 112);
            _coastalFoamTransform = ToyTerrainMeshFactory.CreateMeshObject(worldRoot, "CoastalFoam", _coastalFoamMesh, new Vector3(0f, -0.97f, 0f), Quaternion.identity, _coastalFoamMat).transform;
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

        private void OnDestroy()
        {
            DestroyProceduralWorldMeshes();
        }

        private void DestroyProceduralWorldMeshes()
        {
            DestroyUnityObj(ref _terrainMesh);
            DestroyUnityObj(ref _coastalFoamMesh);
            DestroyUnityObj(ref _riverBedMesh);
            DestroyUnityObj(ref _riverSurfaceMesh);
            DestroyUnityObj(ref _riverShimmerMesh);
            DestroyUnityObj(ref _terrainAlbedoTex);
            DestroyUnityObj(ref _terrainMat);
        }

        private static void DestroyUnityObj<T>(ref T obj) where T : UnityEngine.Object
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
            obj = null;
        }

        private void ClearWorldState()
        {
            DestroyProceduralWorldMeshes();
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
            StoneNodes.Clear();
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
            var centerCoord = new Vector2Int(2, 2);
            var flankCandidates = new List<Vector2Int>();
            var frontierCandidates = new List<Vector2Int>();

            foreach (Vector2Int z in Topology.AllZoneCoords)
            {
                if (z == centerCoord || z == new Vector2Int(0, 0) || z == new Vector2Int(4, 4)) continue;
                if (z.x + z.y >= 4) continue; // strict Blue logical half

                int hopB = Topology.GetHopFromBlue(z);
                if (hopB == 1) flankCandidates.Add(z);
                if (Topology.AreNeighbors(z, centerCoord)) frontierCandidates.Add(z);
            }

            Vector2Int flank = flankCandidates.Count > 0
                ? flankCandidates[Random.Range(0, flankCandidates.Count)]
                : new Vector2Int(1, 0);

            Vector2Int frontier = default;
            bool foundFrontier = false;
            for (int i = 0; i < frontierCandidates.Count; i++)
            {
                Vector2Int cand = frontierCandidates[(i + Random.Range(0, frontierCandidates.Count)) % frontierCandidates.Count];
                if (cand != flank)
                {
                    frontier = cand;
                    foundFrontier = true;
                    break;
                }
            }
            if (!foundFrontier)
            {
                frontier = flankCandidates.Count > 1 ? flankCandidates[1] : new Vector2Int(2, 1);
            }

            BlueInnerRockyZone = flank;
            RedInnerRockyZone = MirrorZone(flank);

            _rockyNeutralZones.Add(flank);
            _rockyNeutralZones.Add(MirrorZone(flank));
            _rockyNeutralZones.Add(frontier);
            _rockyNeutralZones.Add(MirrorZone(frontier));
            _rockyNeutralZones.Add(centerCoord);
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
                _riverSurfaceMat.SetTextureOffset(BaseMapPropId, new Vector2(0f, -_seaPhase * 0.24f));
            }
            if (_riverShimmerMat != null)
            {
                _riverShimmerMat.SetTextureOffset(BaseMapPropId, new Vector2(Mathf.Sin(_seaPhase * 0.45f) * 0.05f, -_seaPhase * 0.36f));
            }
            if (_oceanSurfaceMat != null)
            {
                _oceanSurfaceMat.SetTextureOffset(BaseMapPropId, new Vector2(_seaPhase * 0.032f, _seaPhase * 0.020f));
            }
            if (_oceanShimmerMat != null)
            {
                _oceanShimmerMat.SetTextureOffset(BaseMapPropId, new Vector2(-_seaPhase * 0.024f, _seaPhase * 0.038f));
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

        private Vector3 RiverPerpVec => Topology != null
            ? new Vector3(Topology.AxisDir.x, 0f, Topology.AxisDir.y)
            : new Vector3(0.70710678f, 0f, 0.70710678f);

        private Vector3 RiverDirVec => Topology != null
            ? new Vector3(Topology.RiverDir.x, 0f, Topology.RiverDir.y)
            : new Vector3(0.70710678f, 0f, -0.70710678f);

        private float SampleRiverLat(float s)
        {
            float raw = _riverBaseLat
                + Mathf.Cos(s * _riverFreq1 + _riverPhase1) * _riverAmp1
                + Mathf.Sin(s * _riverFreq2 + _riverPhase2) * _riverAmp2;
            return Mathf.Clamp(raw, 6.0f, 12.2f) * _riverSideSign;
        }

        public float GetRiverSignedDistance(Vector3 pos)
        {
            if (Topology != null)
            {
                return Topology.GetRiverSignedDistance(new Vector2(pos.x, pos.z), SampleRiverLat);
            }
            float s = (pos.x - pos.z) * 0.5f;
            float u = (pos.x + pos.z) * 0.70710678f;
            return u - SampleRiverLat(s);
        }

        private float SampleWavePlusRockyHeight(Vector2 p)
        {
            // Strictly even cosine harmonics => h(-x, -z) == h(x, z)
            float hWave = Mathf.Cos(Vector2.Dot(p, _hillK1)) * _hillAmp1
                + Mathf.Cos(Vector2.Dot(p, _hillK2)) * _hillAmp2
                + Mathf.Cos(Vector2.Dot(p, _hillK3)) * _hillAmp3;
            float y = 1.48f + hWave;

            // Symmetric elevation bumps on the 5 rocky neutral highland zones
            for (int i = 0; i < _rockyNeutralZones.Count; i++)
            {
                Vector2Int rz = _rockyNeutralZones[i];
                Vector2 c = Topology.GetZoneCentroidXZ(rz);
                float dSq = (p - c).sqrMagnitude;
                float boost = (rz.x == 2 && rz.y == 2) ? 2.45f : 1.75f;
                y += boost * Mathf.Exp(-dSq / (2f * 11.5f * 11.5f));
            }

            return y;
        }

        /// <summary>
        /// Evaluates 180-degree symmetric interior rolling hill elevation (excluding river & coastal carving)
        /// with gentle buildable terrace clearings around all 25 symmetric Voronoi zone centroids.
        /// </summary>
        public float SampleSymmetricLandHeight(float x, float z)
        {
            Vector2 p = new Vector2(x, z);
            float y = SampleWavePlusRockyHeight(p);

            // Gentle symmetric buildable terracing around every zone centroid (0..12 cover all 25 zones via +-c)
            float bestDist = float.MaxValue;
            Vector2 bestCent = Vector2.zero;
            float terraceRadius = 7.2f;

            for (int idx = 0; idx <= 12; idx++)
            {
                Vector2Int coord = new Vector2Int(idx / GameConfig.ZoneGridCount, idx % GameConfig.ZoneGridCount);
                Vector2 c = Topology.GetZoneCentroidXZ(coord);
                float d = idx == 12 ? p.magnitude : Mathf.Min((p - c).magnitude, (p + c).magnitude);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestCent = c;
                }
            }

            float radius = bestCent.sqrMagnitude > 1f && (Topology.GetZoneCentroidXZ(new Vector2Int(0, 0)) - bestCent).sqrMagnitude < 1f
                ? 10.5f
                : terraceRadius;
            float flatCore = radius > 8f ? 3.6f : 2.6f;
            if (bestDist < radius)
            {
                float plateauY = SampleWavePlusRockyHeight(bestCent);
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((bestDist - flatCore) / (radius - flatCore)));
                y = Mathf.Lerp(plateauY, y, t);
            }

            return y;
        }

        /// <summary>
        /// Evaluates continuous 3D diorama island terrain elevation including rolling hills,
        /// rocky highland peaks, carved river valley, and sloped sandy beaches down to ocean seabed.
        /// </summary>
        public float SampleHeight(float x, float z)
        {
            if (Topology == null) return 0f;

            float y = SampleSymmetricLandHeight(x, z);

            float r = Mathf.Sqrt(x * x + z * z);
            float ang = r > 0.001f ? Mathf.Atan2(z, x) : 0f;
            float playR = Topology.SamplePlayableRadius(ang);
            float beachR = Topology.SampleBeachRadius(ang);
            float shoalR = Topology.SampleShoalRadius(ang);

            // Smooth river valley carving extending cleanly down into ocean beach estuaries
            if (r < beachR + 3.0f)
            {
                float absRiv = Mathf.Abs(GetRiverSignedDistance(new Vector3(x, 0f, z)));
                if (absRiv < 13.8f)
                {
                    float estuaryDrop = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - (playR - 4.0f)) / Mathf.Max(1f, (beachR + 2.5f) - (playR - 4.0f))));
                    float bedFloor = Mathf.Lerp(-0.38f, -1.28f, estuaryDrop);
                    float bankFloor = Mathf.Lerp(0.50f, -0.55f, estuaryDrop);
                    float targetRivY = absRiv <= 1.95f
                        ? bedFloor
                        : Mathf.Lerp(bedFloor, bankFloor, Mathf.SmoothStep(0f, 1f, (absRiv - 1.95f) / 1.55f));
                    float valleyBlend = absRiv <= 3.5f ? 0f : Mathf.SmoothStep(0f, 1f, (absRiv - 3.5f) / 10.3f);
                    y = Mathf.Lerp(targetRivY, y, valleyBlend);
                }
            }

            // Smooth organic shore descent across beach & underwater shoal
            if (r > playR - 2.6f)
            {
                if (r <= playR)
                {
                    float tCoast = Mathf.SmoothStep(0f, 1f, (r - (playR - 2.6f)) / 2.6f);
                    y = Mathf.Lerp(y, Mathf.Min(y, 0.42f), tCoast);
                }
                else if (r <= beachR + 2.5f)
                {
                    float edgeY = Mathf.Min(y, 0.42f);
                    float tBeach = Mathf.SmoothStep(0f, 1f, (r - playR) / (beachR + 2.5f - playR));
                    y = Mathf.Lerp(edgeY, -1.10f, tBeach);
                }
                else
                {
                    float tShoal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - (beachR + 2.5f)) / Mathf.Max(1f, shoalR - (beachR + 2.5f))));
                    y = Mathf.Lerp(-1.10f, -1.68f, tShoal);
                }
            }

            return y;
        }

        /// <summary>
        /// Returns the lowest terrain elevation across the building's footprint center, inner ring,
        /// and outer perimeter corners minus a small burial margin, so downhill corners touch ground
        /// while uphill corners embed naturally into slopes with zero floating gaps or artificial plinths.
        /// </summary>
        public float SampleBuildingBaseHeight(float x, float z, float footprintRadius)
        {
            float minY = SampleHeight(x, z);
            if (Topology == null) return minY - 0.06f;

            float outerR = Mathf.Max(0.85f, footprintRadius * 0.58f);
            float innerR = outerR * 0.55f;
            for (int i = 0; i < 8; i++)
            {
                float ang = i * (Mathf.PI * 0.25f);
                float cs = Mathf.Cos(ang);
                float sn = Mathf.Sin(ang);
                minY = Mathf.Min(minY, SampleHeight(x + cs * outerR, z + sn * outerR));
                minY = Mathf.Min(minY, SampleHeight(x + cs * innerR, z + sn * innerR));
            }
            return minY - 0.06f;
        }

        public float SampleWalkHeight(float x, float z)
        {
            var pos = new Vector3(x, 0f, z);
            if (IsOnBridge(pos, out float deckY, out _)) return deckY;
            return SampleHeight(x, z);
        }

        public float SampleSlopeDegrees(float x, float z)
        {
            const float eps = 0.75f;
            float hx0 = SampleHeight(x - eps, z);
            float hx1 = SampleHeight(x + eps, z);
            float hz0 = SampleHeight(x, z - eps);
            float hz1 = SampleHeight(x, z + eps);
            float dx = (hx1 - hx0) / (eps * 2f);
            float dz = (hz1 - hz0) / (eps * 2f);
            return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
        }

        public bool IsInsidePlayableIsland(Vector3 pos, float margin = 0f)
        {
            if (Topology != null) return Topology.IsInsidePlayableIsland(pos, margin);
            return Mathf.Abs(pos.x) <= GameConfig.PlayableHalfExtent - margin && Mathf.Abs(pos.z) <= GameConfig.PlayableHalfExtent - margin;
        }

        public Vector3 ClampInsidePlayableIsland(Vector3 pos, float margin = 1.4f)
        {
            if (Topology != null) return Topology.ClampInsidePlayableIsland(pos, margin);
            pos.x = Mathf.Clamp(pos.x, -GameConfig.PlayableHalfExtent + margin, GameConfig.PlayableHalfExtent - margin);
            pos.z = Mathf.Clamp(pos.z, -GameConfig.PlayableHalfExtent + margin, GameConfig.PlayableHalfExtent - margin);
            return pos;
        }

        private Vector3 Grounded(Vector3 pos, float yOffset = 0f)
        {
            pos.y = SampleHeight(pos.x, pos.z) + yOffset;
            return pos;
        }

        private Vector3 KeepOnSideOfRiver(Vector3 candidate, float sideSign, float bankMargin)
        {
            float signed = GetRiverSignedDistance(candidate);
            if (sideSign < 0f && signed > -bankMargin)
            {
                candidate -= RiverPerpVec * (signed + bankMargin);
            }
            else if (sideSign > 0f && signed < bankMargin)
            {
                candidate += RiverPerpVec * (bankMargin - signed);
            }
            return ClampInsidePlayableIsland(candidate, 2.2f);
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
                    deckY = 0.36f + t * 0.44f;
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
            candidate += RiverPerpVec * (safeSigned - signedDist);
            return ClampInsidePlayableIsland(candidate, 1.4f);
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

        public Vector2Int WorldToZoneCoord(Vector3 pos)
        {
            if (Topology != null) return Topology.WorldToZone(pos);
            int gx = Mathf.Clamp(Mathf.FloorToInt((pos.x - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
            int gz = Mathf.Clamp(Mathf.FloorToInt((pos.z - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
            return new Vector2Int(gx, gz);
        }

        public static Vector2Int WorldToZoneCoordFallback(Vector3 pos)
        {
            int gx = Mathf.Clamp(Mathf.FloorToInt((pos.x - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
            int gz = Mathf.Clamp(Mathf.FloorToInt((pos.z - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
            return new Vector2Int(gx, gz);
        }

        public bool HasRiverInZone(Vector2Int zone)
        {
            for (int i = 0; i < _riverSamples.Count; i++)
            {
                if (WorldToZoneCoord(_riverSamples[i]) == zone) return true;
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

            // Organic sculpted sandbars and craggy coastal boulders placed strictly outside curved coastline
            float[] coveAngles = { -2.45f, -1.05f, 0.25f, 0.88f, 2.15f, -0.42f };
            for (int i = 0; i < coveAngles.Length; i++)
            {
                float ang = coveAngles[i];
                float rCove = Topology.SampleBeachRadius(ang) - 1.2f;
                Vector3 covePos = new Vector3(Mathf.Cos(ang) * rCove, -0.78f, Mathf.Sin(ang) * rCove);
                Mesh coveMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(500 + i, 9.2f, 7.2f, 0.22f, -0.22f, 20);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"SandCove_{i}", coveMesh, covePos, Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f), patchSandMat), ShadowCastingMode.Off, true);

                Mesh boulderMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(520 + i, 1.55f, 1.25f, 1.35f, 0.24f, 0.32f);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"CoastBoulder_{i}", boulderMesh, covePos + new Vector3(2.4f, 0.10f, 1.1f), Quaternion.Euler(0f, i * 37f, 0f), i % 2 == 0 ? rockLight : rockDark);
            }

            // 1. Southwest Lighthouse Islet (outside beach shoal)
            float lhAng = Mathf.Atan2(-Topology.AxisDir.y, -Topology.AxisDir.x) - 0.58f;
            float lhRad = Topology.SampleShoalRadius(lhAng) + 16f;
            Vector3 lhPos = new Vector3(Mathf.Cos(lhAng) * lhRad, -0.65f, Mathf.Sin(lhAng) * lhRad);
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

            // 2. Three additional scenic pine & rock islets orbiting outside the coastal shoals
            float[] isletAngles = { lhAng + Mathf.PI, lhAng + 1.55f, lhAng - 1.55f };
            Vector3[] islets = new Vector3[3];
            for (int i = 0; i < 3; i++)
            {
                float rIso = Topology.SampleShoalRadius(isletAngles[i]) + 15f;
                islets[i] = new Vector3(Mathf.Cos(isletAngles[i]) * rIso, -0.7f, Mathf.Sin(isletAngles[i]) * rIso);
            }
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
            Vector3[] boatSpots = new Vector3[3];
            float[] boatAngles = { lhAng + 0.72f, lhAng + Mathf.PI + 0.75f, lhAng + 2.35f };
            for (int i = 0; i < 3; i++)
            {
                float rBoat = Topology.SampleShoalRadius(boatAngles[i]) + 14f;
                boatSpots[i] = new Vector3(Mathf.Cos(boatAngles[i]) * rBoat, -0.92f, Mathf.Sin(boatAngles[i]) * rBoat);
            }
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

            // Sample continuous procedural centerline along rotated RiverDir clipped strictly to the organic beach mouths
            Vector3 perp = RiverPerpVec;
            Vector3 rDirVec = RiverDirVec;
            float sMin = 0f;
            float sMax = 0f;
            for (float probe = 0f; probe <= 110f; probe += 0.5f)
            {
                Vector3 p = rDirVec * (-probe) + perp * SampleRiverLat(-probe);
                float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                float ang = r > 0.001f ? Mathf.Atan2(p.z, p.x) : 0f;
                if (r > Topology.SampleBeachRadius(ang) + 2.2f) break;
                sMin = -probe;
            }
            for (float probe = 0f; probe <= 110f; probe += 0.5f)
            {
                Vector3 p = rDirVec * probe + perp * SampleRiverLat(probe);
                float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                float ang = r > 0.001f ? Mathf.Atan2(p.z, p.x) : 0f;
                if (r > Topology.SampleBeachRadius(ang) + 2.2f) break;
                sMax = probe;
            }

            int segments = 96;
            Vector3[] riverPoints = new Vector3[segments + 1];
            float[] riverWidthScales = new float[segments + 1];
            _riverSamples.Clear();
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float s = Mathf.Lerp(sMin, sMax, t);
                float lat = SampleRiverLat(s);
                Vector3 pos = rDirVec * s + perp * lat;
                float r = Mathf.Sqrt(pos.x * pos.x + pos.z * pos.z);
                float ang = r > 0.001f ? Mathf.Atan2(pos.z, pos.x) : 0f;
                float playR = Topology.SamplePlayableRadius(ang);
                float beachR = Topology.SampleBeachRadius(ang);

                float estuaryStart = playR - 5.5f;
                float estuaryEnd = beachR + 2.2f;
                if (r > estuaryStart)
                {
                    float estuaryT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - estuaryStart) / Mathf.Max(1f, estuaryEnd - estuaryStart)));
                    pos.y = Mathf.Lerp(0f, -1.18f, estuaryT);
                    riverWidthScales[i] = Mathf.Lerp(1.0f, 1.36f, estuaryT);
                }
                else
                {
                    pos.y = 0f;
                    riverWidthScales[i] = 1.0f;
                }

                riverPoints[i] = pos;
                if (IsInsidePlayableIsland(pos, 0f))
                {
                    _riverSamples.Add(new Vector3(pos.x, 0f, pos.z));
                    if (i % 2 == 0)
                    {
                        BlockedLandmarks.Add(new Vector4(pos.x, pos.z, 2.5f, 1f));
                    }
                }
            }

            // 1. Submerged stony river channel liner tucked softly beneath the sculpted terrain banks (zero proud borders)
            _riverBedMesh = ToyTerrainMeshFactory.CreateRiverChannelMesh(riverPoints, 2.18f, 1.92f, 1.62f, -0.05f, -0.22f);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverBed", _riverBedMesh, Vector3.zero, Quaternion.identity, riverBedMat), ShadowCastingMode.Off, true);

            // 2. Translucent animated flowing river water & shimmer tucked cleanly into banks and flaring beneath ocean at mouths
            _riverSurfaceMesh = ToyTerrainMeshFactory.CreateRiverWaterMesh(riverPoints, 2.18f, 0.045f, -0.020f, 0.20f, riverWidthScales);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverSurface", _riverSurfaceMesh, Vector3.zero, Quaternion.identity, _riverSurfaceMat), ShadowCastingMode.Off, false);

            _riverShimmerMesh = ToyTerrainMeshFactory.CreateRiverWaterMesh(riverPoints, 1.85f, 0.054f, 0.00f, 0.15f, riverWidthScales);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverShimmer", _riverShimmerMesh, Vector3.zero, Quaternion.identity, _riverShimmerMat), ShadowCastingMode.Off, false);

            // 5 Handcrafted Wooden Arch Bridges placed dynamically within playable span with >= 16m spacing
            Bridges.Clear();
            float sOuter = Mathf.Min(48f, Topology.MinPlayableRadius * 0.72f);
            float sInner = sOuter * 0.50f;
            float[] bridgeS =
            {
                -sOuter + Random.Range(-3.0f, 3.0f),
                -sInner + Random.Range(-3.5f, 3.5f),
                Random.Range(-4.0f, 4.0f),
                sInner + Random.Range(-3.5f, 3.5f),
                sOuter + Random.Range(-3.0f, 3.0f)
            };
            for (int b = 0; b < bridgeS.Length; b++)
            {
                float s = bridgeS[b];
                float lat = SampleRiverLat(s);
                Vector3 center = rDirVec * s + perp * lat;
                float sNext = s + 1.5f;
                float latNext = SampleRiverLat(sNext);
                Vector3 riverDir = (rDirVec * sNext + perp * latNext - center).normalized;
                Vector3 crossDir = Vector3.Cross(Vector3.up, riverDir).normalized;
                if (Vector3.Dot(crossDir, perp) < 0f) crossDir = -crossDir;
                float crossYaw = Quaternion.LookRotation(crossDir).eulerAngles.y;

                Bridges.Add(new BridgeInfo
                {
                    Center = center,
                    BlueBankEntry = Grounded(center - crossDir * 4.45f),
                    RedBankEntry = Grounded(center + crossDir * 4.45f),
                    CrossDir = crossDir,
                    RiverDir = riverDir,
                    HalfWidth = 1.80f,
                    HalfLength = 3.95f
                });

                var bridge = new GameObject($"WoodenBridge_{b}").transform;
                bridge.SetParent(riverRoot, false);
                bridge.position = center + Vector3.up * 0.14f;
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

                Vector3 tan = (riverPoints[i + 1] - riverPoints[i - 1]);
                tan.y = 0f;
                tan.Normalize();
                Vector3 sideVec = new Vector3(tan.z, 0f, -tan.x);
                float sideSign = (i % 8 == 0) ? 1f : -1f;
                Vector3 bankSpot = new Vector3(c.x, 0f, c.z) + sideVec * (sideSign * 2.42f);
                if (!IsInsidePlayableIsland(bankSpot, 3.0f)) continue;
                bankSpot.y = SampleHeight(bankSpot.x, bankSpot.z) - 0.04f;

                Mesh reedMesh = ToyTerrainMeshFactory.CreateReedClumpMesh(820 + (i % 6), 0.34f, 0.78f, 7);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, $"ReedClump_{i}", reedMesh, bankSpot, Quaternion.Euler(0f, i * 47f, 0f), reedMat), ShadowCastingMode.Off, true);
                if (i % 8 == 4)
                {
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(riverRoot, PrimitiveType.Capsule, $"Cattail_{i}", bankSpot + new Vector3(0.12f, 0.68f, -0.08f), new Vector3(0.08f, 0.14f, 0.08f), new Vector3(8f, i * 22f, -6f), cattailMat), ShadowCastingMode.Off, false);
                }
                if (i % 12 == 0)
                {
                    Vector3 stoneSpot = new Vector3(c.x, 0f, c.z) - sideVec * (sideSign * 2.08f);
                    if (!IsInsidePlayableIsland(stoneSpot, 3.0f)) continue;
                    stoneSpot.y = SampleHeight(stoneSpot.x, stoneSpot.z) - 0.02f;
                    Mesh wetStone = ToyTerrainMeshFactory.CreateFacetedRockMesh(840 + (i % 4), 0.34f, 0.22f, 0.30f, 0.28f, 0.30f);
                    ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, $"RiverStone_{i}", wetStone, stoneSpot, Quaternion.Euler(0f, i * 33f, 0f), wetRockMat), ShadowCastingMode.Off, true);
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

            // Main cobblestone King's Highway linking dynamic Blue & Red Heartlands via the Center Bridge
            _roadSamples.Clear();
            float wobA = Random.Range(-3.0f, 3.0f);
            float wobB = Random.Range(-3.0f, 3.0f);
            Vector3 perpW = RiverPerpVec;
            Vector3 rDirW = RiverDirVec;
            Vector3 blueStart = BlueTownHallPos - new Vector3(0f, 0f, 3.2f);
            Vector3 redStart = RedTownHallPos - new Vector3(0f, 0f, 3.2f);

            Vector3 cbBlue = centerBridge.Center - centerBridge.CrossDir * 2.95f;
            Vector3 cbBluePre = KeepOnSideOfRiver(centerBridge.Center - centerBridge.CrossDir * 6.0f, -1f, 4.4f);
            Vector3 cbRed = centerBridge.Center + centerBridge.CrossDir * 2.95f;
            Vector3 cbRedPre = KeepOnSideOfRiver(centerBridge.Center + centerBridge.CrossDir * 6.0f, 1f, 4.4f);

            Vector3[] kingsWest =
            {
                blueStart,
                KeepOnSideOfRiver(Vector3.Lerp(blueStart, cbBluePre, 0.30f) + rDirW * wobA, -1f, 4.8f),
                KeepOnSideOfRiver(Vector3.Lerp(blueStart, cbBluePre, 0.62f) - rDirW * wobB, -1f, 4.8f),
                KeepOnSideOfRiver(Vector3.Lerp(blueStart, cbBluePre, 0.84f) + rDirW * (wobA * 0.5f), -1f, 4.8f),
                cbBluePre,
                cbBlue
            };
            CreateRoadRibbon(roadRoot, "Road_KingsHighway_West", kingsWest, 2.45f, 0.056f, 0.55f, cobbleRoadMat);

            Vector3[] kingsEast =
            {
                cbRed,
                cbRedPre,
                KeepOnSideOfRiver(Vector3.Lerp(cbRedPre, redStart, 0.22f) - rDirW * (wobB * 0.5f), 1f, 4.8f),
                KeepOnSideOfRiver(Vector3.Lerp(cbRedPre, redStart, 0.48f) + rDirW * wobA, 1f, 4.8f),
                KeepOnSideOfRiver(Vector3.Lerp(cbRedPre, redStart, 0.74f) - rDirW * wobB, 1f, 4.8f),
                redStart
            };
            CreateRoadRibbon(roadRoot, "Road_KingsHighway_East", kingsEast, 2.45f, 0.056f, 0.55f, cobbleRoadMat);

            // Dynamic country dirt trails branching from Heartlands to outlying flank bridges
            Vector3 ebPre = KeepOnSideOfRiver(eastBridge.Center - eastBridge.CrossDir * 6.0f, -1f, 4.4f);
            Vector3 blueEastMid = KeepOnSideOfRiver(Vector3.Lerp(blueStart, ebPre, 0.52f) + rDirW * Random.Range(3.5f, 7.5f), -1f, 4.8f);
            Vector3[] blueQuarry =
            {
                blueStart,
                KeepOnSideOfRiver(Vector3.Lerp(blueStart, blueEastMid, 0.48f), -1f, 4.8f),
                blueEastMid,
                KeepOnSideOfRiver(Vector3.Lerp(blueEastMid, ebPre, 0.52f), -1f, 4.8f),
                ebPre,
                eastBridge.Center - eastBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_BlueQuarry", blueQuarry, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            Vector3 wbPre = KeepOnSideOfRiver(westBridge.Center - westBridge.CrossDir * 6.0f, -1f, 4.4f);
            Vector3 blueWestMid = KeepOnSideOfRiver(Vector3.Lerp(blueStart, wbPre, 0.52f) - rDirW * Random.Range(3.5f, 7.5f), -1f, 4.8f);
            Vector3[] blueForest =
            {
                blueStart,
                KeepOnSideOfRiver(Vector3.Lerp(blueStart, blueWestMid, 0.48f), -1f, 4.8f),
                blueWestMid,
                KeepOnSideOfRiver(Vector3.Lerp(blueWestMid, wbPre, 0.52f), -1f, 4.8f),
                wbPre,
                westBridge.Center - westBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_BlueForest", blueForest, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            Vector3 wbRedPre = KeepOnSideOfRiver(westBridge.Center + westBridge.CrossDir * 6.0f, 1f, 4.4f);
            Vector3 redWestMid = KeepOnSideOfRiver(Vector3.Lerp(redStart, wbRedPre, 0.52f) - rDirW * Random.Range(3.5f, 7.5f), 1f, 4.8f);
            Vector3[] redQuarry =
            {
                redStart,
                KeepOnSideOfRiver(Vector3.Lerp(redStart, redWestMid, 0.48f), 1f, 4.8f),
                redWestMid,
                KeepOnSideOfRiver(Vector3.Lerp(redWestMid, wbRedPre, 0.52f), 1f, 4.8f),
                wbRedPre,
                westBridge.Center + westBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_RedQuarry", redQuarry, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            Vector3 ebRedPre = KeepOnSideOfRiver(eastBridge.Center + eastBridge.CrossDir * 6.0f, 1f, 4.4f);
            Vector3 redEastMid = KeepOnSideOfRiver(Vector3.Lerp(redStart, ebRedPre, 0.52f) + rDirW * Random.Range(3.5f, 7.5f), 1f, 4.8f);
            Vector3[] redForest =
            {
                redStart,
                KeepOnSideOfRiver(Vector3.Lerp(redStart, redEastMid, 0.48f), 1f, 4.8f),
                redEastMid,
                KeepOnSideOfRiver(Vector3.Lerp(redEastMid, ebRedPre, 0.52f), 1f, 4.8f),
                ebRedPre,
                eastBridge.Center + eastBridge.CrossDir * 2.95f
            };
            CreateRoadRibbon(roadRoot, "Road_RedForest", redForest, 1.80f, 0.040f, 0.48f, dirtRoadMat);

            // Organic cobblestone plazas under Blue & Red Town Hall approaches (grounded on rolling terrain)
            Mesh bluePlaza = ToyTerrainMeshFactory.CreateOrganicPatchMesh(310, 4.6f, 3.8f, 0.046f, -0.02f, 20);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(roadRoot, "BlueTownPlaza", bluePlaza, Grounded(BlueTownHallPos + new Vector3(0f, 0f, -1.6f)), Quaternion.identity, cobblePadMat), ShadowCastingMode.Off, true);
            Mesh redPlaza = ToyTerrainMeshFactory.CreateOrganicPatchMesh(311, 4.6f, 3.8f, 0.046f, -0.02f, 20);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(roadRoot, "RedTownPlaza", redPlaza, Grounded(RedTownHallPos + new Vector3(0f, 0f, -1.6f)), Quaternion.identity, cobblePadMat), ShadowCastingMode.Off, true);

            // Handcrafted roadside milestones & wooden signposts along active highway
            Vector3 signA = KeepOnSideOfRiver(Vector3.Lerp(blueStart, cbBluePre, 0.65f) - rDirW * 2.4f, -1f, 5.0f);
            Vector3 signB = KeepOnSideOfRiver(Vector3.Lerp(cbRedPre, redStart, 0.35f) + rDirW * 2.4f, 1f, 5.0f);
            AddRoadSignpost(roadRoot, Grounded(signA), 38f, signWood, signBoard, cliffMid);
            AddRoadSignpost(roadRoot, Grounded(signB), -142f, signWood, signBoard, cliffMid);
            Vector3[] milestones =
            {
                KeepOnSideOfRiver(Vector3.Lerp(blueStart, cbBluePre, 0.34f) + rDirW * 2.0f, -1f, 4.6f),
                Grounded(centerBridge.Center + centerBridge.RiverDir * 3.8f + centerBridge.CrossDir * 4.5f),
                KeepOnSideOfRiver(Vector3.Lerp(cbRedPre, redStart, 0.68f) - rDirW * 2.0f, 1f, 4.6f)
            };
            for (int m = 0; m < milestones.Length; m++)
            {
                Mesh stonePost = ToyTerrainMeshFactory.CreateFacetedRockMesh(320 + m, 0.22f, 0.56f, 0.20f, 0.22f, 0.25f);
                ToyTerrainMeshFactory.CreateMeshObject(roadRoot, $"RoadMilestone_{m}", stonePost, Grounded(milestones[m]), Quaternion.Euler(0f, m * 42f, 0f), m % 2 == 0 ? cliffMid : cliffSand);
            }

            // Sculpted craggy multi-peak granite cliffs on all neutral rocky Voronoi zones
            Vector2Int[] rockyZones = GetRockyNeutralZones();
            for (int i = 0; i < rockyZones.Length; i++)
            {
                Vector2Int z = rockyZones[i];
                Vector3 c = ZoneCenter(z);
                int zSeed = 100 + z.x * 13 + z.y * 29;

                // Pick cliff spot tucked cleanly toward outer corner inside Voronoi polygon away from center, river & roads
                int cornerShift = Random.Range(0, 4);
                Vector3 cliffPos = Topology.ClampInsideZone(c + new Vector3(9.5f, 0f, 9.5f), z, 3.8f);
                bool foundCliff = false;
                for (int k = 0; k < 12; k++)
                {
                    float ang = ((k + cornerShift) / 12f) * Mathf.PI * 2f;
                    Vector3 cand = c + new Vector3(Mathf.Cos(ang) * 10.5f, 0f, Mathf.Sin(ang) * 10.5f);
                    cand = Topology.ClampInsideZone(cand, z, 3.6f);
                    if (PlanarDist(c, cand) < 7.5f) continue;
                    if (!IsNearRiver(cand, 5.0f) && !IsNearRoad(cand, 4.2f) && IsInsidePlayableIsland(cand, 3.8f))
                    {
                        cliffPos = cand;
                        foundCliff = true;
                        break;
                    }
                }
                if (!foundCliff)
                {
                    for (int k = 0; k < 12; k++)
                    {
                        float ang = ((k + cornerShift) / 12f) * Mathf.PI * 2f;
                        Vector3 cand = Topology.ClampInsideZone(c + new Vector3(Mathf.Cos(ang) * 8.2f, 0f, Mathf.Sin(ang) * 8.2f), z, 3.2f);
                        if (PlanarDist(c, cand) < 6.2f) continue;
                        if (!IsNearRiver(cand, 3.6f) && IsInsidePlayableIsland(cand, 3.2f))
                        {
                            cliffPos = cand;
                            break;
                        }
                    }
                }
                cliffPos.y = SampleHeight(cliffPos.x, cliffPos.z) - 0.24f;

                float scaleH = z == new Vector2Int(2, 2) ? 1.32f : 1.0f;
                var mound = new GameObject($"RockyCliff_{z.x}_{z.y}").transform;
                mound.SetParent(roadRoot, false);
                mound.position = cliffPos;

                Mesh mainPeak = ToyTerrainMeshFactory.CreateFacetedRockMesh(zSeed + 1, 2.35f, 2.95f * scaleH, 2.05f, 0.22f, 0.34f);
                ToyTerrainMeshFactory.CreateMeshObject(mound, "CliffPeakMain", mainPeak, Vector3.zero, Quaternion.Euler(0f, i * 31f, 0f), cliffDark);

                Mesh shoulderW = ToyTerrainMeshFactory.CreateFacetedRockMesh(zSeed + 2, 1.75f, 2.05f * scaleH, 1.55f, 0.24f, 0.32f);
                ToyTerrainMeshFactory.CreateMeshObject(mound, "CliffShoulderW", shoulderW, new Vector3(-1.35f, -0.10f, 0.55f), Quaternion.Euler(4f, i * 53f, -5f), cliffMid);

                Mesh shoulderE = ToyTerrainMeshFactory.CreateFacetedRockMesh(zSeed + 3, 1.60f, 1.75f * scaleH, 1.48f, 0.24f, 0.30f);
                ToyTerrainMeshFactory.CreateMeshObject(mound, "CliffShoulderE", shoulderE, new Vector3(1.28f, -0.10f, -0.62f), Quaternion.Euler(-4f, i * 19f, 6f), cliffSand);

                Mesh buttressN = ToyTerrainMeshFactory.CreateFacetedRockMesh(zSeed + 4, 1.40f, 1.22f * scaleH, 1.32f, 0.26f, 0.33f);
                ToyTerrainMeshFactory.CreateMeshObject(mound, "CliffMossButtress", buttressN, new Vector3(-0.35f, -0.12f, -1.45f), Quaternion.Euler(0f, 72f + i * 17f, 0f), cliffMoss);

                for (int sc = 0; sc < 5; sc++)
                {
                    float ang = (sc / 5f) * Mathf.PI * 2f + i * 0.4f;
                    float dist = 2.15f + (sc % 2) * 0.55f;
                    Mesh scree = ToyTerrainMeshFactory.CreateFacetedRockMesh(zSeed + 20 + sc, 0.58f, 0.44f, 0.50f, 0.26f, 0.34f);
                    Vector3 screeOff = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                    screeOff.y = SampleHeight(cliffPos.x + screeOff.x, cliffPos.z + screeOff.z) - cliffPos.y - 0.08f;
                    ToyTerrainMeshFactory.CreateMeshObject(
                        mound,
                        $"TalusBoulder_{sc}",
                        scree,
                        screeOff,
                        Quaternion.Euler(0f, sc * 64f, 0f),
                        sc % 2 == 0 ? cliffMid : cliffDark);
                }

                BlockedLandmarks.Add(new Vector4(cliffPos.x, cliffPos.z, 3.8f, 2f));
            }

            // Organic undulating meadow patches & wildflower clusters grounded across 3D terrain
            float rSpan = Topology.MaxPlayableRadius - 4f;
            for (int i = 0; i < 42; i++)
            {
                Vector3 pos = new Vector3(Random.Range(-rSpan, rSpan), 0f, Random.Range(-rSpan, rSpan));
                if (!IsInsidePlayableIsland(pos, 3.5f)) continue;
                if (Vector3.Distance(pos, BlueTownHallPos) < 9f || Vector3.Distance(pos, RedTownHallPos) < 9f) continue;
                if (IsNearRiver(pos, 4.2f)) continue;
                pos.y = SampleHeight(pos.x, pos.z) + 0.01f;

                float r = Random.Range(2.4f, 4.8f);
                Mesh knollMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(700 + (i % 10), r, r * 0.84f, 0.022f, -0.02f, 18);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(roadRoot, $"GrassKnoll_{i}", knollMesh, pos, Quaternion.Euler(0f, i * 29f, 0f), i % 3 == 0 ? highGrass : altGrass), ShadowCastingMode.Off, true);

                if (i % 2 == 0)
                {
                    AddFlowerCluster(roadRoot, Grounded(pos + new Vector3(Random.Range(-1.8f, 1.8f), 0f, Random.Range(-1.8f, 1.8f)), 0.02f));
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
                    if (IsOnBridge(c, out float deckY, out _))
                    {
                        for (int k = 0; k < 5; k++)
                        {
                            verts[r * 5 + k].y += deckY;
                        }
                        continue;
                    }
                    if (IsInRiverWater(c))
                    {
                        Vector3 nudged = KeepOnSideOfRiver(c, bridgeSideSign, 3.2f);
                        Vector3 shift = nudged - c;
                        shift.y = 0f;
                        for (int k = 0; k < 5; k++)
                        {
                            verts[r * 5 + k] += shift;
                        }
                    }

                    // Drape all 5 cross-section vertices directly onto 3D rolling terrain height
                    for (int k = 0; k < 5; k++)
                    {
                        Vector3 wk = verts[r * 5 + k];
                        verts[r * 5 + k].y += SampleHeight(wk.x, wk.z);
                    }
                }
                mesh.vertices = verts;
                mesh.RecalculateNormals();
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
                Vector3 pos = Topology.ClampInsideZone(center + candidates[k] + new Vector3(Random.Range(-1.0f, 1.0f), 0f, Random.Range(-1.0f, 1.0f)), zone, 3.0f);
                if (!IsSpotClearForNode(pos, 3.6f) || IsNearRoad(pos, 2.1f)) continue;
                SpawnStone(parent, Grounded(pos), nodeAmounts[placed]);
                placed++;
            }

            // Ring fallback guarantees every planned stone node always spawns on valid dry ground inside polygon
            for (int ring = 0; ring < 48 && placed < nodeAmounts.Length; ring++)
            {
                float ang = (ring / 16f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                float rad = 4.6f + (ring / 16) * 3.8f;
                Vector3 pos = Topology.ClampInsideZone(center + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad), zone, 2.4f);
                if (!IsSpotClearForNode(pos, 2.6f)) continue;
                SpawnStone(parent, Grounded(pos), nodeAmounts[placed]);
                placed++;
            }

            // Relaxed emergency fallback so exact zone stone budget is never truncated on irregular coastal cells
            for (int ring = 0; ring < 72 && placed < nodeAmounts.Length; ring++)
            {
                float ang = (ring / 24f) * Mathf.PI * 2f;
                float rad = 4.0f + (ring / 24) * 4.0f;
                Vector3 pos = Topology.ClampInsideZone(center + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad), zone, 2.0f);
                if (!IsInsidePlayableIsland(pos, 1.8f) || IsNearRiver(pos, 1.4f)) continue;
                SpawnStone(parent, Grounded(pos), nodeAmounts[placed]);
                placed++;
            }

            if (placed < nodeAmounts.Length)
            {
                Vector3 fallbackPos = Topology.ClampInsideZone(KeepOnSideOfRiver(center + new Vector3(4.2f, 0f, -4.2f), zone.x + zone.y < 4 ? -1f : 1f, 3.2f), zone, 1.8f);
                while (placed < nodeAmounts.Length)
                {
                    SpawnStone(parent, Grounded(fallbackPos + new Vector3(placed * 1.4f, 0f, 0f)), nodeAmounts[placed]);
                    placed++;
                }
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
            Vector2Int blueHomeCoord = new Vector2Int(0, 0);
            while (blueStarter < targetStarterTrees && starterAttempts < 100)
            {
                starterAttempts++;
                float ang = starterAttempts <= 16
                    ? (blueStarter / (float)targetStarterTrees) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f)
                    : Random.Range(0f, Mathf.PI * 2f);
                float rad = starterAttempts <= 16 ? Random.Range(7.8f, 11.5f) : Random.Range(6.8f, 12.8f);
                Vector3 off = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                Vector3 bluePos = Topology.ClampInsideZone(BlueTownHallPos + off, blueHomeCoord, 2.5f);
                Vector3 redPos = new Vector3(-bluePos.x, 0f, -bluePos.z);

                if (WorldToZoneCoord(bluePos) != blueHomeCoord) continue;
                if (!IsSpotClearForNode(bluePos, 2.8f) || IsNearRoad(bluePos, 2.1f)) continue;
                if (!IsSpotClearForNode(redPos, 2.8f) || IsNearRoad(redPos, 2.1f)) continue;

                bool isPine = Random.value > 0.42f;
                bool isAutumn = !isPine && Random.value > 0.70f;
                float treeScale = Random.Range(0.92f, 1.22f);
                SpawnTree(nodesRoot, Grounded(bluePos), isPine, isAutumn, treeScale);
                SpawnTree(nodesRoot, Grounded(redPos), isPine, isAutumn, treeScale);
                blueStarter++;
            }

            // Budget-driven mirrored forest grove pairs across the organic island (~6 pairs -> ~60 trees)
            int grovePairs = 0;
            int targetGrovePairs = Mathf.Max(2, _budget.ForestGrovePairCount);
            int totalTreesPlaced = blueStarter * 2;
            float rBound = Topology.MaxPlayableRadius - 3f;
            int attempts = 0;
            while (grovePairs < targetGrovePairs && attempts < 280)
            {
                attempts++;
                Vector3 centerA = new Vector3(Random.Range(-rBound, rBound), 0f, Random.Range(-rBound, rBound));
                if (Vector2.Dot(new Vector2(centerA.x, centerA.z), -Topology.AxisDir) < 6.0f) continue;
                if (WorldToZoneCoord(centerA) == blueHomeCoord) continue;
                if (!IsInsidePlayableIsland(centerA, 3.2f) || !IsSpotClearForNode(centerA, 3.6f)) continue;

                Vector3 centerB = -centerA;
                if (!IsInsidePlayableIsland(centerB, 3.2f) || !IsSpotClearForNode(centerB, 3.6f)) continue;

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

                    if (WorldToZoneCoord(candA) == blueHomeCoord) continue;
                    if (Vector2.Dot(new Vector2(candA.x, candA.z), -Topology.AxisDir) < 2.2f) continue;
                    if (!IsInsidePlayableIsland(candA, 2.5f) || !IsInsidePlayableIsland(candB, 2.5f)) continue;

                    if (IsSpotClearForNode(candA, minSpacing) && !IsNearRoad(candA, 2.25f) &&
                        IsSpotClearForNode(candB, minSpacing) && !IsNearRoad(candB, 2.25f))
                    {
                        bool isPine = Random.value > 0.40f;
                        bool isAutumn = !isPine && Random.value > 0.68f;
                        float treeScale = Random.Range(0.90f, 1.24f);
                        SpawnTree(nodesRoot, Grounded(candA), isPine, isAutumn, treeScale);
                        SpawnTree(nodesRoot, Grounded(candB), isPine, isAutumn, treeScale);
                        placedInGrove++;
                        totalTreesPlaced += 2;
                    }
                }
                if (placedInGrove > 0) grovePairs++;
            }

            // Mirrored pair top-up so every procedural seed hits the target map-size timber budget (~60 trees)
            int topUpAttempts = 0;
            while (totalTreesPlaced < _budget.TargetTotalTrees && topUpAttempts < 180)
            {
                topUpAttempts++;
                Vector3 candA = new Vector3(Random.Range(-rBound, rBound), 0f, Random.Range(-rBound, rBound));
                if (Vector2.Dot(new Vector2(candA.x, candA.z), -Topology.AxisDir) < 2.5f) continue;
                if (WorldToZoneCoord(candA) == blueHomeCoord) continue;
                if (!IsInsidePlayableIsland(candA, 2.5f)) continue;
                Vector3 candB = -candA;
                if (!IsInsidePlayableIsland(candB, 2.5f)) continue;

                if (IsSpotClearForNode(candA, 2.6f) && !IsNearRoad(candA, 2.2f) &&
                    IsSpotClearForNode(candB, 2.6f) && !IsNearRoad(candB, 2.2f))
                {
                    bool isPine = Random.value > 0.40f;
                    bool isAutumn = !isPine && Random.value > 0.68f;
                    float treeScale = Random.Range(0.90f, 1.24f);
                    SpawnTree(nodesRoot, Grounded(candA), isPine, isAutumn, treeScale);
                    SpawnTree(nodesRoot, Grounded(candB), isPine, isAutumn, treeScale);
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
            while (decorCount < 38 && decorAttempts < 240)
            {
                decorAttempts++;
                Vector3 p = new Vector3(Random.Range(-rBound, rBound), 0f, Random.Range(-rBound, rBound));
                if (!IsInsidePlayableIsland(p, 2.0f) || !IsSpotClearForNode(p, 2.4f) || IsNearRoad(p, 2.2f)) continue;
                p.y = SampleHeight(p.x, p.z);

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
            float grassBound = Topology.MaxPlayableRadius + 1.5f;
            while (placed < targetTufts && attempts < 6000)
            {
                attempts++;
                Vector3 p = new Vector3(Random.Range(-grassBound, grassBound), 0f, Random.Range(-grassBound, grassBound));
                if (!IsInsidePlayableIsland(p, 1.2f)) continue;
                if (Mathf.Abs(GetRiverSignedDistance(p)) < 3.25f) continue;
                if (IsNearRoad(p, 1.75f)) continue;
                if (Vector3.Distance(p, BlueTownHallPos + new Vector3(0f, 0f, -1.2f)) < 5.2f) continue;
                if (Vector3.Distance(p, RedTownHallPos + new Vector3(0f, 0f, -1.2f)) < 5.2f) continue;
                if (IsBlockedByLandmark(p, 0.9f, out _)) continue;

                // Natural organic meadow clumpiness (dense pastoral drifts + lighter open grass)
                float drift = 0.5f + 0.5f * Mathf.Sin(p.x * 0.14f + Mathf.Cos(p.z * 0.12f) * 2.1f);
                if (Random.value > 0.35f + drift * 0.65f) continue;

                p.y = SampleHeight(p.x, p.z);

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

        private static float PlanarDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private bool IsSpotClearForNode(Vector3 pos, float minSpacing)
        {
            if (!IsInsidePlayableIsland(pos, 2.2f)) return false;
            if (PlanarDist(pos, BlueTownHallPos) < 7.8f) return false;
            if (PlanarDist(pos, RedTownHallPos) < 7.8f) return false;
            if (IsNearRiver(pos, 1.8f)) return false;
            if (IsBlockedByLandmark(pos, 1.8f, out _)) return false;

            // Keep exact Voronoi zone centroids clear so Defense Towers and Houses snap neatly
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector3 zc = ZoneCenter(new Vector2Int(gx, gz));
                    if (PlanarDist(pos, zc) < 3.4f) return false;
                }
            }

            for (int i = 0; i < ResourceNodes.Count; i++)
            {
                if (PlanarDist(pos, ResourceNodes[i].transform.position) < minSpacing) return false;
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
                if (WorldToZoneCoord(node.transform.position) == zone) count++;
            }
            return count;
        }

        private Vector3 ZoneCenter(Vector2Int zone)
        {
            if (Topology != null)
            {
                Vector2 c = Topology.GetZoneCentroidXZ(zone);
                return new Vector3(c.x, SampleHeight(c.x, c.y), c.y);
            }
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
            StoneNodes.Add(node);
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
                if (Topology.GetDistanceToZoneBorder(zone, p) < 2.2f) continue;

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
            Vector3 cand = waterCenter + dirFromRiver * 2.95f;
            cand = Topology.ClampInsideZone(cand, zone, 1.6f);
            cand = ClampOutOfRiverWater(cand, preferredSideSign);
            cand.y = SampleHeight(cand.x, cand.z);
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
                    pos = Topology.ClampInsideZone(pos, zone, 3.8f);
                    if (Topology.GetDistanceToZoneBorder(zone, pos) < 3.4f) continue;
                    if (SampleSlopeDegrees(pos.x, pos.z) > 18f) continue;
                    if (!IsSpotClearForNode(pos, 3.6f) || IsNearRoad(pos, 3.3f)) continue;

                    SpawnFertileField(root, zone, Grounded(pos), ang * Mathf.Rad2Deg, seed);
                    return true;
                }
            }

            // Relaxed road margin fallback if zone roads cut close
            for (int step = 0; step < 24; step++)
            {
                float ang = startAng + (step / 24f) * Mathf.PI * 2f;
                Vector3 pos = Topology.ClampInsideZone(center + new Vector3(Mathf.Cos(ang) * 6.8f, 0f, Mathf.Sin(ang) * 6.8f), zone, 3.4f);
                if (!IsSpotClearForNode(pos, 3.3f)) continue;
                SpawnFertileField(root, zone, Grounded(pos), ang * Mathf.Rad2Deg, seed);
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
                Vector3 pBlue = Topology.ClampInsideZone(BlueTownHallPos + off, new Vector2Int(0, 0), 2.0f);
                Vector3 pRed = new Vector3(-pBlue.x, 0f, -pBlue.z);
                SpawnDeer(deerRoot, pBlue, -1f);
                SpawnDeer(deerRoot, pRed, 1f);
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
                Vector3 riverCenter22 = RiverPerpVec * lat0;
                Vector3 cBlueBank = ClampToPlayableAndZone(riverCenter22 - RiverPerpVec * 4.2f, new Vector2Int(2, 2));
                Vector3 cRedBank = ClampToPlayableAndZone(riverCenter22 + RiverPerpVec * 4.2f, new Vector2Int(2, 2));
                SpawnDeer(deerRoot, cBlueBank, -1f);
                SpawnDeer(deerRoot, cRedBank, 1f);
            }
        }

        private Vector3 ClampToPlayableAndZone(Vector3 pos, Vector2Int zone)
        {
            if (Topology != null)
            {
                Vector3 p = Topology.ClampInsideZone(pos, zone, 2.0f);
                return Grounded(p);
            }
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
                Vector3 pA = Topology.ClampInsideZone(ZoneCenter(zA) + jitter, zA, 2.0f);
                Vector3 pB = Topology.ClampInsideZone(-pA, zB, 2.0f);
                SpawnDeer(deerRoot, pA, GetRiverSignedDistance(pA) >= 0f ? 1f : -1f);
                SpawnDeer(deerRoot, pB, GetRiverSignedDistance(pB) >= 0f ? 1f : -1f);
            }
        }

        private void SpawnDeer(Transform root, Vector3 pos, float preferredBank)
        {
            pos = ClampOutOfRiverWater(pos, preferredBank);
            pos.y = SampleHeight(pos.x, pos.z);
            var go = new GameObject($"ToyDeer_{Wildlife.Count}");
            go.transform.SetParent(root, false);
            var deer = go.AddComponent<WildlifeAgent>();
            deer.Initialize(pos, this);
            Wildlife.Add(deer);
        }
    }
}
