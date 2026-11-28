using System.Collections;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.World
{
    /// <summary>
    /// Harvestable Tree or Stone Outcrop with hit wobble, depletion, and regrowth.
    /// </summary>
    public class ResourceNode : MonoBehaviour
    {
        public ResourceType Type { get; private set; }
        public int RemainingAmount { get; private set; }
        public bool IsAvailable => RemainingAmount > 0 && !_isFelling;

        private int _maxAmount;
        private Transform _visualRoot;
        private Transform[] _rockChunks;
        private float _regrowTimer;
        private bool _isFelling;
        private Vector3 _baseScale;

        public void InitializeTree(bool isPine, float scale)
        {
            Type = ResourceType.Wood;
            _maxAmount = 3;
            RemainingAmount = _maxAmount;

            _visualRoot = new GameObject("TreeVisual").transform;
            _visualRoot.SetParent(transform, false);
            _baseScale = Vector3.one * scale;
            _visualRoot.localScale = _baseScale;

            Material barkMat = Palette.GetLit("TreeBark", Palette.BarkBrown, 0.18f, 0f, "wood");
            Material leafDeep = Palette.GetLit("LeafDeep", Palette.FoliageDeep, 0.22f, 0f);
            Material leafBright = Palette.GetLit("LeafBright", Palette.FoliageBright, 0.25f, 0f);

            ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 0.65f, 0f), new Vector3(0.34f, 0.68f, 0.34f), Vector3.zero, barkMat);

            if (isPine)
            {
                ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cylinder, "Tier1", new Vector3(0f, 1.35f, 0f), new Vector3(1.55f, 0.38f, 1.55f), Vector3.zero, leafDeep);
                ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cylinder, "Tier2", new Vector3(0f, 1.98f, 0f), new Vector3(1.18f, 0.38f, 1.18f), Vector3.zero, leafBright);
                ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cylinder, "Tier3", new Vector3(0f, 2.58f, 0f), new Vector3(0.75f, 0.36f, 0.75f), Vector3.zero, leafBright);
                ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Sphere, "Tip", new Vector3(0f, 3.05f, 0f), new Vector3(0.45f, 0.45f, 0.45f), Vector3.zero, leafBright);
            }
            else
            {
                ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Sphere, "CrownMain", new Vector3(0f, 1.90f, 0f), new Vector3(1.65f, 1.35f, 1.65f), Vector3.zero, leafBright);
                ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Sphere, "CrownSide1", new Vector3(0.55f, 1.65f, 0.35f), new Vector3(1.05f, 0.95f, 1.05f), Vector3.zero, leafDeep);
                ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Sphere, "CrownSide2", new Vector3(-0.52f, 1.72f, -0.32f), new Vector3(1.10f, 0.98f, 1.10f), Vector3.zero, leafBright);
            }
        }

        public void InitializeStone(float scale)
        {
            Type = ResourceType.Stone;
            _maxAmount = 6;
            RemainingAmount = _maxAmount;

            _visualRoot = new GameObject("StoneVisual").transform;
            _visualRoot.SetParent(transform, false);
            _baseScale = Vector3.one * scale;
            _visualRoot.localScale = _baseScale;

            Material rockLight = Palette.GetLit("OutcropLight", Palette.StoneLight, 0.22f, 0f, "stone");
            Material rockDark = Palette.GetLit("OutcropDark", Palette.StoneDark, 0.18f, 0f, "stone");

            _rockChunks = new Transform[4];
            _rockChunks[0] = ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "Rock0", new Vector3(0f, 0.48f, 0f), new Vector3(1.35f, 0.95f, 1.25f), new Vector3(8f, 18f, -6f), rockLight).transform;
            _rockChunks[1] = ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "Rock1", new Vector3(-0.62f, 0.36f, 0.38f), new Vector3(0.85f, 0.72f, 0.85f), new Vector3(-12f, 40f, 14f), rockDark).transform;
            _rockChunks[2] = ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "Rock2", new Vector3(0.68f, 0.32f, -0.35f), new Vector3(0.78f, 0.64f, 0.72f), new Vector3(16f, -22f, 8f), rockLight).transform;
            _rockChunks[3] = ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "Rock3", new Vector3(0.18f, 0.82f, 0.24f), new Vector3(0.65f, 0.56f, 0.65f), new Vector3(24f, 35f, 12f), rockDark).transform;
        }

        public void HitVisualFeedback(Vector3 hitFrom)
        {
            if (_visualRoot == null || _isFelling) return;
            StopCoroutine(nameof(WobbleRoutine));
            StartCoroutine(WobbleRoutine(hitFrom));

            Color burstCol = Type == ResourceType.Wood ? Palette.TimberLight : Palette.StoneLight;
            FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 0.9f, burstCol, 7, 2.8f, 0.13f);
        }

        public bool TryHarvestOne()
        {
            if (!IsAvailable) return false;
            RemainingAmount--;

            if (Type == ResourceType.Stone && _visualRoot != null)
            {
                float ratio = Mathf.Max(0.32f, (float)RemainingAmount / _maxAmount);
                _visualRoot.localScale = _baseScale * ratio;
            }

            if (RemainingAmount <= 0)
            {
                if (Type == ResourceType.Wood)
                {
                    StartCoroutine(FellTreeRoutine());
                }
                else
                {
                    if (_visualRoot != null) _visualRoot.gameObject.SetActive(false);
                    _regrowTimer = 50f;
                }
            }
            return true;
        }

        private void Update()
        {
            if (RemainingAmount <= 0 && !_isFelling && _regrowTimer > 0f)
            {
                _regrowTimer -= Time.deltaTime;
                if (_regrowTimer <= 0f)
                {
                    RemainingAmount = _maxAmount;
                    if (_visualRoot != null)
                    {
                        _visualRoot.gameObject.SetActive(true);
                        _visualRoot.localRotation = Quaternion.identity;
                        StartCoroutine(Ease.Tween(0.55f, t =>
                        {
                            if (_visualRoot != null) _visualRoot.localScale = _baseScale * t;
                        }, Ease.OutBack, false));
                    }
                }
            }
        }

        private IEnumerator WobbleRoutine(Vector3 hitFrom)
        {
            Vector3 push = (transform.position - hitFrom);
            push.y = 0f;
            if (push.sqrMagnitude < 0.001f) push = Vector3.forward;
            push.Normalize();
            Vector3 axis = Vector3.Cross(Vector3.up, push);

            yield return Ease.Tween(0.22f, t =>
            {
                if (_visualRoot != null)
                {
                    float angle = Mathf.Sin(t * Mathf.PI) * 9f;
                    _visualRoot.localRotation = Quaternion.AngleAxis(angle, axis);
                }
            }, Ease.OutCubic, false);

            if (_visualRoot != null) _visualRoot.localRotation = Quaternion.identity;
        }

        private IEnumerator FellTreeRoutine()
        {
            _isFelling = true;
            Vector3 fallAxis = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.right;
            yield return Ease.Tween(0.65f, t =>
            {
                if (_visualRoot != null)
                {
                    _visualRoot.localRotation = Quaternion.AngleAxis(t * 86f, fallAxis);
                }
            }, Ease.OutCubic, false);

            FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 0.4f, Palette.FoliageBright, 10, 3.0f, 0.16f);
            if (_visualRoot != null) _visualRoot.gameObject.SetActive(false);
            _isFelling = false;
            _regrowTimer = 42f;
        }
    }
}
