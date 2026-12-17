using System.Collections;
using UnityEngine;
using SunnySettlers.Audio;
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
        public int MaxAmount => _maxAmount;
        public bool IsAvailable => RemainingAmount > 0 && !_isFelling;
        public bool IsTree => Type == ResourceType.Wood;
        public bool NeedsRegrowTick => !IsNetworkReplica && Type == ResourceType.Wood && RemainingAmount <= 0 && !_isFelling && _regrowTimer > 0f;
        public float RegrowRemainingSeconds => _regrowTimer;
        public bool IsNetworkReplica { get; set; }

        private int _maxAmount;
        private Transform _visualRoot;
        private Renderer _primaryRenderer;
        private Transform[] _rockChunks;
        private StoneDepositVisualPrefab _stoneVisualPrefab;
        private float _regrowTimer;
        private bool _isFelling;
        private bool _isWobbling;
        private float _windPhase;
        private Vector3 _baseScale;

        public void InitializeTree(bool isPine, float scale, bool isAutumn = false)
        {
            Type = ResourceType.Wood;
            _maxAmount = 2;
            RemainingAmount = _maxAmount;

            _visualRoot = new GameObject("TreeVisual").transform;
            _visualRoot.SetParent(transform, false);
            _baseScale = Vector3.one * scale;
            _visualRoot.localScale = _baseScale;

            int seed = Mathf.Abs(Mathf.RoundToInt(transform.position.x * 29f + transform.position.z * 43f)) + (isPine ? 11 : (isAutumn ? 23 : 37));
            int varSeed = seed % 8;
            _windPhase = (seed % 100) * 0.0628f;

            string treePrefabPath = isPine
                ? "Prefabs/World/Tree_Pine"
                : (!isAutumn
                    ? "Prefabs/World/Tree_Oak"
                    : (seed % 3 == 0 ? "Prefabs/World/Tree_Birch" : "Prefabs/World/Tree_AutumnOak"));
            GameObject treePrefab = Resources.Load<GameObject>(treePrefabPath);
            if (treePrefab != null)
            {
                GameObject instance = Object.Instantiate(treePrefab, _visualRoot, false);
                instance.name = treePrefab.name;
                var tvp = instance.GetComponent<TreeVisualPrefab>();
                if (tvp != null)
                {
                    tvp.StripChildColliders();
                    int vHash = Mathf.Abs(seed * 31 + Mathf.RoundToInt(transform.position.x * 13f) + Mathf.RoundToInt(transform.position.z * 7f));
                    tvp.ApplyVariant(tvp.VariantCount > 0 ? vHash % tvp.VariantCount : 0);
                    tvp.PruneInactiveVariants();
                    ProceduralMeshCombiner.CombineStaticHierarchy(_visualRoot);
                    _primaryRenderer = _visualRoot.GetComponentInChildren<Renderer>();
                    return;
                }
                Object.DestroyImmediate(instance);
            }

            // Subtle irregular soil / forest litter base (never a stark circular disc)
            Material litterMat = Palette.GetLit("TreeLitter", Palette.HighlandGrass, 0.10f, 0f, "grass");
            Mesh litterMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(varSeed, 0.92f, 0.84f, 0.014f, -0.02f, 14);
            GameObject rootPatch = ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "RootPatch", litterMesh, Vector3.zero, Quaternion.identity, litterMat);
            ProceduralMeshCombiner.SetShadowMode(rootPatch, UnityEngine.Rendering.ShadowCastingMode.Off, true);

            if (isPine)
            {
                Material pineBark = Palette.GetLit("PineBark", Palette.BarkDeep, 0.16f, 0f, "bark");
                Material pineDeep = Palette.GetLit("PineDeep", Palette.PineDeep, 0.20f, 0f, "needles");
                Material pineMid = Palette.GetLit("PineMid", Palette.PineMid, 0.22f, 0f, "needles");
                Material pineTip = Palette.GetLit("PineTip", Palette.PineTip, 0.24f, 0f, "needles");

                Mesh trunkMesh = ToyTerrainMeshFactory.CreateTaperedTrunkMesh(varSeed, 0.19f, 0.05f, 2.55f, 8, 5, 0.08f, 1.55f);
                ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "Trunk", trunkMesh, Vector3.zero, Quaternion.identity, pineBark);

                Mesh b0 = ToyTerrainMeshFactory.CreatePineBoughTierMesh(varSeed + 10, 1.24f, 0.95f, 9, 0.24f);
                Mesh b1 = ToyTerrainMeshFactory.CreatePineBoughTierMesh(varSeed + 20, 1.02f, 0.88f, 9, 0.20f);
                Mesh b2 = ToyTerrainMeshFactory.CreatePineBoughTierMesh(varSeed + 30, 0.76f, 0.80f, 8, 0.16f);
                Mesh b3 = ToyTerrainMeshFactory.CreatePineBoughTierMesh(varSeed + 40, 0.46f, 0.86f, 7, 0.11f);

                ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "Bough0", b0, new Vector3(0f, 0.88f, 0f), Quaternion.Euler(0f, (seed * 17) % 360, 0f), pineDeep);
                ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "Bough1", b1, new Vector3(0f, 1.48f, 0f), Quaternion.Euler(0f, (seed * 37) % 360, 0f), pineMid);
                ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "Bough2", b2, new Vector3(0f, 2.04f, 0f), Quaternion.Euler(0f, (seed * 53) % 360, 0f), pineMid);
                ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "BoughTip", b3, new Vector3(0f, 2.54f, 0f), Quaternion.Euler(0f, (seed * 71) % 360, 0f), pineTip);
            }
            else
            {
                bool useBirch = isAutumn && (seed % 3 == 0);
                Material barkMat = useBirch
                    ? Palette.GetLit("BirchBark", Palette.BirchBark, 0.18f, 0f, "bark")
                    : Palette.GetLit("OakBark", Palette.BarkWarm, 0.18f, 0f, "bark");

                Material deepLeaf = isAutumn
                    ? Palette.GetLit("AutumnRusset", Palette.AutumnRusset, 0.22f, 0f, "foliage")
                    : Palette.GetLit("OakDeep", Palette.OakDeep, 0.20f, 0f, "foliage");
                Material midLeaf = isAutumn
                    ? Palette.GetLit("AutumnAmber", Palette.AutumnAmber, 0.24f, 0f, "foliage")
                    : Palette.GetLit("OakMid", Palette.OakMid, 0.22f, 0f, "foliage");
                Material topLeaf = isAutumn
                    ? Palette.GetLit("AutumnGold", Palette.AutumnGoldLeaf, 0.26f, 0f, "foliage")
                    : Palette.GetLit("OakSunlit", Palette.OakSunlit, 0.24f, 0f, "foliage");

                Mesh trunkMesh = ToyTerrainMeshFactory.CreateTaperedTrunkMesh(varSeed, 0.24f, 0.11f, 1.56f, 8, 5, 0.14f, 1.65f);
                ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "Trunk", trunkMesh, Vector3.zero, Quaternion.identity, barkMat);

                // 3 spreading wooden boughs emerging from upper trunk into canopy clusters
                Mesh branchMesh = ToyTerrainMeshFactory.CreateBranchMesh(0.10f, 0.04f, 0.92f, 6);
                for (int b = 0; b < 3; b++)
                {
                    float bYaw = b * 118f + (seed % 40);
                    Quaternion bRot = Quaternion.Euler(0f, bYaw, 0f) * Quaternion.Euler(36f, 0f, 0f);
                    ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, $"Branch_{b}", branchMesh, new Vector3(0f, 1.15f + b * 0.08f, 0f), bRot, barkMat);
                }

                // 5 sculpted overlapping broadleaf clusters
                Mesh cMain = ToyTerrainMeshFactory.CreateCanopyClusterMesh(varSeed + 10, 0.96f, 0.80f, 0.92f, 0.24f);
                Mesh cSide1 = ToyTerrainMeshFactory.CreateCanopyClusterMesh(varSeed + 20, 0.68f, 0.56f, 0.66f, 0.26f);
                Mesh cSide2 = ToyTerrainMeshFactory.CreateCanopyClusterMesh(varSeed + 30, 0.66f, 0.54f, 0.64f, 0.25f);
                Mesh cSide3 = ToyTerrainMeshFactory.CreateCanopyClusterMesh(varSeed + 40, 0.62f, 0.52f, 0.62f, 0.24f);
                Mesh cTop = ToyTerrainMeshFactory.CreateCanopyClusterMesh(varSeed + 50, 0.64f, 0.54f, 0.62f, 0.22f);

                ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "CanopyMain", cMain, new Vector3(0f, 1.98f, 0f), Quaternion.Euler(0f, 15f, 0f), midLeaf);
                ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "CanopyLow1", cSide1, new Vector3(0.54f, 1.72f, 0.32f), Quaternion.Euler(4f, 45f, -5f), deepLeaf);
                ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "CanopyLow2", cSide2, new Vector3(-0.50f, 1.78f, -0.30f), Quaternion.Euler(-4f, 130f, 5f), midLeaf);
                ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "CanopyLow3", cSide3, new Vector3(-0.12f, 1.74f, 0.55f), Quaternion.Euler(5f, 220f, 0f), deepLeaf);
                ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "CanopyCrown", cTop, new Vector3(0.08f, 2.42f, -0.08f), Quaternion.Euler(0f, 75f, 0f), topLeaf);
            }

            ProceduralMeshCombiner.CombineStaticHierarchy(_visualRoot);
            _primaryRenderer = _visualRoot.GetComponentInChildren<Renderer>();
        }

        public void InitializeStone(int stoneAmount, float scale)
        {
            Type = ResourceType.Stone;
            _maxAmount = Mathf.Max(1, stoneAmount);
            RemainingAmount = _maxAmount;

            var hoverCol = gameObject.AddComponent<BoxCollider>();
            hoverCol.center = new Vector3(0f, 0.52f * scale, 0f);
            hoverCol.size = new Vector3(2.3f * scale, 1.25f * scale, 2.3f * scale);

            _visualRoot = new GameObject("StoneVisual").transform;
            _visualRoot.SetParent(transform, false);
            _baseScale = Vector3.one * scale;
            _visualRoot.localScale = _baseScale;

            GameObject stonePrefab = Resources.Load<GameObject>(
                stoneAmount >= 7 ? "Prefabs/World/StoneDeposit_Large" : "Prefabs/World/StoneDeposit_Small");
            if (stonePrefab != null)
            {
                GameObject instance = Object.Instantiate(stonePrefab, _visualRoot, false);
                instance.name = stonePrefab.name;
                _stoneVisualPrefab = instance.GetComponent<StoneDepositVisualPrefab>();
                if (_stoneVisualPrefab != null)
                {
                    _stoneVisualPrefab.StripChildColliders();
                    if (_stoneVisualPrefab.VariantCount > 0)
                    {
                        int sHash = Mathf.Abs(Mathf.RoundToInt(transform.position.x * 23f + transform.position.z * 37f) + stoneAmount * 11);
                        _stoneVisualPrefab.ApplyVariant(sHash % _stoneVisualPrefab.VariantCount);
                    }
                    _rockChunks = _stoneVisualPrefab.rockChunks;
                    _stoneVisualPrefab.ApplyRemainingState(RemainingAmount, _maxAmount, false);
                    enabled = false;
                    return;
                }
                Object.DestroyImmediate(instance);
            }

            int seed = Mathf.Abs(Mathf.RoundToInt(transform.position.x * 31f + transform.position.z * 17f)) + stoneAmount * 7;
            int varSeed = seed % 8;

            Material graniteLight = Palette.GetLit("OutcropGraniteLight", Palette.GraniteLight, 0.22f, 0f, "rock");
            Material graniteMid = Palette.GetLit("OutcropGraniteMid", Palette.GraniteMid, 0.20f, 0f, "rock");
            Material graniteDark = Palette.GetLit("OutcropGraniteDark", Palette.GraniteDark, 0.16f, 0f, "rock");
            Material sandstone = Palette.GetLit("OutcropSandstone", Palette.SandstoneWarm, 0.18f, 0f, "rock");
            Material mossRock = Palette.GetLit("OutcropMoss", Palette.GraniteMoss, 0.16f, 0f, "rock");
            Material gravelMat = Palette.GetLit("OutcropGravel", Palette.GraniteDark, 0.10f, 0f, "gravel");

            var baseStatic = new GameObject("StoneBaseStatic").transform;
            baseStatic.SetParent(_visualRoot, false);

            // Permanent irregular crushed-stone quarry floor + angular scree wedges (no round disc)
            Mesh floorMesh = ToyTerrainMeshFactory.CreateOrganicPatchMesh(varSeed, 1.48f, 1.32f, 0.036f, -0.025f, 18);
            GameObject floorGo = ToyTerrainMeshFactory.CreateMeshObject(baseStatic, "QuarryFloor", floorMesh, Vector3.zero, Quaternion.identity, gravelMat);
            ProceduralMeshCombiner.SetShadowMode(floorGo, UnityEngine.Rendering.ShadowCastingMode.Off, true);

            for (int c = 0; c < 5; c++)
            {
                float ang = (c / 5f) * Mathf.PI * 2f + 0.35f;
                Vector3 chipPos = new Vector3(Mathf.Cos(ang) * 0.92f, 0f, Mathf.Sin(ang) * 0.86f);
                Mesh chipMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(varSeed + 40 + c * 8, 0.26f, 0.17f, 0.22f, 0.26f, 0.32f);
                GameObject chipGo = ToyTerrainMeshFactory.CreateMeshObject(
                    baseStatic,
                    $"ScreeChip_{c}",
                    chipMesh,
                    chipPos,
                    Quaternion.Euler(0f, c * 68f + (seed % 45), 0f),
                    c % 2 == 0 ? graniteDark : sandstone);
                ProceduralMeshCombiner.SetShadowMode(chipGo, UnityEngine.Rendering.ShadowCastingMode.Off, true);
            }
            ProceduralMeshCombiner.CombineStaticHierarchy(baseStatic);

            // 6 interlocking sculpted granite crags & boulders depleted one by one (index 5 -> 0)
            _rockChunks = new Transform[6];

            Mesh m0 = ToyTerrainMeshFactory.CreateFacetedRockMesh(varSeed + 1, 0.54f, 0.68f, 0.48f, 0.24f, 0.30f);
            _rockChunks[0] = ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "RockChunk0", m0, new Vector3(-0.36f, 0f, -0.22f), Quaternion.Euler(0f, 18f, 0f), graniteLight).transform;

            Mesh m1 = ToyTerrainMeshFactory.CreateFacetedRockMesh(varSeed + 2, 0.46f, 0.56f, 0.44f, 0.24f, 0.32f);
            _rockChunks[1] = ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "RockChunk1", m1, new Vector3(0.42f, 0f, -0.28f), Quaternion.Euler(3f, -42f, -4f), sandstone).transform;

            Mesh m2 = ToyTerrainMeshFactory.CreateFacetedRockMesh(varSeed + 3, 0.50f, 0.62f, 0.46f, 0.22f, 0.29f);
            _rockChunks[2] = ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "RockChunk2", m2, new Vector3(-0.44f, 0f, 0.34f), Quaternion.Euler(-4f, 64f, 3f), graniteDark).transform;

            Mesh m3 = ToyTerrainMeshFactory.CreateFacetedRockMesh(varSeed + 4, 0.48f, 0.72f, 0.46f, 0.22f, 0.31f);
            _rockChunks[3] = ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "RockChunk3", m3, new Vector3(0.36f, 0f, 0.30f), Quaternion.Euler(2f, 112f, -3f), graniteMid).transform;

            Mesh m4 = ToyTerrainMeshFactory.CreateFacetedRockMesh(varSeed + 5, 0.62f, 1.05f, 0.58f, 0.20f, 0.33f);
            _rockChunks[4] = ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "RockChunk4", m4, new Vector3(-0.04f, 0f, 0.04f), Quaternion.Euler(0f, 24f, 2f), graniteLight).transform;

            Mesh m5 = ToyTerrainMeshFactory.CreateFacetedRockMesh(varSeed + 6, 0.42f, 0.78f, 0.38f, 0.26f, 0.34f);
            _rockChunks[5] = ToyTerrainMeshFactory.CreateMeshObject(_visualRoot, "RockChunk5", m5, new Vector3(0.10f, 0.34f, -0.04f), Quaternion.Euler(8f, -15f, -6f), mossRock).transform;

            // Stone outcrops do not sway or regrow; disable Update() entirely
            enabled = false;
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
                if (_stoneVisualPrefab != null)
                {
                    _stoneVisualPrefab.ApplyRemainingState(RemainingAmount, _maxAmount, spawnBreakFx: true);
                }
                else if (_rockChunks != null && _rockChunks.Length > 0)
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
                    ToyAudioManager.Instance?.PlayStoneCrumble(transform.position);
                    FloatingFeedback.SpawnText(transform.position + Vector3.up * 1.4f, "Stone Depleted!", Palette.StoneLight, 0.9f);
                }
                return true;
            }

            if (RemainingAmount <= 0)
            {
                if (gameObject.activeInHierarchy)
                {
                    StartCoroutine(FellTreeRoutine());
                }
                else
                {
                    if (_visualRoot != null) _visualRoot.gameObject.SetActive(false);
                    _isFelling = false;
                    _regrowTimer = GameConfig.TreeRegrowDuration;
                }
            }
            return true;
        }

        private void OnDisable()
        {
            if (_isFelling && Type == ResourceType.Wood && RemainingAmount <= 0)
            {
                _isFelling = false;
                if (_visualRoot != null) _visualRoot.gameObject.SetActive(false);
                if (!IsNetworkReplica && _regrowTimer <= 0f)
                {
                    _regrowTimer = GameConfig.TreeRegrowDuration;
                }
            }
        }

        public void ApplyNetworkAmount(int amount)
        {
            int clamped = Mathf.Clamp(amount, 0, _maxAmount);
            if (clamped == RemainingAmount && !(clamped > 0 && _isFelling)) return;

            if (Type == ResourceType.Stone)
            {
                int prev = RemainingAmount;
                RemainingAmount = clamped;
                if (_stoneVisualPrefab != null)
                {
                    _stoneVisualPrefab.ApplyRemainingState(RemainingAmount, _maxAmount, spawnBreakFx: true);
                }
                else if (_rockChunks != null && _rockChunks.Length > 0)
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
                if (prev > 0 && RemainingAmount <= 0)
                {
                    ToyAudioManager.Instance?.PlayStoneCrumble(transform.position);
                    FloatingFeedback.SpawnText(transform.position + Vector3.up * 1.4f, "Stone Depleted!", Palette.StoneLight, 0.9f);
                }
                return;
            }

            if (clamped <= 0 && RemainingAmount > 0)
            {
                RemainingAmount = 0;
                if (gameObject.activeInHierarchy && !_isFelling)
                {
                    StartCoroutine(FellTreeRoutine());
                }
                else if (_visualRoot != null)
                {
                    _visualRoot.gameObject.SetActive(false);
                }
                return;
            }

            if (clamped > 0 && RemainingAmount <= 0)
            {
                RemainingAmount = clamped;
                _isFelling = false;
                _regrowTimer = 0f;
                if (_visualRoot != null)
                {
                    _visualRoot.gameObject.SetActive(true);
                    _visualRoot.localRotation = Quaternion.identity;
                    _visualRoot.localScale = _baseScale;
                }
                return;
            }

            RemainingAmount = clamped;
        }

        public void TickAmbientSway(float time)
        {
            if (Type != ResourceType.Wood || RemainingAmount <= 0 || _isFelling || _isWobbling || _visualRoot == null) return;
            if (_primaryRenderer != null && !_primaryRenderer.isVisible) return;

            float swayX = Mathf.Sin(time * 1.15f + _windPhase) * 1.1f;
            float swayZ = Mathf.Cos(time * 0.92f + _windPhase * 1.3f) * 0.9f;
            _visualRoot.localRotation = Quaternion.Euler(swayX, 0f, swayZ);
        }

        public void TickRegrow(float dt)
        {
            if (!NeedsRegrowTick) return;
            _regrowTimer -= dt;
            if (_regrowTimer <= 0f)
            {
                _regrowTimer = 0f;
                RemainingAmount = _maxAmount;
                if (_visualRoot != null)
                {
                    _visualRoot.gameObject.SetActive(true);
                    _visualRoot.localRotation = Quaternion.identity;
                    if (gameObject.activeInHierarchy)
                    {
                        StartCoroutine(Ease.Tween(0.55f, t =>
                        {
                            if (_visualRoot != null) _visualRoot.localScale = _baseScale * t;
                        }, Ease.OutBack, false));
                    }
                    else
                    {
                        _visualRoot.localScale = _baseScale;
                    }
                }
            }
        }

        private IEnumerator WobbleRoutine(Vector3 hitFrom)
        {
            _isWobbling = true;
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
            _isWobbling = false;
        }

        private IEnumerator FellTreeRoutine()
        {
            _isFelling = true;
            ToyAudioManager.Instance?.PlayTreeFall(transform.position);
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
            _regrowTimer = GameConfig.TreeRegrowDuration;
        }
    }
}
