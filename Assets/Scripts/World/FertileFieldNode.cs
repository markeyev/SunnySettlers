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

        private static readonly Vector3[] LocalWorkOffsets =
        {
            new Vector3(-1.55f, 0f, -1.05f),
            new Vector3(0.05f, 0f, -1.25f),
            new Vector3(1.55f, 0f, -0.95f),
            new Vector3(1.45f, 0f, 1.05f),
            new Vector3(-0.05f, 0f, 1.25f),
            new Vector3(-1.55f, 0f, 0.95f)
        };

        public void Initialize(Vector2Int zone, Vector3 center, float yawDeg, int seed)
        {
            ZoneCoord = zone;
            Center = center;
            _swayPhase = (seed % 100) * 0.0628f;

            transform.position = center;
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.36f, 0f);
            col.size = new Vector3(6.6f, 0.9f, 6.2f);

            BuildVisuals(seed);
        }

        private void BuildVisuals(int seed)
        {
            Material soilMat = Palette.GetLit("PlowedSoil", Palette.SoilRichLoam, 0.10f, 0f, "plowed_soil", null, new Vector2(4.2f, 4.2f));
            Material wheatMat = Palette.GetLit("WheatGold", Palette.WheatGold, 0.18f, 0f, "grass_blade");
            Material amberMat = Palette.GetLit("WheatAmber", Palette.WheatAmber, 0.20f, 0f, "cloth");
            Material fenceMat = Palette.GetLit("FieldFenceWood", Palette.TimberDark, 0.22f, 0f, "wood");
            Material poppyMat = Palette.GetLit("FieldPoppy", Palette.MushroomRed, 0.24f, 0f);

            // Feathered plowed dark-loam ground bed
            Mesh bedMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(seed + 11, 3.15f, 2.75f, 0.032f, -0.025f, 20);
            GameObject soilGo = ToyTerrainMeshFactory.CreateMeshObject(transform, "SoilBed", bedMesh, Vector3.zero, Quaternion.identity, soilMat);
            ProceduralMeshCombiner.SetShadowMode(soilGo, UnityEngine.Rendering.ShadowCastingMode.Off, true);

            // Dense golden wheat stalks arranged neatly along plowed crop furrows
            Mesh wheatMesh = ToyTerrainMeshFactory.CreateBatchedWheatFieldMesh(seed + 29, 2.35f, 1.95f, 6, 11);
            GameObject wheatGo = ToyTerrainMeshFactory.CreateMeshObject(transform, "GoldenWheatRows", wheatMesh, new Vector3(0f, 0.024f, 0f), Quaternion.identity, wheatMat);
            ProceduralMeshCombiner.SetShadowMode(wheatGo, UnityEngine.Rendering.ShadowCastingMode.Off, true);
            _wheatLayer = wheatGo.transform;
            _wheatRenderer = wheatGo.GetComponent<Renderer>();

            // Rustic wooden split-rail border fence along two field edges
            for (int end = -1; end <= 1; end += 2)
            {
                float zFence = end * 2.58f;
                for (int p = -1; p <= 1; p++)
                {
                    ToyBuildingFactory.AddPart(transform, PrimitiveType.Cylinder, $"FencePost_{end}_{p}", new Vector3(p * 1.45f, 0.26f, zFence), new Vector3(0.09f, 0.28f, 0.09f), Vector3.zero, fenceMat);
                }
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, $"FenceRailTop_{end}", new Vector3(0f, 0.42f, zFence), new Vector3(3.15f, 0.06f, 0.07f), Vector3.zero, fenceMat);
                ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, $"FenceRailBot_{end}", new Vector3(0f, 0.24f, zFence), new Vector3(3.15f, 0.06f, 0.07f), Vector3.zero, fenceMat);
            }

            // Harvested bound wheat sheaf & wildflowers along field corner
            ToyBuildingFactory.AddPart(transform, PrimitiveType.Cylinder, "BoundSheaf", new Vector3(-2.45f, 0.28f, -1.85f), new Vector3(0.32f, 0.30f, 0.32f), new Vector3(6f, 18f, -4f), amberMat);
            GameObject p1 = ToyBuildingFactory.AddPart(transform, PrimitiveType.Sphere, "Poppy1", new Vector3(2.48f, 0.22f, -1.65f), Vector3.one * 0.14f, Vector3.zero, poppyMat);
            GameObject p2 = ToyBuildingFactory.AddPart(transform, PrimitiveType.Sphere, "Poppy2", new Vector3(-2.35f, 0.22f, 1.85f), Vector3.one * 0.14f, Vector3.zero, poppyMat);
            ProceduralMeshCombiner.SetShadowMode(p1, UnityEngine.Rendering.ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(p2, UnityEngine.Rendering.ShadowCastingMode.Off, false);

            var excluded = new HashSet<Transform> { _wheatLayer };
            ProceduralMeshCombiner.CombineStaticHierarchy(transform, excluded);
        }

        private DioramaWorldBuilder _cachedWorld;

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
