using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.World
{
    /// <summary>
    /// Unlimited Fertile Wheat Field providing endless Food to a Farm built inside the same zone.
    /// Harvest rate improves when the zone has fewer trees (sunny open meadow) and slows when forested.
    /// </summary>
    public class FertileFieldNode : MonoBehaviour
    {
        public Vector2Int ZoneCoord { get; private set; }
        public Vector3 Center { get; private set; }
        public float Radius { get; private set; } = 3.0f;

        private Transform _wheatLayer;
        private Renderer _wheatRenderer;
        private float _swayPhase;
        private DioramaWorldBuilder _cachedWorld;
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>();

        private static readonly Vector3[] LocalWorkOffsets =
        {
            new Vector3(-1.55f, 0f, -1.05f),
            new Vector3(0.05f, 0f, -1.25f),
            new Vector3(1.55f, 0f, -0.95f),
            new Vector3(1.45f, 0f, 1.05f),
            new Vector3(-0.05f, 0f, 1.25f),
            new Vector3(-1.55f, 0f, 0.95f)
        };

        public void Initialize(Vector2Int zone, Vector3 center, float yawDeg, int seed, DioramaWorldBuilder world = null)
        {
            ZoneCoord = zone;
            Center = center;
            _cachedWorld = world;
            _swayPhase = (seed % 100) * 0.0628f;

            transform.position = center;
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.36f, 0f);
            col.size = new Vector3(6.6f, 0.9f, 6.2f);

            BuildVisuals(seed);
        }

        private void OnDestroy()
        {
            ProceduralMeshCombiner.DestroyOwnedMeshes(_ownedMeshes);
        }

        private float SampleLocalGroundY(float localX, float localZ)
        {
            if (_cachedWorld == null) _cachedWorld = GetComponentInParent<DioramaWorldBuilder>();
            if (_cachedWorld == null) return 0f;
            Vector3 worldPos = transform.TransformPoint(new Vector3(localX, 0f, localZ));
            return _cachedWorld.SampleHeight(worldPos.x, worldPos.z) - transform.position.y;
        }

        private void BuildVisuals(int seed)
        {
            int variant = Mathf.Abs(seed) % 4;
            Material soilMat = Palette.GetLit("PlowedSoil", Palette.SoilRichLoam, 0.10f, 0f, "plowed_soil", null, new Vector2(4.2f, 4.2f));
            Material wheatMat = variant == 3
                ? Palette.GetLit("BarleyPale", Color.Lerp(Palette.WheatGold, Palette.WheatTipLight, 0.55f), 0.18f, 0f, "grass_blade")
                : Palette.GetLit("WheatGold", Palette.WheatGold, 0.18f, 0f, "grass_blade");
            Material amberMat = Palette.GetLit("WheatAmber", Palette.WheatAmber, 0.20f, 0f, "cloth");
            Material fenceMat = Palette.GetLit("FieldFenceWood", Palette.TimberDark, 0.22f, 0f, "wood");
            Material poppyMat = Palette.GetLit("FieldPoppy", Palette.MushroomRed, 0.24f, 0f);
            Material burlapMat = Palette.GetLit("FieldBurlap", Palette.SandstoneWarm, 0.16f, 0f, "cloth");
            Material ironMat = Palette.GetLit("FieldIron", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material yellowMat = Palette.GetLit("FieldYellow", Palette.FlowerYellow, 0.24f, 0f);
            Material lavenderMat = Palette.GetLit("FieldLavender", Palette.FlowerLavender, 0.24f, 0f);
            Material rockMat = Palette.GetLit("FieldStone", Palette.GraniteMid, 0.18f, 0f, "rock");
            Material mossMat = Palette.GetLit("FieldMoss", Palette.GrassTuftLush, 0.16f, 0f);

            // Solid 3D furrowed earth mound conforming directly to local slope height
            Mesh bedMesh = ToyTerrainMeshFactory.Create3DFurrowedSoilBedMesh(
                seed + 11,
                3.05f,
                2.68f,
                SampleLocalGroundY,
                14,
                12,
                0.14f,
                0.055f,
                0.55f);
            _ownedMeshes.Add(bedMesh);
            GameObject soilGo = ToyTerrainMeshFactory.CreateMeshObject(transform, "SoilBed", bedMesh, Vector3.zero, Quaternion.identity, soilMat);
            ProceduralMeshCombiner.SetShadowMode(soilGo, UnityEngine.Rendering.ShadowCastingMode.On, true);

            // Dense golden wheat/barley stalks seated into the 3D plowed crop furrows
            Mesh wheatMesh = ToyTerrainMeshFactory.CreateBatchedWheatFieldMesh(
                seed + 29,
                2.32f,
                1.92f,
                6,
                11,
                SampleLocalGroundY,
                0.11f);
            _ownedMeshes.Add(wheatMesh);
            GameObject wheatGo = ToyTerrainMeshFactory.CreateMeshObject(transform, "GoldenWheatRows", wheatMesh, Vector3.zero, Quaternion.identity, wheatMat);
            ProceduralMeshCombiner.SetShadowMode(wheatGo, UnityEngine.Rendering.ShadowCastingMode.Off, true);
            _wheatLayer = wheatGo.transform;
            _wheatRenderer = wheatGo.GetComponent<Renderer>();

            // Rustic slope-following split-rail border fence along two field edges
            for (int end = -1; end <= 1; end += 2)
            {
                float zFence = end * 2.58f;
                float yLeft = SampleLocalGroundY(-1.45f, zFence);
                float yRight = SampleLocalGroundY(1.45f, zFence);
                for (int p = -1; p <= 1; p++)
                {
                    float px = p * 1.45f;
                    float gy = SampleLocalGroundY(px, zFence);
                    ToyBuildingFactory.AddPart(transform, PrimitiveType.Cylinder, $"FencePost_{end}_{p}", new Vector3(px, gy + 0.17f, zFence), new Vector3(0.09f, 0.35f, 0.09f), Vector3.zero, fenceMat);
                }

                float midRailY = 0.5f * (yLeft + yRight);
                float railSpan = Mathf.Sqrt(2.90f * 2.90f + (yRight - yLeft) * (yRight - yLeft)) + 0.25f;
                float slopeDeg = Mathf.Atan2(yRight - yLeft, 2.90f) * Mathf.Rad2Deg;
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, $"FenceRailTop_{end}", new Vector3(0f, midRailY + 0.42f, zFence), new Vector3(railSpan, 0.06f, 0.07f), new Vector3(0f, 0f, slopeDeg), fenceMat);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, $"FenceRailBot_{end}", new Vector3(0f, midRailY + 0.24f, zFence), new Vector3(railSpan, 0.06f, 0.07f), new Vector3(0f, 0f, slopeDeg), fenceMat);
            }

            if (variant == 1)
            {
                // Scarecrow & golden sunflowers
                Vector3 sc = new Vector3(-2.45f, SampleLocalGroundY(-2.45f, -1.85f) + 0.02f, -1.85f);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cylinder, "ScareStake", sc + new Vector3(0f, 0.48f, 0f), new Vector3(0.07f, 0.64f, 0.07f), Vector3.zero, fenceMat);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "ScareArms", sc + new Vector3(0f, 0.88f, 0f), new Vector3(0.70f, 0.065f, 0.065f), new Vector3(0f, 15f, 6f), fenceMat);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "ScareCoat", sc + new Vector3(0f, 0.72f, 0f), new Vector3(0.28f, 0.40f, 0.16f), new Vector3(0f, 15f, 0f), burlapMat);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "ScareHead", sc + new Vector3(0f, 1.04f, 0f), Vector3.one * 0.19f, new Vector3(0f, 15f, 0f), amberMat);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cylinder, "ScareHatBrim", sc + new Vector3(0f, 1.13f, 0f), new Vector3(0.32f, 0.02f, 0.32f), new Vector3(-5f, 15f, 8f), amberMat);
                ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "Sunflower1", new Vector3(2.42f, SampleLocalGroundY(2.42f, -1.65f) + 0.18f, -1.65f), Vector3.one * 0.14f, new Vector3(0f, 35f, 0f), yellowMat), UnityEngine.Rendering.ShadowCastingMode.Off, false);
                ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "Sunflower2", new Vector3(-2.30f, SampleLocalGroundY(-2.30f, 1.85f) + 0.18f, 1.85f), Vector3.one * 0.14f, new Vector3(0f, 15f, 0f), yellowMat), UnityEngine.Rendering.ShadowCastingMode.Off, false);
            }
            else if (variant == 2)
            {
                // Stacked hay bales + leaning pitchfork + wooden bucket
                float yHay1 = SampleLocalGroundY(2.36f, -1.72f);
                float yHay2 = SampleLocalGroundY(2.12f, -1.36f);
                float yHayTop = 0.5f * (yHay1 + yHay2);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "HayBale1", new Vector3(2.36f, yHay1 + 0.12f, -1.72f), new Vector3(0.46f, 0.32f, 0.32f), new Vector3(0f, 18f, 0f), amberMat);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "HayBale2", new Vector3(2.12f, yHay2 + 0.12f, -1.36f), new Vector3(0.42f, 0.32f, 0.32f), new Vector3(0f, -22f, 0f), amberMat);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "HayBale3", new Vector3(2.26f, yHayTop + 0.44f, -1.56f), new Vector3(0.40f, 0.30f, 0.30f), new Vector3(0f, 40f, 0f), amberMat);
                float yFork = SampleLocalGroundY(1.94f, -1.74f);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cylinder, "ForkHandle", new Vector3(1.94f, yFork + 0.58f, -1.74f), new Vector3(0.032f, 0.50f, 0.032f), new Vector3(12f, 0f, 10f), fenceMat);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "ForkHead", new Vector3(1.86f, yFork + 0.18f, -1.84f), new Vector3(0.18f, 0.20f, 0.03f), new Vector3(12f, 0f, 10f), ironMat);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cylinder, "FieldBucket", new Vector3(-2.38f, SampleLocalGroundY(-2.38f, -1.72f) + 0.12f, -1.72f), new Vector3(0.24f, 0.16f, 0.24f), Vector3.zero, fenceMat);
            }
            else if (variant == 3)
            {
                // Pale barley + fieldstone cairn + lavender wildflowers
                float yCairn = SampleLocalGroundY(-2.42f, -1.78f);
                ToyTerrainMeshFactory.CreateMeshObject(transform, "FieldCairn", ToyTerrainMeshFactory.CreateFacetedRockMesh(seed + 44, 0.32f, 0.24f, 0.28f, 0.24f, 0.30f), new Vector3(-2.42f, yCairn, -1.78f), Quaternion.Euler(0f, 24f, 0f), rockMat);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "CairnMoss", new Vector3(-2.38f, yCairn + 0.20f, -1.76f), new Vector3(0.22f, 0.08f, 0.18f), Vector3.zero, mossMat);
                ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "Lav1", new Vector3(2.44f, SampleLocalGroundY(2.44f, -1.65f) + 0.16f, -1.65f), Vector3.one * 0.13f, new Vector3(0f, 20f, 0f), lavenderMat), UnityEngine.Rendering.ShadowCastingMode.Off, false);
                ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "Lav2", new Vector3(-2.32f, SampleLocalGroundY(-2.32f, 1.82f) + 0.16f, 1.82f), Vector3.one * 0.13f, new Vector3(0f, 55f, 0f), lavenderMat), UnityEngine.Rendering.ShadowCastingMode.Off, false);
            }
            else
            {
                // Classic wheat sheaf + red poppies
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cylinder, "BoundSheaf", new Vector3(-2.45f, SampleLocalGroundY(-2.45f, -1.85f) + 0.24f, -1.85f), new Vector3(0.32f, 0.30f, 0.32f), new Vector3(6f, 18f, -4f), amberMat);
                ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "Poppy1", new Vector3(2.48f, SampleLocalGroundY(2.48f, -1.65f) + 0.16f, -1.65f), Vector3.one * 0.13f, new Vector3(0f, 25f, 0f), poppyMat), UnityEngine.Rendering.ShadowCastingMode.Off, false);
                ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, "Poppy2", new Vector3(-2.35f, SampleLocalGroundY(-2.35f, 1.85f) + 0.16f, 1.85f), Vector3.one * 0.13f, new Vector3(0f, 60f, 0f), poppyMat), UnityEngine.Rendering.ShadowCastingMode.Off, false);
            }

            var excluded = new HashSet<Transform> { _wheatLayer };
            ProceduralMeshCombiner.CombineStaticHierarchy(transform, excluded, false, _ownedMeshes);
        }

        public Vector3 GetWorkPoint(int spotIndex)
        {
            if (_cachedWorld == null) _cachedWorld = GetComponentInParent<DioramaWorldBuilder>();
            Vector3 local = LocalWorkOffsets[Mathf.Abs(spotIndex) % LocalWorkOffsets.Length];
            Vector3 wp = transform.TransformPoint(local);
            wp.y = _cachedWorld != null ? _cachedWorld.SampleHeight(wp.x, wp.z) : transform.position.y;
            return wp;
        }

        public void TickAmbientSway(float time)
        {
            if (_wheatLayer == null) return;
            if (_wheatRenderer != null && !_wheatRenderer.isVisible) return;
            float sway = Mathf.Sin(time * 1.45f + _swayPhase) * 2.2f;
            _wheatLayer.localRotation = Quaternion.Euler(sway * 0.5f, 0f, sway);
        }
    }
}
