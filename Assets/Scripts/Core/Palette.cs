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
        public static readonly Color MeadowGrass = Hex("#7CB342");
        public static readonly Color MeadowAlt = Hex("#6BA037");
        public static readonly Color MeadowHighlight = Hex("#94C954");
        public static readonly Color HighlandGrass = Hex("#809E56");
        public static readonly Color LimestoneSlab = Hex("#C9C7BE");
        public static readonly Color AutumnGold = Hex("#E5A93B");
        public static readonly Color BushGreen = Hex("#4B8B32");
        public static readonly Color DirtTrail = Hex("#D8B886");
        public static readonly Color ClayPath = Hex("#CFA974");
        public static readonly Color SandCoast = Hex("#EED9A4");
        public static readonly Color WaterShallow = Hex("#4FC3F7");
        public static readonly Color WaterDeep = Hex("#1E88E5");
        public static readonly Color RiverTurquoise = Hex("#38B6DF");
        public static readonly Color WaterFoam = Hex("#E1F5FE");
        public static readonly Color MushroomRed = Hex("#E24B42");
        public static readonly Color FlowerLavender = Hex("#B388FF");
        public static readonly Color LighthouseCream = Hex("#FFF4DF");
        public static readonly Color SailWhite = Hex("#FFFDF7");
        public static readonly Color RubbleGrey = Hex("#8B9099");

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
        public static readonly Color DeerTan = Hex("#C88E56");
        public static readonly Color DeerBelly = Hex("#F2DFC4");
        public static readonly Color AntlerIvory = Hex("#E8D5B7");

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
            Color? emission = null)
        {
            string cacheKey = $"lit:{key}:{ColorUtility.ToHtmlStringRGBA(color)}:{smoothness:F2}:{metallic:F2}:{pattern ?? "none"}:{(emission.HasValue ? ColorUtility.ToHtmlStringRGBA(emission.Value) : "noem")}";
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

        public static Material GetTransparent(string key, Color color)
        {
            string cacheKey = $"trans:{key}:{ColorUtility.ToHtmlStringRGBA(color)}";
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
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.35f);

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

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = $"Tex_{pattern}";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float v = 0.94f;
                    switch (pattern)
                    {
                        case "wood":
                            float grain = Mathf.Sin((y + Mathf.Sin(x * 0.25f) * 2.2f) * 0.6f) * 0.06f;
                            float plank = (y % 16 == 0) ? -0.10f : 0f;
                            v = 0.95f + grain + plank;
                            break;
                        case "shingles":
                            int row = y / 12;
                            int offsetX = (row % 2) * 8;
                            bool edge = (y % 12 == 0) || ((x + offsetX) % 16 == 0);
                            float tileVar = (((row * 7 + (x + offsetX) / 16 * 13) % 5) - 2) * 0.025f;
                            v = (edge ? 0.84f : 0.97f) + tileVar;
                            break;
                        case "stone":
                            int sRow = y / 16;
                            int sx = x + (sRow % 2) * 10;
                            bool mortar = (y % 16 <= 1) || (sx % 20 <= 1);
                            float blockVar = (((sRow * 11 + sx / 20 * 17) % 7) - 3) * 0.02f;
                            v = (mortar ? 0.82f : 0.96f) + blockVar;
                            break;
                        case "grass":
                            float n1 = Mathf.Sin(x * 0.35f) * Mathf.Cos(y * 0.35f) * 0.05f;
                            float n2 = Mathf.Sin((x + y) * 0.7f) * 0.03f;
                            v = 0.96f + n1 + n2;
                            break;
                        case "cloth":
                            bool weave = ((x / 4 + y / 4) % 2) == 0;
                            v = weave ? 1.0f : 0.91f;
                            break;
                        case "stripe":
                            v = ((x / 12) % 2 == 0) ? 1.0f : 0.78f;
                            break;
                    }
                    pixels[y * size + x] = new Color(v, v, v, 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            TextureCache[pattern] = tex;
            return tex;
        }
    }
}
