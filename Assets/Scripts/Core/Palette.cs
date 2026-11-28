using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SunnySettlers.Core
{
    /// <summary>
    /// Single-source Art Bible palette, procedural toy textures, and URP material cache.
    /// </summary>
    public static class Palette
    {
        // Terrain & Water
        public static readonly Color MeadowGrass = Hex("#68983C");
        public static readonly Color MeadowAlt = Hex("#5B8734");
        public static readonly Color MeadowHighlight = Hex("#7EA949");
        public static readonly Color HighlandGrass = Hex("#6E8848");
        public static readonly Color GrassTuftLush = Hex("#5D8E34");
        public static readonly Color GrassTuftSunlit = Hex("#84AF46");
        public static readonly Color GrassTuftDry = Hex("#A9A858");
        public static readonly Color LimestoneSlab = Hex("#C9C7BE");
        public static readonly Color AutumnGold = Hex("#E5A93B");
        public static readonly Color BushGreen = Hex("#4B8B32");
        public static readonly Color DirtTrail = Hex("#D8B886");
        public static readonly Color ClayPath = Hex("#CFA974");
        public static readonly Color SandCoast = Hex("#EED9A4");
        public static readonly Color WaterShallow = Hex("#4FC3F7");
        public static readonly Color WaterDeep = Hex("#1E88E5");
        public static readonly Color RiverTurquoise = Hex("#2E8F9B");
        public static readonly Color WaterFoam = Hex("#E1F5FE");
        public static readonly Color MushroomRed = Hex("#E24B42");
        public static readonly Color FlowerLavender = Hex("#B388FF");
        public static readonly Color LighthouseCream = Hex("#FFF4DF");
        public static readonly Color SailWhite = Hex("#FFFDF7");
        public static readonly Color RubbleGrey = Hex("#8B9099");

        // Realistic Stone & Road Tones
        public static readonly Color GraniteLight = Hex("#B7B8B2");
        public static readonly Color GraniteMid = Hex("#8E9296");
        public static readonly Color GraniteDark = Hex("#5D6269");
        public static readonly Color GraniteMoss = Hex("#73826B");
        public static readonly Color SandstoneWarm = Hex("#C6B89E");
        public static readonly Color MortarDark = Hex("#494D52");
        public static readonly Color RoadDirt = Hex("#B99B72");
        public static readonly Color RoadCobble = Hex("#A4A29B");
        public static readonly Color RoadVerge = Hex("#7E8C56");

        // Architecture & Props
        public static readonly Color TimberLight = Hex("#D9A066");
        public static readonly Color TimberDark = Hex("#7A4E2D");
        public static readonly Color PlasterCream = Hex("#F6EBD8");
        public static readonly Color StoneLight = Hex("#B8BCC4");
        public static readonly Color StoneDark = Hex("#787F8C");
        public static readonly Color RoofTerracotta = Hex("#D95B38");
        public static readonly Color RoofSlate = Hex("#5F6D7E");
        public static readonly Color RoofCedar = Hex("#9E5A36");
        public static readonly Color WindowWarm = Hex("#FFE082");
        public static readonly Color FlowerPink = Hex("#FF80AB");
        public static readonly Color FlowerYellow = Hex("#FFD54F");
        public static readonly Color SmokeSoft = Hex("#ECE4D8");

        // Foliage & Wildlife
        public static readonly Color FoliageBright = Hex("#63A838");
        public static readonly Color FoliageDeep = Hex("#3C7228");
        public static readonly Color BarkBrown = Hex("#6E472B");
        public static readonly Color BarkDeep = Hex("#4E3524");
        public static readonly Color BarkWarm = Hex("#6B4A32");
        public static readonly Color BirchBark = Hex("#DDD6C7");
        public static readonly Color PineDeep = Hex("#244B27");
        public static readonly Color PineMid = Hex("#356832");
        public static readonly Color PineTip = Hex("#4E843C");
        public static readonly Color OakDeep = Hex("#316125");
        public static readonly Color OakMid = Hex("#4B8431");
        public static readonly Color OakSunlit = Hex("#6FA53E");
        public static readonly Color AutumnAmber = Hex("#DA8A2A");
        public static readonly Color AutumnRusset = Hex("#B84A26");
        public static readonly Color AutumnGoldLeaf = Hex("#EAB83E");
        public static readonly Color ReedGreen = Hex("#4E7B33");
        public static readonly Color CattailBrown = Hex("#684126");
        public static readonly Color DeerTan = Hex("#C88E56");
        public static readonly Color DeerBelly = Hex("#F2DFC4");
        public static readonly Color AntlerIvory = Hex("#E8D5B7");
        public static readonly Color DeerCoatRich = Hex("#B87642");
        public static readonly Color DeerBackDark = Hex("#8C542B");
        public static readonly Color DeerCream = Hex("#F0DEC2");
        public static readonly Color DeerMuzzleDark = Hex("#3A2A20");
        public static readonly Color AntlerBone = Hex("#D8C7A8");

        // Fish, Farms & Coastal Vocations
        public static readonly Color FishSilverBlue = Hex("#6EA8C4");
        public static readonly Color FishBellyPearl = Hex("#DDEBF0");
        public static readonly Color FishCoralFin = Hex("#D97A4E");
        public static readonly Color FishGoldAccent = Hex("#E5B85C");
        public static readonly Color FishermanOilskin = Hex("#D49B35");
        public static readonly Color RoofTealSlate = Hex("#3E6E7C");
        public static readonly Color SoilRichLoam = Hex("#6E4B30");
        public static readonly Color WheatGold = Hex("#E4B84A");
        public static readonly Color WheatAmber = Hex("#C99632");
        public static readonly Color WheatTipLight = Hex("#F4D678");
        public static readonly Color RoofThatch = Hex("#CFA458");

        // Water & Beds
        public static readonly Color RiverBedDark = Hex("#2C5654");
        public static readonly Color RiverBedSand = Hex("#C2A777");
        public static readonly Color RiverWaterClear = Hex("#288A96");
        public static readonly Color OceanShallowClear = Hex("#2E96A8");
        public static readonly Color OceanDeepRich = Hex("#103F5C");
        public static readonly Color WaterFoamBright = Hex("#EFFBFF");

        // Factions
        public static readonly Color TeamBlue = Hex("#2979FF");
        public static readonly Color TeamBlueLight = Hex("#82B1FF");
        public static readonly Color TeamRed = Hex("#E53935");
        public static readonly Color TeamRedLight = Hex("#FF8A80");

        // Characters & Tools
        public static readonly Color SkinWarm = Hex("#F4C7A1");
        public static readonly Color CheekRose = Hex("#EF9A9A");
        public static readonly Color SteelBright = Hex("#CFD8DC");
        public static readonly Color LeatherBrown = Hex("#5D4037");
        public static readonly Color StrawGold = Hex("#E8C568");
        public static readonly Color EyeInk = Hex("#22262E");
        public static readonly Color HairChestnut = Hex("#6D4C41");
        public static readonly Color MeatCoral = Hex("#D86352");

        // Atmosphere & UI
        public static readonly Color SunWarm = Hex("#FFF0D2");
        public static readonly Color SkyZenith = Hex("#5CA9E6");
        public static readonly Color SkyHorizon = Hex("#FFF1D0");
        public static readonly Color FogMist = Hex("#DCEEFF");
        public static readonly Color AmbientSky = Hex("#8BC4F0");
        public static readonly Color AmbientEquator = Hex("#E8DFC8");
        public static readonly Color AmbientGround = Hex("#524234");
        public static readonly Color ShadowSlate = Hex("#334152");
        public static readonly Color UiWoodPanel = Hex("#5C3D28");
        public static readonly Color UiWoodBorder = Hex("#8D6242");
        public static readonly Color UiParchment = Hex("#F6EBD8");
        public static readonly Color UiTextDark = Hex("#3A2518");
        public static readonly Color UiTextLight = Hex("#FFF7E8");
        public static readonly Color AccentGold = Hex("#FFC107");
        public static readonly Color AlertCoral = Hex("#FF5252");
        public static readonly Color ValidMint = Hex("#4CAF50");
        public static readonly Color PureWhitePreserve = Hex("#FFFFFF");

        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>();

        private static Material _baseLit;
        private static Material _baseLitEmissive;
        private static Material _baseLitTransparent;
        private static Material _baseUnlit;

        public static void SetBaseMaterials(Material lit, Material litEmissive, Material litTransparent, Material unlit)
        {
            if (lit != null) _baseLit = lit;
            if (litEmissive != null) _baseLitEmissive = litEmissive;
            if (litTransparent != null) _baseLitTransparent = litTransparent;
            if (unlit != null) _baseUnlit = unlit;
        }

        public static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                return parsed;
            }
            return new Color(1f, 0.5f, 0.5f, 1f);
        }

        public static Color GetFactionColor(Faction faction, bool light = false)
        {
            if (faction == Faction.Blue) return light ? TeamBlueLight : TeamBlue;
            if (faction == Faction.Red) return light ? TeamRedLight : TeamRed;
            return StoneLight;
        }

        public static Material GetLit(
            string key,
            Color color,
            float smoothness = 0.28f,
            float metallic = 0f,
            string pattern = null,
            Color? emission = null,
            Vector2? uvScale = null)
        {
            string uvTag = uvScale.HasValue ? $"{uvScale.Value.x:F2}x{uvScale.Value.y:F2}" : "1x1";
            string cacheKey = $"lit:{key}:{ColorUtility.ToHtmlStringRGBA(color)}:{smoothness:F2}:{metallic:F2}:{pattern ?? "none"}:{(emission.HasValue ? ColorUtility.ToHtmlStringRGBA(emission.Value) : "noem")}:{uvTag}";
            if (MaterialCache.TryGetValue(cacheKey, out Material cached) && cached != null)
            {
                return cached;
            }

            Material mat = CreateBaseUrpLitMaterial(emission.HasValue, false);
            mat.name = $"M_{key}";
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            if (!string.IsNullOrEmpty(pattern))
            {
                Texture2D tex = GetPatternTexture(pattern);
                if (tex != null)
                {
                    mat.SetTexture("_BaseMap", tex);
                }
            }
            else
            {
                mat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            }

            if (uvScale.HasValue)
            {
                mat.SetTextureScale("_BaseMap", uvScale.Value);
            }

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }

            MaterialCache[cacheKey] = mat;
            return mat;
        }

        public static Material GetUnlit(string key, Color color)
        {
            string cacheKey = $"unlit:{key}:{ColorUtility.ToHtmlStringRGBA(color)}";
            if (MaterialCache.TryGetValue(cacheKey, out Material cached) && cached != null)
            {
                return cached;
            }

            Material template = _baseUnlit != null ? _baseUnlit : Resources.Load<Material>("BaseMaterials/BaseUrpUnlit");
            Material mat;
            if (template != null)
            {
                _baseUnlit = template;
                mat = new Material(template);
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                {
                    Debug.LogError("[Palette] Could not find Universal Render Pipeline/Unlit shader.");
                    return GetLit(key, color, 0f, 0f);
                }
                mat = new Material(shader);
            }

            mat.name = $"M_Unlit_{key}";
            mat.SetColor("_BaseColor", color);
            MaterialCache[cacheKey] = mat;
            return mat;
        }

        public static Material GetTransparent(
            string key,
            Color color,
            float smoothness = 0.35f,
            string pattern = null,
            Vector2? uvScale = null,
            int renderQueueOffset = 0)
        {
            string uvTag = uvScale.HasValue ? $"{uvScale.Value.x:F2}x{uvScale.Value.y:F2}" : "1x1";
            string cacheKey = $"trans:{key}:{ColorUtility.ToHtmlStringRGBA(color)}:{smoothness:F2}:{pattern ?? "none"}:{uvTag}:{renderQueueOffset}";
            if (MaterialCache.TryGetValue(cacheKey, out Material cached) && cached != null)
            {
                return cached;
            }

            Material mat = CreateBaseUrpLitMaterial(false, true);
            mat.name = $"M_Trans_{key}";
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + renderQueueOffset;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);

            if (!string.IsNullOrEmpty(pattern))
            {
                Texture2D tex = GetPatternTexture(pattern);
                if (tex != null)
                {
                    mat.SetTexture("_BaseMap", tex);
                }
            }
            else
            {
                mat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            }

            if (uvScale.HasValue)
            {
                mat.SetTextureScale("_BaseMap", uvScale.Value);
            }

            MaterialCache[cacheKey] = mat;
            return mat;
        }

        public static void ClearCaches()
        {
            MaterialCache.Clear();
            TextureCache.Clear();
        }

        private static Material CreateBaseUrpLitMaterial(bool emissive, bool transparent)
        {
            Material template = null;
            if (transparent)
            {
                template = _baseLitTransparent != null ? _baseLitTransparent : Resources.Load<Material>("BaseMaterials/BaseUrpLitTransparent");
                if (template != null) _baseLitTransparent = template;
            }
            else if (emissive)
            {
                template = _baseLitEmissive != null ? _baseLitEmissive : Resources.Load<Material>("BaseMaterials/BaseUrpLitEmissive");
                if (template != null) _baseLitEmissive = template;
            }

            if (template == null)
            {
                template = _baseLit != null ? _baseLit : Resources.Load<Material>("BaseMaterials/BaseUrpLit");
                if (template != null) _baseLit = template;
            }

            if (template != null)
            {
                return new Material(template);
            }

            RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
            if (rp != null && rp.defaultMaterial != null)
            {
                return new Material(rp.defaultMaterial);
            }

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
            {
                Debug.LogError("[Palette] Universal Render Pipeline/Lit shader not found!");
                return new Material(Shader.Find("Hidden/InternalErrorShader"));
            }
            return new Material(litShader);
        }

        public static Texture2D GetPatternTexture(string pattern)
        {
            if (TextureCache.TryGetValue(pattern, out Texture2D cached) && cached != null)
            {
                return cached;
            }

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = $"Tex_{pattern}";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color col = new Color(0.95f, 0.95f, 0.95f, 1f);
                    float fine = Hash01(x, y, 7) - 0.5f;

                    switch (pattern)
                    {
                        case "wood":
                        {
                            float grain = Mathf.Sin((y + Mathf.Sin(x * 0.14f) * 3.2f) * 0.48f) * 0.055f;
                            int plankIdx = y / 32;
                            bool seam = (y % 32 == 0) || (x % 128 == (plankIdx * 47) % 128);
                            float plankVar = (Hash01(plankIdx, 3, 19) - 0.5f) * 0.08f;
                            float v = Mathf.Clamp01((seam ? 0.78f : 0.95f) + grain + plankVar + fine * 0.03f);
                            col = new Color(v, v * 0.98f, v * 0.95f, 1f);
                            break;
                        }
                        case "shingles":
                        {
                            int row = y / 16;
                            int ox = (x + (row % 2) * 16) % size;
                            int tileCol = ox / 32;
                            int lx = ox % 32;
                            int ly = y % 16;
                            bool shadowEdge = ly == 0 || lx == 0;
                            bool topLip = ly == 15;
                            float tileVar = (Hash01(tileCol, row, 41) - 0.5f) * 0.11f;
                            float v = Mathf.Clamp01((shadowEdge ? 0.72f : (topLip ? 1.03f : 0.94f)) + tileVar + fine * 0.035f);
                            col = new Color(v, v, v, 1f);
                            break;
                        }
                        case "stone":
                        {
                            // Staggered dressed ashlar courses with bevels, recessed mortar & mineral grain
                            int row = y / 16;
                            int rowY = y % 16;
                            int courseWidth = (row % 3 == 0) ? 32 : ((row % 3 == 1) ? 24 : 28);
                            int shift = (row * 13) % courseWidth;
                            int sx = (x + shift) % size;
                            int colIdx = sx / courseWidth;
                            int bx = sx % courseWidth;

                            bool mortar = rowY <= 1 || bx <= 1;
                            bool topBevel = !mortar && (rowY == 2 || bx == 2);
                            bool botShade = !mortar && (rowY == 15 || bx == courseWidth - 1);
                            float blockShift = (Hash01(colIdx, row, 101) - 0.5f) * 0.14f;
                            float mineral = (Hash01(x / 2, y / 2, 211) - 0.5f) * 0.05f + fine * 0.045f;

                            float v = mortar
                                ? 0.64f + fine * 0.04f
                                : 0.93f + blockShift + mineral + (topBevel ? 0.06f : 0f) - (botShade ? 0.06f : 0f);
                            v = Mathf.Clamp01(v);
                            col = new Color(v, v * 0.99f, v * 0.97f, 1f);
                            break;
                        }
                        case "rock":
                        {
                            // Natural fractured granite strata, crevices & mineral flecks
                            float strata = Mathf.Sin((x * 0.098f + y * 0.147f) + Mathf.Sin(x * 0.049f) * 1.6f) * 0.07f;
                            float blotch = (ValueNoise(x, y, 16, 307) - 0.5f) * 0.18f + (ValueNoise(x, y, 8, 313) - 0.5f) * 0.10f;
                            float creviceRaw = Mathf.Abs(Mathf.Sin((x * 0.0736f - y * 0.098f) + ValueNoise(x, y, 16, 401) * 2.1f));
                            float crevice = creviceRaw < 0.08f ? -0.18f : 0f;
                            float fleck = Hash01(x, y, 503) > 0.92f ? -0.10f : (Hash01(x, y, 509) > 0.94f ? 0.08f : 0f);
                            float v = Mathf.Clamp01(0.88f + strata + blotch + crevice + fleck + fine * 0.05f);
                            col = new Color(v, v * 0.99f, v * 0.97f, 1f);
                            break;
                        }
                        case "gravel":
                        {
                            float pebble = (ValueNoise(x, y, 4, 601) - 0.5f) * 0.22f + (ValueNoise(x, y, 8, 607) - 0.5f) * 0.12f;
                            float v = Mathf.Clamp01(0.84f + pebble + fine * 0.10f);
                            col = new Color(v, v * 0.98f, v * 0.95f, 1f);
                            break;
                        }
                        case "road_cobble":
                        {
                            // U spans road cross-section [0..1]: feathered verge -> curbstones -> laid cobble crown
                            float u = x / (float)size;
                            float centerDist = Mathf.Abs(u - 0.5f) * 2f; // 0 center, 1 outer verge edge
                            float wobble = (ValueNoise(x, y, 8, 701) - 0.5f) * 0.04f;
                            float edgeU = centerDist + wobble;

                            if (edgeU > 0.74f)
                            {
                                // Grassy earth shoulder blending smoothly toward meadow
                                float shoulder = 0.78f + (ValueNoise(x, y, 8, 719) - 0.5f) * 0.12f + fine * 0.05f;
                                float blend = Mathf.Clamp01((edgeU - 0.74f) / 0.26f);
                                col = Color.Lerp(
                                    new Color(shoulder * 0.88f, shoulder * 0.86f, shoulder * 0.76f, 1f),
                                    new Color(0.68f, 0.76f, 0.48f, 1f),
                                    blend * 0.85f);
                            }
                            else if (edgeU > 0.62f)
                            {
                                // Dressed curbstone border
                                int cy = y / 16;
                                bool joint = (y % 16 <= 1);
                                float cv = (joint ? 0.62f : 0.94f) + (Hash01(cy, 9, 733) - 0.5f) * 0.10f + fine * 0.04f;
                                col = new Color(cv, cv * 0.98f, cv * 0.94f, 1f);
                            }
                            else
                            {
                                // Staggered rounded/rectangular cobblestone setts + worn carriage center
                                int cRow = y / 12;
                                int cx = (x + (cRow % 2) * 6) % size;
                                int cCol = cx / 12;
                                int lx = cx % 12;
                                int ly = y % 12;
                                float dx = (lx - 5.5f) / 5.5f;
                                float dy = (ly - 5.5f) / 5.5f;
                                bool joint = (dx * dx * 0.85f + dy * dy * 0.85f) > 0.84f || lx == 0 || ly == 0;
                                float stoneShift = (Hash01(cCol, cRow, 751) - 0.5f) * 0.16f;
                                float wear = Mathf.Exp(-Mathf.Pow((u - 0.34f) * 9f, 2f)) + Mathf.Exp(-Mathf.Pow((u - 0.66f) * 9f, 2f));
                                float v = joint
                                    ? 0.58f + fine * 0.04f
                                    : 0.90f + stoneShift + wear * 0.08f + fine * 0.04f;
                                v = Mathf.Clamp01(v);
                                col = new Color(v, v * 0.98f, v * 0.94f, 1f);
                            }
                            break;
                        }
                        case "road_dirt":
                        {
                            // Country wagon trail: soft green verges + twin compacted wheel ruts + warm earth crown
                            float u = x / (float)size;
                            float centerDist = Mathf.Abs(u - 0.5f) * 2f;
                            float wobble = (ValueNoise(x, y, 8, 809) - 0.5f) * 0.06f;
                            float edgeU = centerDist + wobble;
                            float grit = (ValueNoise(x, y, 4, 823) - 0.5f) * 0.10f + (ValueNoise(x, y, 16, 829) - 0.5f) * 0.08f;

                            if (edgeU > 0.72f)
                            {
                                float blend = Mathf.Clamp01((edgeU - 0.72f) / 0.28f);
                                float v = 0.84f + grit + fine * 0.05f;
                                col = Color.Lerp(
                                    new Color(v, v * 0.92f, v * 0.80f, 1f),
                                    new Color(0.66f, 0.76f, 0.46f, 1f),
                                    blend * 0.88f);
                            }
                            else
                            {
                                float rut = Mathf.Exp(-Mathf.Pow((u - 0.32f) * 11f, 2f)) + Mathf.Exp(-Mathf.Pow((u - 0.68f) * 11f, 2f));
                                float pebble = Hash01(x / 2, y / 2, 853) > 0.93f ? 0.08f : 0f;
                                float v = Mathf.Clamp01(0.95f - rut * 0.14f + grit + pebble + fine * 0.05f);
                                col = new Color(v, v * 0.94f, v * 0.84f, 1f);
                            }
                            break;
                        }
                        case "grass":
                        {
                            float basePatch = (ValueNoise(x, y, 16, 907) - 0.5f) * 0.16f + (ValueNoise(x, y, 8, 911) - 0.5f) * 0.10f;
                            float tuft = (ValueNoise(x, y, 4, 919) - 0.5f) * 0.08f;
                            float blade = Mathf.Sin(x * 0.34f + ValueNoise(x, y, 8, 929) * 2.8f) * 0.03f;
                            float clover = Hash01(x, y, 937) > 0.94f ? 0.08f : 0f;
                            float earth = Hash01(x / 2, y / 2, 941) < 0.08f ? -0.07f : 0f;
                            float v = Mathf.Clamp01(0.93f + basePatch + tuft + blade + clover + earth + fine * 0.05f);
                            col = new Color(v * 0.96f, v * 1.02f, v * 0.90f, 1f);
                            break;
                        }
                        case "grass_blade":
                        {
                            float vNorm = y / (float)(size - 1);
                            float rootShade = Mathf.Lerp(0.62f, 1.08f, Mathf.Pow(vNorm, 0.72f));
                            float fiber = Mathf.Sin(x * 0.55f) * 0.03f + fine * 0.03f;
                            float v = Mathf.Clamp01(rootShade + fiber);
                            col = new Color(v * 0.95f, v * 1.02f, v * 0.88f, 1f);
                            break;
                        }
                        case "plowed_soil":
                        {
                            float furrow = Mathf.Sin(x * 0.3927f + ValueNoise(x, y, 16, 1709) * 1.8f);
                            float ridge = furrow > 0f ? 0.10f : -0.14f;
                            float loam = (ValueNoise(x, y, 8, 1721) - 0.5f) * 0.16f + (ValueNoise(x, y, 4, 1733) - 0.5f) * 0.10f;
                            float clod = Hash01(x / 2, y / 2, 1741) > 0.90f ? -0.10f : 0f;
                            float v = Mathf.Clamp01(0.84f + ridge + loam + clod + fine * 0.05f);
                            col = new Color(v, v * 0.88f, v * 0.76f, 1f);
                            break;
                        }
                        case "cloth":
                        {
                            bool weave = ((x / 4 + y / 4) % 2) == 0;
                            float v = (weave ? 0.99f : 0.92f) + fine * 0.025f;
                            col = new Color(v, v, v, 1f);
                            break;
                        }
                        case "stripe":
                        {
                            float v = ((x / 16) % 2 == 0) ? 1.0f : 0.76f;
                            col = new Color(v, v, v, 1f);
                            break;
                        }
                        case "bark":
                        {
                            float furrow = Mathf.Sin(x * 0.38f + ValueNoise(x, y, 16, 1009) * 3.8f);
                            float ridge = furrow > 0.1f ? 0.08f : -0.18f;
                            float knot = ValueNoise(x, y, 8, 1013) - 0.5f;
                            float v = Mathf.Clamp01(0.86f + ridge + knot * 0.14f + fine * 0.06f);
                            col = new Color(v, v * 0.94f, v * 0.88f, 1f);
                            break;
                        }
                        case "foliage":
                        {
                            float cluster = (ValueNoise(x, y, 16, 1103) - 0.5f) * 0.24f + (ValueNoise(x, y, 8, 1109) - 0.5f) * 0.16f;
                            float leaf = (ValueNoise(x, y, 4, 1117) - 0.5f) * 0.18f;
                            float stipple = Hash01(x, y, 1123) > 0.86f ? 0.09f : (Hash01(x, y, 1129) > 0.88f ? -0.10f : 0f);
                            float v = Mathf.Clamp01(0.92f + cluster + leaf + stipple + fine * 0.05f);
                            col = new Color(v * 0.97f, v * 1.03f, v * 0.92f, 1f);
                            break;
                        }
                        case "needles":
                        {
                            float diag1 = Mathf.Sin((x * 0.42f + y * 0.26f) + ValueNoise(x, y, 8, 1201) * 2.2f);
                            float diag2 = Mathf.Sin((x * -0.36f + y * 0.30f) + ValueNoise(x, y, 8, 1213) * 2.0f);
                            float spray = (diag1 + diag2) * 0.08f;
                            float pocket = (ValueNoise(x, y, 16, 1217) - 0.5f) * 0.20f;
                            float v = Mathf.Clamp01(0.90f + spray + pocket + fine * 0.07f);
                            col = new Color(v * 0.94f, v * 1.02f, v * 0.96f, 1f);
                            break;
                        }
                        case "riverbed":
                        {
                            float u = x / (float)size;
                            float edgeDist = Mathf.Abs(u - 0.5f) * 2f; // 0 center channel, 1 outer bank
                            float pebbles = (ValueNoise(x, y, 4, 1301) - 0.5f) * 0.20f + (ValueNoise(x, y, 8, 1307) - 0.5f) * 0.14f;
                            float noiseU = edgeDist + (ValueNoise(x, y, 8, 1319) - 0.5f) * 0.08f;
                            if (noiseU > 0.56f)
                            {
                                // Wet golden pebble shore sloping up into sandy meadow bank
                                float shoreT = Mathf.Clamp01((noiseU - 0.56f) / 0.44f);
                                Color sand = new Color(0.84f, 0.74f, 0.54f, 1f);
                                Color wetSand = new Color(0.56f, 0.50f, 0.38f, 1f);
                                Color baseShore = Color.Lerp(wetSand, sand, shoreT);
                                float shade = 0.94f + pebbles + fine * 0.05f;
                                col = new Color(Mathf.Clamp01(baseShore.r * shade), Mathf.Clamp01(baseShore.g * shade), Mathf.Clamp01(baseShore.b * shade), 1f);
                            }
                            else
                            {
                                // Deep teal-slate stony river channel with submerged cobbles
                                float depthT = Mathf.Clamp01(noiseU / 0.56f);
                                Color center = new Color(0.18f, 0.35f, 0.34f, 1f);
                                Color shallows = new Color(0.38f, 0.46f, 0.40f, 1f);
                                Color ch = Color.Lerp(center, shallows, depthT);
                                float cobble = 0.92f + pebbles + fine * 0.06f;
                                col = new Color(Mathf.Clamp01(ch.r * cobble), Mathf.Clamp01(ch.g * cobble), Mathf.Clamp01(ch.b * cobble), 1f);
                            }
                            break;
                        }
                        case "river_surface":
                        {
                            float u = x / (float)size;
                            float centerDist = Mathf.Abs(u - 0.5f) * 2f;
                            float flow = Mathf.Sin(x * 0.22f + y * 0.147f + ValueNoise(x, y, 16, 1409) * 3.0f);
                            float caust = Mathf.Pow(Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(x * 0.196f - y * 0.196f + ValueNoise(x, y, 16, 1423) * 3.2f)), 3f);
                            float edgeWobble = centerDist + (ValueNoise(x, y, 8, 1427) - 0.5f) * 0.12f;
                            float bankFoam = Mathf.Clamp01((edgeWobble - 0.72f) / 0.20f);
                            float shimmer = caust * 0.22f + Mathf.Max(0f, flow) * 0.10f;
                            float alpha = Mathf.Lerp(0.76f, 0.94f, bankFoam * 0.8f);
                            if (edgeWobble > 0.95f) alpha *= Mathf.Clamp01((1.04f - edgeWobble) / 0.09f);
                            col = new Color(
                                Mathf.Clamp01(0.84f + shimmer * 0.3f + bankFoam * 0.25f),
                                Mathf.Clamp01(0.95f + shimmer * 0.2f + bankFoam * 0.15f),
                                Mathf.Clamp01(1.00f),
                                Mathf.Clamp01(alpha));
                            break;
                        }
                        case "water_surface":
                        {
                            // Seamless caustic wave network for translucent ocean & river shimmer
                            float w1 = Mathf.Sin((x * 0.09817f + y * 0.14726f) + ValueNoise(x, y, 16, 1511) * 2.6f);
                            float w2 = Mathf.Sin((x * -0.14726f + y * 0.09817f) + ValueNoise(x, y, 16, 1523) * 2.6f);
                            float caustic = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(w1 + w2) * 0.55f), 2.5f);
                            float swell = (ValueNoise(x, y, 16, 1531) - 0.5f) * 0.14f;
                            float glint = caustic * 0.34f + swell;
                            col = new Color(
                                Mathf.Clamp01(0.82f + glint * 0.45f),
                                Mathf.Clamp01(0.94f + glint * 0.35f),
                                Mathf.Clamp01(1.00f),
                                Mathf.Clamp01(0.78f + caustic * 0.20f));
                            break;
                        }
                        case "water_foam":
                        {
                            // Frothy lacy seafoam strip with alpha fade at edges (u in [0..1])
                            float u = x / (float)size;
                            float centerDist = Mathf.Abs(u - 0.5f) * 2f;
                            float lace = ValueNoise(x, y, 8, 1601) * 0.55f + ValueNoise(x, y, 4, 1607) * 0.45f;
                            float ring = Mathf.Clamp01(1f - Mathf.Pow(centerDist, 1.4f));
                            float alpha = Mathf.Clamp01((ring * 1.15f + (lace - 0.45f) * 0.85f) * ring);
                            col = new Color(0.97f, 0.99f, 1.0f, alpha);
                            break;
                        }
                    }
                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            TextureCache[pattern] = tex;
            return tex;
        }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                int wx = x & 127;
                int wy = y & 127;
                uint h = (uint)(wx * 374761393 + wy * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFu) / 65535f;
            }
        }

        private static float ValueNoise(int x, int y, int cellSize, int seed)
        {
            int gx = x / cellSize;
            int gy = y / cellSize;
            int cells = 128 / cellSize;
            int gx1 = (gx + 1) % cells;
            int gy1 = (gy + 1) % cells;
            float tx = (x % cellSize) / (float)cellSize;
            float ty = (y % cellSize) / (float)cellSize;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            float c00 = Hash01(gx, gy, seed);
            float c10 = Hash01(gx1, gy, seed);
            float c01 = Hash01(gx, gy1, seed);
            float c11 = Hash01(gx1, gy1, seed);
            return Mathf.Lerp(Mathf.Lerp(c00, c10, tx), Mathf.Lerp(c01, c11, tx), ty);
        }
    }
}
