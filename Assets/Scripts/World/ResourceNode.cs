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

        public void InitializeTree(bool isPine, float scale, bool isAutumn = false)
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
            Material leafBright = isAutumn
                ? Palette.GetLit("LeafAutumn", Palette.AutumnGold, 0.26f, 0f)
                : Palette.GetLit("LeafBright", Palette.FoliageBright, 0.25f, 0f);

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

        public void InitializeStone(int stoneAmount, float scale)
        {
            Type = ResourceType.Stone;
            _maxAmount = Mathf.Max(1, stoneAmount);
            RemainingAmount = _maxAmount;

            _visualRoot = new GameObject("StoneVisual").transform;
            _visualRoot.SetParent(transform, false);
            _baseScale = Vector3.one * scale;
            _visualRoot.localScale = _baseScale;

            Material rockLight = Palette.GetLit("OutcropLight", Palette.StoneLight, 0.22f, 0f, "stone");
            Material rockDark = Palette.GetLit("OutcropDark", Palette.StoneDark, 0.18f, 0f, "stone");
            Material limeMat = Palette.GetLit("OutcropLime", Palette.LimestoneSlab, 0.20f, 0f, "stone");
            Material rubbleMat = Palette.GetLit("OutcropRubble", Palette.RubbleGrey, 0.14f, 0f, "stone");

            // Permanent excavated stone pad remains visible once quarry is mined dry
            ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cylinder, "RubbleBase", new Vector3(0f, 0.06f, 0f), new Vector3(2.35f, 0.12f, 2.20f), Vector3.zero, rubbleMat);
            ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "RubbleChipA", new Vector3(-0.72f, 0.14f, -0.58f), new Vector3(0.32f, 0.16f, 0.28f), new Vector3(4f, 22f, -5f), rockDark);
            ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "RubbleChipB", new Vector3(0.74f, 0.13f, 0.56f), new Vector3(0.28f, 0.14f, 0.30f), new Vector3(-6f, 40f, 8f), limeMat);

            // 6 progressive granite blocks hidden one by one as the finite deposit is depleted
            _rockChunks = new Transform[6];
            _rockChunks[0] = ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "RockChunk0", new Vector3(-0.56f, 0.34f, -0.32f), new Vector3(0.76f, 0.60f, 0.72f), new Vector3(8f, 18f, -6f), rockLight).transform;
            _rockChunks[1] = ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "RockChunk1", new Vector3(0.58f, 0.32f, -0.38f), new Vector3(0.74f, 0.56f, 0.68f), new Vector3(14f, -22f, 8f), limeMat).transform;
            _rockChunks[2] = ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "RockChunk2", new Vector3(-0.48f, 0.38f, 0.44f), new Vector3(0.82f, 0.68f, 0.78f), new Vector3(-12f, 40f, 14f), rockDark).transform;
            _rockChunks[3] = ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "RockChunk3", new Vector3(0.46f, 0.42f, 0.38f), new Vector3(0.86f, 0.76f, 0.80f), new Vector3(10f, 52f, -9f), rockLight).transform;
            _rockChunks[4] = ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "RockChunk4", new Vector3(-0.08f, 0.62f, -0.04f), new Vector3(1.10f, 0.92f, 1.04f), new Vector3(6f, 14f, -4f), rockDark).transform;
            _rockChunks[5] = ToyBuildingFactory.AddPart(_visualRoot, PrimitiveType.Cube, "RockChunk5", new Vector3(0.14f, 0.98f, 0.10f), new Vector3(0.68f, 0.62f, 0.66f), new Vector3(22f, 35f, 12f), limeMat).transform;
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

            if (Type == ResourceType.Stone)
            {
                if (_rockChunks != null && _rockChunks.Length > 0)
                {
                    float frac = (float)RemainingAmount / Mathf.Max(1, _maxAmount);
                    int visibleChunks = RemainingAmount <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(frac * _rockChunks.Length), 1, _rockChunks.Length);
                    for (int i = 0; i < _rockChunks.Length; i++)
                    {
                        if (_rockChunks[i] != null)
                        {
                            bool shouldShow = i < visibleChunks;
                            if (_rockChunks[i].gameObject.activeSelf && !shouldShow)
                            {
                                FloatingFeedback.SpawnBurst(_rockChunks[i].position + Vector3.up * 0.25f, Palette.StoneLight, 8, 2.9f, 0.14f);
                            }
                            _rockChunks[i].gameObject.SetActive(shouldShow);
                        }
                    }
                }

                if (RemainingAmount <= 0)
                {
                    FloatingFeedback.SpawnText(transform.position + Vector3.up * 1.4f, "Stone Depleted!", Palette.StoneLight, 0.9f);
                }
                return true;
            }

            if (RemainingAmount <= 0)
            {
                StartCoroutine(FellTreeRoutine());
            }
            return true;
        }

        private void Update()
        {
            if (Type == ResourceType.Wood && RemainingAmount <= 0 && !_isFelling && _regrowTimer > 0f)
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
