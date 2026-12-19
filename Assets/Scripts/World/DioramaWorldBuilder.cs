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
        public int SectorA;
        public int SectorB;
        public int ArmIndex;
    }

    /// <summary>
    /// Builds an N-fold symmetric diorama island (2P/3P/4P) featuring Voronoi territory zones,
    /// 3D rolling meadow hills, sculpted river valleys with arched wooden bridges, rocky highland peaks,
    /// outlying coastal islets, animated sailboats, forests, fertile fields, and roaming wildlife.
    /// </summary>
    public class DioramaWorldBuilder : MonoBehaviour
    {
        public GameObject GroundObject { get; private set; }
        public int CurrentSeed { get; private set; }
        public int PlayerCount { get; private set; } = 2;
        public IslandTopology Topology { get; private set; }
        public Vector3 BlueTownHallPos { get; private set; }
        public Vector3 RedTownHallPos { get; private set; }
        public Vector3 GoldTownHallPos { get; private set; }
        public Vector3 PurpleTownHallPos { get; private set; }
        public Vector2Int BlueInnerRockyZone { get; private set; }
        public Vector2Int RedInnerRockyZone { get; private set; }
        private readonly Vector3[] _townHallPositions = new Vector3[4];
        private readonly List<Mesh> _extraProceduralMeshes = new List<Mesh>();
        public readonly List<ResourceNode> ResourceNodes = new List<ResourceNode>();
        public readonly List<ResourceNode> StoneNodes = new List<ResourceNode>();
        public readonly List<WildlifeAgent> Wildlife = new List<WildlifeAgent>();
        public readonly List<FishShoalNode> FishShoals = new List<FishShoalNode>();
        public readonly List<FertileFieldNode> FertileFields = new List<FertileFieldNode>();
        public readonly List<BridgeInfo> Bridges = new List<BridgeInfo>();
        public bool AreBridgesOpen { get; private set; }
        public Transform BridgesRoot => _bridgesRoot;
        public TerrainPathWearSystem PathWear { get; private set; }

        // (x, z, radius, kind: 1=river, 2=cliff, 3=fertile_field)
        public readonly List<Vector4> BlockedLandmarks = new List<Vector4>();
        public readonly Dictionary<Vector2Int, int> InitialStoneByZone = new Dictionary<Vector2Int, int>();

        private static int _lastSeed;
        public int BuildGeneration { get; private set; }
        private Transform _worldRoot;
        private Transform _bridgesRoot;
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
        private readonly List<Transform> _buoys = new List<Transform>();
        private readonly List<Vector3> _buoyBasePos = new List<Vector3>();
        private readonly List<float> _buoyPhases = new List<float>();
        private readonly List<Transform> _seagulls = new List<Transform>();
        private readonly List<Vector3> _seagullCenters = new List<Vector3>();
        private readonly List<float> _seagullPhases = new List<float>();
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

        public Vector3 GetTownHallPos(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            return idx >= 0 && idx < _townHallPositions.Length ? _townHallPositions[idx] : Vector3.zero;
        }

        public Vector3 GetSectorTownHallPos(int sectorIdx)
        {
            if (Topology == null || sectorIdx < 0 || sectorIdx >= PlayerCount) return BlueTownHallPos;
            return GetTownHallPos(Topology.GetFactionForSector(sectorIdx));
        }

        public void BuildWorld(int? overrideSeed = null, int playerCount = 2)
        {
            ClearWorldState();
            BuildGeneration++;
            PlayerCount = Mathf.Clamp(playerCount, 2, FactionUtility.MaxPlayableFactions);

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

            Topology = new IslandTopology(CurrentSeed, SampleRiverLat, PlayerCount);
            _budget = GameConfig.ComputeMapResourceBudget();
            SelectProceduralRockyZones();

            // Set dynamic Town Hall placements at the symmetric Voronoi Heartland centroids
            float thRadius = GameConfig.GetSpec(BuildingType.TownHall).FootprintRadius;
            for (int i = 0; i < _townHallPositions.Length; i++)
            {
                _townHallPositions[i] = Vector3.zero;
            }
            for (int s = 0; s < PlayerCount; s++)
            {
                Faction f = Topology.GetFactionForSector(s);
                Vector2Int homeZ = Topology.GetHomeZoneCoord(f);
                Vector2 homeXZ = Topology.GetZoneCentroidXZ(homeZ);
                float homeY = SampleBuildingBaseHeight(homeXZ.x, homeXZ.y, thRadius);
                Vector3 hallPos = new Vector3(homeXZ.x, homeY, homeXZ.y);
                int idx = FactionUtility.ToIndex(f);
                if (idx >= 0 && idx < _townHallPositions.Length)
                {
                    _townHallPositions[idx] = hallPos;
                }
            }
            BlueTownHallPos = _townHallPositions[0];
            RedTownHallPos = _townHallPositions[1];
            GoldTownHallPos = _townHallPositions[2] != Vector3.zero ? _townHallPositions[2] : GameConfig.GoldTownHallPos;
            PurpleTownHallPos = _townHallPositions[3] != Vector3.zero ? _townHallPositions[3] : GameConfig.PurpleTownHallPos;
            GameConfig.BlueTownHallPos = BlueTownHallPos;
            GameConfig.RedTownHallPos = RedTownHallPos;
            GameConfig.GoldTownHallPos = GoldTownHallPos;
            GameConfig.PurpleTownHallPos = PurpleTownHallPos;

            var worldRoot = new GameObject("SunnyDioramaWorld").transform;
            worldRoot.SetParent(transform, false);
            _worldRoot = worldRoot;

            // Single seamless sculpted 3D organic island mesh + continuous bilinear blended terrain texture
            Material sandMat = Palette.GetLit("SandCoast", Palette.SandCoast, 0.15f, 0f, "gravel", null, new Vector2(1.0f, 1.0f));
            float mapHalfExtent = Topology.TerrainHalfExtent;
            int terrainMeshRes = PlayerCount >= 3 ? 136 : 112;
            int albedoTexRes = PlayerCount >= 3 ? 1280 : 1024;
            int wearGridRes = PlayerCount >= 3 ? 384 : TerrainPathWearSystem.GridSize;

            _terrainMesh = ToyTerrainMeshFactory.CreateOrganicIslandTerrainMesh(
                terrainMeshRes,
                mapHalfExtent,
                Topology.SamplePlayableRadius,
                Topology.SampleShoalRadius,
                SampleHeight);
            _terrainAlbedoTex = ToyTerrainMeshFactory.CreateOrganicIslandAlbedoTexture(
                albedoTexRes,
                mapHalfExtent,
                Topology.SamplePlayableRadius,
                SampleHeight,
                (x, z) => Mathf.Abs(GetRiverSignedDistance(new Vector3(x, 0f, z))),
                CurrentSeed);
            PathWear = new TerrainPathWearSystem(mapHalfExtent, wearGridRes);
            Material baseIslandMat = Resources.Load<Material>("BaseMaterials/BaseIslandTerrain");
            if (baseIslandMat != null && baseIslandMat.shader != null && baseIslandMat.shader.isSupported)
            {
                _terrainMat = new Material(baseIslandMat);
                if (PathWear.WearTexture != null)
                {
                    _terrainMat.SetTexture("_WearMask", PathWear.WearTexture);
                }
            }
            else
            {
                _terrainMat = new Material(Palette.GetLit("OrganicIslandBase", Color.white, 0.10f, 0f));
            }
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

            float oceanSize = PlayerCount >= 3 ? 640f : 480f;
            float waveTileA = PlayerCount >= 3 ? 36f : 28f;
            float waveTileB = PlayerCount >= 3 ? 24f : 19f;

            Material seabedMat = Palette.GetLit("OceanSeabed", Palette.OceanDeepRich, 0.10f, 0f);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(worldRoot, PrimitiveType.Cube, "OceanSeabed", new Vector3(0f, -1.78f, 0f), new Vector3(oceanSize, 0.25f, oceanSize), Vector3.zero, seabedMat), ShadowCastingMode.Off, false);

            // Layered animated translucent ocean surface + caustic shimmer + organic coastal surf foam
            _oceanSurfaceMat = Palette.GetTransparent("OceanSurface", new Color(0.12f, 0.48f, 0.62f, 0.84f), 0.92f, "water_surface", null, 0);
            Mesh oceanMesh = ToyTerrainMeshFactory.CreateWaterPlaneMesh(oceanSize, oceanSize, 32, 32, waveTileA);
            _oceanSurfaceTransform = ToyTerrainMeshFactory.CreateMeshObject(worldRoot, "OceanSurface", oceanMesh, new Vector3(0f, -1.04f, 0f), Quaternion.identity, _oceanSurfaceMat).transform;
            ProceduralMeshCombiner.SetShadowMode(_oceanSurfaceTransform.gameObject, ShadowCastingMode.Off, false);

            _oceanShimmerMat = Palette.GetTransparent("OceanShimmer", new Color(0.68f, 0.90f, 0.94f, 0.22f), 0.95f, "water_surface", null, 1);
            Mesh shimmerMesh = ToyTerrainMeshFactory.CreateWaterPlaneMesh(oceanSize, oceanSize, 20, 20, waveTileB);
            _oceanShimmerTransform = ToyTerrainMeshFactory.CreateMeshObject(worldRoot, "OceanShimmer", shimmerMesh, new Vector3(0f, -0.99f, 0f), Quaternion.identity, _oceanShimmerMat).transform;
            ProceduralMeshCombiner.SetShadowMode(_oceanShimmerTransform.gameObject, ShadowCastingMode.Off, false);

            _coastalFoamMat = Palette.GetTransparent("CoastalFoam", new Color(0.96f, 0.99f, 1.0f, 0.62f), 0.45f, "water_foam", null, 2);
            _coastalFoamMesh = ToyTerrainMeshFactory.CreateOrganicCoastalFoamMesh(ang => Topology.SampleBeachRadius(ang) + 2.2f, 2.8f, 0.02f, PlayerCount >= 3 ? 144 : 112);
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
            PathWear?.Dispose();
            PathWear = null;
            DestroyUnityObj(ref _terrainMesh);
            DestroyUnityObj(ref _coastalFoamMesh);
            DestroyUnityObj(ref _riverBedMesh);
            DestroyUnityObj(ref _riverSurfaceMesh);
            DestroyUnityObj(ref _riverShimmerMesh);
            DestroyUnityObj(ref _terrainAlbedoTex);
            DestroyUnityObj(ref _terrainMat);
            for (int i = 0; i < _extraProceduralMeshes.Count; i++)
            {
                Mesh m = _extraProceduralMeshes[i];
                DestroyUnityObj(ref m);
            }
            _extraProceduralMeshes.Clear();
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
            _bridgesRoot = null;
            AreBridgesOpen = false;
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
            _buoys.Clear();
            _buoyBasePos.Clear();
            _buoyPhases.Clear();
            _seagulls.Clear();
            _seagullCenters.Clear();
            _seagullPhases.Clear();
            _roadSamples.Clear();
            _riverSamples.Clear();
            _rockyNeutralZones.Clear();
        }

        private void SelectProceduralRockyZones()
        {
            _rockyNeutralZones.Clear();
            if (PlayerCount >= 3)
            {
                SelectProceduralRockyZonesNFold();
                return;
            }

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

        private void SelectProceduralRockyZonesNFold()
        {
            Vector2Int centerCoord = Topology.GetCenterZoneCoord();
            Vector2Int home0 = Topology.GetHomeZoneCoord(Topology.GetFactionForSector(0));
            Faction sector0Faction = Topology.GetFactionForSector(0);
            var flankCandidates = new List<Vector2Int>();
            var frontierCandidates = new List<Vector2Int>();

            foreach (Vector2Int z in Topology.AllZoneCoords)
            {
                if (z == centerCoord || IsAnyHomeZoneCoord(z)) continue;
                Vector2 cXZ = Topology.GetZoneCentroidXZ(z);
                if (Topology.GetSectorForPosition(new Vector3(cXZ.x, 0f, cXZ.y)) != 0) continue;

                if (Topology.GetHopDistance(sector0Faction, z) == 1) flankCandidates.Add(z);
                if (Topology.AreNeighbors(z, centerCoord) || Topology.GetHopDistance(sector0Faction, z) >= 2) frontierCandidates.Add(z);
            }

            Vector2Int flank0 = flankCandidates.Count > 0
                ? flankCandidates[Random.Range(0, flankCandidates.Count)]
                : centerCoord;
            Vector2Int frontier0 = flank0;
            for (int i = 0; i < frontierCandidates.Count; i++)
            {
                Vector2Int cand = frontierCandidates[(i + Random.Range(0, frontierCandidates.Count)) % frontierCandidates.Count];
                if (cand != flank0)
                {
                    frontier0 = cand;
                    break;
                }
            }

            float sectorStep = (Mathf.PI * 2f) / PlayerCount;
            Vector2 flank0XZ = Topology.GetZoneCentroidXZ(flank0);
            Vector2 frontier0XZ = Topology.GetZoneCentroidXZ(frontier0);

            // First PlayerCount entries = flank per sector, next PlayerCount entries = frontier per sector, last = center
            for (int s = 0; s < PlayerCount; s++)
            {
                Vector3 rotFlank = RotateXZ(new Vector3(flank0XZ.x, 0f, flank0XZ.y), s * sectorStep);
                Vector2Int rz = Topology.WorldToZone(rotFlank);
                if (!_rockyNeutralZones.Contains(rz)) _rockyNeutralZones.Add(rz);
                if (Topology.GetFactionForSector(s) == Faction.Blue) BlueInnerRockyZone = rz;
                if (Topology.GetFactionForSector(s) == Faction.Red) RedInnerRockyZone = rz;
            }
            for (int s = 0; s < PlayerCount; s++)
            {
                Vector3 rotFrontier = RotateXZ(new Vector3(frontier0XZ.x, 0f, frontier0XZ.y), s * sectorStep);
                Vector2Int rz = Topology.WorldToZone(rotFrontier);
                if (!_rockyNeutralZones.Contains(rz)) _rockyNeutralZones.Add(rz);
            }
            _rockyNeutralZones.Add(centerCoord);
        }

        private bool IsAnyHomeZoneCoord(Vector2Int zone)
        {
            if (Topology == null) return zone == new Vector2Int(0, 0) || zone == new Vector2Int(4, 4);
            for (int s = 0; s < PlayerCount; s++)
            {
                if (Topology.GetHomeZoneCoord(Topology.GetFactionForSector(s)) == zone) return true;
            }
            return false;
        }

        private static Vector3 RotateXZ(Vector3 v, float radians)
        {
            float cs = Mathf.Cos(radians);
            float sn = Mathf.Sin(radians);
            return new Vector3(v.x * cs - v.z * sn, v.y, v.x * sn + v.z * cs);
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

            for (int i = 0; i < _buoys.Count; i++)
            {
                Transform buoy = _buoys[i];
                if (buoy == null) continue;
                float p = _seaPhase * 1.8f + _buoyPhases[i];
                buoy.position = _buoyBasePos[i] + new Vector3(0f, Mathf.Sin(p) * 0.06f, 0f);
                buoy.rotation = Quaternion.Euler(Mathf.Sin(p * 0.9f) * 5f, _buoyPhases[i] * 30f, Mathf.Cos(p * 1.1f) * 5f);
            }

            for (int i = 0; i < _seagulls.Count; i++)
            {
                Transform gull = _seagulls[i];
                if (gull == null) continue;
                float speed = 0.24f + (i % 3) * 0.04f;
                float a = _seaPhase * speed + _seagullPhases[i];
                float rad = 11f + (i % 3) * 4.5f;
                Vector3 c = _seagullCenters[i];
                Vector3 offset = new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a * 2.2f) * 0.55f, Mathf.Sin(a) * rad);
                gull.position = c + offset;
                float yaw = -a * Mathf.Rad2Deg;
                gull.rotation = Quaternion.Euler(0f, yaw, Mathf.Sin(a * 2.2f) * 10f);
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

        private float SampleRiverArmWobble(float along)
        {
            float hubFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((along - 6.0f) / 10.0f));
            float w = Mathf.Sin((along - 6.0f) * _riverFreq1 + _riverPhase1) * (_riverAmp1 * 0.95f)
                    + Mathf.Sin((along - 6.0f) * _riverFreq2 + _riverPhase2) * (_riverAmp2 * 0.75f);
            return Mathf.Clamp(w * hubFade, -2.6f, 2.6f);
        }

        private void GetRiverPushOutVector(Vector3 pos, out float signedDist, out Vector3 pushDir)
        {
            if (PlayerCount <= 2)
            {
                pushDir = RiverPerpVec;
                signedDist = GetRiverSignedDistance(pos);
                return;
            }

            Vector2 p = new Vector2(pos.x, pos.z);
            float r = p.magnitude;
            float hubAbs = Mathf.Max(0f, r - 0.55f);

            float bestAbs = float.MaxValue;
            float bestSigned = 0f;
            Vector3 bestPush = r > 0.001f ? new Vector3(p.x / r, 0f, p.y / r) : Vector3.forward;

            for (int k = 0; k < PlayerCount; k++)
            {
                float armAng = Topology.GetRiverArmAngle(k);
                Vector2 dir = new Vector2(Mathf.Cos(armAng), Mathf.Sin(armAng));
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float along = Vector2.Dot(p, dir);
                float clampedAlong = Mathf.Max(0f, along);
                float lat = Vector2.Dot(p, perp) - SampleRiverArmWobble(clampedAlong);
                float absD = along >= 0f ? Mathf.Abs(lat) : Mathf.Sqrt(along * along + lat * lat);
                if (absD < bestAbs)
                {
                    bestAbs = absD;
                    bestSigned = lat;
                    bestPush = new Vector3(perp.x, 0f, perp.y);
                }
            }

            if (hubAbs < bestAbs)
            {
                signedDist = bestSigned >= 0f ? hubAbs : -hubAbs;
                pushDir = r > 0.001f ? new Vector3(p.x / r, 0f, p.y / r) : bestPush;
                return;
            }

            signedDist = bestSigned;
            pushDir = bestPush;
        }

        public float GetRiverSignedDistance(Vector3 pos)
        {
            if (PlayerCount >= 3 && Topology != null)
            {
                GetRiverPushOutVector(pos, out float sd, out _);
                return sd;
            }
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
            float hWave;
            if (PlayerCount <= 2)
            {
                // Strictly even cosine harmonics => h(-x, -z) == h(x, z)
                hWave = Mathf.Cos(Vector2.Dot(p, _hillK1)) * _hillAmp1
                    + Mathf.Cos(Vector2.Dot(p, _hillK2)) * _hillAmp2
                    + Mathf.Cos(Vector2.Dot(p, _hillK3)) * _hillAmp3;
            }
            else
            {
                float sum = 0f;
                float step = (Mathf.PI * 2f) / PlayerCount;
                for (int k = 0; k < PlayerCount; k++)
                {
                    float a = -k * step;
                    float cs = Mathf.Cos(a);
                    float sn = Mathf.Sin(a);
                    Vector2 rp = new Vector2(p.x * cs - p.y * sn, p.x * sn + p.y * cs);
                    sum += Mathf.Cos(Vector2.Dot(rp, _hillK1)) * _hillAmp1
                         + Mathf.Cos(Vector2.Dot(rp, _hillK2)) * _hillAmp2
                         + Mathf.Cos(Vector2.Dot(rp, _hillK3)) * _hillAmp3;
                }
                hWave = sum / (PlayerCount * 0.55f);
            }
            float y = 1.48f + hWave;

            // Symmetric elevation bumps on the rocky neutral highland zones
            Vector2Int centerCoord = Topology != null ? Topology.GetCenterZoneCoord() : new Vector2Int(2, 2);
            for (int i = 0; i < _rockyNeutralZones.Count; i++)
            {
                Vector2Int rz = _rockyNeutralZones[i];
                Vector2 c = Topology.GetZoneCentroidXZ(rz);
                float dSq = (p - c).sqrMagnitude;
                float boost = (rz == centerCoord) ? 2.45f : 1.75f;
                y += boost * Mathf.Exp(-dSq / (2f * 11.5f * 11.5f));
            }

            return y;
        }

        /// <summary>
        /// Evaluates N-fold symmetric interior rolling hill elevation (excluding river & coastal carving)
        /// with gentle buildable terrace clearings around all Voronoi zone centroids.
        /// </summary>
        public float SampleSymmetricLandHeight(float x, float z)
        {
            Vector2 p = new Vector2(x, z);
            float y = SampleWavePlusRockyHeight(p);

            float bestDist = float.MaxValue;
            Vector2 bestCent = Vector2.zero;
            Vector2Int bestCoord = default;
            float terraceRadius = 7.2f;

            if (PlayerCount <= 2)
            {
                for (int idx = 0; idx <= 12; idx++)
                {
                    Vector2Int coord = new Vector2Int(idx / GameConfig.ZoneGridCount, idx % GameConfig.ZoneGridCount);
                    Vector2 c = Topology.GetZoneCentroidXZ(coord);
                    float d = idx == 12 ? p.magnitude : Mathf.Min((p - c).magnitude, (p + c).magnitude);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestCent = c;
                        bestCoord = coord;
                    }
                }
            }
            else
            {
                float bestSq = float.MaxValue;
                foreach (Vector2Int coord in Topology.AllZoneCoords)
                {
                    Vector2 c = Topology.GetZoneCentroidXZ(coord);
                    float dSq = (p - c).sqrMagnitude;
                    if (dSq < bestSq)
                    {
                        bestSq = dSq;
                        bestCent = c;
                        bestCoord = coord;
                    }
                }
                bestDist = Mathf.Sqrt(bestSq);
            }

            bool isHomeTerrace = PlayerCount <= 2
                ? bestCent.sqrMagnitude > 1f && (Topology.GetZoneCentroidXZ(new Vector2Int(0, 0)) - bestCent).sqrMagnitude < 1f
                : IsAnyHomeZoneCoord(bestCoord);
            float radius = isHomeTerrace ? 10.5f : terraceRadius;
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

        public Vector3 KeepOnSideOfRiver(Vector3 candidate, float sideSign, float bankMargin)
        {
            GetRiverPushOutVector(candidate, out float signed, out Vector3 pushDir);
            if (sideSign < 0f && signed > -bankMargin)
            {
                candidate -= pushDir * (signed + bankMargin);
            }
            else if (sideSign > 0f && signed < bankMargin)
            {
                candidate += pushDir * (bankMargin - signed);
            }
            return ClampInsidePlayableIsland(candidate, 2.2f);
        }

        public Vector3 KeepPosOnSector(int targetSector, Vector3 pos, float bankMargin = 2.6f)
        {
            if (PlayerCount <= 2 || Topology == null)
            {
                Faction f = targetSector == 1 ? Faction.Red : Faction.Blue;
                return KeepOnSideOfRiver(pos, GetFactionHomeRiverSide(f), bankMargin);
            }

            float sectorStep = (Mathf.PI * 2f) / PlayerCount;
            float centerAng = Topology.Sector0CenterAngle + targetSector * sectorStep;
            Vector3 sectorBisector = new Vector3(Mathf.Cos(centerAng), 0f, Mathf.Sin(centerAng));

            float armMinusAng = Topology.GetRiverArmAngle((targetSector - 1 + PlayerCount) % PlayerCount);
            float armPlusAng = Topology.GetRiverArmAngle(targetSector % PlayerCount);
            Vector2 dirM = new Vector2(Mathf.Cos(armMinusAng), Mathf.Sin(armMinusAng));
            Vector2 perpM = new Vector2(-dirM.y, dirM.x); // points into targetSector (+side of arm targetSector-1)
            Vector2 dirP = new Vector2(Mathf.Cos(armPlusAng), Mathf.Sin(armPlusAng));
            Vector2 perpP = new Vector2(-dirP.y, dirP.x);   // points out of targetSector (-side is targetSector)

            Vector2 p = new Vector2(pos.x, pos.z);
            float minR = 3.2f + bankMargin;
            if (p.magnitude < minR)
            {
                pos = sectorBisector * minR;
                p = new Vector2(pos.x, pos.z);
            }

            if (Topology.GetSectorForPosition(pos) != targetSector)
            {
                float dist = Mathf.Max(minR, p.magnitude);
                pos = sectorBisector * dist;
                p = new Vector2(pos.x, pos.z);
            }

            float alongM = Vector2.Dot(p, dirM);
            if (alongM > 0f)
            {
                float dM = Vector2.Dot(p, perpM) - SampleRiverArmWobble(alongM);
                if (dM < bankMargin)
                {
                    pos += new Vector3(perpM.x, 0f, perpM.y) * (bankMargin - dM);
                    p = new Vector2(pos.x, pos.z);
                }
            }

            float alongP = Vector2.Dot(p, dirP);
            if (alongP > 0f)
            {
                float dP = Vector2.Dot(p, perpP) - SampleRiverArmWobble(alongP);
                if (dP > -bankMargin)
                {
                    pos -= new Vector3(perpP.x, 0f, perpP.y) * (dP + bankMargin);
                }
            }

            return ClampInsidePlayableIsland(pos, 2.2f);
        }

        public void SetBridgesOpen(bool open, bool spawnEffects = false)
        {
            AreBridgesOpen = open;
            if (_bridgesRoot != null)
            {
                _bridgesRoot.gameObject.SetActive(open);
            }
            if (open && spawnEffects)
            {
                for (int i = 0; i < Bridges.Count; i++)
                {
                    FloatingFeedback.SpawnBurst(Bridges[i].Center + Vector3.up * 0.8f, Palette.SmokeSoft, 12, 3.6f, 0.25f);
                }
            }
        }

        public float GetFactionHomeRiverSide(Faction faction)
        {
            Vector3 hallPos = GetTownHallPos(faction);
            if (hallPos == Vector3.zero) hallPos = BlueTownHallPos;
            return GetRiverSignedDistance(hallPos) >= 0f ? 1f : -1f;
        }

        public bool CanWearTerrainAt(Vector3 worldPos)
        {
            if (PathWear == null) return false;
            if (!IsInsidePlayableIsland(worldPos, 1.8f)) return false;
            if (IsInRiverWater(worldPos) || IsOnBridge(worldPos, out _, out _)) return false;

            for (int i = 0; i < _townHallPositions.Length; i++)
            {
                Vector3 hall = _townHallPositions[i];
                if (hall == Vector3.zero) continue;
                float dx = worldPos.x - hall.x;
                float dz = worldPos.z - hall.z;
                if (dx * dx + dz * dz < 4.7f * 4.7f) return false;
            }

            return true;
        }

        public void RecordUnitFootstep(ref int lastCellIndex, Vector3 worldPos, float matchTime)
        {
            if (!CanWearTerrainAt(worldPos))
            {
                lastCellIndex = -1;
                return;
            }
            PathWear.RecordStep(ref lastCellIndex, worldPos, matchTime);
        }

        public bool IsOnFactionHomeSide(Faction faction, Vector3 pos)
        {
            if (faction == Faction.None) return true;
            if (PlayerCount >= 3 && Topology != null)
            {
                int sec = Topology.GetSectorIndexForFaction(faction);
                return sec >= 0 && Topology.GetSectorForPosition(pos) == sec && Mathf.Abs(GetRiverSignedDistance(pos)) > 0.25f;
            }
            return GetRiverSignedDistance(pos) * GetFactionHomeRiverSide(faction) > 0f;
        }

        public Vector3 KeepPosOnFactionSide(Faction faction, Vector3 pos, float bankMargin = 2.6f)
        {
            if (PlayerCount >= 3 && Topology != null)
            {
                int sec = Topology.GetSectorIndexForFaction(faction);
                if (sec >= 0) return KeepPosOnSector(sec, pos, bankMargin);
            }
            return KeepOnSideOfRiver(pos, GetFactionHomeRiverSide(faction), bankMargin);
        }

        public bool ZoneHasDryLandOnFactionSide(Vector2Int zone, Faction faction)
        {
            if (faction == Faction.None) return true;
            if (PlayerCount >= 3 && Topology != null)
            {
                int sec = Topology.GetSectorIndexForFaction(faction);
                if (sec < 0) return false;
                Vector3 center = ZoneCenter(zone);
                if (Topology.GetSectorForPosition(center) == sec && Mathf.Abs(GetRiverSignedDistance(center)) >= 2.2f) return true;
                IReadOnlyList<Vector2> poly = Topology.GetZonePolygon(zone);
                if (poly != null)
                {
                    for (int i = 0; i < poly.Count; i++)
                    {
                        Vector3 pt = new Vector3(poly[i].x, 0f, poly[i].y);
                        if (Topology.GetSectorForPosition(pt) == sec && Mathf.Abs(GetRiverSignedDistance(pt)) >= 2.6f) return true;
                        Vector3 mid = (center + pt) * 0.5f;
                        if (Topology.GetSectorForPosition(mid) == sec && Mathf.Abs(GetRiverSignedDistance(mid)) >= 2.4f) return true;
                    }
                }
                return false;
            }

            float homeSign = GetFactionHomeRiverSide(faction);
            Vector3 c2 = ZoneCenter(zone);
            if (GetRiverSignedDistance(c2) * homeSign >= 2.2f) return true;

            if (Topology != null)
            {
                IReadOnlyList<Vector2> poly = Topology.GetZonePolygon(zone);
                if (poly != null)
                {
                    for (int i = 0; i < poly.Count; i++)
                    {
                        Vector3 pt = new Vector3(poly[i].x, 0f, poly[i].y);
                        if (GetRiverSignedDistance(pt) * homeSign >= 2.6f) return true;
                    }
                }
            }
            return false;
        }

        public bool IsOnBridge(Vector3 pos, out float deckY, out BridgeInfo bridgeOut)
        {
            if (!AreBridgesOpen)
            {
                deckY = 0f;
                bridgeOut = default;
                return false;
            }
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
            GetRiverPushOutVector(candidate, out float signedDist, out Vector3 pushDir);
            float safeSigned = preferredSideSign >= 0f ? 2.45f : -2.45f;
            candidate += pushDir * (safeSigned - signedDist);
            return ClampInsidePlayableIsland(candidate, 1.4f);
        }

        public bool NeedsBridgeCrossing(Vector3 fromPos, Vector3 toPos)
        {
            if (PlayerCount >= 3 && Topology != null)
            {
                return Topology.GetSectorForPosition(fromPos) != Topology.GetSectorForPosition(toPos);
            }
            float mySide = GetRiverSignedDistance(fromPos);
            float targetSide = GetRiverSignedDistance(toPos);
            return (mySide < 0f && targetSide > 0f) || (mySide > 0f && targetSide < 0f);
        }

        public BridgeInfo FindBestBridge(Vector3 fromPos, Vector3 toPos)
        {
            if (Bridges.Count == 0) return default;
            if (PlayerCount >= 3 && Topology != null)
            {
                int secFrom = Topology.GetSectorForPosition(fromPos);
                int secTo = Topology.GetSectorForPosition(toPos);
                if (secFrom != secTo)
                {
                    BridgeInfo bestDirect = default;
                    float bestDirectScore = float.MaxValue;
                    BridgeInfo bestStep = default;
                    float bestStepScore = float.MaxValue;

                    for (int i = 0; i < Bridges.Count; i++)
                    {
                        BridgeInfo b = Bridges[i];
                        bool direct = (b.SectorA == secFrom && b.SectorB == secTo) || (b.SectorB == secFrom && b.SectorA == secTo);
                        bool touchesFrom = b.SectorA == secFrom || b.SectorB == secFrom;
                        float score = Vector3.Distance(fromPos, b.Center) + Vector3.Distance(b.Center, toPos);
                        if (direct && score < bestDirectScore)
                        {
                            bestDirectScore = score;
                            bestDirect = b;
                        }
                        else if (touchesFrom && score < bestStepScore)
                        {
                            bestStepScore = score;
                            bestStep = b;
                        }
                    }

                    if (bestDirectScore < float.MaxValue) return bestDirect;
                    if (bestStepScore < float.MaxValue) return bestStep;
                }
            }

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
            if (!AreBridgesOpen) return false;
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

                if (i == 0 || i == 3)
                {
                    // Beached wooden skiff + mooring bollards & coiled rope on sandy cove edge
                    Vector3 skiffPos = covePos + new Vector3(-2.1f, 0.26f, -1.2f);
                    float yaw = -ang * Mathf.Rad2Deg + 35f;
                    MedievalBuildingMeshFactory.CreateMeshObject(coastalStatic, $"BeachedSkiff_{i}",
                        MedievalBuildingMeshFactory.CreateWoodenSkiffMesh(1.9f, 0.78f, 0.38f),
                        skiffPos, Quaternion.Euler(-4f, yaw, 8f), trunkMat);
                    ToyBuildingFactory.AddPart(coastalStatic, PrimitiveType.Cylinder, $"CoveBollard_{i}", skiffPos + new Vector3(1.1f, 0.22f, 0.6f), new Vector3(0.18f, 0.32f, 0.18f), Vector3.zero, trunkMat);
                    ToyBuildingFactory.AddPart(coastalStatic, PrimitiveType.Cylinder, $"CoveOar_{i}", skiffPos + new Vector3(0.3f, 0.36f, -0.4f), new Vector3(0.05f, 0.65f, 0.05f), new Vector3(78f, yaw + 15f, 0f), Palette.GetLit("CoastOar", Palette.OakPlankWarm, 0.24f, 0f, "wood"));
                }
                else if (i == 2)
                {
                    // Weathered driftwood shipwreck ribs & broken mast stub half-buried in cove sand
                    Vector3 wreckPos = covePos + new Vector3(-1.4f, 0.12f, 1.5f);
                    Material wreckMat = Palette.GetLit("ShipwreckWood", Palette.OakWeathered, 0.18f, 0f, "wood");
                    for (int rb = 0; rb < 4; rb++)
                    {
                        ToyBuildingFactory.AddPart(coastalStatic, PrimitiveType.Cube, $"WreckRib_{rb}",
                            wreckPos + new Vector3(rb * 0.45f, 0.26f, (rb % 2) * 0.18f),
                            new Vector3(0.11f, 0.85f, 0.12f), new Vector3(18f, 25f, -34f + rb * 8f), wreckMat);
                    }
                    ToyBuildingFactory.AddPart(coastalStatic, PrimitiveType.Cylinder, "BrokenMastStub",
                        wreckPos + new Vector3(0.8f, 0.42f, 0.1f), new Vector3(0.16f, 0.56f, 0.16f), new Vector3(22f, 0f, 18f), trunkMat);
                }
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

            GameObject isletPinePrefab = Resources.Load<GameObject>("Prefabs/World/Tree_Pine");

            for (int i = 0; i < islets.Length; i++)
            {
                Vector3 ip = islets[i];
                Mesh baseMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(560 + i, 7.8f, 6.8f, 0.45f, -0.35f, 22);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletBase_{i}", baseMesh, ip, Quaternion.Euler(0f, i * 42f, 0f), patchSandMat), ShadowCastingMode.Off, true);

                Mesh knollMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(570 + i, 5.2f, 4.6f, 0.68f, -0.15f, 20);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletKnoll_{i}", knollMesh, ip + new Vector3(0f, 0.25f, 0f), Quaternion.Euler(0f, i * 31f, 0f), isletGrassMat), ShadowCastingMode.Off, true);

                Mesh isoFoam = ToyTerrainMeshFactory.CreateHollowRingMesh(6.2f, 8.4f, 0f, 28);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletSurfFoam_{i}", isoFoam, new Vector3(ip.x, -0.96f, ip.z), Quaternion.Euler(0f, i * 42f, 0f), foamMat), ShadowCastingMode.Off, false);

                Vector3 pBase = ip + new Vector3(-1.3f, 0.65f, 0.9f);
                Vector3 pBase2 = ip + new Vector3(0.4f, 0.60f, 1.9f);
                if (isletPinePrefab != null)
                {
                    SpawnIsletPinePrefab(isletPinePrefab, coastalStatic, pBase, 1.05f, i * 65f, i % 4);
                    SpawnIsletPinePrefab(isletPinePrefab, coastalStatic, pBase2, 0.78f, i * 95f + 40f, (i + 2) % 4);
                }
                else
                {
                    Mesh trA = ToyTerrainMeshFactory.CreateTaperedTrunkMesh(590 + i, 0.20f, 0.05f, 2.75f, 8, 5, 0.10f, 1.55f);
                    ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineTrunkA_{i}", trA, pBase, Quaternion.identity, isletBark);
                    ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineBoughA0_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(591 + i, 1.32f, 1.0f, 9, 0.24f), pBase + Vector3.up * 0.95f, Quaternion.Euler(0f, i * 45f, 0f), pineDeep);
                    ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineBoughA1_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(592 + i, 1.02f, 0.90f, 8, 0.20f), pBase + Vector3.up * 1.62f, Quaternion.Euler(0f, i * 85f, 0f), pineMid);
                    ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineBoughA2_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(593 + i, 0.64f, 0.88f, 7, 0.14f), pBase + Vector3.up * 2.24f, Quaternion.Euler(0f, i * 25f, 0f), pineMid);

                    Mesh trB = ToyTerrainMeshFactory.CreateTaperedTrunkMesh(595 + i, 0.15f, 0.04f, 2.0f, 7, 4, 0.08f, 1.45f);
                    ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineTrunkB_{i}", trB, pBase2, Quaternion.identity, isletBark);
                    ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineBoughB0_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(596 + i, 0.96f, 0.80f, 8, 0.20f), pBase2 + Vector3.up * 0.72f, Quaternion.Euler(0f, i * 60f, 0f), pineDeep);
                    ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletPineBoughB1_{i}", ToyTerrainMeshFactory.CreatePineBoughTierMesh(597 + i, 0.60f, 0.78f, 7, 0.15f), pBase2 + Vector3.up * 1.28f, Quaternion.Euler(0f, i * 15f, 0f), pineMid);
                }

                Mesh iBoulder = ToyTerrainMeshFactory.CreateFacetedRockMesh(580 + i, 1.45f, 1.35f, 1.25f, 0.24f, 0.33f);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"IsletBoulder_{i}", iBoulder, ip + new Vector3(2.4f, 0.55f, -1.5f), Quaternion.Euler(0f, 30f * i, 0f), rockLight);
            }

            // Dramatic offshore coastal sea-stacks with white surf foam rings
            for (int st = 0; st < 3; st++)
            {
                float stackAng = lhAng + 0.52f + st * 2.05f;
                float stackRad = Topology.SampleShoalRadius(stackAng) + 11.5f;
                Vector3 stPos = new Vector3(Mathf.Cos(stackAng) * stackRad, -1.10f, Mathf.Sin(stackAng) * stackRad);
                Mesh stMain = ToyTerrainMeshFactory.CreateFacetedRockMesh(610 + st, 2.3f, 2.8f, 2.1f, 0.26f, 0.34f);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"SeaStack_{st}", stMain, stPos + Vector3.up * 0.4f, Quaternion.Euler(0f, st * 55f, 0f), rockDark);
                Mesh stSide = ToyTerrainMeshFactory.CreateFacetedRockMesh(620 + st, 1.4f, 1.6f, 1.3f, 0.26f, 0.34f);
                ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"SeaStackSpur_{st}", stSide, stPos + new Vector3(1.6f, 0.2f, -1.1f), Quaternion.Euler(0f, st * 80f, 0f), rockLight);
                Mesh stFoam = ToyTerrainMeshFactory.CreateHollowRingMesh(2.6f, 3.8f, 0f, 22);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(coastalStatic, $"SeaStackFoam_{st}", stFoam, new Vector3(stPos.x, -0.96f, stPos.z), Quaternion.identity, foamMat), ShadowCastingMode.Off, false);
            }

            ProceduralMeshCombiner.CombineStaticHierarchy(coastalStatic);

            // 3. Sculpted toy sailboats (5) cruising around the island + bobbing buoys + soaring seabirds
            float[] boatAngles = { lhAng + 0.42f, lhAng + 1.45f, lhAng + Mathf.PI + 0.65f, lhAng - 0.85f, lhAng + 2.55f };
            Material hullMat = Palette.GetLit("SailHull", Palette.RoofCedar, 0.3f, 0f, "wood");
            Material sailWhite = Palette.GetLit("SailWhite", Palette.SailWhite, 0.25f, 0f, "cloth");
            Material sailCrimson = Palette.GetLit("SailCrimson", Palette.TeamRedLight, 0.25f, 0f, "cloth");
            Material sailAmber = Palette.GetLit("SailAmber", Palette.AutumnGoldLeaf, 0.25f, 0f, "cloth");
            Material brassMat = Palette.GetLit("SeaBrass", Palette.BronzeAged, 0.55f, 0.6f);
            Mesh skiffHullMesh = MedievalBuildingMeshFactory.CreateWoodenSkiffMesh(3.4f, 1.35f, 0.65f);

            for (int i = 0; i < boatAngles.Length; i++)
            {
                float rBoat = Topology.SampleShoalRadius(boatAngles[i]) + 13.5f + (i % 2) * 3.0f;
                Vector3 boatPos = new Vector3(Mathf.Cos(boatAngles[i]) * rBoat, -0.95f, Mathf.Sin(boatAngles[i]) * rBoat);
                var boat = new GameObject($"ToySailboat_{i}").transform;
                boat.SetParent(parent, false);
                boat.position = boatPos;
                Material sailColor = i % 3 == 0 ? sailWhite : (i % 3 == 1 ? sailCrimson : sailAmber);
                ToyTerrainMeshFactory.CreateMeshObject(boat, "Hull", skiffHullMesh, new Vector3(0f, 0.16f, 0f), Quaternion.Euler(0f, 90f, 0f), hullMat);
                ToyBuildingFactory.AddPart(boat, PrimitiveType.Cylinder, "Mast", new Vector3(0f, 1.55f, 0f), new Vector3(0.14f, 1.35f, 0.14f), Vector3.zero, trunkMat);
                ToyBuildingFactory.AddPart(boat, PrimitiveType.Cube, "MainSail", new Vector3(0f, 1.75f, 0.12f), new Vector3(0.10f, 1.75f, 1.45f), new Vector3(0f, 14f, 0f), sailColor);
                ToyBuildingFactory.AddPart(boat, PrimitiveType.Cube, "ForeJib", new Vector3(0f, 1.38f, 1.08f), new Vector3(0.08f, 1.15f, 0.78f), new Vector3(14f, 10f, 0f), sailWhite);
                ToyBuildingFactory.AddPart(boat, PrimitiveType.Cube, "MastPennant", new Vector3(0f, 2.84f, -0.24f), new Vector3(0.06f, 0.14f, 0.48f), Vector3.zero, sailColor);
                _sailboats.Add(boat);
                _sailboatBasePos.Add(boatPos);
                _sailboatPhases.Add(i * 1.65f);
            }

            // 4 Bobbing striped harbor channel buoys along ocean approaches
            for (int b = 0; b < 4; b++)
            {
                float bAng = lhAng + b * (Mathf.PI * 0.5f) + 0.25f;
                float rBuoy = Topology.SampleShoalRadius(bAng) + 7.2f;
                Vector3 bPos = new Vector3(Mathf.Cos(bAng) * rBuoy, -0.96f, Mathf.Sin(bAng) * rBuoy);
                var buoy = new GameObject($"ChannelBuoy_{b}").transform;
                buoy.SetParent(parent, false);
                buoy.position = bPos;
                ToyBuildingFactory.AddPart(buoy, PrimitiveType.Cylinder, "Float", new Vector3(0f, 0.12f, 0f), new Vector3(0.85f, 0.18f, 0.85f), Vector3.zero, hullMat);
                ToyBuildingFactory.AddPart(buoy, PrimitiveType.Cylinder, "StripeRed", new Vector3(0f, 0.52f, 0f), new Vector3(0.40f, 0.35f, 0.40f), Vector3.zero, sailCrimson);
                ToyBuildingFactory.AddPart(buoy, PrimitiveType.Cube, "TopBeacon", new Vector3(0f, 0.94f, 0f), Vector3.one * 0.24f, Vector3.zero, brassMat);
                _buoys.Add(buoy);
                _buoyBasePos.Add(bPos);
                _buoyPhases.Add(b * 1.57f);
            }

            // 7 Soaring coastal seabirds circling above beaches and islets
            for (int g = 0; g < 7; g++)
            {
                float gAng = (g / 7f) * Mathf.PI * 2f;
                float rGull = Topology.SampleBeachRadius(gAng) + 4.5f;
                Vector3 center = new Vector3(Mathf.Cos(gAng) * rGull, 10.2f + (g % 3) * 1.4f, Mathf.Sin(gAng) * rGull);
                var gull = new GameObject($"CoastalGull_{g}").transform;
                gull.SetParent(parent, false);
                gull.position = center;
                ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(gull, PrimitiveType.Cube, "Body", Vector3.zero, new Vector3(0.14f, 0.10f, 0.46f), Vector3.zero, sailWhite), ShadowCastingMode.Off, false);
                ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(gull, PrimitiveType.Cube, "WingL", new Vector3(-0.34f, 0.08f, 0f), new Vector3(0.68f, 0.04f, 0.20f), new Vector3(0f, 10f, 18f), sailWhite), ShadowCastingMode.Off, false);
                ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(gull, PrimitiveType.Cube, "WingR", new Vector3(0.34f, 0.08f, 0f), new Vector3(0.68f, 0.04f, 0.20f), new Vector3(0f, -10f, -18f), sailWhite), ShadowCastingMode.Off, false);
                _seagulls.Add(gull);
                _seagullCenters.Add(center);
                _seagullPhases.Add(g * 0.90f);
            }
        }

        private static void SpawnIsletPinePrefab(GameObject prefab, Transform parent, Vector3 pos, float scale, float yawDeg, int variant)
        {
            GameObject inst = Object.Instantiate(prefab, parent, false);
            inst.transform.localPosition = pos;
            inst.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            inst.transform.localScale = Vector3.one * scale;
            var tvp = inst.GetComponent<TreeVisualPrefab>();
            if (tvp != null)
            {
                tvp.StripChildColliders();
                tvp.ApplyVariant(variant);
                tvp.PruneInactiveVariants();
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

            if (PlayerCount >= 3)
            {
                BuildRiverAndBridgesNFold(parent, riverRoot, riverBedMat, reedMat, cattailMat, wetRockMat, plankMat, railMat, stoneMat, stoneCapMat);
                return;
            }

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
            // Parented to _bridgesRoot so they stay hidden and impassable until minute 10:00 (BridgesOpenMatchSeconds)
            Bridges.Clear();
            _bridgesRoot = new GameObject("RiverBridges").transform;
            _bridgesRoot.SetParent(parent, false);
            GameObject bridgePrefab = Resources.Load<GameObject>("Prefabs/World/WoodenBridge");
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

                SpawnBridgeStructure(
                    bridgePrefab, center, crossDir, riverDir, crossYaw, b, 0, 1, 0,
                    plankMat, railMat, stoneMat, stoneCapMat);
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

            ProceduralMeshCombiner.CombineStaticHierarchy(_bridgesRoot);
            AreBridgesOpen = false;
            _bridgesRoot.gameObject.SetActive(false);

            ProceduralMeshCombiner.CombineStaticHierarchy(riverRoot);
        }

        private void SpawnBridgeStructure(
            GameObject bridgePrefab,
            Vector3 center,
            Vector3 crossDir,
            Vector3 riverDir,
            float crossYaw,
            int b,
            int sectorA,
            int sectorB,
            int armIndex,
            Material plankMat,
            Material railMat,
            Material stoneMat,
            Material stoneCapMat)
        {
            Bridges.Add(new BridgeInfo
            {
                Center = center,
                BlueBankEntry = Grounded(center - crossDir * 4.45f),
                RedBankEntry = Grounded(center + crossDir * 4.45f),
                CrossDir = crossDir,
                RiverDir = riverDir,
                HalfWidth = 1.80f,
                HalfLength = 3.95f,
                SectorA = sectorA,
                SectorB = sectorB,
                ArmIndex = armIndex
            });

            // Reserve bridgehead landings so early buildings never block future bridge exits
            Vector3 approachA = center - crossDir * 3.3f;
            Vector3 approachB = center + crossDir * 3.3f;
            BlockedLandmarks.Add(new Vector4(approachA.x, approachA.z, 1.85f, 1f));
            BlockedLandmarks.Add(new Vector4(approachB.x, approachB.z, 1.85f, 1f));

            if (bridgePrefab != null)
            {
                GameObject bridgeInst = Object.Instantiate(bridgePrefab, _bridgesRoot, false);
                bridgeInst.name = $"WoodenBridge_{b}";
                bridgeInst.transform.position = center + Vector3.up * 0.14f;
                bridgeInst.transform.rotation = Quaternion.Euler(0f, crossYaw, 0f);
                var bridgeVp = bridgeInst.GetComponent<WorldPropVariantPrefab>();
                if (bridgeVp != null)
                {
                    bridgeVp.StripChildColliders();
                    bridgeVp.ApplyVariant(b);
                    bridgeVp.PruneInactiveVariants();
                }
                else
                {
                    foreach (Collider col in bridgeInst.GetComponentsInChildren<Collider>(true))
                    {
                        if (col != null) Object.DestroyImmediate(col);
                    }
                }
                return;
            }

            var bridge = new GameObject($"WoodenBridge_{b}").transform;
            bridge.SetParent(_bridgesRoot, false);
            bridge.position = center + Vector3.up * 0.14f;
            bridge.rotation = Quaternion.Euler(0f, crossYaw, 0f);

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

            for (int k = -3; k <= 3; k++)
            {
                float z = k * 0.85f;
                float arch = 0.24f + (1f - (k * k) / 10.5f) * 0.42f;
                ToyBuildingFactory.AddPart(bridge, PrimitiveType.Cube, $"Plank_{k}", new Vector3(0f, arch, z), new Vector3(2.85f, 0.16f, 0.72f), new Vector3(k * -4.5f, 0f, 0f), plankMat);
            }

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

        private void BuildRiverAndBridgesNFold(
            Transform parent,
            Transform riverRoot,
            Material riverBedMat,
            Material reedMat,
            Material cattailMat,
            Material wetRockMat,
            Material plankMat,
            Material railMat,
            Material stoneMat,
            Material stoneCapMat)
        {
            _riverSamples.Clear();
            Bridges.Clear();
            _bridgesRoot = new GameObject("RiverBridges").transform;
            _bridgesRoot.SetParent(parent, false);
            GameObject bridgePrefab = Resources.Load<GameObject>("Prefabs/World/WoodenBridge");

            // Central pond where all N river arms meet cleanly without overlapping strips
            Mesh hubBed = CreateRiverDiscMesh(3.40f, -0.22f, 24);
            Mesh hubWater = CreateRiverDiscMesh(2.95f, 0.045f, 24);
            Mesh hubShimmer = CreateRiverDiscMesh(2.45f, 0.054f, 24);
            _extraProceduralMeshes.Add(hubBed);
            _extraProceduralMeshes.Add(hubWater);
            _extraProceduralMeshes.Add(hubShimmer);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverHubBed", hubBed, Vector3.zero, Quaternion.identity, riverBedMat), ShadowCastingMode.Off, true);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverHubSurface", hubWater, Vector3.zero, Quaternion.identity, _riverSurfaceMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, "RiverHubShimmer", hubShimmer, Vector3.zero, Quaternion.identity, _riverShimmerMat), ShadowCastingMode.Off, false);
            BlockedLandmarks.Add(new Vector4(0f, 0f, 3.3f, 1f));

            float innerBridgeOff = Random.Range(-3.2f, 3.2f);
            float outerBridgeOff = Random.Range(-3.5f, 3.5f);
            float rInnerBridge = Topology.BasePlayableRadius * 0.36f + innerBridgeOff;
            float rOuterBridge = Topology.BasePlayableRadius * 0.72f + outerBridgeOff;
            float[] armBridgeRadii = { rInnerBridge, rOuterBridge };
            int bridgeCounter = 0;

            for (int arm = 0; arm < PlayerCount; arm++)
            {
                float armAng = Topology.GetRiverArmAngle(arm);
                Vector3 armDir = new Vector3(Mathf.Cos(armAng), 0f, Mathf.Sin(armAng));
                Vector3 armPerp = new Vector3(-armDir.z, 0f, armDir.x);

                float sMin = 2.6f;
                float sMax = sMin;
                for (float probe = sMin; probe <= Topology.TerrainHalfExtent + 24f; probe += 0.5f)
                {
                    Vector3 p = armDir * probe + armPerp * SampleRiverArmWobble(probe);
                    float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                    float ang = r > 0.001f ? Mathf.Atan2(p.z, p.x) : armAng;
                    if (r > Topology.SampleBeachRadius(ang) + 2.2f) break;
                    sMax = probe;
                }

                int segments = 64;
                Vector3[] armPoints = new Vector3[segments + 1];
                float[] armWidthScales = new float[segments + 1];
                for (int i = 0; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    float s = Mathf.Lerp(sMin, sMax, t);
                    Vector3 pos = armDir * s + armPerp * SampleRiverArmWobble(s);
                    float r = Mathf.Sqrt(pos.x * pos.x + pos.z * pos.z);
                    float ang = r > 0.001f ? Mathf.Atan2(pos.z, pos.x) : armAng;
                    float playR = Topology.SamplePlayableRadius(ang);
                    float beachR = Topology.SampleBeachRadius(ang);

                    float estuaryStart = playR - 5.5f;
                    float estuaryEnd = beachR + 2.2f;
                    if (r > estuaryStart)
                    {
                        float estuaryT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - estuaryStart) / Mathf.Max(1f, estuaryEnd - estuaryStart)));
                        pos.y = Mathf.Lerp(0f, -1.18f, estuaryT);
                        armWidthScales[i] = Mathf.Lerp(1.0f, 1.36f, estuaryT);
                    }
                    else
                    {
                        pos.y = 0f;
                        armWidthScales[i] = 1.0f;
                    }

                    armPoints[i] = pos;
                    if (IsInsidePlayableIsland(pos, 0f))
                    {
                        if (s >= 8.0f) _riverSamples.Add(new Vector3(pos.x, 0f, pos.z));
                        if (i % 2 == 0)
                        {
                            BlockedLandmarks.Add(new Vector4(pos.x, pos.z, 2.5f, 1f));
                        }
                    }
                }

                Mesh bed = ToyTerrainMeshFactory.CreateRiverChannelMesh(armPoints, 2.18f, 1.92f, 1.62f, -0.05f, -0.22f);
                Mesh surf = ToyTerrainMeshFactory.CreateRiverWaterMesh(armPoints, 2.18f, 0.045f, -0.020f, 0.20f, armWidthScales);
                Mesh shim = ToyTerrainMeshFactory.CreateRiverWaterMesh(armPoints, 1.85f, 0.054f, 0.00f, 0.15f, armWidthScales);
                _extraProceduralMeshes.Add(bed);
                _extraProceduralMeshes.Add(surf);
                _extraProceduralMeshes.Add(shim);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, $"RiverBed_Arm{arm}", bed, Vector3.zero, Quaternion.identity, riverBedMat), ShadowCastingMode.Off, true);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, $"RiverSurface_Arm{arm}", surf, Vector3.zero, Quaternion.identity, _riverSurfaceMat), ShadowCastingMode.Off, false);
                ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, $"RiverShimmer_Arm{arm}", shim, Vector3.zero, Quaternion.identity, _riverShimmerMat), ShadowCastingMode.Off, false);

                // Two arched wooden bridges per radial river arm (6 on 3P, 8 on 4P)
                for (int bi = 0; bi < armBridgeRadii.Length; bi++)
                {
                    float s = armBridgeRadii[bi];
                    Vector3 center = armDir * s + armPerp * SampleRiverArmWobble(s);
                    float sNext = s + 1.5f;
                    Vector3 nextCenter = armDir * sNext + armPerp * SampleRiverArmWobble(sNext);
                    Vector3 riverDir = (nextCenter - center).normalized;
                    Vector3 crossDir = Vector3.Cross(Vector3.up, riverDir).normalized;
                    if (Vector3.Dot(crossDir, armPerp) < 0f) crossDir = -crossDir;
                    float crossYaw = Quaternion.LookRotation(crossDir).eulerAngles.y;

                    int secA = Topology.GetSectorForPosition(center - crossDir * 5.0f);
                    int secB = Topology.GetSectorForPosition(center + crossDir * 5.0f);
                    SpawnBridgeStructure(
                        bridgePrefab, center, crossDir, riverDir, crossYaw, bridgeCounter++, secA, secB, arm,
                        plankMat, railMat, stoneMat, stoneCapMat);
                }

                // Natural riverbank reeds, cattails & wet stream stones along arm
                for (int i = 4; i < segments - 4; i += 4)
                {
                    Vector3 c = armPoints[i];
                    bool nearBridge = false;
                    for (int b = 0; b < Bridges.Count; b++)
                    {
                        if (Vector3.Distance(c, Bridges[b].Center) < 5.6f) { nearBridge = true; break; }
                    }
                    if (nearBridge) continue;

                    Vector3 tan = armPoints[i + 1] - armPoints[i - 1];
                    tan.y = 0f;
                    tan.Normalize();
                    Vector3 sideVec = new Vector3(tan.z, 0f, -tan.x);
                    float sideSign = (i % 8 == 0) ? 1f : -1f;
                    Vector3 bankSpot = new Vector3(c.x, 0f, c.z) + sideVec * (sideSign * 2.42f);
                    if (!IsInsidePlayableIsland(bankSpot, 3.0f)) continue;
                    bankSpot.y = SampleHeight(bankSpot.x, bankSpot.z) - 0.04f;

                    Mesh reedMesh = ToyTerrainMeshFactory.CreateReedClumpMesh(820 + ((arm * 7 + i) % 6), 0.34f, 0.78f, 7);
                    ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, $"ReedClump_{arm}_{i}", reedMesh, bankSpot, Quaternion.Euler(0f, i * 47f, 0f), reedMat), ShadowCastingMode.Off, true);
                    if (i % 8 == 4)
                    {
                        ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(riverRoot, PrimitiveType.Capsule, $"Cattail_{arm}_{i}", bankSpot + new Vector3(0.12f, 0.68f, -0.08f), new Vector3(0.08f, 0.14f, 0.08f), new Vector3(8f, i * 22f, -6f), cattailMat), ShadowCastingMode.Off, false);
                    }
                    if (i % 12 == 0)
                    {
                        Vector3 stoneSpot = new Vector3(c.x, 0f, c.z) - sideVec * (sideSign * 2.08f);
                        if (!IsInsidePlayableIsland(stoneSpot, 3.0f)) continue;
                        stoneSpot.y = SampleHeight(stoneSpot.x, stoneSpot.z) - 0.02f;
                        Mesh wetStone = ToyTerrainMeshFactory.CreateFacetedRockMesh(840 + ((arm * 3 + i) % 4), 0.34f, 0.22f, 0.30f, 0.28f, 0.30f);
                        ProceduralMeshCombiner.SetShadowMode(ToyTerrainMeshFactory.CreateMeshObject(riverRoot, $"RiverStone_{arm}_{i}", wetStone, stoneSpot, Quaternion.Euler(0f, i * 33f, 0f), wetRockMat), ShadowCastingMode.Off, true);
                    }
                }
            }

            ProceduralMeshCombiner.CombineStaticHierarchy(_bridgesRoot);
            AreBridgesOpen = false;
            _bridgesRoot.gameObject.SetActive(false);

            ProceduralMeshCombiner.CombineStaticHierarchy(riverRoot);
        }

        private static Mesh CreateRiverDiscMesh(float radius, float y, int segments)
        {
            var mesh = new Mesh { name = "RiverHubDisc" };
            var verts = new Vector3[segments + 1];
            var normals = new Vector3[segments + 1];
            var uvs = new Vector2[segments + 1];
            var tris = new int[segments * 3];

            verts[0] = new Vector3(0f, y, 0f);
            normals[0] = Vector3.up;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float cs = Mathf.Cos(a);
                float sn = Mathf.Sin(a);
                verts[i + 1] = new Vector3(cs * radius, y, sn * radius);
                normals[i + 1] = Vector3.up;
                uvs[i + 1] = new Vector2(0.5f + cs * 0.5f, 0.5f + sn * 0.5f);
                int next = ((i + 1) % segments) + 1;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = next;
                tris[i * 3 + 2] = i + 1;
            }
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            return mesh;
        }

        private void BuildBiomeReliefAndTrails(Transform parent)
        {
            Material cobblePadMat = Palette.GetLit("TownPlazaCobble", Palette.RoadCobble, 0.16f, 0f, "stone", null, new Vector2(2.4f, 2.4f));
            Material cliffDark = Palette.GetLit("CliffDark", Palette.GraniteDark, 0.18f, 0f, "rock");
            Material cliffMid = Palette.GetLit("CliffMid", Palette.GraniteMid, 0.20f, 0f, "rock");
            Material cliffSand = Palette.GetLit("CliffSandstone", Palette.SandstoneWarm, 0.20f, 0f, "rock");
            Material cliffMoss = Palette.GetLit("CliffMoss", Palette.GraniteMoss, 0.16f, 0f, "rock");

            // Plazas, cliffs & wildflowers (road ribbons and flat green spots removed for clean 3D rolling terrain)
            var reliefRoot = new GameObject("BiomeRelief").transform;
            reliefRoot.SetParent(parent, false);
            _roadSamples.Clear();

            // Organic cobblestone plazas under every active Town Hall approach
            for (int s = 0; s < PlayerCount; s++)
            {
                Faction f = Topology != null ? Topology.GetFactionForSector(s) : (s == 0 ? Faction.Blue : Faction.Red);
                Vector3 hallPos = GetTownHallPos(f);
                if (hallPos == Vector3.zero) continue;
                Mesh plaza = ToyTerrainMeshFactory.CreateOrganicPatchMesh(310 + s, 4.6f, 3.8f, 0.046f, -0.02f, 20);
                ProceduralMeshCombiner.SetShadowMode(
                    ToyTerrainMeshFactory.CreateMeshObject(reliefRoot, $"{f}TownPlaza", plaza, Grounded(hallPos + new Vector3(0f, 0f, -1.6f)), Quaternion.identity, cobblePadMat),
                    ShadowCastingMode.Off, true);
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

                Vector2Int centerCoord = Topology != null ? Topology.GetCenterZoneCoord() : new Vector2Int(2, 2);
                float scaleH = z == centerCoord ? 1.32f : 1.0f;
                var mound = new GameObject($"RockyCliff_{z.x}_{z.y}").transform;
                mound.SetParent(reliefRoot, false);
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

            // Scattered wildflower clusters grounded cleanly onto 3D undulating terrain (no flat green discs)
            float rSpan = Topology.MaxPlayableRadius - 4f;
            int flowerAttempts = PlayerCount == 2 ? 42 : (PlayerCount == 3 ? 58 : 68);
            for (int i = 0; i < flowerAttempts; i++)
            {
                Vector3 pos = new Vector3(Random.Range(-rSpan, rSpan), 0f, Random.Range(-rSpan, rSpan));
                if (!IsInsidePlayableIsland(pos, 3.5f)) continue;
                bool nearTown = false;
                for (int h = 0; h < _townHallPositions.Length; h++)
                {
                    if (_townHallPositions[h] != Vector3.zero && Vector3.Distance(pos, _townHallPositions[h]) < 9f)
                    {
                        nearTown = true;
                        break;
                    }
                }
                if (nearTown) continue;
                if (IsNearRiver(pos, 4.2f)) continue;
                pos.y = SampleHeight(pos.x, pos.z) + 0.01f;

                if (i % 2 == 0)
                {
                    AddFlowerCluster(reliefRoot, Grounded(pos + new Vector3(Random.Range(-1.8f, 1.8f), 0f, Random.Range(-1.8f, 1.8f)), 0.02f));
                }
            }

            ProceduralMeshCombiner.CombineStaticHierarchy(reliefRoot);
        }

        private bool IsNearRoad(Vector3 pos, float clearance) => false;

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

            if (PlayerCount >= 3)
            {
                BuildFiniteStoneDepositsNFold(stoneRoot);
                return;
            }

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

        private void BuildFiniteStoneDepositsNFold(Transform stoneRoot)
        {
            int hHalf = _budget.HeartlandStone / 2;
            int[] heartBudget = { hHalf, _budget.HeartlandStone - hHalf };
            int[] flankBudget = Random.value < 0.5f ? new[] { 7, 7 } : new[] { 8, 8 };
            int[] frontierBudget = Random.value < 0.5f ? new[] { 6, 6, 6 } : new[] { 7, 7, 6 };
            int[] centerBudget = Random.value < 0.5f ? new[] { 8, 8, 8 } : new[] { 9, 9, 8 };

            Vector2Int home0 = Topology.GetHomeZoneCoord(Topology.GetFactionForSector(0));
            Vector2Int flank0 = _rockyNeutralZones.Count > 0 ? _rockyNeutralZones[0] : home0;
            Vector2Int frontier0 = _rockyNeutralZones.Count > PlayerCount ? _rockyNeutralZones[PlayerCount] : Topology.GetCenterZoneCoord();
            Vector2Int centerCoord = Topology.GetCenterZoneCoord();

            PlaceAndCloneZoneStoneNFold(stoneRoot, home0, heartBudget);
            if (flank0 != home0) PlaceAndCloneZoneStoneNFold(stoneRoot, flank0, flankBudget);
            if (frontier0 != centerCoord && frontier0 != flank0 && frontier0 != home0) PlaceAndCloneZoneStoneNFold(stoneRoot, frontier0, frontierBudget);
            PlaceZoneStoneBudget(stoneRoot, centerCoord, centerBudget);
        }

        private void PlaceAndCloneZoneStoneNFold(Transform stoneRoot, Vector2Int sector0Zone, int[] budget)
        {
            int startIdx = StoneNodes.Count;
            PlaceZoneStoneBudget(stoneRoot, sector0Zone, budget);
            int placedCount = StoneNodes.Count - startIdx;
            if (placedCount <= 0) return;

            var srcPositions = new Vector3[placedCount];
            var srcAmounts = new int[placedCount];
            int total = 0;
            for (int i = 0; i < placedCount; i++)
            {
                ResourceNode n = StoneNodes[startIdx + i];
                srcPositions[i] = n.transform.position;
                srcAmounts[i] = n.RemainingAmount;
                total += srcAmounts[i];
            }

            float sectorStep = (Mathf.PI * 2f) / PlayerCount;
            Vector2 srcCentXZ = Topology.GetZoneCentroidXZ(sector0Zone);
            Vector2Int home0 = Topology.GetHomeZoneCoord(Topology.GetFactionForSector(0));
            bool isHome = sector0Zone == home0;
            for (int s = 1; s < PlayerCount; s++)
            {
                float rot = s * sectorStep;
                Vector2Int rotZone = isHome
                    ? Topology.GetHomeZoneCoord(Topology.GetFactionForSector(s))
                    : Topology.WorldToZone(RotateXZ(new Vector3(srcCentXZ.x, 0f, srcCentXZ.y), rot));
                InitialStoneByZone[rotZone] = total;

                for (int i = 0; i < placedCount; i++)
                {
                    Vector3 rotPos = RotateXZ(srcPositions[i], rot);
                    rotPos = Topology.ClampInsideZone(rotPos, rotZone, 1.4f);
                    if (WorldToZoneCoord(rotPos) != rotZone)
                    {
                        rotPos = Topology.ClampInsideZone(rotPos, rotZone, 1.0f);
                    }
                    SpawnStone(stoneRoot, Grounded(rotPos), srcAmounts[i]);
                }
            }
        }

        private bool IsSafeInZoneForHeartlandNode(Vector3 pos, Vector2Int zone, float minHallDist, float minNodeSpacing, float islandMargin)
        {
            if (WorldToZoneCoord(pos) != zone) return false;
            if (!IsInsidePlayableIsland(pos, islandMargin) || IsNearRiver(pos, 1.4f)) return false;
            for (int h = 0; h < _townHallPositions.Length; h++)
            {
                if (_townHallPositions[h] != Vector3.zero && PlanarDist(pos, _townHallPositions[h]) < minHallDist) return false;
            }
            for (int i = 0; i < ResourceNodes.Count; i++)
            {
                if (PlanarDist(pos, ResourceNodes[i].transform.position) < minNodeSpacing) return false;
            }
            return true;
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
                if (WorldToZoneCoord(pos) != zone || !IsSpotClearForNode(pos, 3.6f) || IsNearRoad(pos, 2.1f)) continue;
                SpawnStone(parent, Grounded(pos), nodeAmounts[placed]);
                placed++;
            }

            // Ring 1 fallback keeps full Town Hall clearance inside the target polygon
            for (int ring = 0; ring < 48 && placed < nodeAmounts.Length; ring++)
            {
                float ang = (ring / 16f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                float rad = 4.6f + (ring / 16) * 3.8f;
                Vector3 pos = Topology.ClampInsideZone(center + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad), zone, 2.4f);
                if (WorldToZoneCoord(pos) != zone || !IsSpotClearForNode(pos, 2.6f)) continue;
                SpawnStone(parent, Grounded(pos), nodeAmounts[placed]);
                placed++;
            }

            // Tier 2 relaxed fallback: stays strictly inside zone, away from Town Hall and existing nodes
            float[] t2Radii = { 5.4f, 6.8f, 8.2f, 9.6f };
            for (int ri = 0; ri < t2Radii.Length && placed < nodeAmounts.Length; ri++)
            {
                for (int step = 0; step < 36 && placed < nodeAmounts.Length; step++)
                {
                    float ang = (step / 36f) * Mathf.PI * 2f;
                    Vector3 pos = Topology.ClampInsideZone(center + new Vector3(Mathf.Cos(ang) * t2Radii[ri], 0f, Mathf.Sin(ang) * t2Radii[ri]), zone, 1.4f);
                    if (!IsSafeInZoneForHeartlandNode(pos, zone, 5.2f, 2.2f, 1.5f)) continue;
                    SpawnStone(parent, Grounded(pos), nodeAmounts[placed]);
                    placed++;
                }
            }

            // Tier 3 guaranteed fallback on tight/coastal cells (sector-agnostic, respects hall clearance & spacing)
            float[] t3Radii = { 4.8f, 6.2f, 7.8f, 9.4f };
            for (int ri = 0; ri < t3Radii.Length && placed < nodeAmounts.Length; ri++)
            {
                for (int step = 0; step < 48 && placed < nodeAmounts.Length; step++)
                {
                    float ang = (step / 48f) * Mathf.PI * 2f;
                    Vector3 pos = Topology.ClampInsideZone(center + new Vector3(Mathf.Cos(ang) * t3Radii[ri], 0f, Mathf.Sin(ang) * t3Radii[ri]), zone, 1.0f);
                    if (!IsSafeInZoneForHeartlandNode(pos, zone, 4.6f, 1.8f, 1.0f)) continue;
                    SpawnStone(parent, Grounded(pos), nodeAmounts[placed]);
                    placed++;
                }
            }

            // Absolute last resort if irregular border constrained all angles
            for (int step = 0; step < 32 && placed < nodeAmounts.Length; step++)
            {
                float ang = (step / 32f) * Mathf.PI * 2f;
                Vector3 pos = Topology.ClampInsideZone(center + new Vector3(Mathf.Cos(ang) * 5.2f, 0f, Mathf.Sin(ang) * 5.2f), zone, 0.8f);
                if (WorldToZoneCoord(pos) != zone) continue;
                bool tooClose = false;
                for (int h = 0; h < _townHallPositions.Length; h++)
                {
                    if (_townHallPositions[h] != Vector3.zero && PlanarDist(pos, _townHallPositions[h]) < 4.5f) { tooClose = true; break; }
                }
                if (tooClose) continue;
                for (int n = 0; n < ResourceNodes.Count; n++)
                {
                    if (PlanarDist(pos, ResourceNodes[n].transform.position) < 1.6f) { tooClose = true; break; }
                }
                if (tooClose) continue;
                SpawnStone(parent, Grounded(pos), nodeAmounts[placed]);
                placed++;
            }
        }

        private void BuildForestsAndDecor(Transform parent)
        {
            var nodesRoot = new GameObject("ForestResources").transform;
            nodesRoot.SetParent(parent, false);

            if (PlayerCount >= 3)
            {
                BuildForestsAndDecorNFold(nodesRoot, parent);
                return;
            }

            // Mirrored starter trees in Heartlands (0,0) & (4,4) with guaranteed fallback to bare minimum
            int blueStarter = 0;
            int starterAttempts = 0;
            int targetStarterTrees = Mathf.Max(2, _budget.HeartlandTrees);
            Vector2Int blueHomeCoord = new Vector2Int(0, 0);
            Vector2Int redHomeCoord = new Vector2Int(4, 4);
            while (blueStarter < targetStarterTrees && starterAttempts < 100)
            {
                starterAttempts++;
                float ang = starterAttempts <= 16
                    ? (blueStarter / (float)targetStarterTrees) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f)
                    : Random.Range(0f, Mathf.PI * 2f);
                float rad = starterAttempts <= 16 ? Random.Range(7.8f, 11.5f) : Random.Range(6.8f, 12.8f);
                Vector3 off = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                Vector3 bluePos = Topology.ClampInsideZone(BlueTownHallPos + off, blueHomeCoord, 2.5f);
                Vector3 redPos = Topology.ClampInsideZone(new Vector3(-bluePos.x, 0f, -bluePos.z), redHomeCoord, 2.5f);

                if (WorldToZoneCoord(bluePos) != blueHomeCoord || WorldToZoneCoord(redPos) != redHomeCoord) continue;
                if (!IsSpotClearForNode(bluePos, 2.8f) || IsNearRoad(bluePos, 2.1f)) continue;
                if (!IsSpotClearForNode(redPos, 2.8f) || IsNearRoad(redPos, 2.1f)) continue;

                bool isPine = Random.value > 0.42f;
                bool isAutumn = !isPine && Random.value > 0.70f;
                float treeScale = Random.Range(0.92f, 1.22f);
                SpawnTree(nodesRoot, Grounded(bluePos), isPine, isAutumn, treeScale);
                SpawnTree(nodesRoot, Grounded(redPos), isPine, isAutumn, treeScale);
                blueStarter++;
            }

            float[] treeT2Radii = { 5.8f, 7.2f, 8.8f, 10.4f };
            for (int ri = 0; ri < treeT2Radii.Length && blueStarter < targetStarterTrees; ri++)
            {
                for (int step = 0; step < 24 && blueStarter < targetStarterTrees; step++)
                {
                    float ang = (step / 24f) * Mathf.PI * 2f + 0.19f;
                    Vector3 off = new Vector3(Mathf.Cos(ang) * treeT2Radii[ri], 0f, Mathf.Sin(ang) * treeT2Radii[ri]);
                    Vector3 bluePos = Topology.ClampInsideZone(BlueTownHallPos + off, blueHomeCoord, 1.5f);
                    Vector3 redPos = Topology.ClampInsideZone(new Vector3(-bluePos.x, 0f, -bluePos.z), redHomeCoord, 1.5f);
                    if (!IsSafeInZoneForHeartlandNode(bluePos, blueHomeCoord, 5.4f, 2.1f, 1.5f)) continue;
                    if (!IsSafeInZoneForHeartlandNode(redPos, redHomeCoord, 5.4f, 2.1f, 1.5f)) continue;

                    bool isPine = Random.value > 0.42f;
                    bool isAutumn = !isPine && Random.value > 0.70f;
                    float treeScale = Random.Range(0.92f, 1.22f);
                    SpawnTree(nodesRoot, Grounded(bluePos), isPine, isAutumn, treeScale);
                    SpawnTree(nodesRoot, Grounded(redPos), isPine, isAutumn, treeScale);
                    blueStarter++;
                }
            }

            float[] treeT3Radii = { 5.0f, 6.4f, 8.0f, 9.8f };
            for (int ri = 0; ri < treeT3Radii.Length && blueStarter < targetStarterTrees; ri++)
            {
                for (int step = 0; step < 48 && blueStarter < targetStarterTrees; step++)
                {
                    float ang = (step / 48f) * Mathf.PI * 2f;
                    Vector3 off = new Vector3(Mathf.Cos(ang) * treeT3Radii[ri], 0f, Mathf.Sin(ang) * treeT3Radii[ri]);
                    Vector3 bluePos = Topology.ClampInsideZone(BlueTownHallPos + off, blueHomeCoord, 1.0f);
                    Vector3 redPos = Topology.ClampInsideZone(new Vector3(-bluePos.x, 0f, -bluePos.z), redHomeCoord, 1.0f);
                    if (!IsSafeInZoneForHeartlandNode(bluePos, blueHomeCoord, 4.6f, 1.6f, 1.1f)) continue;
                    if (!IsSafeInZoneForHeartlandNode(redPos, redHomeCoord, 4.6f, 1.6f, 1.1f)) continue;

                    bool isPine = Random.value > 0.42f;
                    bool isAutumn = !isPine && Random.value > 0.70f;
                    float treeScale = Random.Range(0.92f, 1.22f);
                    SpawnTree(nodesRoot, Grounded(bluePos), isPine, isAutumn, treeScale);
                    SpawnTree(nodesRoot, Grounded(redPos), isPine, isAutumn, treeScale);
                    blueStarter++;
                }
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

            int targetTufts = PlayerCount == 2 ? 1180 : (PlayerCount == 3 ? 1650 : 1950);
            int maxAttempts = targetTufts * 5;
            int placed = 0;
            int attempts = 0;
            float grassBound = Topology.MaxPlayableRadius + 1.5f;
            while (placed < targetTufts && attempts < maxAttempts)
            {
                attempts++;
                Vector3 p = new Vector3(Random.Range(-grassBound, grassBound), 0f, Random.Range(-grassBound, grassBound));
                if (!IsInsidePlayableIsland(p, 1.2f)) continue;
                if (Mathf.Abs(GetRiverSignedDistance(p)) < 3.25f) continue;
                if (IsNearRoad(p, 1.75f)) continue;
                bool nearTown = false;
                for (int h = 0; h < _townHallPositions.Length; h++)
                {
                    Vector3 hall = _townHallPositions[h];
                    if (hall != Vector3.zero && Vector3.Distance(p, hall + new Vector3(0f, 0f, -1.2f)) < 5.2f)
                    {
                        nearTown = true;
                        break;
                    }
                }
                if (nearTown) continue;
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
            for (int h = 0; h < _townHallPositions.Length; h++)
            {
                if (_townHallPositions[h] != Vector3.zero && PlanarDist(pos, _townHallPositions[h]) < 7.8f) return false;
            }
            if (IsNearRiver(pos, 1.8f)) return false;
            if (IsBlockedByLandmark(pos, 1.8f, out _)) return false;

            // Keep exact Voronoi zone centroids clear so Defense Towers and Houses snap neatly
            if (Topology != null)
            {
                foreach (Vector2Int coord in Topology.AllZoneCoords)
                {
                    Vector3 zc = ZoneCenter(coord);
                    if (PlanarDist(pos, zc) < 3.4f) return false;
                }
            }
            else
            {
                for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
                {
                    for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                    {
                        Vector3 zc = ZoneCenter(new Vector2Int(gx, gz));
                        if (PlanarDist(pos, zc) < 3.4f) return false;
                    }
                }
            }

            for (int i = 0; i < ResourceNodes.Count; i++)
            {
                if (PlanarDist(pos, ResourceNodes[i].transform.position) < minSpacing) return false;
            }
            return true;
        }

        private void BuildForestsAndDecorNFold(Transform nodesRoot, Transform parent)
        {
            Vector2Int home0 = Topology.GetHomeZoneCoord(Topology.GetFactionForSector(0));
            Vector3 hall0 = GetSectorTownHallPos(0);
            float sectorStep = (Mathf.PI * 2f) / PlayerCount;

            void SpawnClonedTree(Vector3 pos0, bool isPine, bool isAutumn, float treeScale)
            {
                SpawnTree(nodesRoot, Grounded(pos0), isPine, isAutumn, treeScale);
                for (int s = 1; s < PlayerCount; s++)
                {
                    Vector3 rotPos = RotateXZ(pos0, s * sectorStep);
                    SpawnTree(nodesRoot, Grounded(rotPos), isPine, isAutumn, treeScale);
                }
            }

            void SpawnClonedHomeTree(Vector3 pos0, bool isPine, bool isAutumn, float treeScale)
            {
                SpawnTree(nodesRoot, Grounded(pos0), isPine, isAutumn, treeScale);
                for (int s = 1; s < PlayerCount; s++)
                {
                    Vector2Int homeS = Topology.GetHomeZoneCoord(Topology.GetFactionForSector(s));
                    Vector3 rotPos = Topology.ClampInsideZone(RotateXZ(pos0, s * sectorStep), homeS, 1.1f);
                    SpawnTree(nodesRoot, Grounded(rotPos), isPine, isAutumn, treeScale);
                }
            }

            // 1. Starter trees in Sector 0 Heartland cloned identically across all N sectors with guaranteed fallback
            int starterPlaced = 0;
            int starterAttempts = 0;
            int targetStarterTrees = Mathf.Max(2, _budget.HeartlandTrees);
            while (starterPlaced < targetStarterTrees && starterAttempts < 120)
            {
                starterAttempts++;
                float ang = starterAttempts <= 16
                    ? (starterPlaced / (float)targetStarterTrees) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f)
                    : Random.Range(0f, Mathf.PI * 2f);
                float rad = starterAttempts <= 16 ? Random.Range(7.8f, 11.5f) : Random.Range(6.8f, 12.8f);
                Vector3 off = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                Vector3 cand0 = Topology.ClampInsideZone(hall0 + off, home0, 2.5f);

                if (WorldToZoneCoord(cand0) != home0) continue;
                if (!IsSpotClearForNode(cand0, 2.8f) || IsNearRoad(cand0, 2.1f)) continue;

                bool isPine = Random.value > 0.42f;
                bool isAutumn = !isPine && Random.value > 0.70f;
                float treeScale = Random.Range(0.92f, 1.22f);
                SpawnClonedHomeTree(cand0, isPine, isAutumn, treeScale);
                starterPlaced++;
            }

            float[] nfT2Radii = { 5.8f, 7.2f, 8.8f, 10.4f };
            for (int ri = 0; ri < nfT2Radii.Length && starterPlaced < targetStarterTrees; ri++)
            {
                for (int step = 0; step < 24 && starterPlaced < targetStarterTrees; step++)
                {
                    float ang = (step / 24f) * Mathf.PI * 2f + 0.19f;
                    Vector3 cand0 = Topology.ClampInsideZone(hall0 + new Vector3(Mathf.Cos(ang) * nfT2Radii[ri], 0f, Mathf.Sin(ang) * nfT2Radii[ri]), home0, 1.4f);
                    if (!IsSafeInZoneForHeartlandNode(cand0, home0, 5.4f, 2.1f, 1.5f)) continue;

                    bool isPine = Random.value > 0.42f;
                    bool isAutumn = !isPine && Random.value > 0.70f;
                    float treeScale = Random.Range(0.92f, 1.22f);
                    SpawnClonedHomeTree(cand0, isPine, isAutumn, treeScale);
                    starterPlaced++;
                }
            }

            float[] nfT3Radii = { 5.0f, 6.4f, 8.0f, 9.8f };
            for (int ri = 0; ri < nfT3Radii.Length && starterPlaced < targetStarterTrees; ri++)
            {
                for (int step = 0; step < 48 && starterPlaced < targetStarterTrees; step++)
                {
                    float ang = (step / 48f) * Mathf.PI * 2f;
                    Vector3 cand0 = Topology.ClampInsideZone(hall0 + new Vector3(Mathf.Cos(ang) * nfT3Radii[ri], 0f, Mathf.Sin(ang) * nfT3Radii[ri]), home0, 1.0f);
                    if (!IsSafeInZoneForHeartlandNode(cand0, home0, 4.6f, 1.6f, 1.1f)) continue;

                    bool isPine = Random.value > 0.42f;
                    bool isAutumn = !isPine && Random.value > 0.70f;
                    float treeScale = Random.Range(0.92f, 1.22f);
                    SpawnClonedHomeTree(cand0, isPine, isAutumn, treeScale);
                    starterPlaced++;
                }
            }

            // 2. Groves inside Sector 0 away from river arms, cloned symmetrically to Sectors 1..N-1
            int sectorGroves = 0;
            int targetSectorGroves = Mathf.Max(2, _budget.ForestGrovePairCount);
            int treesInSector0 = starterPlaced;
            int targetPerSectorTrees = Mathf.Max(24, _budget.TargetTotalTrees / 2);
            float rBound = Topology.MaxPlayableRadius - 3f;
            int attempts = 0;
            while (sectorGroves < targetSectorGroves && attempts < 320)
            {
                attempts++;
                Vector3 center0 = new Vector3(Random.Range(-rBound, rBound), 0f, Random.Range(-rBound, rBound));
                if (Topology.GetSectorForPosition(center0) != 0) continue;
                if (WorldToZoneCoord(center0) == home0) continue;
                if (Mathf.Abs(GetRiverSignedDistance(center0)) < 4.5f) continue;
                if (!IsInsidePlayableIsland(center0, 3.2f) || !IsSpotClearForNode(center0, 3.6f)) continue;

                bool denseGrove = sectorGroves < 2;
                int groveTarget = denseGrove ? 6 : Random.Range(3, 5);
                float maxSpread = denseGrove ? 6.4f : 7.6f;
                float minSpacing = denseGrove ? 2.45f : 2.55f;

                int placedInGrove = 0;
                int tries = 0;
                while (placedInGrove < groveTarget && tries < 36)
                {
                    tries++;
                    Vector2 off = Random.insideUnitCircle * Random.Range(2.0f, maxSpread);
                    Vector3 cand0 = center0 + new Vector3(off.x, 0f, off.y);

                    if (Topology.GetSectorForPosition(cand0) != 0) continue;
                    if (WorldToZoneCoord(cand0) == home0) continue;
                    if (Mathf.Abs(GetRiverSignedDistance(cand0)) < 3.2f) continue;
                    if (!IsInsidePlayableIsland(cand0, 2.5f)) continue;

                    if (IsSpotClearForNode(cand0, minSpacing) && !IsNearRoad(cand0, 2.25f))
                    {
                        bool isPine = Random.value > 0.40f;
                        bool isAutumn = !isPine && Random.value > 0.68f;
                        float treeScale = Random.Range(0.90f, 1.24f);
                        SpawnClonedTree(cand0, isPine, isAutumn, treeScale);
                        placedInGrove++;
                        treesInSector0++;
                    }
                }
                if (placedInGrove > 0) sectorGroves++;
            }

            // 3. Sector 0 top-up so every faction sector receives equal per-player tree budget (~30/player)
            int topUpAttempts = 0;
            while (treesInSector0 < targetPerSectorTrees && topUpAttempts < 240)
            {
                topUpAttempts++;
                Vector3 cand0 = new Vector3(Random.Range(-rBound, rBound), 0f, Random.Range(-rBound, rBound));
                if (Topology.GetSectorForPosition(cand0) != 0) continue;
                if (WorldToZoneCoord(cand0) == home0) continue;
                if (Mathf.Abs(GetRiverSignedDistance(cand0)) < 3.2f) continue;
                if (!IsInsidePlayableIsland(cand0, 2.5f)) continue;

                if (IsSpotClearForNode(cand0, 2.6f) && !IsNearRoad(cand0, 2.2f))
                {
                    bool isPine = Random.value > 0.40f;
                    bool isAutumn = !isPine && Random.value > 0.68f;
                    float treeScale = Random.Range(0.90f, 1.24f);
                    SpawnClonedTree(cand0, isPine, isAutumn, treeScale);
                    treesInSector0++;
                }
            }

            SpawnForestDecorScatter(parent, rBound, PlayerCount >= 3 ? 54 : 38);
        }

        private void SpawnForestDecorScatter(Transform parent, float rBound, int targetDecor)
        {
            var decorStatic = new GameObject("ForestDecorStatic").transform;
            decorStatic.SetParent(parent, false);
            Material bushMat = Palette.GetLit("BerryBush", Palette.BushGreen, 0.22f, 0f, "foliage");
            Material bushDeepMat = Palette.GetLit("BerryBushDeep", Palette.OakDeep, 0.20f, 0f, "foliage");
            Material capMat = Palette.GetLit("MushCap", Palette.MushroomRed, 0.3f, 0f);
            Material stalkMat = Palette.GetLit("MushStalk", Palette.PlasterCream, 0.2f, 0f);
            Material logMat = Palette.GetLit("FallenLog", Palette.BarkBrown, 0.20f, 0f, "bark");
            Material mossMat = Palette.GetLit("DecorMoss", Palette.GrassTuftLush, 0.18f, 0f);
            Material fungiMat = Palette.GetLit("DecorFungi", Palette.SandstoneWarm, 0.18f, 0f);
            Material rockMat = Palette.GetLit("DecorRock", Palette.GraniteMid, 0.20f, 0f, "rock");
            Material pinkMat = Palette.GetLit("DecorPink", Palette.FlowerPink, 0.26f, 0f);
            Material yellowMat = Palette.GetLit("DecorYellow", Palette.FlowerYellow, 0.26f, 0f);
            Material lavMat = Palette.GetLit("DecorLavender", Palette.FlowerLavender, 0.26f, 0f);

            int decorCount = 0;
            int decorAttempts = 0;
            while (decorCount < targetDecor && decorAttempts < targetDecor * 7)
            {
                decorAttempts++;
                Vector3 p = new Vector3(Random.Range(-rBound, rBound), 0f, Random.Range(-rBound, rBound));
                if (!IsInsidePlayableIsland(p, 2.0f) || !IsSpotClearForNode(p, 2.4f) || IsNearRoad(p, 2.2f)) continue;
                p.y = SampleHeight(p.x, p.z);

                var item = new GameObject($"ForestDecor_{decorCount}").transform;
                item.SetParent(decorStatic, false);
                item.position = p;
                item.rotation = Quaternion.Euler(0f, decorCount * 47f, 0f);

                int kind = decorCount % 4;
                if (kind == 0)
                {
                    // Layered berry bush + fern frond
                    ToyTerrainMeshFactory.CreateMeshObject(item, "ShrubA", ToyTerrainMeshFactory.CreateCanopyClusterMesh(900 + (decorCount % 6), 0.48f, 0.38f, 0.46f, 0.26f), Vector3.up * 0.24f, Quaternion.identity, bushMat);
                    ToyTerrainMeshFactory.CreateMeshObject(item, "ShrubB", ToyTerrainMeshFactory.CreateCanopyClusterMesh(950 + (decorCount % 6), 0.34f, 0.28f, 0.34f, 0.26f), new Vector3(0.28f, 0.18f, 0.18f), Quaternion.Euler(0f, 60f, 0f), bushDeepMat);
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(item, PrimitiveType.Cube, "Berry0", new Vector3(0.18f, 0.44f, -0.24f), Vector3.one * 0.08f, new Vector3(35f, 45f, 0f), capMat), ShadowCastingMode.Off, false);
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(item, PrimitiveType.Cube, "Berry1", new Vector3(-0.22f, 0.36f, 0.20f), Vector3.one * 0.075f, new Vector3(35f, 45f, 0f), capMat), ShadowCastingMode.Off, false);
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(item, PrimitiveType.Cube, "FernFrond", new Vector3(-0.34f, 0.10f, -0.18f), new Vector3(0.10f, 0.03f, 0.36f), new Vector3(-22f, -35f, 0f), bushMat), ShadowCastingMode.Off, false);
                }
                else if (kind == 1)
                {
                    // Fairy toadstool ring of 3 staggered mushrooms + mossy pebble
                    for (int m = 0; m < 3; m++)
                    {
                        float a = m * 2.1f;
                        float sc = m == 0 ? 1.0f : (m == 1 ? 0.72f : 0.56f);
                        Vector3 mp = new Vector3(Mathf.Cos(a) * 0.22f, 0f, Mathf.Sin(a) * 0.22f);
                        ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(item, PrimitiveType.Cylinder, $"Stem_{m}", mp + Vector3.up * (0.12f * sc), new Vector3(0.11f * sc, 0.12f * sc, 0.11f * sc), Vector3.zero, stalkMat), ShadowCastingMode.Off, false);
                        ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(item, PrimitiveType.Cube, $"Cap_{m}", mp + Vector3.up * (0.26f * sc), new Vector3(0.32f * sc, 0.14f * sc, 0.32f * sc), new Vector3(0f, m * 35f, 0f), capMat), ShadowCastingMode.Off, false);
                    }
                    ToyTerrainMeshFactory.CreateMeshObject(item, "Pebble", ToyTerrainMeshFactory.CreateFacetedRockMesh(920 + (decorCount % 5), 0.18f, 0.12f, 0.16f, 0.24f, 0.30f), Vector3.zero, Quaternion.identity, rockMat);
                }
                else if (kind == 2)
                {
                    // Mossy fallen hollow log + shelf bracket fungi
                    ToyBuildingFactory.AddPart(item, PrimitiveType.Cylinder, "MossLog", Vector3.up * 0.16f, new Vector3(0.26f, 0.72f, 0.26f), new Vector3(90f, 0f, 0f), logMat);
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(item, PrimitiveType.Cube, "LogMoss", new Vector3(0f, 0.28f, 0.08f), new Vector3(0.20f, 0.06f, 0.52f), Vector3.zero, mossMat), ShadowCastingMode.Off, false);
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(item, PrimitiveType.Cylinder, "LogFungi", new Vector3(0.13f, 0.18f, -0.22f), new Vector3(0.18f, 0.02f, 0.16f), Vector3.zero, fungiMat), ShadowCastingMode.Off, false);
                }
                else
                {
                    // Wildflower & fern rockery
                    ToyTerrainMeshFactory.CreateMeshObject(item, "FieldRock", ToyTerrainMeshFactory.CreateFacetedRockMesh(940 + (decorCount % 6), 0.34f, 0.24f, 0.30f, 0.25f, 0.32f), Vector3.zero, Quaternion.identity, rockMat);
                    ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(item, PrimitiveType.Cube, "RockMoss", new Vector3(0.06f, 0.18f, 0f), new Vector3(0.24f, 0.07f, 0.22f), Vector3.zero, mossMat), ShadowCastingMode.Off, false);
                    Material flMat = decorCount % 3 == 0 ? pinkMat : (decorCount % 3 == 1 ? yellowMat : lavMat);
                    for (int f = 0; f < 3; f++)
                    {
                        float a = f * 2.1f;
                        ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(item, PrimitiveType.Cube, $"Frond_{f}", new Vector3(Mathf.Cos(a) * 0.26f, 0.08f, Mathf.Sin(a) * 0.26f), new Vector3(0.09f, 0.025f, 0.32f), new Vector3(-25f, f * 120f, 0f), bushMat), ShadowCastingMode.Off, false);
                        ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(item, PrimitiveType.Cube, $"Flower_{f}", new Vector3(Mathf.Cos(a + 0.5f) * 0.28f, 0.10f, Mathf.Sin(a + 0.5f) * 0.28f), Vector3.one * 0.09f, new Vector3(0f, f * 45f, 0f), flMat), ShadowCastingMode.Off, false);
                    }
                }
                decorCount++;
            }

            ProceduralMeshCombiner.CombineStaticHierarchy(decorStatic);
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

            if (PlayerCount >= 3)
            {
                BuildFishShoalsNFold(fishRoot);
                return;
            }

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

        private void BuildFishShoalsNFold(Transform fishRoot)
        {
            // Collect river sample indices along Arm 0 cleanly away from center hub & bridges, then rotate to all N arms
            float arm0Ang = Topology.GetRiverArmAngle(0);
            Vector2 arm0Dir = new Vector2(Mathf.Cos(arm0Ang), Mathf.Sin(arm0Ang));
            Vector2 perp = new Vector2(-arm0Dir.y, arm0Dir.x);
            Vector2 sector0Dir = new Vector2(Mathf.Cos(Topology.Sector0CenterAngle), Mathf.Sin(Topology.Sector0CenterAngle));
            Vector2 bankDir0 = Vector2.Dot(perp, sector0Dir) >= 0f ? perp : -perp;
            Vector2Int centerCoord = Topology.GetCenterZoneCoord();

            var arm0Quiet = new List<int>();
            var arm0Fallback = new List<int>();
            var arm0Any = new List<int>();

            for (int i = 0; i < _riverSamples.Count; i++)
            {
                Vector3 p = _riverSamples[i];
                Vector2 p2 = new Vector2(p.x, p.z);
                float along = Vector2.Dot(p2, arm0Dir);
                if (along < 12.0f) continue;
                if (Mathf.Abs(Vector2.Dot(p2, perp) - SampleRiverArmWobble(along)) > 0.65f) continue;
                if (!IsInsidePlayableIsland(p, 5.5f)) continue;

                Vector3 bankSample = p + new Vector3(bankDir0.x, 0f, bankDir0.y) * 3.0f;
                Vector2Int zone = WorldToZoneCoord(bankSample);
                if (IsAnyHomeZoneCoord(zone) || zone == centerCoord) continue;

                bool nearBridge = false;
                for (int b = 0; b < Bridges.Count; b++)
                {
                    if (Vector3.Distance(p, Bridges[b].Center) < 4.4f) { nearBridge = true; break; }
                }
                if (nearBridge) continue;

                arm0Any.Add(i);
                float bankBorderDist = Topology.GetDistanceToZoneBorder(zone, bankSample);
                if (!HasBridgeInZone(zone) && bankBorderDist >= 1.2f) arm0Quiet.Add(i);
                else if (HasBridgeInZone(zone) || bankBorderDist >= 0.4f) arm0Fallback.Add(i);
            }

            List<int> pool = arm0Quiet.Count > 0 ? arm0Quiet : (arm0Fallback.Count > 0 ? arm0Fallback : arm0Any);
            if (pool.Count == 0) return;

            int chosenIdx = pool[Random.Range(0, pool.Count)];
            Vector3 water0 = _riverSamples[chosenIdx];
            Vector3 prev0 = _riverSamples[Mathf.Max(0, chosenIdx - 1)];
            Vector3 next0 = _riverSamples[Mathf.Min(_riverSamples.Count - 1, chosenIdx + 1)];
            Vector3 rDir0 = (next0 - prev0);
            rDir0.y = 0f;
            rDir0 = rDir0.sqrMagnitude > 0.001f ? rDir0.normalized : new Vector3(arm0Dir.x, 0f, arm0Dir.y);

            float sectorStep = (Mathf.PI * 2f) / PlayerCount;
            for (int arm = 0; arm < PlayerCount; arm++)
            {
                float rot = arm * sectorStep;
                Vector3 waterCenter = RotateXZ(water0, rot);
                Vector3 riverDir = RotateXZ(rDir0, rot).normalized;
                Vector3 bankSideVec = RotateXZ(new Vector3(bankDir0.x, 0f, bankDir0.y), rot).normalized;
                Vector2Int zone = WorldToZoneCoord(waterCenter + bankSideVec * 3.0f);
                bool hasBridge = HasBridgeInZone(zone);

                float sideSign = Mathf.Sign(GetRiverSignedDistance(waterCenter + bankSideVec * 3.0f));
                if (Mathf.Approximately(sideSign, 0f)) sideSign = 1f;

                Vector3 bankA = ComputeSafeFishBankSpot(waterCenter, bankSideVec, sideSign, zone);
                Vector3 bankB = ComputeSafeFishBankSpot(waterCenter + riverDir * 1.4f, bankSideVec, sideSign, zone);

                var go = new GameObject($"FishShoal_{arm}_{zone.x}_{zone.y}");
                go.transform.SetParent(fishRoot, false);
                var shoal = go.AddComponent<FishShoalNode>();
                shoal.Initialize(zone, waterCenter, riverDir, bankA, bankB, hasBridge);
                FishShoals.Add(shoal);
            }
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

            if (PlayerCount >= 3)
            {
                BuildFertileFieldsNFold(fieldsRoot);
                return;
            }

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

        private void BuildFertileFieldsNFold(Transform fieldsRoot)
        {
            Vector2Int centerCoord = Topology.GetCenterZoneCoord();
            var eligible = new List<Vector2Int>();
            var fallback = new List<Vector2Int>();

            foreach (Vector2Int z in Topology.AllZoneCoords)
            {
                if (z == centerCoord || IsAnyHomeZoneCoord(z)) continue;
                Vector2 cXZ = Topology.GetZoneCentroidXZ(z);
                if (Topology.GetSectorForPosition(new Vector3(cXZ.x, 0f, cXZ.y)) != 0) continue;
                if (InitialStoneByZone.ContainsKey(z)) continue;
                if (!HasRiverInZone(z)) eligible.Add(z);
                else fallback.Add(z);
            }

            ShuffleList(eligible);
            ShuffleList(fallback);
            eligible.AddRange(fallback);
            if (eligible.Count == 0) return;

            int beforeCount = FertileFields.Count;
            bool placed0 = false;
            for (int i = 0; i < eligible.Count; i++)
            {
                if (TryPlaceSingleFertileField(fieldsRoot, eligible[i], CurrentSeed + 8100 + i * 17))
                {
                    placed0 = true;
                    break;
                }
            }
            if (!placed0 || FertileFields.Count <= beforeCount) return;

            FertileFieldNode srcField = FertileFields[FertileFields.Count - 1];
            Vector3 srcPos = srcField.transform.position;
            float srcYaw = srcField.transform.eulerAngles.y;
            float sectorStep = (Mathf.PI * 2f) / PlayerCount;
            float stepDeg = sectorStep * Mathf.Rad2Deg;
            for (int s = 1; s < PlayerCount; s++)
            {
                Vector3 rotPos = RotateXZ(srcPos, s * sectorStep);
                Vector2Int rotZone = WorldToZoneCoord(rotPos);
                rotPos = Topology.ClampInsideZone(rotPos, rotZone, 2.2f);
                SpawnFertileField(fieldsRoot, rotZone, Grounded(rotPos), srcYaw - s * stepDeg, CurrentSeed + 8100 + s * 97);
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
            field.Initialize(zone, pos, yawDeg, seed, this);
            FertileFields.Add(field);
            BlockedLandmarks.Add(new Vector4(pos.x, pos.z, 3.1f, 3f));
        }

        private void BuildWildlife(Transform parent)
        {
            var deerRoot = new GameObject("Wildlife").transform;
            deerRoot.SetParent(parent, false);

            if (PlayerCount >= 3)
            {
                BuildWildlifeNFold(deerRoot);
                return;
            }

            // Mirrored starter deer per Heartland (2 in (0,0) and 2 in (4,4))
            int hDeer = Mathf.Max(1, _budget.HeartlandDeer);
            Vector2Int blueHomeDeer = new Vector2Int(0, 0);
            Vector2Int redHomeDeer = new Vector2Int(4, 4);
            for (int i = 0; i < hDeer; i++)
            {
                Vector3 off = new Vector3((i % 2 == 0 ? -5.5f : 5.5f) + Random.Range(-1.8f, 1.8f), 0f, (i % 2 == 0 ? 5.8f : -5.8f) + Random.Range(-1.8f, 1.8f));
                Vector3 pBlue = Topology.ClampInsideZone(BlueTownHallPos + off, blueHomeDeer, 1.8f);
                Vector3 pRed = Topology.ClampInsideZone(new Vector3(-pBlue.x, 0f, -pBlue.z), redHomeDeer, 1.8f);
                SpawnHeartlandDeerInZone(deerRoot, pBlue, blueHomeDeer, BlueTownHallPos, -1f);
                SpawnHeartlandDeerInZone(deerRoot, pRed, redHomeDeer, RedTownHallPos, 1f);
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

        private void SpawnHeartlandDeerInZone(Transform root, Vector3 pos, Vector2Int homeZone, Vector3 hallPos, float preferredBank)
        {
            pos = Topology.ClampInsideZone(pos, homeZone, 1.6f);
            if (IsInRiverWater(pos))
            {
                pos = Topology.ClampInsideZone(ClampOutOfRiverWater(pos, preferredBank), homeZone, 1.2f);
            }
            if (WorldToZoneCoord(pos) != homeZone)
            {
                pos = Topology.ClampInsideZone(hallPos + new Vector3(4.5f, 0f, -4.5f), homeZone, 1.1f);
            }
            pos.y = SampleHeight(pos.x, pos.z);
            var go = new GameObject($"ToyDeer_{Wildlife.Count}");
            go.transform.SetParent(root, false);
            var deer = go.AddComponent<WildlifeAgent>();
            deer.Initialize(pos, this);
            Wildlife.Add(deer);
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

        private void BuildWildlifeNFold(Transform deerRoot)
        {
            float sectorStep = (Mathf.PI * 2f) / PlayerCount;
            Vector2Int home0 = Topology.GetHomeZoneCoord(Topology.GetFactionForSector(0));
            Vector3 hall0 = GetSectorTownHallPos(0);

            int hDeer = Mathf.Max(1, _budget.HeartlandDeer);
            for (int i = 0; i < hDeer; i++)
            {
                Vector3 off = new Vector3((i % 2 == 0 ? -5.5f : 5.5f) + Random.Range(-1.8f, 1.8f), 0f, (i % 2 == 0 ? 5.8f : -5.8f) + Random.Range(-1.8f, 1.8f));
                Vector3 p0 = Topology.ClampInsideZone(hall0 + off, home0, 1.8f);
                for (int s = 0; s < PlayerCount; s++)
                {
                    Faction sf = Topology.GetFactionForSector(s);
                    Vector2Int homeS = Topology.GetHomeZoneCoord(sf);
                    Vector3 hallS = GetSectorTownHallPos(s);
                    Vector3 ps = s == 0 ? p0 : Topology.ClampInsideZone(RotateXZ(p0, s * sectorStep), homeS, 1.8f);
                    SpawnHeartlandDeerInZone(deerRoot, ps, homeS, hallS, GetRiverSignedDistance(ps) >= 0f ? 1f : -1f);
                }
            }

            Vector2Int centerCoord = Topology.GetCenterZoneCoord();
            var candidates = new List<Vector2Int>();
            var fallback = new List<Vector2Int>();
            foreach (Vector2Int z in Topology.AllZoneCoords)
            {
                if (z == centerCoord || IsAnyHomeZoneCoord(z)) continue;
                Vector2 cXZ = Topology.GetZoneCentroidXZ(z);
                if (Topology.GetSectorForPosition(new Vector3(cXZ.x, 0f, cXZ.y)) != 0) continue;
                if (CountFertileFieldsInZone(z) == 0) candidates.Add(z);
                else fallback.Add(z);
            }
            ShuffleList(candidates);
            ShuffleList(fallback);
            candidates.AddRange(fallback);
            if (candidates.Count == 0) return;

            Vector2Int z0 = candidates[0];
            for (int d = 0; d < 2; d++)
            {
                Vector3 jitter = new Vector3(
                    (d == 0 ? -4.8f : 4.8f) + Random.Range(-2.2f, 2.2f),
                    0f,
                    (d == 0 ? 4.2f : -4.2f) + Random.Range(-2.2f, 2.2f));
                Vector3 p0 = Topology.ClampInsideZone(ZoneCenter(z0) + jitter, z0, 2.0f);
                p0 = KeepPosOnSector(0, p0, 2.4f);
                for (int s = 0; s < PlayerCount; s++)
                {
                    Vector3 ps = s == 0 ? p0 : RotateXZ(p0, s * sectorStep);
                    SpawnDeer(deerRoot, ps, GetRiverSignedDistance(ps) >= 0f ? 1f : -1f);
                }
            }
        }
    }
}
