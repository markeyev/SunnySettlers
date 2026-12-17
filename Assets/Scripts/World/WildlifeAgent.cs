using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using SunnySettlers.Audio;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.World
{
    /// <summary>
    /// Graceful sculpted woodland Deer (stag or doe) that grazes meadows, flicks its ears, and yields Food when hunted.
    /// </summary>
    public class WildlifeAgent : MonoBehaviour
    {
        private const float BodyStandY = 0.72f;

        public bool IsAlive { get; private set; } = true;
        public bool HasMeatPickup { get; private set; }
        public Vector2Int HomeZone { get; private set; }
        public bool IsNetworkReplica { get; set; }

        private Vector3 _netTargetPos;
        private float _netTargetYaw;
        private bool _hasNetTarget;

        private Vector3 _homeOrigin;
        private Vector3 _targetPos;
        private float _stateTimer;
        private float _phase;
        private float _respawnTimer;
        private bool _isGrazing;
        private DioramaWorldBuilder _world;
        private float _homeSideSign = -1f;
        private float _zoneMinX, _zoneMaxX, _zoneMinZ, _zoneMaxZ;

        private Transform _bodyPivot;
        private Transform _neckPivot;
        private Transform _tailPivot;
        private Transform _earL, _earR;
        private Transform _legFL, _legFR, _legBL, _legBR;
        private GameObject _deerVisual;
        private GameObject _meatBundle;

        public void Initialize(Vector3 spawnPos, DioramaWorldBuilder world = null)
        {
            _world = world;
            _homeOrigin = spawnPos;
            transform.position = spawnPos;
            _phase = Random.Range(0f, 6.28f);

            if (_world != null && _world.Topology != null)
            {
                HomeZone = _world.Topology.WorldToZone(spawnPos);
            }
            else
            {
                int gx = Mathf.Clamp(Mathf.FloorToInt((spawnPos.x - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
                int gz = Mathf.Clamp(Mathf.FloorToInt((spawnPos.z - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
                HomeZone = new Vector2Int(gx, gz);
                _zoneMinX = GameConfig.ZoneOrigin + gx * GameConfig.ZoneSize + 1.8f;
                _zoneMaxX = GameConfig.ZoneOrigin + (gx + 1) * GameConfig.ZoneSize - 1.8f;
                _zoneMinZ = GameConfig.ZoneOrigin + gz * GameConfig.ZoneSize + 1.8f;
                _zoneMaxZ = GameConfig.ZoneOrigin + (gz + 1) * GameConfig.ZoneSize - 1.8f;
            }
            _homeSideSign = _world != null && _world.GetRiverSignedDistance(spawnPos) >= 0f ? 1f : -1f;

            BuildDeerModel();
            PickNextWanderTarget();
        }

        private void BuildDeerModel()
        {
            _deerVisual = new GameObject("DeerVisual");
            _deerVisual.transform.SetParent(transform, false);

            bool isStag = Wildlife.RandomBoolForSeed(_phase);
            float scale = isStag ? 1.06f : 0.94f;
            _deerVisual.transform.localScale = Vector3.one * scale;

            int coatVariant = Mathf.Abs(Mathf.RoundToInt(_homeOrigin.x * 19f + _homeOrigin.z * 31f)) % 4;
            Color primaryCoat;
            Color saddleCoat;
            string coatKey;
            switch (coatVariant)
            {
                case 1:
                    primaryCoat = Palette.DeerTan;
                    saddleCoat = Palette.DeerCoatRich;
                    coatKey = "Tawny";
                    break;
                case 2:
                    primaryCoat = Color.Lerp(Palette.DeerBackDark, Palette.BarkDeep, 0.35f);
                    saddleCoat = Palette.BarkDeep;
                    coatKey = "Chestnut";
                    break;
                case 3:
                    primaryCoat = Color.Lerp(Palette.DeerCream, Palette.BirchBark, 0.45f);
                    saddleCoat = Palette.SandstoneWarm;
                    coatKey = "Pale";
                    break;
                default:
                    primaryCoat = Palette.DeerCoatRich;
                    saddleCoat = Palette.DeerBackDark;
                    coatKey = "Classic";
                    break;
            }

            Material coatMat = Palette.GetLit($"DeerCoat_{coatKey}", primaryCoat, 0.22f, 0f);
            Material backMat = Palette.GetLit($"DeerBack_{coatKey}", saddleCoat, 0.20f, 0f);
            Material creamMat = Palette.GetLit("DeerCream", Palette.DeerCream, 0.20f, 0f);
            Material whiteMat = Palette.GetLit("DeerWhiteTail", Palette.SailWhite, 0.20f, 0f);
            Material antlerMat = Palette.GetLit("AntlerBone", Palette.AntlerBone, 0.28f, 0f);
            Material darkMat = Palette.GetLit("DeerMuzzleDark", Palette.DeerMuzzleDark, 0.45f, 0f);
            Material eyeMat = Palette.GetLit("DeerEye", Palette.EyeInk, 0.72f, 0f);

            _bodyPivot = new GameObject("BodyPivot").transform;
            _bodyPivot.SetParent(_deerVisual.transform, false);
            _bodyPivot.localPosition = new Vector3(0f, BodyStandY, 0f);

            // Sculpted anatomical torso with darker dorsal saddle, pale underbelly, and white rump patch
            ToyTerrainMeshFactory.CreateMeshObject(_bodyPivot, "Torso", ToyTerrainMeshFactory.CreateSculptedDeerBodyMesh(), Vector3.zero, Quaternion.identity, coatMat);
            ToyBuildingFactory.AddPart(_bodyPivot, PrimitiveType.Sphere, "DorsalSaddle", new Vector3(0f, 0.14f, -0.02f), new Vector3(0.22f, 0.12f, 0.54f), Vector3.zero, backMat);
            ToyBuildingFactory.AddPart(_bodyPivot, PrimitiveType.Sphere, "ChestBrisket", new Vector3(0f, -0.05f, 0.25f), new Vector3(0.24f, 0.22f, 0.24f), Vector3.zero, coatMat);
            ToyBuildingFactory.AddPart(_bodyPivot, PrimitiveType.Sphere, "Belly", new Vector3(0f, -0.11f, -0.02f), new Vector3(0.24f, 0.16f, 0.48f), Vector3.zero, creamMat);
            ToyBuildingFactory.AddPart(_bodyPivot, PrimitiveType.Sphere, "RumpPatch", new Vector3(0f, 0.02f, -0.39f), new Vector3(0.20f, 0.22f, 0.14f), Vector3.zero, whiteMat);

            if (coatVariant == 1)
            {
                Vector3[] spotOffsets =
                {
                    new Vector3(-0.135f, 0.07f, 0.08f),
                    new Vector3(-0.145f, 0.04f, -0.10f),
                    new Vector3(-0.125f, 0.09f, -0.22f),
                    new Vector3(0.135f, 0.07f, 0.06f),
                    new Vector3(0.145f, 0.04f, -0.12f),
                    new Vector3(0.125f, 0.09f, -0.24f)
                };
                for (int sp = 0; sp < spotOffsets.Length; sp++)
                {
                    GameObject spot = ToyBuildingFactory.AddPart(_bodyPivot, PrimitiveType.Cube, $"FawnSpot_{sp}",
                        spotOffsets[sp], new Vector3(0.032f, 0.042f, 0.048f), new Vector3(0f, 0f, 18f * (sp < 3 ? -1f : 1f)), creamMat);
                    ProceduralMeshCombiner.SetShadowMode(spot, ShadowCastingMode.Off, false);
                }
            }

            // White-underside perky tail
            _tailPivot = new GameObject("TailPivot").transform;
            _tailPivot.SetParent(_bodyPivot, false);
            _tailPivot.localPosition = new Vector3(0f, 0.08f, -0.40f);
            ToyBuildingFactory.AddPart(_tailPivot, PrimitiveType.Capsule, "TailTop", new Vector3(0f, 0.03f, -0.05f), new Vector3(0.06f, 0.08f, 0.06f), new Vector3(-55f, 0f, 0f), backMat);
            ToyBuildingFactory.AddPart(_tailPivot, PrimitiveType.Sphere, "TailWhite", new Vector3(0f, 0.01f, -0.06f), new Vector3(0.08f, 0.10f, 0.08f), Vector3.zero, whiteMat);

            // Graceful neck + sculpted head + snout + cupped ears + optional branching antlers
            _neckPivot = new GameObject("NeckPivot").transform;
            _neckPivot.SetParent(_bodyPivot, false);
            _neckPivot.localPosition = new Vector3(0f, 0.11f, 0.30f);

            ToyBuildingFactory.AddPart(_neckPivot, PrimitiveType.Capsule, "Neck", new Vector3(0f, 0.16f, 0.05f), new Vector3(0.14f, 0.20f, 0.16f), new Vector3(18f, 0f, 0f), coatMat);
            ToyBuildingFactory.AddPart(_neckPivot, PrimitiveType.Sphere, "ThroatCream", new Vector3(0f, 0.12f, 0.10f), new Vector3(0.10f, 0.22f, 0.09f), new Vector3(18f, 0f, 0f), creamMat);

            Transform headAnchor = new GameObject("HeadAnchor").transform;
            headAnchor.SetParent(_neckPivot, false);
            headAnchor.localPosition = new Vector3(0f, 0.34f, 0.16f);
            headAnchor.localRotation = Quaternion.Euler(6f, 0f, 0f);

            ToyTerrainMeshFactory.CreateMeshObject(headAnchor, "HeadSculpt", ToyTerrainMeshFactory.CreateSculptedDeerHeadMesh(), Vector3.zero, Quaternion.identity, coatMat);
            ToyBuildingFactory.AddPart(headAnchor, PrimitiveType.Sphere, "ChinCream", new Vector3(0f, -0.055f, 0.12f), new Vector3(0.06f, 0.04f, 0.11f), Vector3.zero, creamMat);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(headAnchor, PrimitiveType.Sphere, "Nose", new Vector3(0f, -0.045f, 0.21f), new Vector3(0.048f, 0.040f, 0.048f), Vector3.zero, darkMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(headAnchor, PrimitiveType.Sphere, "EyeL", new Vector3(-0.070f, 0.025f, 0.055f), Vector3.one * 0.036f, Vector3.zero, eyeMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(headAnchor, PrimitiveType.Sphere, "EyeR", new Vector3(0.070f, 0.025f, 0.055f), Vector3.one * 0.036f, Vector3.zero, eyeMat), ShadowCastingMode.Off, false);

            _earL = MakeEar(headAnchor, "EarL", -1f, coatMat, creamMat);
            _earR = MakeEar(headAnchor, "EarR", 1f, coatMat, creamMat);

            if (isStag)
            {
                Vector3 antScale = coatVariant == 2 ? new Vector3(1.18f, 1.15f, 1.15f) : Vector3.one;
                GameObject antL = ToyTerrainMeshFactory.CreateMeshObject(headAnchor, "AntlerL", ToyTerrainMeshFactory.CreateDeerAntlerMesh(true), new Vector3(-0.042f, 0.078f, -0.025f), Quaternion.identity, antlerMat);
                GameObject antR = ToyTerrainMeshFactory.CreateMeshObject(headAnchor, "AntlerR", ToyTerrainMeshFactory.CreateDeerAntlerMesh(false), new Vector3(0.042f, 0.078f, -0.025f), Quaternion.identity, antlerMat);
                if (antL != null) antL.transform.localScale = antScale;
                if (antR != null) antR.transform.localScale = antScale;
            }

            // 4 articulated slender deer legs (shoulder/haunch + slim cannon bone + cloven hoof)
            _legFL = MakeLeg("LegFL", new Vector3(-0.105f, -0.04f, 0.25f), false, coatMat, darkMat);
            _legFR = MakeLeg("LegFR", new Vector3(0.105f, -0.04f, 0.25f), false, coatMat, darkMat);
            _legBL = MakeLeg("LegBL", new Vector3(-0.110f, -0.02f, -0.27f), true, coatMat, darkMat);
            _legBR = MakeLeg("LegBR", new Vector3(0.110f, -0.02f, -0.27f), true, coatMat, darkMat);

            // Combine static mesh parts within each animated deer pivot
            ProceduralMeshCombiner.CombineStaticHierarchy(_bodyPivot, new HashSet<Transform> { _neckPivot, _tailPivot, _legFL, _legFR, _legBL, _legBR });
            ProceduralMeshCombiner.CombineStaticHierarchy(_neckPivot, new HashSet<Transform> { _earL, _earR });
            ProceduralMeshCombiner.CombineStaticHierarchy(_tailPivot);
            ProceduralMeshCombiner.CombineStaticHierarchy(_legFL);
            ProceduralMeshCombiner.CombineStaticHierarchy(_legFR);
            ProceduralMeshCombiner.CombineStaticHierarchy(_legBL);
            ProceduralMeshCombiner.CombineStaticHierarchy(_legBR);

            // Meat pickup bundle (hidden until felled)
            _meatBundle = new GameObject("MeatBundle");
            _meatBundle.transform.SetParent(transform, false);
            ToyBuildingFactory.AddPart(_meatBundle.transform, PrimitiveType.Sphere, "Roast", new Vector3(0f, 0.22f, 0f), new Vector3(0.45f, 0.28f, 0.34f), Vector3.zero, Palette.GetLit("Meat", Palette.MeatCoral, 0.35f, 0f));
            ToyBuildingFactory.AddPart(_meatBundle.transform, PrimitiveType.Cylinder, "Bone", new Vector3(0.24f, 0.22f, 0f), new Vector3(0.08f, 0.14f, 0.08f), new Vector3(0f, 0f, 90f), antlerMat);
            _meatBundle.SetActive(false);
        }

        private static Transform MakeEar(Transform headAnchor, string name, float sideSign, Material coatMat, Material innerMat)
        {
            var earPivot = new GameObject(name).transform;
            earPivot.SetParent(headAnchor, false);
            earPivot.localPosition = new Vector3(sideSign * 0.068f, 0.062f, -0.065f);
            earPivot.localRotation = Quaternion.Euler(-18f, sideSign * 22f, -sideSign * 36f);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(earPivot, PrimitiveType.Cube, "Outer", new Vector3(0f, 0.065f, 0f), new Vector3(0.042f, 0.135f, 0.024f), Vector3.zero, coatMat), ShadowCastingMode.Off, true);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(earPivot, PrimitiveType.Cube, "Inner", new Vector3(0f, 0.062f, 0.008f), new Vector3(0.026f, 0.105f, 0.014f), Vector3.zero, innerMat), ShadowCastingMode.Off, true);
            return earPivot;
        }

        private Transform MakeLeg(string name, Vector3 pos, bool hindLeg, Material coatMat, Material hoofMat)
        {
            var leg = new GameObject(name).transform;
            leg.SetParent(_bodyPivot, false);
            leg.localPosition = pos;
            Vector3 haunchScale = hindLeg ? new Vector3(0.11f, 0.20f, 0.15f) : new Vector3(0.095f, 0.18f, 0.115f);
            float haunchPitch = hindLeg ? -12f : 6f;
            ToyBuildingFactory.AddPart(leg, PrimitiveType.Sphere, "Thigh", new Vector3(0f, -0.09f, hindLeg ? -0.02f : 0f), haunchScale, new Vector3(haunchPitch, 0f, 0f), coatMat);
            ToyBuildingFactory.AddPart(leg, PrimitiveType.Capsule, "UpperShin", new Vector3(0f, -0.32f, 0f), new Vector3(0.064f, 0.18f, 0.064f), Vector3.zero, coatMat);
            ToyBuildingFactory.AddPart(leg, PrimitiveType.Capsule, "Cannon", new Vector3(0f, -0.52f, 0f), new Vector3(0.046f, 0.14f, 0.046f), Vector3.zero, coatMat);
            ToyBuildingFactory.AddPart(leg, PrimitiveType.Cube, "Hoof", new Vector3(0f, -0.66f, 0.014f), new Vector3(0.056f, 0.045f, 0.072f), Vector3.zero, hoofMat);
            return leg;
        }

        public void TakeArrowHit()
        {
            if (!IsAlive) return;
            IsAlive = false;
            HasMeatPickup = true;
            ToyAudioManager.Instance?.PlayArrowHit(transform.position);
            int zoneTrees = _world != null ? _world.CountTotalTreesInZone(HomeZone) : 6;
            _respawnTimer = GameConfig.DeerBaseRespawnDuration / GameConfig.GetForestDensityMultiplier(zoneTrees);
            FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 0.7f, Palette.MeatCoral, 10, 3.0f, 0.14f);
            StartCoroutine(FallRoutine());
        }

        public bool CollectMeat()
        {
            if (!HasMeatPickup) return false;
            HasMeatPickup = false;
            if (_meatBundle != null) _meatBundle.SetActive(false);
            return true;
        }

        private IEnumerator FallRoutine()
        {
            if (_bodyPivot != null)
            {
                yield return Ease.Tween(0.4f, t =>
                {
                    if (_bodyPivot != null)
                    {
                        _bodyPivot.localRotation = Quaternion.Euler(0f, 0f, t * 86f);
                        _bodyPivot.localPosition = new Vector3(0f, Mathf.Lerp(BodyStandY, 0.22f, t), 0f);
                    }
                }, Ease.OutCubic, false);
            }
            if (_deerVisual != null) _deerVisual.SetActive(false);
            if (_meatBundle != null) _meatBundle.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _phase += dt;

            if (IsNetworkReplica)
            {
                if (_earL != null && _earR != null && IsAlive)
                {
                    float flick = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(_phase * 1.9f)), 8f) * 16f;
                    _earL.localRotation = Quaternion.Euler(-18f, -22f + flick, 36f);
                    _earR.localRotation = Quaternion.Euler(-18f, 22f - flick * 0.6f, -36f);
                }

                if (IsAlive && _hasNetTarget)
                {
                    float dist = Vector3.Distance(transform.position, _netTargetPos);
                    if (dist > 8f)
                    {
                        transform.position = _netTargetPos;
                    }
                    else
                    {
                        transform.position = Vector3.Lerp(transform.position, _netTargetPos, Mathf.Clamp01(dt * 8f));
                    }
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, _netTargetYaw, 0f), Mathf.Clamp01(dt * 8f));

                    bool moving = dist > 0.15f;
                    if (moving)
                    {
                        float repStride = Mathf.Sin(_phase * 8f) * 26f;
                        _legFL.localRotation = Quaternion.Euler(repStride, 0f, 0f);
                        _legBR.localRotation = Quaternion.Euler(repStride, 0f, 0f);
                        _legFR.localRotation = Quaternion.Euler(-repStride, 0f, 0f);
                        _legBL.localRotation = Quaternion.Euler(-repStride, 0f, 0f);
                        _bodyPivot.localPosition = new Vector3(0f, BodyStandY + Mathf.Abs(Mathf.Sin(_phase * 8f)) * 0.04f, 0f);
                    }
                    else
                    {
                        ResetLegs(dt);
                        _bodyPivot.localPosition = new Vector3(0f, BodyStandY + Mathf.Sin(_phase * 2f) * 0.012f, 0f);
                    }
                }
                return;
            }

            if (!IsAlive)
            {
                _respawnTimer -= dt;
                if (_respawnTimer <= 0f && !HasMeatPickup)
                {
                    Respawn();
                }
                return;
            }

            if (_earL != null && _earR != null)
            {
                float flick = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(_phase * 1.9f)), 8f) * 16f;
                _earL.localRotation = Quaternion.Euler(-18f, -22f + flick, 36f);
                _earR.localRotation = Quaternion.Euler(-18f, 22f - flick * 0.6f, -36f);
            }

            _stateTimer -= dt;
            if (_isGrazing)
            {
                float dip = Mathf.Sin(_phase * 2.5f) * 7f + 48f;
                _neckPivot.localRotation = Quaternion.Slerp(_neckPivot.localRotation, Quaternion.Euler(dip, Mathf.Sin(_phase * 1.1f) * 10f, 0f), dt * 6f);
                _tailPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_phase * 4f) * 14f, 0f);
                _bodyPivot.localPosition = new Vector3(0f, BodyStandY + Mathf.Sin(_phase * 2f) * 0.012f, 0f);
                ResetLegs(dt);

                if (_stateTimer <= 0f)
                {
                    _isGrazing = false;
                    PickNextWanderTarget();
                }
                return;
            }

            Vector3 delta = _targetPos - transform.position;
            delta.y = 0f;
            if (delta.magnitude < 0.6f || _stateTimer <= 0f)
            {
                _isGrazing = true;
                _stateTimer = Random.Range(2.4f, 4.8f);
                return;
            }

            Vector3 dir = delta.normalized;
            Vector3 nextPos = transform.position + dir * (1.85f * dt);
            nextPos = ClampToHomeZone(nextPos);
            transform.position = nextPos;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 6f);

            float stride = Mathf.Sin(_phase * 8f) * 26f;
            _legFL.localRotation = Quaternion.Euler(stride, 0f, 0f);
            _legBR.localRotation = Quaternion.Euler(stride, 0f, 0f);
            _legFR.localRotation = Quaternion.Euler(-stride, 0f, 0f);
            _legBL.localRotation = Quaternion.Euler(-stride, 0f, 0f);
            _neckPivot.localRotation = Quaternion.Slerp(_neckPivot.localRotation, Quaternion.Euler(Mathf.Sin(_phase * 8f) * 5f, 0f, 0f), dt * 8f);
            _bodyPivot.localPosition = new Vector3(0f, BodyStandY + Mathf.Abs(Mathf.Sin(_phase * 8f)) * 0.04f, 0f);
        }

        private void ResetLegs(float dt)
        {
            _legFL.localRotation = Quaternion.Slerp(_legFL.localRotation, Quaternion.identity, dt * 8f);
            _legFR.localRotation = Quaternion.Slerp(_legFR.localRotation, Quaternion.identity, dt * 8f);
            _legBL.localRotation = Quaternion.Slerp(_legBL.localRotation, Quaternion.identity, dt * 8f);
            _legBR.localRotation = Quaternion.Slerp(_legBR.localRotation, Quaternion.identity, dt * 8f);
        }

        private Vector3 ClampToHomeZone(Vector3 p)
        {
            if (_world != null && _world.Topology != null)
            {
                p = _world.Topology.ClampInsideZone(p, HomeZone, 1.8f);
            }
            else
            {
                p.x = Mathf.Clamp(p.x, _zoneMinX, _zoneMaxX);
                p.z = Mathf.Clamp(p.z, _zoneMinZ, _zoneMaxZ);
            }
            if (_world != null)
            {
                p = _world.ClampOutOfRiverWater(p, _homeSideSign);
                p.y = _world.SampleHeight(p.x, p.z);
            }
            else
            {
                p.y = 0f;
            }
            return p;
        }

        private void PickNextWanderTarget()
        {
            Vector3 candidate = _homeOrigin;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 rnd = Random.insideUnitCircle * 8.5f;
                Vector3 p = ClampToHomeZone(_homeOrigin + new Vector3(rnd.x, 0f, rnd.y));
                if (_world != null && _world.GetRiverSignedDistance(p) * _homeSideSign < 0.2f) continue;
                candidate = p;
                break;
            }
            _targetPos = candidate;
            _stateTimer = Random.Range(3.5f, 6.5f);
        }

        private void Respawn()
        {
            Vector3 p = _homeOrigin;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector2 rnd = Random.insideUnitCircle * 5.5f;
                Vector3 c = ClampToHomeZone(_homeOrigin + new Vector3(rnd.x, 0f, rnd.y));
                if (_world != null && _world.GetRiverSignedDistance(c) * _homeSideSign < 0.2f) continue;
                p = c;
                break;
            }
            transform.position = p;

            IsAlive = true;
            HasMeatPickup = false;
            if (_meatBundle != null) _meatBundle.SetActive(false);
            if (_deerVisual != null) _deerVisual.SetActive(true);
            if (_bodyPivot != null)
            {
                _bodyPivot.localRotation = Quaternion.identity;
                _bodyPivot.localPosition = new Vector3(0f, BodyStandY, 0f);
            }
            PickNextWanderTarget();
        }

        public void ApplyNetworkState(Vector3 pos, float yaw, bool alive, bool hasMeat)
        {
            if (IsAlive && !alive)
            {
                if (_bodyPivot != null)
                {
                    _bodyPivot.localRotation = Quaternion.Euler(0f, 0f, 86f);
                    _bodyPivot.localPosition = new Vector3(0f, 0.22f, 0f);
                }
            }
            else if (!IsAlive && alive)
            {
                if (_bodyPivot != null)
                {
                    _bodyPivot.localRotation = Quaternion.identity;
                    _bodyPivot.localPosition = new Vector3(0f, BodyStandY, 0f);
                }
            }

            IsAlive = alive;
            HasMeatPickup = hasMeat;
            if (_deerVisual != null) _deerVisual.SetActive(alive);
            if (_meatBundle != null) _meatBundle.SetActive(!alive && hasMeat);

            _netTargetPos = pos;
            _netTargetYaw = yaw;
            if (!_hasNetTarget)
            {
                transform.position = pos;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                _hasNetTarget = true;
            }
        }

        private static class Wildlife
        {
            public static bool RandomBoolForSeed(float phase) => Mathf.Abs(Mathf.Sin(phase * 13.7f)) > 0.36f;
        }
    }
}
