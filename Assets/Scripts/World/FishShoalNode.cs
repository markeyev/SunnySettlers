using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.World
{
    /// <summary>
    /// Unlimited river fish shoal featuring animated swimming & leaping fish plus surface ripples.
    /// Provides dry riverbank fishing spots for the Fisherman.
    /// </summary>
    public class FishShoalNode : MonoBehaviour
    {
        public Vector2Int ZoneCoord { get; private set; }
        public Vector3 WaterCenter { get; private set; }
        public Vector3 BankSpot { get; private set; }
        public Vector3 AltBankSpot { get; private set; }
        public bool HasBridgeInZone { get; private set; }

        private struct FishSwimmer
        {
            public Transform Root;
            public Transform TailPivot;
            public float OrbitRadiusX;
            public float OrbitRadiusZ;
            public float Speed;
            public float Phase;
            public float JumpPeriod;
        }

        private readonly FishSwimmer[] _fish = new FishSwimmer[6];
        private readonly Transform[] _ripples = new Transform[3];
        private Renderer _primaryRenderer;
        private Vector3 _riverDir;
        private Vector3 _crossDir;
        private float _phase;

        public void Initialize(
            Vector2Int zone,
            Vector3 waterCenter,
            Vector3 riverDir,
            Vector3 bankSpot,
            Vector3 altBankSpot,
            bool hasBridge)
        {
            ZoneCoord = zone;
            WaterCenter = waterCenter;
            BankSpot = bankSpot;
            AltBankSpot = altBankSpot;
            HasBridgeInZone = hasBridge;

            _riverDir = riverDir.sqrMagnitude > 0.01f ? riverDir.normalized : new Vector3(0.707f, 0f, -0.707f);
            _crossDir = Vector3.Cross(Vector3.up, _riverDir).normalized;

            transform.position = waterCenter;

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.28f, 0f);
            col.size = new Vector3(4.6f, 0.9f, 4.6f);

            BuildVisuals();
        }

        private void BuildVisuals()
        {
            int variant = Mathf.Abs(Mathf.RoundToInt(WaterCenter.x * 13f + WaterCenter.z * 23f)) % 3;
            Material silverMat = Palette.GetLit("FishSilverBlue", Palette.FishSilverBlue, 0.52f, 0.12f);
            Material goldMat = Palette.GetLit("FishGoldAccent", Palette.FishGoldAccent, 0.48f, 0.15f);
            Material finMat = Palette.GetLit("FishCoralFin", Palette.FishCoralFin, 0.38f, 0f);
            Material eyeMat = Palette.GetLit("FishEye", Palette.EyeInk, 0.8f, 0f);
            Material rippleMat = Palette.GetTransparent("FishRippleThin", new Color(Palette.WaterFoamBright.r, Palette.WaterFoamBright.g, Palette.WaterFoamBright.b, 0.42f), 0.2f, null, null, 3);

            Mesh bodyMesh = ToyTerrainMeshFactory.CreateFishBodyMesh(0.82f, 0.26f, 0.18f);
            Mesh tailMesh = ToyTerrainMeshFactory.CreateFishTailFinMesh(0.24f);
            Mesh rippleMesh = ToyTerrainMeshFactory.CreateHollowRingMesh(0.56f, 0.64f, 0.012f, 24);

            for (int i = 0; i < _fish.Length; i++)
            {
                var root = new GameObject($"RiverFish_{i}").transform;
                root.SetParent(transform, false);

                Material coat = (variant == 2 ? (i % 2 == 0) : (i % 3 == 0)) ? goldMat : silverMat;
                GameObject bodyGo = ToyTerrainMeshFactory.CreateMeshObject(root, "FishBody", bodyMesh, Vector3.zero, Quaternion.identity, coat);
                if (i == 0 && bodyGo != null) _primaryRenderer = bodyGo.GetComponent<Renderer>();
                ToyBuildingFactory.AddPart(root, PrimitiveType.Cube, "EyeL", new Vector3(-0.064f, 0.032f, 0.28f), Vector3.one * 0.034f, Vector3.zero, eyeMat);
                ToyBuildingFactory.AddPart(root, PrimitiveType.Cube, "EyeR", new Vector3(0.064f, 0.032f, 0.28f), Vector3.one * 0.034f, Vector3.zero, eyeMat);

                var tailPivot = new GameObject("TailPivot").transform;
                tailPivot.SetParent(root, false);
                tailPivot.localPosition = new Vector3(0f, 0f, -0.40f);
                ToyTerrainMeshFactory.CreateMeshObject(tailPivot, "TailFin", tailMesh, Vector3.zero, Quaternion.identity, finMat);

                _fish[i] = new FishSwimmer
                {
                    Root = root,
                    TailPivot = tailPivot,
                    OrbitRadiusX = 0.52f + (i % 3) * 0.22f,
                    OrbitRadiusZ = 1.15f + (i % 2) * 0.45f,
                    Speed = 0.95f + i * 0.14f,
                    Phase = i * 1.12f,
                    JumpPeriod = 3.2f + (i % 3) * 1.1f
                };
            }

            for (int r = 0; r < _ripples.Length; r++)
            {
                _ripples[r] = ToyTerrainMeshFactory.CreateMeshObject(transform, $"WaterRipple_{r}", rippleMesh, new Vector3((r - 1) * 0.7f, 0.052f, (r % 2 - 0.5f) * 1.0f), Quaternion.identity, rippleMat).transform;
            }

            if (variant == 1)
            {
                // Lily pads + floating pink/cream lotus blossoms around eddy
                Material padMat = Palette.GetLit("LilyPadGreen", Palette.BushGreen, 0.24f, 0f);
                Material lotusMat = Palette.GetLit("LotusPink", Palette.FlowerPink, 0.28f, 0f);
                Vector3[] pads = { new Vector3(-0.95f, 0.045f, 0.85f), new Vector3(0.92f, 0.045f, -0.95f), new Vector3(0.88f, 0.045f, 0.78f) };
                for (int lp = 0; lp < pads.Length; lp++)
                {
                    GameObject pad = ToyBuildingFactory.AddPart(transform, PrimitiveType.Cylinder, $"LilyPad_{lp}", pads[lp], new Vector3(0.42f, 0.015f, 0.42f), Vector3.zero, padMat);
                    ProceduralMeshCombiner.SetShadowMode(pad, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                    if (lp < 2)
                    {
                        GameObject bloom = ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, $"Lotus_{lp}", pads[lp] + Vector3.up * 0.045f, Vector3.one * 0.12f, new Vector3(0f, lp * 45f, 0f), lotusMat);
                        ProceduralMeshCombiner.SetShadowMode(bloom, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                    }
                }
            }
            else if (variant == 2)
            {
                // Mossy river stepping stones & small reed tufts near shoal edge
                Material rockMat = Palette.GetLit("ShoalRock", Palette.GraniteDark, 0.25f, 0f, "rock");
                Material mossMat = Palette.GetLit("ShoalMoss", Palette.GrassTuftLush, 0.18f, 0f);
                Vector3[] rocks = { new Vector3(-1.05f, -0.02f, -0.95f), new Vector3(1.08f, -0.02f, 0.90f) };
                for (int rk = 0; rk < rocks.Length; rk++)
                {
                    ToyTerrainMeshFactory.CreateMeshObject(transform, $"ShoalStone_{rk}", ToyTerrainMeshFactory.CreateFacetedRockMesh(820 + rk, 0.28f, 0.18f, 0.25f, 0.24f, 0.30f), rocks[rk], Quaternion.Euler(0f, rk * 55f, 0f), rockMat);
                    GameObject moss = ToyBuildingFactory.AddPart(transform, PrimitiveType.Cube, $"ShoalMoss_{rk}", rocks[rk] + Vector3.up * 0.14f, new Vector3(0.20f, 0.05f, 0.18f), Vector3.zero, mossMat);
                    ProceduralMeshCombiner.SetShadowMode(moss, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                }
            }
        }

        public Vector3 GetBestBankSpot(Vector3 fromPos, DioramaWorldBuilder world)
        {
            if (world != null)
            {
                float fromSide = world.GetRiverSignedDistance(fromPos);
                float bankASide = world.GetRiverSignedDistance(BankSpot);
                float bankBSide = world.GetRiverSignedDistance(AltBankSpot);
                if (fromSide * bankASide >= 0f && fromSide * bankBSide < 0f) return BankSpot;
                if (fromSide * bankBSide >= 0f && fromSide * bankASide < 0f) return AltBankSpot;
            }
            return Vector3.Distance(fromPos, BankSpot) <= Vector3.Distance(fromPos, AltBankSpot) ? BankSpot : AltBankSpot;
        }

        public void TriggerSplash(Vector3 nearPos)
        {
            Vector3 splashSpot = Vector3.Lerp(WaterCenter, nearPos, 0.35f) + Vector3.up * 0.14f;
            FloatingFeedback.SpawnBurst(splashSpot, Palette.WaterFoamBright, 10, 2.8f, 0.11f);
        }

        public void TickAmbientSwim(float dt)
        {
            if (_primaryRenderer != null && !_primaryRenderer.isVisible) return;
            _phase += dt;

            for (int i = 0; i < _fish.Length; i++)
            {
                FishSwimmer f = _fish[i];
                if (f.Root == null) continue;

                float a = _phase * f.Speed + f.Phase;
                float crossOff = Mathf.Cos(a) * f.OrbitRadiusX;
                float alongOff = Mathf.Sin(a) * f.OrbitRadiusZ;

                float dCross = -Mathf.Sin(a) * f.OrbitRadiusX * f.Speed;
                float dAlong = Mathf.Cos(a) * f.OrbitRadiusZ * f.Speed;

                Vector3 worldPos = WaterCenter + _crossDir * crossOff + _riverDir * alongOff;
                Vector3 tangent = (_crossDir * dCross + _riverDir * dAlong);

                // Periodic playful leap above water surface so river fish are clearly visible from the diorama view
                float jumpCycle = Mathf.Repeat(_phase * 0.42f + i * 0.27f, 1f);
                float jumpArc = jumpCycle < 0.24f ? Mathf.Sin((jumpCycle / 0.24f) * Mathf.PI) : 0f;
                float y = 0.095f + jumpArc * 0.44f;

                f.Root.position = new Vector3(worldPos.x, y, worldPos.z);
                if (tangent.sqrMagnitude > 0.0001f)
                {
                    Quaternion yawRot = Quaternion.LookRotation(tangent.normalized, Vector3.up);
                    float pitch = jumpArc > 0.01f ? Mathf.Cos((jumpCycle / 0.24f) * Mathf.PI) * -28f : 0f;
                    f.Root.rotation = yawRot * Quaternion.Euler(pitch, 0f, Mathf.Sin(a * 3f) * 6f);
                }

                if (f.TailPivot != null)
                {
                    f.TailPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_phase * 14f + i) * 26f, 0f);
                }
            }

            for (int r = 0; r < _ripples.Length; r++)
            {
                if (_ripples[r] == null) continue;
                float t = Mathf.Repeat(_phase * 0.55f + r * 0.33f, 1f);
                float sc = Mathf.Lerp(0.45f, 1.85f, t);
                _ripples[r].localScale = new Vector3(sc, 1f, sc);
            }
        }
    }
}
