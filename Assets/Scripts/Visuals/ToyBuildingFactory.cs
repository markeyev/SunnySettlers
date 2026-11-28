using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Visuals
{
    public class BuildingVisualRefs
    {
        public GameObject Root;
        public GameObject Stage0Blueprint;
        public GameObject Stage1Foundation;
        public GameObject Stage2Framing;
        public GameObject Stage3Complete;
        public GameObject AssaultFlagRoot;
        public Transform PennantPivot;
        public Transform CranePivot;
        public Transform TrainingDummyPivot;
        public ParticleSystem ChimneySmoke;
        public Renderer[] FactionBannerRenderers;
    }

    /// <summary>
    /// Builds handcrafted sunny wooden-toy 3D architectural models with 4 construction stages.
    /// Zero colliders are left on decorative child parts; only the BuildingInstance root holds a BoxCollider.
    /// </summary>
    public static class ToyBuildingFactory
    {
        public static BuildingVisualRefs Build(BuildingType type, Faction faction, Transform parent)
        {
            var refs = new BuildingVisualRefs();
            var root = new GameObject($"Visual_{type}_{faction}");
            root.transform.SetParent(parent, false);
            refs.Root = root;

            BuildingSpec spec = GameConfig.GetSpec(type);
            float r = spec.FootprintRadius;

            refs.Stage0Blueprint = CreateChild(root.transform, "Stage0_Blueprint");
            refs.Stage1Foundation = CreateChild(root.transform, "Stage1_Foundation");
            refs.Stage2Framing = CreateChild(root.transform, "Stage2_Framing");
            refs.Stage3Complete = CreateChild(root.transform, "Stage3_Complete");
            refs.AssaultFlagRoot = CreateChild(root.transform, "AssaultSite");

            Color teamColor = Palette.GetFactionColor(faction);
            Color teamLight = Palette.GetFactionColor(faction, true);

            BuildBlueprintStage(refs.Stage0Blueprint.transform, r, teamColor);
            BuildFoundationStage(refs.Stage1Foundation.transform, type, r);
            BuildFramingStage(refs.Stage2Framing.transform, type, r);

            switch (type)
            {
                case BuildingType.TownHall:
                    BuildTownHallComplete(refs, teamColor, teamLight);
                    break;
                case BuildingType.Woodcutter:
                    BuildWoodcutterComplete(refs, teamColor);
                    break;
                case BuildingType.StoneQuarry:
                    BuildStoneQuarryComplete(refs, teamColor);
                    break;
                case BuildingType.HunterLodge:
                    BuildHunterLodgeComplete(refs, teamColor);
                    break;
                case BuildingType.Barracks:
                    BuildBarracksComplete(refs, teamColor, teamLight);
                    break;
                case BuildingType.DefenseTower:
                    BuildDefenseTowerComplete(refs, teamColor, teamLight);
                    break;
            }

            if (type == BuildingType.DefenseTower)
            {
                BuildAssaultSite(refs.AssaultFlagRoot.transform, teamColor, teamLight);
            }

            return refs;
        }

        public static void SetVisibleStage(BuildingVisualRefs refs, BuildingState state, float progress)
        {
            if (refs == null) return;
            bool isAssault = state == BuildingState.AssaultContested;
            bool isComplete = state == BuildingState.Complete;

            refs.AssaultFlagRoot.SetActive(isAssault);
            refs.Stage0Blueprint.SetActive(!isAssault && state == BuildingState.Blueprint);
            refs.Stage1Foundation.SetActive(!isAssault && state == BuildingState.UnderConstruction && progress < 0.45f);
            refs.Stage2Framing.SetActive(!isAssault && state == BuildingState.UnderConstruction && progress >= 0.45f);
            refs.Stage3Complete.SetActive(!isAssault && isComplete);

            if (refs.ChimneySmoke != null)
            {
                if (isComplete && !refs.ChimneySmoke.isPlaying) refs.ChimneySmoke.Play();
                else if (!isComplete && refs.ChimneySmoke.isPlaying) refs.ChimneySmoke.Stop();
            }
        }

        private static void BuildBlueprintStage(Transform parent, float r, Color teamColor)
        {
            float d = r * 0.72f;
            Material ropeMat = Palette.GetUnlit("BlueprintRope", Palette.AccentGold);
            Material stakeMat = Palette.GetLit("StakeWood", Palette.TimberDark, 0.2f, 0f, "wood");
            Material padMat = Palette.GetTransparent("BlueprintPad", new Color(teamColor.r, teamColor.g, teamColor.b, 0.25f));

            AddPart(parent, PrimitiveType.Cube, "FloorGuide", Vector3.up * 0.03f, new Vector3(d * 2f, 0.04f, d * 2f), Vector3.zero, padMat);

            Vector3[] corners =
            {
                new Vector3(-d, 0f, -d),
                new Vector3(d, 0f, -d),
                new Vector3(d, 0f, d),
                new Vector3(-d, 0f, d)
            };

            for (int i = 0; i < 4; i++)
            {
                AddPart(parent, PrimitiveType.Cylinder, $"Stake_{i}", corners[i] + Vector3.up * 0.36f, new Vector3(0.11f, 0.38f, 0.11f), Vector3.zero, stakeMat);
                AddPart(parent, PrimitiveType.Sphere, $"StakeCap_{i}", corners[i] + Vector3.up * 0.76f, new Vector3(0.14f, 0.14f, 0.14f), Vector3.zero, ropeMat);
            }

            // Perimeter string beams
            AddPart(parent, PrimitiveType.Cube, "RopeN", new Vector3(0f, 0.56f, d), new Vector3(d * 2f, 0.05f, 0.05f), Vector3.zero, ropeMat);
            AddPart(parent, PrimitiveType.Cube, "RopeS", new Vector3(0f, 0.56f, -d), new Vector3(d * 2f, 0.05f, 0.05f), Vector3.zero, ropeMat);
            AddPart(parent, PrimitiveType.Cube, "RopeE", new Vector3(d, 0.56f, 0f), new Vector3(0.05f, 0.05f, d * 2f), Vector3.zero, ropeMat);
            AddPart(parent, PrimitiveType.Cube, "RopeW", new Vector3(-d, 0.56f, 0f), new Vector3(0.05f, 0.05f, d * 2f), Vector3.zero, ropeMat);
        }

        private static void BuildFoundationStage(Transform parent, BuildingType type, float r)
        {
            float w = r * 1.45f;
            float d = r * 1.35f;
            Material stoneMat = Palette.GetLit("StoneFoundation", Palette.StoneLight, 0.18f, 0f, "stone");
            Material stoneDark = Palette.GetLit("StoneTrim", Palette.StoneDark, 0.15f, 0f, "stone");
            Material plankMat = Palette.GetLit("PlankFloor", Palette.TimberLight, 0.25f, 0f, "wood");

            AddPart(parent, PrimitiveType.Cube, "StoneBase", new Vector3(0f, 0.22f, 0f), new Vector3(w, 0.44f, d), Vector3.zero, stoneMat);
            AddPart(parent, PrimitiveType.Cube, "StoneRim", new Vector3(0f, 0.08f, 0f), new Vector3(w + 0.16f, 0.16f, d + 0.16f), Vector3.zero, stoneDark);
            AddPart(parent, PrimitiveType.Cube, "DeckPlanks", new Vector3(0f, 0.46f, 0f), new Vector3(w - 0.16f, 0.08f, d - 0.16f), Vector3.zero, plankMat);

            // Stacked lumber & tools waiting on site
            AddPart(parent, PrimitiveType.Cylinder, "SpareLog1", new Vector3(-w * 0.25f, 0.62f, d * 0.22f), new Vector3(0.20f, 0.65f, 0.20f), new Vector3(0f, 12f, 90f), plankMat);
            AddPart(parent, PrimitiveType.Cylinder, "SpareLog2", new Vector3(-w * 0.25f, 0.62f, d * 0.36f), new Vector3(0.20f, 0.65f, 0.20f), new Vector3(0f, -6f, 90f), plankMat);
        }

        private static void BuildFramingStage(Transform parent, BuildingType type, float r)
        {
            float w = r * 1.35f;
            float d = r * 1.25f;
            float h = type == BuildingType.DefenseTower ? 3.8f : (type == BuildingType.TownHall ? 3.2f : 2.1f);

            Material stoneMat = Palette.GetLit("StoneFoundation", Palette.StoneLight, 0.18f, 0f, "stone");
            Material timberMat = Palette.GetLit("FrameTimber", Palette.TimberDark, 0.25f, 0f, "wood");
            Material plankMat = Palette.GetLit("PlankLight", Palette.TimberLight, 0.25f, 0f, "wood");

            AddPart(parent, PrimitiveType.Cube, "StoneBase", new Vector3(0f, 0.22f, 0f), new Vector3(w + 0.18f, 0.44f, d + 0.18f), Vector3.zero, stoneMat);
            AddPart(parent, PrimitiveType.Cube, "PartialWall", new Vector3(0f, 0.85f, 0f), new Vector3(w - 0.08f, 0.88f, d - 0.08f), Vector3.zero, plankMat);

            float cx = w * 0.46f;
            float cz = d * 0.46f;
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(parent, PrimitiveType.Cube, $"Post_{ix}_{iz}", new Vector3(ix * cx, 0.44f + h * 0.5f, iz * cz), new Vector3(0.22f, h, 0.22f), Vector3.zero, timberMat);
                }
            }

            // Top wall plates + rafters
            float topY = 0.44f + h;
            AddPart(parent, PrimitiveType.Cube, "TopPlateN", new Vector3(0f, topY, cz), new Vector3(w, 0.20f, 0.20f), Vector3.zero, timberMat);
            AddPart(parent, PrimitiveType.Cube, "TopPlateS", new Vector3(0f, topY, -cz), new Vector3(w, 0.20f, 0.20f), Vector3.zero, timberMat);
            AddPart(parent, PrimitiveType.Cube, "TopPlateE", new Vector3(cx, topY, 0f), new Vector3(0.20f, 0.20f, d), Vector3.zero, timberMat);
            AddPart(parent, PrimitiveType.Cube, "TopPlateW", new Vector3(-cx, topY, 0f), new Vector3(0.20f, 0.20f, d), Vector3.zero, timberMat);
            AddPart(parent, PrimitiveType.Cube, "RafterL", new Vector3(-w * 0.24f, topY + 0.55f, 0f), new Vector3(w * 0.65f, 0.14f, 0.18f), new Vector3(0f, 0f, 34f), timberMat);
            AddPart(parent, PrimitiveType.Cube, "RafterR", new Vector3(w * 0.24f, topY + 0.55f, 0f), new Vector3(w * 0.65f, 0.14f, 0.18f), new Vector3(0f, 0f, -34f), timberMat);
        }

        private static void BuildTownHallComplete(BuildingVisualRefs refs, Color teamColor, Color teamLight)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneMat = Palette.GetLit("StoneLight", Palette.StoneLight, 0.2f, 0f, "stone");
            Material stoneDark = Palette.GetLit("StoneDark", Palette.StoneDark, 0.2f, 0f, "stone");
            Material creamMat = Palette.GetLit("Plaster", Palette.PlasterCream, 0.18f, 0f, "cloth");
            Material timberMat = Palette.GetLit("TimberDark", Palette.TimberDark, 0.25f, 0f, "wood");
            Material timberLight = Palette.GetLit("TimberLight", Palette.TimberLight, 0.28f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofTerracotta", Palette.RoofTerracotta, 0.34f, 0f, "shingles");
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.65f, 0f, null, Palette.WindowWarm * 0.5f);
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.25f, 0f, "cloth");
            Material goldMat = Palette.GetLit("GoldTrim", Palette.AccentGold, 0.6f, 0.4f);

            // Two-tier stepped stone foundation + front porch steps
            AddPart(p, PrimitiveType.Cube, "PlinthLower", new Vector3(0f, 0.16f, 0f), new Vector3(5.8f, 0.32f, 4.9f), Vector3.zero, stoneDark);
            AddPart(p, PrimitiveType.Cube, "PlinthUpper", new Vector3(0f, 0.42f, 0f), new Vector3(5.3f, 0.24f, 4.4f), Vector3.zero, stoneMat);
            AddPart(p, PrimitiveType.Cube, "FrontStep1", new Vector3(0f, 0.12f, -2.55f), new Vector3(1.8f, 0.24f, 0.65f), Vector3.zero, stoneMat);
            AddPart(p, PrimitiveType.Cube, "FrontStep2", new Vector3(0f, 0.28f, -2.35f), new Vector3(1.5f, 0.28f, 0.45f), Vector3.zero, stoneLightMat());

            // Main Hall + Upper overhang story
            AddPart(p, PrimitiveType.Cube, "LowerWalls", new Vector3(0f, 1.40f, 0f), new Vector3(4.8f, 1.80f, 3.9f), Vector3.zero, creamMat);
            AddPart(p, PrimitiveType.Cube, "UpperWalls", new Vector3(0f, 2.85f, 0f), new Vector3(5.05f, 1.25f, 4.15f), Vector3.zero, creamMat);
            AddPart(p, PrimitiveType.Cube, "BeltBeam", new Vector3(0f, 2.26f, 0f), new Vector3(5.2f, 0.20f, 4.3f), Vector3.zero, timberMat);

            // Corner timber posts & Tudor braces
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cube, $"CornerPost_{ix}_{iz}", new Vector3(ix * 2.38f, 1.95f, iz * 1.95f), new Vector3(0.24f, 2.95f, 0.24f), Vector3.zero, timberMat);
                }
            }
            AddPart(p, PrimitiveType.Cube, "BraceL", new Vector3(-1.5f, 2.85f, -2.06f), new Vector3(0.14f, 1.2f, 0.14f), new Vector3(0f, 0f, 30f), timberMat);
            AddPart(p, PrimitiveType.Cube, "BraceR", new Vector3(1.5f, 2.85f, -2.06f), new Vector3(0.14f, 1.2f, 0.14f), new Vector3(0f, 0f, -30f), timberMat);

            // Double arched wooden front door + awning porch
            AddPart(p, PrimitiveType.Cube, "DoorFrame", new Vector3(0f, 1.22f, -1.96f), new Vector3(1.22f, 1.48f, 0.16f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "DoorLeafL", new Vector3(-0.24f, 1.18f, -2.01f), new Vector3(0.46f, 1.32f, 0.12f), Vector3.zero, timberLight);
            AddPart(p, PrimitiveType.Cube, "DoorLeafR", new Vector3(0.24f, 1.18f, -2.01f), new Vector3(0.46f, 1.32f, 0.12f), Vector3.zero, timberLight);
            AddPart(p, PrimitiveType.Sphere, "KnobL", new Vector3(-0.08f, 1.12f, -2.09f), Vector3.one * 0.10f, Vector3.zero, goldMat);
            AddPart(p, PrimitiveType.Sphere, "KnobR", new Vector3(0.08f, 1.12f, -2.09f), Vector3.one * 0.10f, Vector3.zero, goldMat);
            AddPart(p, PrimitiveType.Cube, "PorchCanopy", new Vector3(0f, 2.02f, -2.35f), new Vector3(1.75f, 0.14f, 0.9f), new Vector3(18f, 0f, 0f), roofMat);

            // Windows + flowerboxes on front and sides
            AddWindowWithFlowerBox(p, new Vector3(-1.45f, 1.45f, -1.98f), Quaternion.identity, winMat, timberMat, true);
            AddWindowWithFlowerBox(p, new Vector3(1.45f, 1.45f, -1.98f), Quaternion.identity, winMat, timberMat, true);
            AddWindowWithFlowerBox(p, new Vector3(0f, 2.86f, -2.10f), Quaternion.identity, winMat, timberMat, false);
            AddWindowWithFlowerBox(p, new Vector3(-2.45f, 1.45f, 0f), Quaternion.Euler(0f, 90f, 0f), winMat, timberMat, true);
            AddWindowWithFlowerBox(p, new Vector3(2.45f, 1.45f, 0f), Quaternion.Euler(0f, -90f, 0f), winMat, timberMat, true);

            // Pitched Terracotta Roof + Bell Cupola
            AddPitchedRoof(p, 3.45f, 5.5f, 4.7f, 1.55f, roofMat, timberMat, creamMat);
            AddPart(p, PrimitiveType.Cube, "BellBase", new Vector3(0f, 4.88f, 0f), new Vector3(1.0f, 0.65f, 1.0f), Vector3.zero, creamMat);
            AddPart(p, PrimitiveType.Cube, "BellPost1", new Vector3(-0.36f, 5.45f, -0.36f), new Vector3(0.12f, 0.65f, 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "BellPost2", new Vector3(0.36f, 5.45f, -0.36f), new Vector3(0.12f, 0.65f, 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "BellPost3", new Vector3(-0.36f, 5.45f, 0.36f), new Vector3(0.12f, 0.65f, 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "BellPost4", new Vector3(0.36f, 5.45f, 0.36f), new Vector3(0.12f, 0.65f, 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cylinder, "Bell", new Vector3(0f, 5.42f, 0f), new Vector3(0.28f, 0.22f, 0.28f), Vector3.zero, goldMat);
            AddPart(p, PrimitiveType.Cube, "CupolaRoofL", new Vector3(-0.34f, 5.95f, 0f), new Vector3(0.85f, 0.12f, 1.15f), new Vector3(0f, 0f, 36f), roofMat);
            AddPart(p, PrimitiveType.Cube, "CupolaRoofR", new Vector3(0.34f, 5.95f, 0f), new Vector3(0.85f, 0.12f, 1.15f), new Vector3(0f, 0f, -36f), roofMat);

            // Stone Chimney + live smoke
            AddPart(p, PrimitiveType.Cube, "Chimney", new Vector3(1.65f, 4.35f, 0.9f), new Vector3(0.68f, 1.75f, 0.68f), Vector3.zero, stoneDark);
            AddPart(p, PrimitiveType.Cube, "ChimneyCap", new Vector3(1.65f, 5.26f, 0.9f), new Vector3(0.84f, 0.16f, 0.84f), Vector3.zero, stoneMat);
            refs.ChimneySmoke = CreateChimneySmoke(p, new Vector3(1.65f, 5.42f, 0.9f));

            // Supply barrels & Flagpole
            AddBarrel(p, new Vector3(-2.1f, 0.84f, -2.35f), timberLight, stoneDark);
            AddCrate(p, new Vector3(2.1f, 0.82f, -2.35f), timberLight, timberMat);
            refs.PennantPivot = AddFlagpole(p, new Vector3(-2.35f, 0.55f, -2.1f), 4.6f, bannerMat, goldMat);

            Material stoneLightMat() => stoneMat;
        }

        private static void BuildWoodcutterComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material logMat = Palette.GetLit("WoodcutterLog", Palette.TimberLight, 0.24f, 0f, "wood");
            Material darkTimber = Palette.GetLit("TimberDark", Palette.TimberDark, 0.25f, 0f, "wood");
            Material stoneMat = Palette.GetLit("StoneBase", Palette.StoneLight, 0.2f, 0f, "stone");
            Material roofMat = Palette.GetLit("RoofCedar", Palette.RoofCedar, 0.3f, 0f, "shingles");
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.6f, 0f, null, Palette.WindowWarm * 0.45f);
            Material steelMat = Palette.GetLit("AxeSteel", Palette.SteelBright, 0.7f, 0.7f);
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.25f, 0f, "cloth");

            AddPart(p, PrimitiveType.Cube, "Foundation", new Vector3(0f, 0.18f, 0f), new Vector3(3.1f, 0.36f, 2.7f), Vector3.zero, stoneMat);
            // Stacked horizontal cabin log wall feel
            for (int row = 0; row < 5; row++)
            {
                float y = 0.48f + row * 0.26f;
                AddPart(p, PrimitiveType.Cube, $"CabinTier_{row}", new Vector3(0f, y, 0.1f), new Vector3(2.55f, 0.24f, 2.05f), Vector3.zero, row % 2 == 0 ? logMat : darkTimber);
            }

            AddPart(p, PrimitiveType.Cube, "Door", new Vector3(0f, 0.92f, -0.95f), new Vector3(0.68f, 1.08f, 0.12f), Vector3.zero, darkTimber);
            AddWindowWithFlowerBox(p, new Vector3(-0.82f, 1.08f, -0.95f), Quaternion.identity, winMat, darkTimber, false);
            AddWindowWithFlowerBox(p, new Vector3(0.82f, 1.08f, -0.95f), Quaternion.identity, winMat, darkTimber, false);

            AddPitchedRoof(p, 1.72f, 3.05f, 2.65f, 1.05f, roofMat, darkTimber, logMat);

            // Stovepipe chimney + smoke
            AddPart(p, PrimitiveType.Cylinder, "StovePipe", new Vector3(0.75f, 2.48f, 0.35f), new Vector3(0.24f, 0.58f, 0.24f), Vector3.zero, Palette.GetLit("PipeIron", Palette.ShadowSlate, 0.5f, 0.6f));
            refs.ChimneySmoke = CreateChimneySmoke(p, new Vector3(0.75f, 3.05f, 0.35f));

            // Chopping stump with embedded axe + stacked logs
            AddPart(p, PrimitiveType.Cylinder, "Stump", new Vector3(1.25f, 0.32f, -1.05f), new Vector3(0.46f, 0.32f, 0.46f), Vector3.zero, Palette.GetLit("Bark", Palette.BarkBrown, 0.15f, 0f, "wood"));
            AddPart(p, PrimitiveType.Cube, "EmbeddedAxeHead", new Vector3(1.25f, 0.70f, -1.05f), new Vector3(0.24f, 0.18f, 0.06f), new Vector3(0f, 15f, -35f), steelMat);
            AddPart(p, PrimitiveType.Cylinder, "EmbeddedAxeHandle", new Vector3(1.42f, 0.92f, -1.05f), new Vector3(0.06f, 0.34f, 0.06f), new Vector3(0f, 15f, -35f), logMat);

            for (int i = 0; i < 3; i++)
            {
                AddPart(p, PrimitiveType.Cylinder, $"LogStack_{i}", new Vector3(-1.12f, 0.42f + (i == 2 ? 0.18f : 0f), -0.95f + (i % 2) * 0.24f), new Vector3(0.22f, 0.45f, 0.22f), new Vector3(0f, 0f, 90f), logMat);
            }

            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.35f, 0.35f, 1.1f), 2.7f, bannerMat, Palette.GetLit("Gold", Palette.AccentGold, 0.6f, 0.4f));
        }

        private static void BuildStoneQuarryComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneLight = Palette.GetLit("StoneLight", Palette.StoneLight, 0.22f, 0f, "stone");
            Material stoneDark = Palette.GetLit("StoneDark", Palette.StoneDark, 0.18f, 0f, "stone");
            Material timberMat = Palette.GetLit("TimberDark", Palette.TimberDark, 0.24f, 0f, "wood");
            Material plankMat = Palette.GetLit("TimberLight", Palette.TimberLight, 0.28f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofSlate", Palette.RoofSlate, 0.35f, 0f, "shingles");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.25f, 0f, "cloth");

            AddPart(p, PrimitiveType.Cube, "QuarryPad", new Vector3(0f, 0.18f, 0f), new Vector3(3.4f, 0.36f, 3.0f), Vector3.zero, stoneDark);
            // Work shed on left side
            AddPart(p, PrimitiveType.Cube, "ShedWall", new Vector3(-0.72f, 0.96f, 0.18f), new Vector3(1.55f, 1.22f, 1.75f), Vector3.zero, stoneLight);
            AddPitchedRoof(p, 1.58f, 1.85f, 2.05f, 0.72f, roofMat, timberMat, stoneLight, new Vector3(-0.72f, 0f, 0.18f));
            AddPart(p, PrimitiveType.Cube, "ShedDoor", new Vector3(-0.72f, 0.78f, -0.71f), new Vector3(0.55f, 0.86f, 0.10f), Vector3.zero, timberMat);

            // Cut stone blocks & handcart
            AddPart(p, PrimitiveType.Cube, "CutStone1", new Vector3(0.75f, 0.56f, -0.75f), new Vector3(0.52f, 0.42f, 0.48f), new Vector3(0f, 18f, 0f), stoneLight);
            AddPart(p, PrimitiveType.Cube, "CutStone2", new Vector3(1.18f, 0.52f, -0.35f), new Vector3(0.45f, 0.36f, 0.42f), new Vector3(0f, -12f, 0f), stoneLight);

            // Rotating Timber Swivel Crane
            var craneObj = CreateChild(p, "CranePivot");
            craneObj.transform.localPosition = new Vector3(0.78f, 0.36f, 0.52f);
            refs.CranePivot = craneObj.transform;

            AddPart(craneObj.transform, PrimitiveType.Cylinder, "CraneMast", new Vector3(0f, 1.35f, 0f), new Vector3(0.24f, 1.35f, 0.24f), Vector3.zero, timberMat);
            AddPart(craneObj.transform, PrimitiveType.Cube, "CraneJib", new Vector3(0.65f, 2.45f, 0f), new Vector3(1.75f, 0.18f, 0.18f), new Vector3(0f, 0f, 14f), plankMat);
            AddPart(craneObj.transform, PrimitiveType.Cube, "CraneStrut", new Vector3(0.42f, 2.02f, 0f), new Vector3(0.95f, 0.12f, 0.12f), new Vector3(0f, 0f, 45f), timberMat);
            AddPart(craneObj.transform, PrimitiveType.Cylinder, "CraneRope", new Vector3(1.30f, 1.92f, 0f), new Vector3(0.04f, 0.65f, 0.04f), Vector3.zero, Palette.GetLit("Rope", Palette.StrawGold, 0.2f, 0f));
            AddPart(craneObj.transform, PrimitiveType.Cube, "HangingBlock", new Vector3(1.30f, 1.22f, 0f), new Vector3(0.44f, 0.40f, 0.44f), Vector3.zero, stoneLight);

            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.42f, 0.36f, 1.25f), 2.6f, bannerMat, Palette.GetLit("Gold", Palette.AccentGold, 0.6f, 0.4f));
        }

        private static void BuildHunterLodgeComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneMat = Palette.GetLit("StoneBase", Palette.StoneLight, 0.2f, 0f, "stone");
            Material timberMat = Palette.GetLit("TimberDark", Palette.TimberDark, 0.25f, 0f, "wood");
            Material plankMat = Palette.GetLit("TimberLight", Palette.TimberLight, 0.25f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofMossCedar", Palette.FoliageDeep, 0.28f, 0f, "shingles");
            Material creamMat = Palette.GetLit("Plaster", Palette.PlasterCream, 0.18f, 0f, "cloth");
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.6f, 0f, null, Palette.WindowWarm * 0.45f);
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.25f, 0f, "cloth");

            AddPart(p, PrimitiveType.Cube, "Foundation", new Vector3(0f, 0.18f, 0f), new Vector3(3.3f, 0.36f, 2.9f), Vector3.zero, stoneMat);
            AddPart(p, PrimitiveType.Cube, "CabinWalls", new Vector3(0f, 0.96f, 0.15f), new Vector3(2.45f, 1.24f, 2.0f), Vector3.zero, creamMat);
            AddPart(p, PrimitiveType.Cube, "Door", new Vector3(0f, 0.85f, -0.87f), new Vector3(0.62f, 1.02f, 0.10f), Vector3.zero, timberMat);

            // Decorative antler trophy above door
            AddPart(p, PrimitiveType.Sphere, "TrophyHead", new Vector3(0f, 1.62f, -0.94f), new Vector3(0.24f, 0.22f, 0.20f), Vector3.zero, Palette.GetLit("DeerTan", Palette.DeerTan, 0.25f, 0f));
            AddPart(p, PrimitiveType.Cube, "AntlerL", new Vector3(-0.16f, 1.80f, -0.94f), new Vector3(0.06f, 0.28f, 0.06f), new Vector3(0f, 0f, 28f), Palette.GetLit("Antler", Palette.AntlerIvory, 0.3f, 0f));
            AddPart(p, PrimitiveType.Cube, "AntlerR", new Vector3(0.16f, 1.80f, -0.94f), new Vector3(0.06f, 0.28f, 0.06f), new Vector3(0f, 0f, -28f), Palette.GetLit("Antler", Palette.AntlerIvory, 0.3f, 0f));

            AddWindowWithFlowerBox(p, new Vector3(-0.78f, 1.04f, -0.87f), Quaternion.identity, winMat, timberMat, false);
            AddPitchedRoof(p, 1.58f, 2.95f, 2.55f, 1.10f, roofMat, timberMat, creamMat, new Vector3(0f, 0f, 0.15f));

            // Archery target with stuck arrows
            AddPart(p, PrimitiveType.Cylinder, "TargetLegL", new Vector3(1.28f, 0.50f, -0.78f), new Vector3(0.08f, 0.52f, 0.08f), new Vector3(12f, 0f, 8f), timberMat);
            AddPart(p, PrimitiveType.Cylinder, "TargetLegR", new Vector3(1.52f, 0.50f, -0.78f), new Vector3(0.08f, 0.52f, 0.08f), new Vector3(12f, 0f, -8f), timberMat);
            AddPart(p, PrimitiveType.Cylinder, "TargetStraw", new Vector3(1.40f, 0.88f, -0.86f), new Vector3(0.58f, 0.10f, 0.58f), new Vector3(78f, -25f, 0f), Palette.GetLit("Straw", Palette.StrawGold, 0.2f, 0f));
            AddPart(p, PrimitiveType.Cylinder, "TargetBull", new Vector3(1.36f, 0.88f, -0.92f), new Vector3(0.24f, 0.11f, 0.24f), new Vector3(78f, -25f, 0f), Palette.GetLit("Bull", Palette.TeamRed, 0.2f, 0f));
            AddPart(p, PrimitiveType.Cylinder, "StuckArrow", new Vector3(1.32f, 0.90f, -1.08f), new Vector3(0.03f, 0.26f, 0.03f), new Vector3(82f, -20f, 0f), plankMat);

            // Campfire ring + chimney
            AddPart(p, PrimitiveType.Cylinder, "CampFire", new Vector3(-1.15f, 0.40f, -0.95f), new Vector3(0.55f, 0.08f, 0.55f), Vector3.zero, Palette.GetLit("StoneRing", Palette.StoneDark, 0.2f, 0f));
            AddPart(p, PrimitiveType.Sphere, "EmberGlow", new Vector3(-1.15f, 0.46f, -0.95f), new Vector3(0.28f, 0.16f, 0.28f), Vector3.zero, Palette.GetLit("Ember", Palette.AccentGold, 0.5f, 0f, null, Palette.RoofTerracotta * 1.1f));

            AddPart(p, PrimitiveType.Cube, "Chimney", new Vector3(0.85f, 2.15f, 0.55f), new Vector3(0.45f, 1.1f, 0.45f), Vector3.zero, stoneMat);
            refs.ChimneySmoke = CreateChimneySmoke(p, new Vector3(0.85f, 2.75f, 0.55f));
            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.40f, 0.36f, 1.15f), 2.7f, bannerMat, Palette.GetLit("Gold", Palette.AccentGold, 0.6f, 0.4f));
        }

        private static void BuildBarracksComplete(BuildingVisualRefs refs, Color teamColor, Color teamLight)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneLight = Palette.GetLit("StoneLight", Palette.StoneLight, 0.22f, 0f, "stone");
            Material stoneDark = Palette.GetLit("StoneDark", Palette.StoneDark, 0.2f, 0f, "stone");
            Material timberMat = Palette.GetLit("TimberDark", Palette.TimberDark, 0.24f, 0f, "wood");
            Material plankMat = Palette.GetLit("TimberLight", Palette.TimberLight, 0.26f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofTeam", Palette.RoofSlate, 0.32f, 0f, "shingles");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.28f, 0f, "stripe");
            Material steelMat = Palette.GetLit("Steel", Palette.SteelBright, 0.72f, 0.75f);
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.6f, 0.4f);

            AddPart(p, PrimitiveType.Cube, "Foundation", new Vector3(0f, 0.20f, 0f), new Vector3(4.4f, 0.40f, 3.6f), Vector3.zero, stoneDark);
            AddPart(p, PrimitiveType.Cube, "HallBody", new Vector3(-0.35f, 1.15f, 0.20f), new Vector3(3.15f, 1.55f, 2.45f), Vector3.zero, stoneLight);
            AddPart(p, PrimitiveType.Cube, "GateArch", new Vector3(-0.35f, 0.95f, -1.04f), new Vector3(1.10f, 1.18f, 0.16f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "GateDoor", new Vector3(-0.35f, 0.90f, -1.08f), new Vector3(0.84f, 1.02f, 0.10f), Vector3.zero, plankMat);

            AddPitchedRoof(p, 1.92f, 3.55f, 2.90f, 1.15f, roofMat, timberMat, stoneLight, new Vector3(-0.35f, 0f, 0.20f));

            // Striped pavilion training awning on right side
            AddPart(p, PrimitiveType.Cube, "AwningPost1", new Vector3(1.88f, 1.05f, -0.90f), new Vector3(0.14f, 1.4f, 0.14f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "AwningPost2", new Vector3(1.88f, 1.05f, 1.05f), new Vector3(0.14f, 1.4f, 0.14f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "AwningRoof", new Vector3(1.52f, 1.78f, 0.08f), new Vector3(1.15f, 0.10f, 2.25f), new Vector3(0f, 0f, -18f), bannerMat);

            // Spinning Training Pell / Dummy
            var dummyPivot = CreateChild(p, "TrainingDummyPivot");
            dummyPivot.transform.localPosition = new Vector3(1.55f, 0.40f, -0.95f);
            refs.TrainingDummyPivot = dummyPivot.transform;
            AddPart(dummyPivot.transform, PrimitiveType.Cylinder, "DummyPost", new Vector3(0f, 0.55f, 0f), new Vector3(0.12f, 0.55f, 0.12f), Vector3.zero, timberMat);
            AddPart(dummyPivot.transform, PrimitiveType.Cube, "DummyBody", new Vector3(0f, 0.85f, 0f), new Vector3(0.28f, 0.45f, 0.24f), Vector3.zero, Palette.GetLit("Straw", Palette.StrawGold, 0.2f, 0f));
            AddPart(dummyPivot.transform, PrimitiveType.Cube, "DummyArms", new Vector3(0f, 0.92f, 0f), new Vector3(0.84f, 0.12f, 0.12f), Vector3.zero, plankMat);
            AddPart(dummyPivot.transform, PrimitiveType.Sphere, "DummyHead", new Vector3(0f, 1.24f, 0f), new Vector3(0.24f, 0.24f, 0.24f), Vector3.zero, Palette.GetLit("Helm", teamLight, 0.4f, 0.2f));

            // Weapon rack with tiny swords & shield
            AddPart(p, PrimitiveType.Cube, "RackRail", new Vector3(-1.35f, 0.82f, -1.30f), new Vector3(0.95f, 0.10f, 0.10f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "RackSword1", new Vector3(-1.55f, 0.65f, -1.32f), new Vector3(0.08f, 0.52f, 0.04f), Vector3.zero, steelMat);
            AddPart(p, PrimitiveType.Cube, "RackSword2", new Vector3(-1.35f, 0.65f, -1.32f), new Vector3(0.08f, 0.52f, 0.04f), Vector3.zero, steelMat);
            AddPart(p, PrimitiveType.Cube, "RackShield", new Vector3(-1.12f, 0.66f, -1.32f), new Vector3(0.32f, 0.40f, 0.07f), Vector3.zero, bannerMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.85f, 0.40f, 1.40f), 3.6f, bannerMat, goldMat);
        }

        private static void BuildDefenseTowerComplete(BuildingVisualRefs refs, Color teamColor, Color teamLight)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneLight = Palette.GetLit("StoneLight", Palette.StoneLight, 0.22f, 0f, "stone");
            Material stoneDark = Palette.GetLit("StoneDark", Palette.StoneDark, 0.18f, 0f, "stone");
            Material timberMat = Palette.GetLit("TimberDark", Palette.TimberDark, 0.24f, 0f, "wood");
            Material plankMat = Palette.GetLit("TimberLight", Palette.TimberLight, 0.25f, 0f, "wood");
            Material roofMat = Palette.GetLit("TowerRoof", Palette.RoofTerracotta, 0.34f, 0f, "shingles");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.28f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.6f, 0.4f);

            AddPart(p, PrimitiveType.Cube, "BasePlinth", new Vector3(0f, 0.22f, 0f), new Vector3(2.85f, 0.44f, 2.85f), Vector3.zero, stoneDark);
            AddPart(p, PrimitiveType.Cube, "TowerShaft", new Vector3(0f, 1.55f, 0f), new Vector3(2.15f, 2.35f, 2.15f), Vector3.zero, stoneLight);
            AddPart(p, PrimitiveType.Cube, "Door", new Vector3(0f, 0.85f, -1.09f), new Vector3(0.64f, 0.96f, 0.10f), Vector3.zero, timberMat);

            // Overhanging wooden watch gallery + crenellations
            AddPart(p, PrimitiveType.Cube, "GalleryDeck", new Vector3(0f, 2.85f, 0f), new Vector3(2.65f, 0.34f, 2.65f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "GalleryWalls", new Vector3(0f, 3.32f, 0f), new Vector3(2.55f, 0.72f, 2.55f), Vector3.zero, plankMat);

            // Team banner shields hung on tower sides
            AddPart(p, PrimitiveType.Cube, "TowerShieldF", new Vector3(0f, 2.02f, -1.12f), new Vector3(0.64f, 0.78f, 0.08f), Vector3.zero, bannerMat);
            AddPart(p, PrimitiveType.Cube, "TowerShieldB", new Vector3(0f, 2.02f, 1.12f), new Vector3(0.64f, 0.78f, 0.08f), Vector3.zero, bannerMat);

            // Pointed toy turret roof (layered pyramid blocks)
            AddPart(p, PrimitiveType.Cube, "TurretTier1", new Vector3(0f, 3.85f, 0f), new Vector3(2.90f, 0.38f, 2.90f), Vector3.zero, roofMat);
            AddPart(p, PrimitiveType.Cube, "TurretTier2", new Vector3(0f, 4.22f, 0f), new Vector3(2.15f, 0.40f, 2.15f), Vector3.zero, roofMat);
            AddPart(p, PrimitiveType.Cube, "TurretTier3", new Vector3(0f, 4.62f, 0f), new Vector3(1.30f, 0.42f, 1.30f), Vector3.zero, roofMat);
            AddPart(p, PrimitiveType.Cube, "TurretPeak", new Vector3(0f, 5.02f, 0f), new Vector3(0.55f, 0.44f, 0.55f), Vector3.zero, roofMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(0f, 5.20f, 0f), 1.85f, bannerMat, goldMat);
        }

        private static void BuildAssaultSite(Transform p, Color teamColor, Color teamLight)
        {
            Material ringMat = Palette.GetUnlit("AssaultRing", Palette.AlertCoral);
            Material steelMat = Palette.GetLit("AssaultSteel", Palette.SteelBright, 0.7f, 0.75f);
            Material goldMat = Palette.GetLit("AssaultGold", Palette.AccentGold, 0.6f, 0.4f);
            Material bannerMat = Palette.GetLit("AssaultBanner", teamColor, 0.3f, 0f, "cloth");
            Material moundMat = Palette.GetLit("AssaultMound", Palette.DirtTrail, 0.15f, 0f, "stone");

            AddPart(p, PrimitiveType.Cylinder, "Mound", new Vector3(0f, 0.12f, 0f), new Vector3(1.9f, 0.14f, 1.9f), Vector3.zero, moundMat);
            AddPart(p, PrimitiveType.Cylinder, "AlertRing", new Vector3(0f, 0.05f, 0f), new Vector3(3.4f, 0.03f, 3.4f), Vector3.zero, ringMat);

            // Crossed oversized wooden-toy swords
            AddPart(p, PrimitiveType.Cube, "SwordBlade1", new Vector3(0f, 1.05f, 0f), new Vector3(0.18f, 1.65f, 0.07f), new Vector3(0f, 0f, 32f), steelMat);
            AddPart(p, PrimitiveType.Cube, "SwordGuard1", new Vector3(0.45f, 1.72f, 0f), new Vector3(0.56f, 0.14f, 0.14f), new Vector3(0f, 0f, 32f), goldMat);
            AddPart(p, PrimitiveType.Cube, "SwordBlade2", new Vector3(0f, 1.05f, 0f), new Vector3(0.18f, 1.65f, 0.07f), new Vector3(0f, 0f, -32f), steelMat);
            AddPart(p, PrimitiveType.Cube, "SwordGuard2", new Vector3(-0.45f, 1.72f, 0f), new Vector3(0.56f, 0.14f, 0.14f), new Vector3(0f, 0f, -32f), goldMat);

            AddFlagpole(p, new Vector3(0f, 0.25f, 0.55f), 2.9f, bannerMat, goldMat);
        }

        private static void AddPitchedRoof(Transform p, float baseY, float width, float depth, float height, Material roofMat, Material timberMat, Material gableMat, Vector3? offset = null)
        {
            Vector3 off = offset ?? Vector3.zero;
            float halfW = width * 0.5f;
            float slopeAngle = Mathf.Atan2(height, halfW) * Mathf.Rad2Deg;
            float slopeLen = Mathf.Sqrt(halfW * halfW + height * height) + 0.18f;
            float midY = baseY + height * 0.5f;

            AddPart(p, PrimitiveType.Cube, "RoofL", off + new Vector3(-halfW * 0.5f, midY, 0f), new Vector3(slopeLen, 0.18f, depth + 0.25f), new Vector3(0f, 0f, slopeAngle), roofMat);
            AddPart(p, PrimitiveType.Cube, "RoofR", off + new Vector3(halfW * 0.5f, midY, 0f), new Vector3(slopeLen, 0.18f, depth + 0.25f), new Vector3(0f, 0f, -slopeAngle), roofMat);
            AddPart(p, PrimitiveType.Cube, "RidgeBeam", off + new Vector3(0f, baseY + height + 0.04f, 0f), new Vector3(0.24f, 0.24f, depth + 0.38f), Vector3.zero, timberMat);

            // Gable filler blocks matched to building wall material and tucked cleanly under roof slopes
            AddPart(p, PrimitiveType.Cube, "GableLow", off + new Vector3(0f, baseY + height * 0.22f, 0f), new Vector3(width * 0.52f, height * 0.38f, depth - 0.24f), Vector3.zero, gableMat);
            AddPart(p, PrimitiveType.Cube, "GableHigh", off + new Vector3(0f, baseY + height * 0.50f, 0f), new Vector3(width * 0.22f, height * 0.28f, depth - 0.26f), Vector3.zero, gableMat);
        }

        private static void AddWindowWithFlowerBox(Transform p, Vector3 pos, Quaternion rot, Material winMat, Material timberMat, bool flowerBox)
        {
            var winRoot = new GameObject("WindowUnit");
            winRoot.transform.SetParent(p, false);
            winRoot.transform.localPosition = pos;
            winRoot.transform.localRotation = rot;

            AddPart(winRoot.transform, PrimitiveType.Cube, "Frame", Vector3.zero, new Vector3(0.58f, 0.58f, 0.12f), Vector3.zero, timberMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "Glass", new Vector3(0f, 0f, -0.04f), new Vector3(0.42f, 0.42f, 0.08f), Vector3.zero, winMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "MullionV", new Vector3(0f, 0f, -0.07f), new Vector3(0.05f, 0.42f, 0.05f), Vector3.zero, timberMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "MullionH", new Vector3(0f, 0f, -0.07f), new Vector3(0.42f, 0.05f, 0.05f), Vector3.zero, timberMat);

            if (flowerBox)
            {
                AddPart(winRoot.transform, PrimitiveType.Cube, "Box", new Vector3(0f, -0.34f, -0.10f), new Vector3(0.64f, 0.16f, 0.20f), Vector3.zero, timberMat);
                AddPart(winRoot.transform, PrimitiveType.Sphere, "Flower1", new Vector3(-0.18f, -0.22f, -0.12f), Vector3.one * 0.15f, Vector3.zero, Palette.GetLit("FlowerPink", Palette.FlowerPink, 0.2f, 0f));
                AddPart(winRoot.transform, PrimitiveType.Sphere, "Flower2", new Vector3(0f, -0.21f, -0.13f), Vector3.one * 0.16f, Vector3.zero, Palette.GetLit("FlowerYellow", Palette.FlowerYellow, 0.2f, 0f));
                AddPart(winRoot.transform, PrimitiveType.Sphere, "Flower3", new Vector3(0.18f, -0.22f, -0.12f), Vector3.one * 0.15f, Vector3.zero, Palette.GetLit("FlowerPink", Palette.FlowerPink, 0.2f, 0f));
            }
        }

        private static Transform AddFlagpole(Transform p, Vector3 basePos, float height, Material bannerMat, Material goldMat)
        {
            Material poleMat = Palette.GetLit("FlagpoleWood", Palette.TimberLight, 0.25f, 0f, "wood");
            AddPart(p, PrimitiveType.Cylinder, "Flagpole", basePos + Vector3.up * (height * 0.5f), new Vector3(0.09f, height * 0.5f, 0.09f), Vector3.zero, poleMat);
            AddPart(p, PrimitiveType.Sphere, "Finial", basePos + Vector3.up * height, Vector3.one * 0.18f, Vector3.zero, goldMat);

            var pivot = new GameObject("PennantPivot").transform;
            pivot.SetParent(p, false);
            pivot.localPosition = basePos + Vector3.up * (height - 0.35f);

            AddPart(pivot, PrimitiveType.Cube, "PennantMain", new Vector3(0.42f, 0f, 0f), new Vector3(0.84f, 0.44f, 0.06f), Vector3.zero, bannerMat);
            AddPart(pivot, PrimitiveType.Cube, "PennantTip", new Vector3(0.92f, 0f, 0f), new Vector3(0.28f, 0.26f, 0.06f), Vector3.zero, bannerMat);
            return pivot;
        }

        private static void AddBarrel(Transform p, Vector3 pos, Material woodMat, Material hoopMat)
        {
            AddPart(p, PrimitiveType.Cylinder, "Barrel", pos, new Vector3(0.42f, 0.32f, 0.42f), Vector3.zero, woodMat);
            AddPart(p, PrimitiveType.Cylinder, "HoopTop", pos + Vector3.up * 0.16f, new Vector3(0.44f, 0.04f, 0.44f), Vector3.zero, hoopMat);
            AddPart(p, PrimitiveType.Cylinder, "HoopBot", pos - Vector3.up * 0.16f, new Vector3(0.44f, 0.04f, 0.44f), Vector3.zero, hoopMat);
        }

        private static void AddCrate(Transform p, Vector3 pos, Material lightWood, Material darkWood)
        {
            AddPart(p, PrimitiveType.Cube, "Crate", pos, new Vector3(0.56f, 0.50f, 0.56f), new Vector3(0f, 14f, 0f), lightWood);
            AddPart(p, PrimitiveType.Cube, "CrateTrim", pos + Vector3.up * 0.22f, new Vector3(0.60f, 0.08f, 0.60f), new Vector3(0f, 14f, 0f), darkWood);
        }

        private static ParticleSystem CreateChimneySmoke(Transform p, Vector3 localPos)
        {
            var go = new GameObject("ChimneySmoke");
            go.transform.SetParent(p, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 2.4f;
            main.startSpeed = 0.85f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
            main.startColor = new Color(Palette.SmokeSoft.r, Palette.SmokeSoft.g, Palette.SmokeSoft.b, 0.72f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;

            var emission = ps.emission;
            emission.rateOverTime = 4.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.08f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.4f),
                new Keyframe(0.5f, 1.1f),
                new Keyframe(1f, 1.5f)));

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.material = Palette.GetTransparent("SmokeParticle", new Color(Palette.SmokeSoft.r, Palette.SmokeSoft.g, Palette.SmokeSoft.b, 0.72f));
            return ps;
        }

        private static GameObject CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        public static GameObject AddPart(
            Transform parent,
            PrimitiveType primitive,
            string name,
            Vector3 localPos,
            Vector3 localScale,
            Vector3 localEuler,
            Material material)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localRotation = Quaternion.Euler(localEuler);

            // Remove child collider so non-uniformly scaled toy pieces never create invisible domes
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && material != null)
            {
                r.sharedMaterial = material;
            }
            return go;
        }
    }
}
