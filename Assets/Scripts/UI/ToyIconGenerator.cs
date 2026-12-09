using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.UI
{
    /// <summary>
    /// Procedural 64x64 painted-toy sprites for HUD resources, houses, and rounded UI panels.
    /// </summary>
    public static class ToyIconGenerator
    {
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

        public static Sprite CreateResourceIcon(ResourceType type)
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

        public static Sprite CreateFenceIcon()
        {
            const int s = 64;
            Texture2D tex = NewCanvas(s);
            // Crossrails + 4 wooden palisade stakes + central archway bar
            DrawRect(tex, 6, 20, 52, 6, Palette.TimberLight);
            DrawRect(tex, 6, 36, 52, 6, Palette.TimberLight);
            DrawRect(tex, 10, 12, 8, 36, Palette.TimberDark);
            DrawRect(tex, 22, 12, 8, 42, Palette.TimberDark);
            DrawRect(tex, 34, 12, 8, 42, Palette.TimberDark);
            DrawRect(tex, 46, 12, 8, 36, Palette.TimberDark);
            DrawRect(tex, 22, 46, 20, 6, Palette.AccentGold);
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

        private static Sprite ToSprite(Texture2D tex) =>
            Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
}
