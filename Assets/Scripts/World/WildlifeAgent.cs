using System.Collections;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.World
{
    /// <summary>
    /// Articulated Toy Deer that grazes meadows, flees slightly if startled, and yields Food when hunted.
    /// </summary>
    public class WildlifeAgent : MonoBehaviour
    {
        public bool IsAlive { get; private set; } = true;
        public bool HasMeatPickup { get; private set; }
        public Vector2Int HomeZone { get; private set; }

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
        private Transform _legFL, _legFR, _legBL, _legBR;
        private GameObject _deerVisual;
        private GameObject _meatBundle;

        public void Initialize(Vector3 spawnPos, DioramaWorldBuilder world = null)
        {
            _world = world;
            _homeOrigin = spawnPos;
            transform.position = spawnPos;
            _phase = Random.Range(0f, 6.28f);

            int gx = Mathf.Clamp(Mathf.FloorToInt((spawnPos.x - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
            int gz = Mathf.Clamp(Mathf.FloorToInt((spawnPos.z - GameConfig.ZoneOrigin) / GameConfig.ZoneSize), 0, GameConfig.ZoneGridCount - 1);
            HomeZone = new Vector2Int(gx, gz);
            _zoneMinX = GameConfig.ZoneOrigin + gx * GameConfig.ZoneSize + 1.8f;
            _zoneMaxX = GameConfig.ZoneOrigin + (gx + 1) * GameConfig.ZoneSize - 1.8f;
            _zoneMinZ = GameConfig.ZoneOrigin + gz * GameConfig.ZoneSize + 1.8f;
            _zoneMaxZ = GameConfig.ZoneOrigin + (gz + 1) * GameConfig.ZoneSize - 1.8f;
            _homeSideSign = _world != null && _world.GetRiverSignedDistance(spawnPos) >= 0f ? 1f : -1f;

            BuildDeerModel();
            PickNextWanderTarget();
        }

        private void BuildDeerModel()
        {
            _deerVisual = new GameObject("DeerVisual");
            _deerVisual.transform.SetParent(transform, false);

            Material tanMat = Palette.GetLit("DeerTan", Palette.DeerTan, 0.25f, 0f);
            Material bellyMat = Palette.GetLit("DeerBelly", Palette.DeerBelly, 0.25f, 0f);
            Material antlerMat = Palette.GetLit("Antler", Palette.AntlerIvory, 0.35f, 0f);
            Material eyeMat = Palette.GetLit("DeerEye", Palette.EyeInk, 0.6f, 0f);

            _bodyPivot = new GameObject("BodyPivot").transform;
            _bodyPivot.SetParent(_deerVisual.transform, false);
            _bodyPivot.localPosition = new Vector3(0f, 0.56f, 0f);

            ToyBuildingFactory.AddPart(_bodyPivot, PrimitiveType.Sphere, "Torso", Vector3.zero, new Vector3(0.42f, 0.38f, 0.72f), Vector3.zero, tanMat);
            ToyBuildingFactory.AddPart(_bodyPivot, PrimitiveType.Sphere, "Belly", new Vector3(0f, -0.08f, 0.02f), new Vector3(0.32f, 0.24f, 0.54f), Vector3.zero, bellyMat);

            // Neck & Head with cute ears + antlers
            _neckPivot = new GameObject("NeckPivot").transform;
            _neckPivot.SetParent(_bodyPivot, false);
            _neckPivot.localPosition = new Vector3(0f, 0.14f, 0.28f);
            ToyBuildingFactory.AddPart(_neckPivot, PrimitiveType.Capsule, "Neck", new Vector3(0f, 0.14f, 0.04f), new Vector3(0.18f, 0.18f, 0.18f), new Vector3(14f, 0f, 0f), tanMat);
            ToyBuildingFactory.AddPart(_neckPivot, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.30f, 0.14f), new Vector3(0.24f, 0.22f, 0.30f), new Vector3(6f, 0f, 0f), tanMat);
            ToyBuildingFactory.AddPart(_neckPivot, PrimitiveType.Sphere, "Nose", new Vector3(0f, 0.28f, 0.30f), Vector3.one * 0.07f, Vector3.zero, eyeMat);
            ToyBuildingFactory.AddPart(_neckPivot, PrimitiveType.Sphere, "EyeL", new Vector3(-0.09f, 0.34f, 0.22f), Vector3.one * 0.05f, Vector3.zero, eyeMat);
            ToyBuildingFactory.AddPart(_neckPivot, PrimitiveType.Sphere, "EyeR", new Vector3(0.09f, 0.34f, 0.22f), Vector3.one * 0.05f, Vector3.zero, eyeMat);
            ToyBuildingFactory.AddPart(_neckPivot, PrimitiveType.Cube, "EarL", new Vector3(-0.12f, 0.42f, 0.08f), new Vector3(0.05f, 0.14f, 0.08f), new Vector3(0f, 0f, 26f), tanMat);
            ToyBuildingFactory.AddPart(_neckPivot, PrimitiveType.Cube, "EarR", new Vector3(0.12f, 0.42f, 0.08f), new Vector3(0.05f, 0.14f, 0.08f), new Vector3(0f, 0f, -26f), tanMat);
            ToyBuildingFactory.AddPart(_neckPivot, PrimitiveType.Cube, "AntlerL", new Vector3(-0.08f, 0.50f, 0.10f), new Vector3(0.035f, 0.20f, 0.035f), new Vector3(-10f, 0f, 18f), antlerMat);
            ToyBuildingFactory.AddPart(_neckPivot, PrimitiveType.Cube, "AntlerR", new Vector3(0.08f, 0.50f, 0.10f), new Vector3(0.035f, 0.20f, 0.035f), new Vector3(-10f, 0f, -18f), antlerMat);

            // White bob tail
            _tailPivot = new GameObject("TailPivot").transform;
            _tailPivot.SetParent(_bodyPivot, false);
            _tailPivot.localPosition = new Vector3(0f, 0.08f, -0.34f);
            ToyBuildingFactory.AddPart(_tailPivot, PrimitiveType.Sphere, "Tail", new Vector3(0f, 0.04f, -0.06f), new Vector3(0.12f, 0.14f, 0.14f), Vector3.zero, bellyMat);

            // 4 legs
            _legFL = MakeLeg("LegFL", new Vector3(-0.12f, -0.10f, 0.22f), tanMat, eyeMat);
            _legFR = MakeLeg("LegFR", new Vector3(0.12f, -0.10f, 0.22f), tanMat, eyeMat);
            _legBL = MakeLeg("LegBL", new Vector3(-0.12f, -0.10f, -0.22f), tanMat, eyeMat);
            _legBR = MakeLeg("LegBR", new Vector3(0.12f, -0.10f, -0.22f), tanMat, eyeMat);

            // Meat pickup bundle (hidden until felled)
            _meatBundle = new GameObject("MeatBundle");
            _meatBundle.transform.SetParent(transform, false);
            ToyBuildingFactory.AddPart(_meatBundle.transform, PrimitiveType.Sphere, "Roast", new Vector3(0f, 0.22f, 0f), new Vector3(0.45f, 0.28f, 0.34f), Vector3.zero, Palette.GetLit("Meat", Palette.MeatCoral, 0.35f, 0f));
            ToyBuildingFactory.AddPart(_meatBundle.transform, PrimitiveType.Cylinder, "Bone", new Vector3(0.24f, 0.22f, 0f), new Vector3(0.08f, 0.14f, 0.08f), new Vector3(0f, 0f, 90f), antlerMat);
            _meatBundle.SetActive(false);
        }

        private Transform MakeLeg(string name, Vector3 pos, Material tanMat, Material hoofMat)
        {
            var leg = new GameObject(name).transform;
            leg.SetParent(_bodyPivot, false);
            leg.localPosition = pos;
            ToyBuildingFactory.AddPart(leg, PrimitiveType.Capsule, "Shin", new Vector3(0f, -0.22f, 0f), new Vector3(0.09f, 0.20f, 0.09f), Vector3.zero, tanMat);
            ToyBuildingFactory.AddPart(leg, PrimitiveType.Sphere, "Hoof", new Vector3(0f, -0.43f, 0f), Vector3.one * 0.09f, Vector3.zero, hoofMat);
            return leg;
        }

        public void TakeArrowHit()
        {
            if (!IsAlive) return;
            IsAlive = false;
            HasMeatPickup = true;
            int zoneTrees = _world != null ? _world.CountTotalTreesInZone(HomeZone) : 6;
            _respawnTimer = 26f / GameConfig.GetForestDensityMultiplier(zoneTrees);
            FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 0.6f, Palette.MeatCoral, 10, 3.0f, 0.14f);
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
                        _bodyPivot.localPosition = new Vector3(0f, Mathf.Lerp(0.56f, 0.22f, t), 0f);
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

            if (!IsAlive)
            {
                _respawnTimer -= dt;
                if (_respawnTimer <= 0f && !HasMeatPickup)
                {
                    Respawn();
                }
                return;
            }

            _stateTimer -= dt;
            if (_isGrazing)
            {
                float dip = Mathf.Sin(_phase * 2.5f) * 8f + 52f;
                _neckPivot.localRotation = Quaternion.Slerp(_neckPivot.localRotation, Quaternion.Euler(dip, Mathf.Sin(_phase * 1.1f) * 10f, 0f), dt * 6f);
                _tailPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_phase * 4f) * 14f, 0f);
                _bodyPivot.localPosition = new Vector3(0f, 0.56f + Mathf.Sin(_phase * 2f) * 0.012f, 0f);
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
            nextPos.x = Mathf.Clamp(nextPos.x, _zoneMinX, _zoneMaxX);
            nextPos.z = Mathf.Clamp(nextPos.z, _zoneMinZ, _zoneMaxZ);
            if (_world != null)
            {
                nextPos = _world.ClampOutOfRiverWater(nextPos, _homeSideSign);
            }
            nextPos.y = 0f;
            transform.position = nextPos;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 6f);

            float stride = Mathf.Sin(_phase * 8f) * 28f;
            _legFL.localRotation = Quaternion.Euler(stride, 0f, 0f);
            _legBR.localRotation = Quaternion.Euler(stride, 0f, 0f);
            _legFR.localRotation = Quaternion.Euler(-stride, 0f, 0f);
            _legBL.localRotation = Quaternion.Euler(-stride, 0f, 0f);
            _neckPivot.localRotation = Quaternion.Slerp(_neckPivot.localRotation, Quaternion.Euler(Mathf.Sin(_phase * 8f) * 6f, 0f, 0f), dt * 8f);
            _bodyPivot.localPosition = new Vector3(0f, 0.56f + Mathf.Abs(Mathf.Sin(_phase * 8f)) * 0.04f, 0f);
        }

        private void ResetLegs(float dt)
        {
            _legFL.localRotation = Quaternion.Slerp(_legFL.localRotation, Quaternion.identity, dt * 8f);
            _legFR.localRotation = Quaternion.Slerp(_legFR.localRotation, Quaternion.identity, dt * 8f);
            _legBL.localRotation = Quaternion.Slerp(_legBL.localRotation, Quaternion.identity, dt * 8f);
            _legBR.localRotation = Quaternion.Slerp(_legBR.localRotation, Quaternion.identity, dt * 8f);
        }

        private void PickNextWanderTarget()
        {
            Vector3 candidate = _homeOrigin;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 rnd = Random.insideUnitCircle * 8.5f;
                Vector3 p = _homeOrigin + new Vector3(rnd.x, 0f, rnd.y);
                p.x = Mathf.Clamp(p.x, _zoneMinX, _zoneMaxX);
                p.z = Mathf.Clamp(p.z, _zoneMinZ, _zoneMaxZ);
                if (_world != null)
                {
                    p = _world.ClampOutOfRiverWater(p, _homeSideSign);
                    if (_world.GetRiverSignedDistance(p) * _homeSideSign < 0.2f) continue;
                }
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
                Vector3 c = _homeOrigin + new Vector3(rnd.x, 0f, rnd.y);
                c.x = Mathf.Clamp(c.x, _zoneMinX, _zoneMaxX);
                c.z = Mathf.Clamp(c.z, _zoneMinZ, _zoneMaxZ);
                if (_world != null)
                {
                    c = _world.ClampOutOfRiverWater(c, _homeSideSign);
                    if (_world.GetRiverSignedDistance(c) * _homeSideSign < 0.2f) continue;
                }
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
                _bodyPivot.localPosition = new Vector3(0f, 0.56f, 0f);
            }
            PickNextWanderTarget();
        }
    }
}
