using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.UI
{
    /// <summary>
    /// Procedural 64x64 painted-toy sprites for HUD resources, houses, and rounded UI panels.
    /// </summary>
    public static class ToyIconGenerator
    {
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> CachedResourceSprites = new System.Collections.Generic.Dictionary<string, Sprite>();

        public static Sprite LoadSpriteOrFallback(string resourceName, System.Func<Sprite> fallback)
        {
            if (CachedResourceSprites.TryGetValue(resourceName, out Sprite cached) && cached != null)
            {
                return cached;
            }
            Sprite loaded = Resources.Load<Sprite>($"UI/Icons/{resourceName}");
            if (loaded != null)
            {
                CachedResourceSprites[resourceName] = loaded;
                return loaded;
            }
            return fallback != null ? fallback() : null;
        }

        public static Sprite CreateTitleCrestSprite() => LoadSpriteOrFallback("title_crest", CreateArmyShieldIcon);

        public static Sprite CreateShadedGlassPanelSprite(
            int size,
            int radius,
            int shadowPad,
            Color topFill,
            Color bottomFill,
            Color borderCol,
            Color topSheen)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[size * size];

            int innerMin = shadowPad;
            int innerMax = size - 1 - shadowPad;
            float borderThick = 1.6f;

            for (int y = 0; y < size; y++)
            {
                float v = Mathf.Clamp01((float)(y - innerMin) / Mathf.Max(1, innerMax - innerMin));
                Color fillCol = Color.Lerp(bottomFill, topFill, v);

                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(innerMin + radius - x, x - (innerMax - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(innerMin + radius - y, y - (innerMax - radius)));
                    float distFromRect = Mathf.Sqrt(dx * dx + dy * dy) - radius;

                    // Offset shadow center slightly upward in UV space (downward on screen)
                    float sdx = Mathf.Max(0f, Mathf.Max(innerMin + radius - x, x - (innerMax - radius)));
                    float sdy = Mathf.Max(0f, Mathf.Max(innerMin + radius - (y + 2f), (y + 2f) - (innerMax - radius)));
                    float shadowDist = Mathf.Sqrt(sdx * sdx + sdy * sdy) - radius;

                    Color outCol = new Color(0f, 0f, 0f, 0f);

                    if (shadowDist > 0f && shadowDist < shadowPad)
                    {
                        float t = 1f - shadowDist / shadowPad;
                        outCol = new Color(0.02f, 0.04f, 0.07f, 0.52f * t * t);
                    }

                    float insideCov = Mathf.Clamp01(0.75f - distFromRect);
                    if (insideCov > 0.001f)
                    {
                        Color interior = fillCol;
                        // Subtle top inner glass specular sheen
                        if (distFromRect < -1.5f && v > 0.86f)
                        {
                            float sheenT = Mathf.InverseLerp(0.86f, 0.99f, v);
                            interior = Color.Lerp(interior, topSheen, sheenT * topSheen.a);
                        }

                        float borderCov = Mathf.Clamp01(1f - Mathf.Abs(distFromRect + 0.7f) / borderThick);
                        Color panelCol = Color.Lerp(interior, new Color(borderCol.r, borderCol.g, borderCol.b, Mathf.Max(interior.a, borderCol.a)), borderCov * borderCol.a);

                        float outA = insideCov * panelCol.a + outCol.a * (1f - insideCov * panelCol.a);
                        if (outA > 0.001f)
                        {
                            float fgW = insideCov * panelCol.a;
                            float bgW = outCol.a * (1f - fgW);
                            outCol = new Color(
                                (panelCol.r * fgW + outCol.r * bgW) / outA,
                                (panelCol.g * fgW + outCol.g * bgW) / outA,
                                (panelCol.b * fgW + outCol.b * bgW) / outA,
                                outA);
                        }
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            int b = shadowPad + radius;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        public static Sprite CreateShadedGlassCircleSprite(
            int size,
            int shadowPad,
            Color topFill,
            Color bottomFill,
            Color borderCol)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[size * size];

            float center = (size - 1) * 0.5f;
            float r = center - shadowPad;
            float borderThick = 1.8f;

            for (int y = 0; y < size; y++)
            {
                float v = Mathf.Clamp01((float)(y - shadowPad) / Mathf.Max(1f, size - shadowPad * 2f));
                Color fillCol = Color.Lerp(bottomFill, topFill, v);

                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) - r;
                    float sd = Mathf.Sqrt((x - center) * (x - center) + (y + 2f - center) * (y + 2f - center)) - r;

                    Color outCol = new Color(0f, 0f, 0f, 0f);
                    if (sd > 0f && sd < shadowPad)
                    {
                        float t = 1f - sd / shadowPad;
                        outCol = new Color(0.02f, 0.04f, 0.07f, 0.55f * t * t);
                    }

                    float insideCov = Mathf.Clamp01(0.75f - d);
                    if (insideCov > 0.001f)
                    {
                        Color interior = fillCol;
                        if (d < -1.5f && v > 0.80f)
                        {
                            interior = Color.Lerp(interior, new Color(0.78f, 0.88f, 1f, 0.22f), Mathf.InverseLerp(0.80f, 1f, v) * 0.22f);
                        }
                        float borderCov = Mathf.Clamp01(1f - Mathf.Abs(d + 0.7f) / borderThick);
                        Color circCol = Color.Lerp(interior, new Color(borderCol.r, borderCol.g, borderCol.b, Mathf.Max(interior.a, borderCol.a)), borderCov * borderCol.a);
                        float outA = insideCov * circCol.a + outCol.a * (1f - insideCov * circCol.a);
                        if (outA > 0.001f)
                        {
                            float fgW = insideCov * circCol.a;
                            float bgW = outCol.a * (1f - fgW);
                            outCol = new Color(
                                (circCol.r * fgW + outCol.r * bgW) / outA,
                                (circCol.g * fgW + outCol.g * bgW) / outA,
                                (circCol.b * fgW + outCol.b * bgW) / outA,
                                outA);
                        }
                    }

                    px[y * size + x] = outCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return ToSprite(tex);
        }

        public static Sprite CreateTooltipCaretSprite(int w, int h, Color fillCol, Color borderCol)
        {
            Texture2D tex = NewCanvas(w);
            for (int y = 0; y < h; y++)
            {
                float t = (float)y / Mathf.Max(1, h - 1);
                float halfSpan = Mathf.Lerp(0.5f, w * 0.44f, t);
                float mid = (w - 1) * 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - mid);
                    if (dx <= halfSpan + 0.5f)
                    {
                        bool isEdge = (y < h - 1) && (dx >= halfSpan - 1.4f);
                        float cov = Mathf.Clamp01(halfSpan + 0.5f - dx);
                        Color c = isEdge ? borderCol : fillCol;
                        c.a *= cov;
                        tex.SetPixel(x, y + (w - h) / 2, c);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, (w - h) / 2f, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateRoundedRectSprite(int size = 64, int radius = 14)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(radius - x, x - (size - 1 - radius)));
                    float dy = Mathf.Max(0, Mathf.Max(radius - y, y - (size - 1 - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius + 0.5f - d);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        public static Sprite CreateRoundedOutlineSprite(int size = 64, int radius = 14, int thickness = 2)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x, x - (size - 1 - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y, y - (size - 1 - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float outerAlpha = Mathf.Clamp01(radius + 0.5f - d);
                    float innerAlpha = Mathf.Clamp01(d - (radius - thickness) + 0.5f);
                    float a = outerAlpha * innerAlpha;
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        public static Sprite CreateCircleSprite(int size = 64)
        {
            Texture2D tex = NewCanvas(size);
            float center = (size - 1) * 0.5f;
            float r = center - 1.5f;
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                    float a = Mathf.Clamp01(r + 0.75f - d);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return ToSprite(tex);
        }

        public static Sprite CreateCircleOutlineSprite(int size = 64, int thickness = 2)
        {
            Texture2D tex = NewCanvas(size);
            float center = (size - 1) * 0.5f;
            float outerR = center - 1f;
            float innerR = outerR - thickness;
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                    float outerA = Mathf.Clamp01(outerR + 0.6f - d);
                    float innerA = Mathf.Clamp01(d - innerR + 0.6f);
                    px[y * size + x] = new Color(1f, 1f, 1f, outerA * innerA);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return ToSprite(tex);
        }

        public static Sprite CreateResourceIcon(ResourceType type)
        {
            string resName = type == ResourceType.Wood ? "wood" : (type == ResourceType.Stone ? "stone" : "food");
            return LoadSpriteOrFallback(resName, () => CreateResourceIconProcedural(type));
        }

        private static Sprite CreateResourceIconProcedural(ResourceType type)
        {
            const int s = 64;
            Texture2D tex = NewCanvas(s);
            if (type == ResourceType.Wood)
            {
                DrawRect(tex, 12, 22, 36, 20, Palette.BarkBrown);
                DrawRect(tex, 14, 26, 32, 10, Palette.TimberLight);
                DrawCircle(tex, 48, 32, 10, Palette.TimberLight);
                DrawCircle(tex, 48, 32, 5, Palette.TimberDark);
            }
            else if (type == ResourceType.Stone)
            {
                DrawCircle(tex, 32, 28, 18, Palette.StoneDark);
                DrawCircle(tex, 30, 34, 15, Palette.StoneLight);
                DrawCircle(tex, 25, 38, 6, Palette.PlasterCream);
            }
            else
            {
                DrawCircle(tex, 34, 32, 16, Palette.MeatCoral);
                DrawCircle(tex, 18, 22, 7, Palette.AntlerIvory);
                DrawRect(tex, 18, 22, 10, 6, Palette.AntlerIvory);
                DrawCircle(tex, 38, 36, 6, Palette.WindowWarm);
            }
            tex.Apply();
            return ToSprite(tex);
        }

        public static Sprite CreateBuildingIcon(BuildingType type)
        {
            string resName = type switch
            {
                BuildingType.Woodcutter => "woodcutter",
                BuildingType.StoneQuarry => "quarry",
                BuildingType.HunterLodge => "hunter",
                BuildingType.Farm => "farm",
                BuildingType.FishermanHut => "fisher",
                BuildingType.Barracks => "barracks",
                BuildingType.DefenseTower => "tower",
                BuildingType.PathfinderLodge => "scout",
                BuildingType.MilitiaGarrison => "militia_garrison",
                _ => null
            };
            return !string.IsNullOrEmpty(resName)
                ? LoadSpriteOrFallback(resName, () => CreateBuildingIconProcedural(type))
                : CreateBuildingIconProcedural(type);
        }

        private static Sprite CreateBuildingIconProcedural(BuildingType type)
        {
            const int s = 64;
            Texture2D tex = NewCanvas(s);

            if (type == BuildingType.Woodcutter)
            {
                DrawRect(tex, 14, 12, 36, 22, Palette.TimberLight);
                DrawTriangleRoof(tex, 10, 34, 54, 54, Palette.RoofCedar);
                DrawRect(tex, 26, 12, 12, 14, Palette.TimberDark);
                DrawRect(tex, 48, 12, 6, 24, Palette.SteelBright);
            }
            else if (type == BuildingType.StoneQuarry)
            {
                DrawRect(tex, 12, 12, 28, 20, Palette.StoneLight);
                DrawTriangleRoof(tex, 10, 32, 42, 48, Palette.RoofSlate);
                DrawRect(tex, 44, 12, 6, 38, Palette.TimberDark);
                DrawRect(tex, 32, 46, 20, 5, Palette.TimberLight);
            }
            else if (type == BuildingType.HunterLodge)
            {
                DrawRect(tex, 14, 12, 34, 22, Palette.PlasterCream);
                DrawTriangleRoof(tex, 10, 34, 52, 54, Palette.FoliageDeep);
                DrawCircle(tex, 50, 22, 8, Palette.StrawGold);
                DrawCircle(tex, 50, 22, 4, Palette.TeamRed);
            }
            else if (type == BuildingType.Farm)
            {
                DrawRect(tex, 10, 12, 34, 22, Palette.PlasterCream);
                DrawTriangleRoof(tex, 8, 34, 46, 54, Palette.RoofThatch);
                DrawRect(tex, 22, 12, 10, 14, Palette.TimberLight);
                DrawRect(tex, 46, 12, 12, 16, Palette.WheatGold);
                DrawRect(tex, 46, 18, 12, 4, Palette.TimberDark);
            }
            else if (type == BuildingType.FishermanHut)
            {
                DrawRect(tex, 12, 12, 34, 20, Palette.TimberLight);
                DrawTriangleRoof(tex, 9, 32, 49, 52, Palette.RoofTealSlate);
                DrawRect(tex, 24, 12, 10, 14, Palette.TimberDark);
                DrawCircle(tex, 52, 24, 7, Palette.FishSilverBlue);
                DrawCircle(tex, 44, 24, 4, Palette.FishCoralFin);
            }
            else if (type == BuildingType.Barracks)
            {
                DrawRect(tex, 12, 12, 40, 24, Palette.StoneLight);
                DrawTriangleRoof(tex, 10, 36, 54, 52, Palette.TeamBlue);
                DrawRect(tex, 27, 12, 10, 16, Palette.TimberDark);
                DrawRect(tex, 46, 38, 4, 20, Palette.SteelBright);
            }
            else if (type == BuildingType.PathfinderLodge)
            {
                DrawRect(tex, 12, 12, 30, 22, Palette.TimberLight);
                DrawTriangleRoof(tex, 9, 34, 45, 52, Palette.RoofCedar);
                DrawRect(tex, 44, 12, 10, 34, Palette.TimberDark);
                DrawCircle(tex, 49, 48, 8, Palette.AccentGold);
                DrawCircle(tex, 49, 48, 4, Palette.WaterShallow);
            }
            else if (type == BuildingType.MilitiaGarrison)
            {
                DrawRect(tex, 14, 10, 36, 22, Palette.PlasterWarm);
                DrawTriangleRoof(tex, 11, 32, 53, 46, Palette.RoofTerracotta);
                DrawRect(tex, 24, 42, 16, 14, Palette.TimberDark);
                DrawCircle(tex, 32, 48, 5, Palette.AccentGold);
                DrawRect(tex, 27, 10, 10, 14, Palette.TimberDark);
            }
            else // DefenseTower
            {
                DrawRect(tex, 20, 10, 24, 30, Palette.StoneLight);
                DrawRect(tex, 16, 36, 32, 8, Palette.TimberDark);
                DrawTriangleRoof(tex, 14, 44, 50, 60, Palette.RoofTerracotta);
                DrawRect(tex, 28, 12, 8, 12, Palette.TeamBlue);
            }

            tex.Apply();
            return ToSprite(tex);
        }

        public static Sprite CreateFenceIcon() => LoadSpriteOrFallback("fence", CreateFenceIconProcedural);

        private static Sprite CreateFenceIconProcedural()
        {
            const int s = 64;
            Texture2D tex = NewCanvas(s);
            // Horizontal binding crossbar + 5 packed dark-bark round logs with lighter sharpened tips
            DrawRect(tex, 6, 26, 52, 6, Palette.OakBeamDark);
            int[] xs = { 8, 18, 28, 38, 48 };
            int[] hs = { 28, 32, 34, 31, 29 };
            for (int i = 0; i < xs.Length; i++)
            {
                int x = xs[i];
                int h = hs[i];
                DrawRect(tex, x, 10, 8, h, (i & 1) == 0 ? Palette.TimberDark : Palette.BarkDeep);
                DrawTriangleRoof(tex, x, 10 + h, x + 7, 10 + h + 10, Palette.TimberLight);
            }
            DrawRect(tex, 6, 27, 52, 4, Palette.OakWeathered);
            tex.Apply();
            return ToSprite(tex);
        }

        public static Sprite CreateArmyShieldIcon() => LoadSpriteOrFallback("army_shield", CreateArmyShieldIconProcedural);

        private static Sprite CreateArmyShieldIconProcedural()
        {
            const int s = 64;
            Texture2D tex = NewCanvas(s);
            // Medieval heater shield: bright steel rim, heraldic blue body & pale silver chevron
            DrawRect(tex, 14, 24, 36, 28, Palette.SteelBright);
            for (int y = 8; y < 24; y++)
            {
                int halfW = Mathf.RoundToInt(Mathf.Lerp(2f, 18f, (y - 8f) / 16f));
                DrawRect(tex, 32 - halfW, y, halfW * 2, 1, Palette.SteelBright);
            }
            DrawRect(tex, 18, 26, 28, 22, Palette.HeraldicBlue);
            for (int y = 12; y < 26; y++)
            {
                int halfW = Mathf.RoundToInt(Mathf.Lerp(1f, 14f, (y - 12f) / 14f));
                DrawRect(tex, 32 - halfW, y, halfW * 2, 1, Palette.HeraldicBlue);
            }
            DrawRect(tex, 29, 16, 6, 30, Palette.PlasterCream);
            DrawRect(tex, 21, 33, 22, 5, Palette.PlasterCream);
            tex.Apply();
            return ToSprite(tex);
        }

        public static Sprite CreateFolkIcon() => LoadSpriteOrFallback("folk", CreateFolkIconProcedural);

        private static Sprite CreateFolkIconProcedural()
        {
            const int s = 64;
            Texture2D tex = NewCanvas(s);
            // Stylized villager head & shoulders
            DrawCircle(tex, 32, 44, 10, Palette.SkinWarm);
            DrawCircle(tex, 32, 47, 10, Palette.HeraldicBlueLight);
            DrawCircle(tex, 32, 43, 8, Palette.SkinWarm);
            DrawCircle(tex, 32, 18, 16, Palette.HeraldicBlue);
            DrawRect(tex, 14, 10, 36, 14, Palette.HeraldicBlue);
            DrawRect(tex, 26, 24, 12, 6, Palette.LinenUnbleached);
            tex.Apply();
            return ToSprite(tex);
        }

        public static Sprite CreateDemolishAxeIcon() => LoadSpriteOrFallback("demolish_axe", CreateDemolishAxeIconProcedural);

        private static Sprite CreateDemolishAxeIconProcedural()
        {
            const int s = 64;
            Texture2D tex = NewCanvas(s);
            // Diagonal wooden handle + crisp crimson axe head
            for (int i = 0; i < 38; i++)
            {
                DrawCircle(tex, 14 + i, 12 + i, 3, Palette.TimberLight);
            }
            DrawRect(tex, 34, 34, 18, 14, Palette.TeamRed);
            DrawCircle(tex, 49, 41, 8, Palette.TeamRedLight);
            DrawCircle(tex, 44, 41, 5, Palette.TeamRed);
            DrawCircle(tex, 45, 45, 4, Palette.SteelBright);
            tex.Apply();
            return ToSprite(tex);
        }

        public static Sprite CreatePauseIcon()
        {
            const int s = 64;
            Texture2D tex = NewCanvas(s);
            DrawRect(tex, 19, 14, 9, 36, Color.white);
            DrawRect(tex, 36, 14, 9, 36, Color.white);
            tex.Apply();
            return ToSprite(tex);
        }

        public static Sprite CreateFullscreenIcon()
        {
            const int s = 64;
            Texture2D tex = NewCanvas(s);
            const int t = 5;
            const int arm = 14;
            // Top-left bracket
            DrawRect(tex, 12, 64 - 12 - t, arm, t, Color.white);
            DrawRect(tex, 12, 64 - 12 - arm, t, arm, Color.white);
            // Top-right bracket
            DrawRect(tex, 64 - 12 - arm, 64 - 12 - t, arm, t, Color.white);
            DrawRect(tex, 64 - 12 - t, 64 - 12 - arm, t, arm, Color.white);
            // Bottom-left bracket
            DrawRect(tex, 12, 12, arm, t, Color.white);
            DrawRect(tex, 12, 12, t, arm, Color.white);
            // Bottom-right bracket
            DrawRect(tex, 64 - 12 - arm, 12, arm, t, Color.white);
            DrawRect(tex, 64 - 12 - t, 12, t, arm, Color.white);
            tex.Apply();
            return ToSprite(tex);
        }

        private static Texture2D NewCanvas(int s)
        {
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color[] arr = new Color[s * s];
            for (int i = 0; i < arr.Length; i++) arr[i] = clear;
            tex.SetPixels(arr);
            return tex;
        }

        private static void DrawRect(Texture2D tex, int x0, int y0, int w, int h, Color c)
        {
            for (int y = y0; y < y0 + h; y++)
            {
                for (int x = x0; x < x0 + w; x++)
                {
                    if (x >= 0 && x < tex.width && y >= 0 && y < tex.height)
                        tex.SetPixel(x, y, c);
                }
            }
        }

        private static void DrawCircle(Texture2D tex, int cx, int cy, int r, Color c)
        {
            for (int y = cy - r; y <= cy + r; y++)
            {
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || x >= tex.width || y < 0 || y >= tex.height) continue;
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r)
                        tex.SetPixel(x, y, c);
                }
            }
        }

        private static void DrawTriangleRoof(Texture2D tex, int xMin, int yBase, int xMax, int yPeak, Color c)
        {
            int mid = (xMin + xMax) / 2;
            for (int y = yBase; y <= yPeak; y++)
            {
                float t = (float)(y - yBase) / Mathf.Max(1, yPeak - yBase);
                int left = Mathf.RoundToInt(Mathf.Lerp(xMin, mid, t));
                int right = Mathf.RoundToInt(Mathf.Lerp(xMax, mid, t));
                for (int x = left; x <= right; x++)
                {
                    if (x >= 0 && x < tex.width && y >= 0 && y < tex.height)
                        tex.SetPixel(x, y, c);
                }
            }
        }

        private static Texture2D _attackCursorTex;

        /// <summary>
        /// Returns a cached 32x32 crossed-swords cursor texture (CPU-readable RGBA32, hotspot at top-left blade tip (4,4)).
        /// </summary>
        public static Texture2D GetAttackCursorTexture()
        {
            if (_attackCursorTex != null) return _attackCursorTex;

            const int s = 32;
            Texture2D work = NewCanvas(s);

            Color outline = new Color(0.10f, 0.08f, 0.07f, 1f);
            Color steelBright = new Color(0.97f, 0.98f, 1.00f, 1f);
            Color steelEdge = new Color(0.60f, 0.67f, 0.75f, 1f);
            Color gold = new Color(0.96f, 0.77f, 0.25f, 1f);
            Color crimson = new Color(0.86f, 0.19f, 0.19f, 1f);

            // Secondary blade: top-right (27,27) down-left to pommel (5,5)
            DrawSwordStroke(work, 27, 27, 9, 9, steelEdge, steelBright, 1.45f);
            DrawLineSegment(work, 10, 10, 5, 5, crimson, 1.35f);
            DrawLineSegment(work, 7, 13, 13, 7, gold, 1.35f); // crossguard
            DrawCircleExact(work, 5, 5, 1.6f, gold); // pommel

            // Primary blade (overlaps in front): top-left tip (3,28) down-right to pommel (26,5)
            DrawSwordStroke(work, 3, 28, 22, 9, steelEdge, steelBright, 1.55f);
            DrawLineSegment(work, 22, 9, 27, 4, crimson, 1.35f);
            DrawLineSegment(work, 18, 5, 25, 12, gold, 1.35f); // crossguard
            DrawCircleExact(work, 27, 4, 1.6f, gold); // pommel

            // Warm clash sparkle at blade intersection
            DrawCircleExact(work, 15.5f, 15.5f, 1.3f, gold);

            ApplyDarkCursorOutline(work, outline);
            work.name = "AttackCursor_CrossedSwords";
            work.wrapMode = TextureWrapMode.Clamp;
            work.Apply(false, false);
            _attackCursorTex = work;
            return _attackCursorTex;
        }

        private static Texture2D _rallyCursorTex;

        /// <summary>
        /// Returns a cached 32x32 golden banner rally-point cursor texture (CPU-readable RGBA32,
        /// hotspot at the planted flagpole ring base (10, 25)).
        /// </summary>
        public static Texture2D GetRallyCursorTexture()
        {
            if (_rallyCursorTex != null) return _rallyCursorTex;

            const int s = 32;
            Texture2D work = NewCanvas(s);

            Color outline = new Color(0.10f, 0.08f, 0.07f, 1f);
            Color poleWood = new Color(0.56f, 0.34f, 0.16f, 1f);
            Color gold = new Color(0.98f, 0.80f, 0.24f, 1f);
            Color goldBright = new Color(1.00f, 0.93f, 0.54f, 1f);
            Color royalBlue = new Color(0.22f, 0.54f, 0.96f, 1f);
            Color royalBlueDeep = new Color(0.13f, 0.36f, 0.74f, 1f);

            // Rally gathering ellipse ring centered at (10, 6)
            for (int y = 2; y <= 10; y++)
            {
                for (int x = 2; x <= 18; x++)
                {
                    float dx = (x - 10f) / 6.5f;
                    float dy = (y - 6f) / 2.6f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d >= 0.62f && d <= 1.15f)
                    {
                        work.SetPixel(x, y, d < 0.88f ? goldBright : gold);
                    }
                }
            }

            // Waving swallowtail rally pennant attached to flagpole (x: 11..27, y: 15..26)
            for (int x = 11; x <= 27; x++)
            {
                float u = (x - 11f) / 16f;
                float wave = Mathf.Sin(u * Mathf.PI * 1.4f) * 1.3f;
                float yMin = 15.5f + wave + u * 1.2f;
                float yMax = 26.0f + wave - u * 0.9f;
                float notch = x >= 23 ? (x - 23f) * 0.95f : 0f;
                float mid = (yMin + yMax) * 0.5f;

                for (int y = Mathf.FloorToInt(yMin); y <= Mathf.CeilToInt(yMax); y++)
                {
                    if (y < yMin || y > yMax) continue;
                    if (notch > 0f && Mathf.Abs(y - mid) < notch) continue;

                    bool isBorder = (y - yMin) < 1.35f || (yMax - y) < 1.35f;
                    Color col = isBorder
                        ? gold
                        : (y >= mid ? royalBlue : royalBlueDeep);
                    work.SetPixel(x, y, col);
                }
            }

            // Flagpole & finial orb
            DrawLineSegment(work, 10f, 6f, 10f, 26.5f, poleWood, 1.15f);
            DrawCircleExact(work, 10f, 27.5f, 1.75f, goldBright);
            DrawCircleExact(work, 10f, 6f, 1.35f, goldBright);

            ApplyDarkCursorOutline(work, outline);
            work.name = "RallyCursor_WatchtowerBanner";
            work.wrapMode = TextureWrapMode.Clamp;
            work.Apply(false, false);
            _rallyCursorTex = work;
            return _rallyCursorTex;
        }

        private static void ApplyDarkCursorOutline(Texture2D work, Color outline)
        {
            int s = work.width;
            Color[] src = work.GetPixels();
            Color[] dst = new Color[src.Length];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int idx = y * s + x;
                    if (src[idx].a > 0.1f)
                    {
                        dst[idx] = src[idx];
                        continue;
                    }

                    bool hasNeighbor = false;
                    for (int dy = -1; dy <= 1 && !hasNeighbor; dy++)
                    {
                        int ny = y + dy;
                        if (ny < 0 || ny >= s) continue;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx;
                            if (nx < 0 || nx >= s) continue;
                            if (src[ny * s + nx].a > 0.5f)
                            {
                                hasNeighbor = true;
                                break;
                            }
                        }
                    }
                    dst[idx] = hasNeighbor ? outline : new Color(0f, 0f, 0f, 0f);
                }
            }

            work.SetPixels(dst);
        }

        private static void DrawSwordStroke(Texture2D tex, float x0, float y0, float x1, float y1, Color edgeCol, Color coreCol, float radius)
        {
            DrawLineSegment(tex, x0, y0, x1, y1, edgeCol, radius);
            DrawLineSegment(tex, x0, y0, x1, y1, coreCol, Mathf.Max(0.65f, radius * 0.55f));
        }

        private static void DrawLineSegment(Texture2D tex, float x0, float y0, float x1, float y1, Color c, float radius)
        {
            Vector2 a = new Vector2(x0, y0);
            Vector2 b = new Vector2(x1, y1);
            Vector2 ab = b - a;
            float lenSq = Mathf.Max(0.0001f, ab.sqrMagnitude);
            float rSq = radius * radius;
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - radius - 1f));
            int maxX = Mathf.Min(tex.width - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + radius + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - radius - 1f));
            int maxY = Mathf.Min(tex.height - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + radius + 1f));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float t = Mathf.Clamp01(Vector2.Dot(new Vector2(x, y) - a, ab) / lenSq);
                    Vector2 proj = a + ab * t;
                    if ((new Vector2(x, y) - proj).sqrMagnitude <= rSq)
                    {
                        tex.SetPixel(x, y, c);
                    }
                }
            }
        }

        private static void DrawCircleExact(Texture2D tex, float cx, float cy, float radius, Color c)
        {
            float rSq = radius * radius;
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 1f));
            int maxX = Mathf.Min(tex.width - 1, Mathf.CeilToInt(cx + radius + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 1f));
            int maxY = Mathf.Min(tex.height - 1, Mathf.CeilToInt(cy + radius + 1f));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    if (dx * dx + dy * dy <= rSq)
                    {
                        tex.SetPixel(x, y, c);
                    }
                }
            }
        }

        private static Sprite ToSprite(Texture2D tex) =>
            Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
}
