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
    /// Constructs charming yet realistic medieval 3D architectural models across all 4 construction stages.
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
                case BuildingType.Farm:
                    BuildFarmComplete(refs, teamColor);
                    break;
                case BuildingType.FishermanHut:
                    BuildFishermanHutComplete(refs, teamColor);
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

        // ---- Construction Stages ----

        private static void BuildBlueprintStage(Transform parent, float r, Color teamColor)
        {
            float d = r * 0.72f;
            Material twineMat = Palette.GetUnlit("BlueprintRope", Palette.AccentGold);
            Material stakeMat = Palette.GetLit("StakeOak", Palette.OakBeamDark, 0.22f, 0f, "timber_beam");
            Material padMat = Palette.GetTransparent("BlueprintPad", new Color(teamColor.r, teamColor.g, teamColor.b, 0.22f));

            AddPart(parent, PrimitiveType.Cube, "FloorGuide", Vector3.up * 0.025f, new Vector3(d * 2f, 0.03f, d * 2f), Vector3.zero, padMat);

            Mesh stakeMesh = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.11f, 0.78f, 0.11f, 0.025f);
            Mesh pegMesh = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.15f, 0.10f, 0.15f, 0.02f);

            Vector3[] corners =
            {
                new Vector3(-d, 0f, -d),
                new Vector3(d, 0f, -d),
                new Vector3(d, 0f, d),
                new Vector3(-d, 0f, d)
            };

            for (int i = 0; i < 4; i++)
            {
                MedievalBuildingMeshFactory.CreateMeshObject(parent, $"Stake_{i}", stakeMesh, corners[i] + Vector3.up * 0.36f, Quaternion.identity, stakeMat);
                MedievalBuildingMeshFactory.CreateMeshObject(parent, $"StakeCap_{i}", pegMesh, corners[i] + Vector3.up * 0.74f, Quaternion.identity, twineMat);
            }

            AddPart(parent, PrimitiveType.Cube, "RopeN", new Vector3(0f, 0.56f, d), new Vector3(d * 2f, 0.04f, 0.04f), Vector3.zero, twineMat);
            AddPart(parent, PrimitiveType.Cube, "RopeS", new Vector3(0f, 0.56f, -d), new Vector3(d * 2f, 0.04f, 0.04f), Vector3.zero, twineMat);
            AddPart(parent, PrimitiveType.Cube, "RopeE", new Vector3(d, 0.56f, 0f), new Vector3(0.04f, 0.04f, d * 2f), Vector3.zero, twineMat);
            AddPart(parent, PrimitiveType.Cube, "RopeW", new Vector3(-d, 0.56f, 0f), new Vector3(0.04f, 0.04f, d * 2f), Vector3.zero, twineMat);
        }

        private static void BuildFoundationStage(Transform parent, BuildingType type, float r)
        {
            float w = r * 1.44f;
            float d = r * 1.34f;
            Material stoneMat = Palette.GetLit("StoneFoundation", Palette.GraniteLight, 0.22f, 0f, "stone", null, new Vector2(1.5f, 1.0f));
            Material stoneDark = Palette.GetLit("StoneTrim", Palette.GraniteDark, 0.18f, 0f, "stone");
            Material plankMat = Palette.GetLit("PlankFloor", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material oakMat = Palette.GetLit("FrameOak", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");

            AddBatteredStonePlinth(parent, w + 0.18f, d + 0.18f, 0.44f, stoneDark);
            AddPart(parent, PrimitiveType.Cube, "FloorJoistDeck", new Vector3(0f, 0.45f, 0f), new Vector3(w - 0.16f, 0.07f, d - 0.16f), Vector3.zero, plankMat);

            // Cut beveled ashlar blocks & stacked round timber beams waiting on site
            Mesh blockMesh = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.42f, 0.26f, 0.34f, 0.03f);
            MedievalBuildingMeshFactory.CreateMeshObject(parent, "DressedBlock1", blockMesh, new Vector3(w * 0.26f, 0.61f, -d * 0.18f), Quaternion.Euler(0f, 14f, 0f), stoneMat);
            MedievalBuildingMeshFactory.CreateMeshObject(parent, "DressedBlock2", blockMesh, new Vector3(w * 0.22f, 0.61f, d * 0.20f), Quaternion.Euler(0f, -18f, 0f), stoneDark);

            Mesh logMesh = MedievalUnitMeshFactory.CreateRoughLogMesh(0.11f, 0.92f);
            MedievalBuildingMeshFactory.CreateMeshObject(parent, "SpareLog1", logMesh, new Vector3(-w * 0.24f, 0.59f, d * 0.14f), Quaternion.Euler(0f, 12f, 90f), oakMat);
            MedievalBuildingMeshFactory.CreateMeshObject(parent, "SpareLog2", logMesh, new Vector3(-w * 0.24f, 0.59f, d * 0.34f), Quaternion.Euler(0f, -5f, 90f), plankMat);
            MedievalBuildingMeshFactory.CreateMeshObject(parent, "SpareLog3", logMesh, new Vector3(-w * 0.24f, 0.77f, d * 0.24f), Quaternion.Euler(0f, 4f, 90f), oakMat);
        }

        private static void BuildFramingStage(Transform parent, BuildingType type, float r)
        {
            float w = r * 1.36f;
            float d = r * 1.24f;
            float h = type == BuildingType.DefenseTower ? 3.4f : (type == BuildingType.TownHall ? 2.9f : 1.95f);

            Material stoneMat = Palette.GetLit("StoneFoundation", Palette.GraniteLight, 0.22f, 0f, "stone", null, new Vector2(1.5f, 1.0f));
            Material stoneDark = Palette.GetLit("StoneTrim", Palette.GraniteDark, 0.18f, 0f, "stone");
            Material timberMat = Palette.GetLit("FrameOak", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("PlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");

            AddBatteredStonePlinth(parent, w + 0.22f, d + 0.22f, 0.44f, stoneDark);
            AddPart(parent, PrimitiveType.Cube, "PartialWalls", new Vector3(0f, 0.84f, 0f), new Vector3(w - 0.12f, 0.82f, d - 0.12f), Vector3.zero, plankMat);
            AddCornerQuoins(parent, Vector3.zero, w - 0.08f, d - 0.08f, 0.44f, 0.84f, 3, stoneMat);

            float cx = w * 0.45f;
            float cz = d * 0.45f;
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(parent, PrimitiveType.Cube, $"Post_{ix}_{iz}", new Vector3(ix * cx, 0.44f + h * 0.5f, iz * cz), new Vector3(0.20f, h, 0.20f), Vector3.zero, timberMat);
                    // Diagonal knee-brace timbers
                    AddPart(parent, PrimitiveType.Cube, $"KneeBraceX_{ix}_{iz}", new Vector3(ix * (cx - 0.24f), 0.44f + h - 0.26f, iz * cz), new Vector3(0.11f, 0.62f, 0.11f), new Vector3(0f, 0f, ix * -42f), timberMat);
                }
            }

            float topY = 0.44f + h;
            AddPart(parent, PrimitiveType.Cube, "TopPlateN", new Vector3(0f, topY, cz), new Vector3(w, 0.18f, 0.18f), Vector3.zero, timberMat);
            AddPart(parent, PrimitiveType.Cube, "TopPlateS", new Vector3(0f, topY, -cz), new Vector3(w, 0.18f, 0.18f), Vector3.zero, timberMat);
            AddPart(parent, PrimitiveType.Cube, "TopPlateE", new Vector3(cx, topY, 0f), new Vector3(0.18f, 0.18f, d), Vector3.zero, timberMat);
            AddPart(parent, PrimitiveType.Cube, "TopPlateW", new Vector3(-cx, topY, 0f), new Vector3(0.18f, 0.18f, d), Vector3.zero, timberMat);

            // Real triangular A-frame timber trusses & ridge beam
            float trussH = w * 0.42f;
            float halfW = w * 0.52f;
            float rafterLen = Mathf.Sqrt(halfW * halfW + trussH * trussH);
            float slopeDeg = Mathf.Atan2(trussH, halfW) * Mathf.Rad2Deg;
            for (int t = 0; t < 3; t++)
            {
                float tz = Mathf.Lerp(-cz * 0.85f, cz * 0.85f, t / 2f);
                AddPart(parent, PrimitiveType.Cube, $"TieBeam_{t}", new Vector3(0f, topY + 0.08f, tz), new Vector3(w * 0.96f, 0.13f, 0.13f), Vector3.zero, timberMat);
                AddPart(parent, PrimitiveType.Cube, $"KingPost_{t}", new Vector3(0f, topY + trussH * 0.5f, tz), new Vector3(0.13f, trussH, 0.13f), Vector3.zero, timberMat);
                AddPart(parent, PrimitiveType.Cube, $"RafterL_{t}", new Vector3(-halfW * 0.5f, topY + trussH * 0.5f, tz), new Vector3(rafterLen, 0.13f, 0.14f), new Vector3(0f, 0f, slopeDeg), timberMat);
                AddPart(parent, PrimitiveType.Cube, $"RafterR_{t}", new Vector3(halfW * 0.5f, topY + trussH * 0.5f, tz), new Vector3(rafterLen, 0.13f, 0.14f), new Vector3(0f, 0f, -slopeDeg), timberMat);
            }
            AddPart(parent, PrimitiveType.Cube, "RidgePole", new Vector3(0f, topY + trussH + 0.04f, 0f), new Vector3(0.15f, 0.15f, d + 0.25f), Vector3.zero, timberMat);

            // Wooden builder's ladder leaning against front wall
            AddPart(parent, PrimitiveType.Cube, "LadderRailL", new Vector3(w * 0.16f - 0.18f, 1.05f, -cz - 0.26f), new Vector3(0.07f, 2.2f, 0.07f), new Vector3(-16f, 0f, 0f), plankMat);
            AddPart(parent, PrimitiveType.Cube, "LadderRailR", new Vector3(w * 0.16f + 0.18f, 1.05f, -cz - 0.26f), new Vector3(0.07f, 2.2f, 0.07f), new Vector3(-16f, 0f, 0f), plankMat);
            for (int rIdx = 0; rIdx < 5; rIdx++)
            {
                float frac = (rIdx + 1) / 6f;
                AddPart(parent, PrimitiveType.Cube, $"Rung_{rIdx}", new Vector3(w * 0.16f, frac * 1.9f, -cz - 0.52f + frac * 0.45f), new Vector3(0.38f, 0.05f, 0.05f), Vector3.zero, timberMat);
            }
        }

        // ---- 1. TOWN HALL (Grand 2-Story Medieval Guildhall & Keep) ----

        private static void BuildTownHallComplete(BuildingVisualRefs refs, Color teamColor, Color teamLight)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneMat = Palette.GetLit("StoneLight", Palette.GraniteLight, 0.24f, 0f, "stone", null, new Vector2(1.8f, 1.2f));
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.20f, 0f, "stone", null, new Vector2(1.6f, 1.2f));
            Material plasterMat = Palette.GetLit("PlasterWarm", Palette.PlasterWarm, 0.20f, 0f, "plaster", null, new Vector2(1.5f, 1.5f));
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material oakPlank = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.28f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofTerracottaRich", Palette.RoofTerracottaRich, 0.32f, 0f, "terracotta_tiles", null, new Vector2(1.2f, 1.2f));
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.62f, 0f, null, Palette.WindowWarm * 0.48f);
            Material shutterMat = Palette.GetLit("ShutterGreen", Palette.ShutterGreen, 0.26f, 0f, "wood");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.26f, 0f, "cloth");
            Material bronzeMat = Palette.GetLit("BronzeBell", Palette.BronzeAged, 0.58f, 0.72f);
            Material goldMat = Palette.GetLit("GoldTrim", Palette.AccentGold, 0.58f, 0.55f);
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.46f, 0.65f, "wrought_iron");

            // Battered stone foundation + stepped grand staircase with stone balustrades
            AddBatteredStonePlinth(p, 5.95f, 5.05f, 0.56f, stoneDark);
            AddPart(p, PrimitiveType.Cube, "GrandStep1", new Vector3(0f, 0.13f, -2.66f), new Vector3(1.96f, 0.26f, 0.70f), Vector3.zero, stoneDark);
            AddPart(p, PrimitiveType.Cube, "GrandStep2", new Vector3(0f, 0.34f, -2.40f), new Vector3(1.62f, 0.30f, 0.50f), Vector3.zero, stoneMat);
            AddPart(p, PrimitiveType.Cube, "StairPierL", new Vector3(-0.98f, 0.32f, -2.56f), new Vector3(0.28f, 0.64f, 0.92f), Vector3.zero, stoneDark);
            AddPart(p, PrimitiveType.Cube, "StairPierR", new Vector3(0.98f, 0.32f, -2.56f), new Vector3(0.28f, 0.64f, 0.92f), Vector3.zero, stoneDark);
            AddLanternPost(p, new Vector3(-0.98f, 0.64f, -2.84f), ironMat, winMat);
            AddLanternPost(p, new Vector3(0.98f, 0.64f, -2.84f), ironMat, winMat);

            // Ground Story: Ashlar Stone Keep Base + Staggered Quoins
            AddPart(p, PrimitiveType.Cube, "LowerStoneWalls", new Vector3(0f, 1.44f, 0f), new Vector3(4.80f, 1.76f, 3.88f), Vector3.zero, stoneMat);
            AddCornerQuoins(p, Vector3.zero, 4.84f, 3.92f, 0.56f, 1.70f, 4, stoneDark);

            // Upper Story: Jettied Tudor Half-Timbered Hall supported on Carved Corbels
            AddPart(p, PrimitiveType.Cube, "JettyFloorPlate", new Vector3(0f, 2.34f, 0f), new Vector3(5.26f, 0.18f, 4.34f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "UpperWalls", new Vector3(0f, 2.98f, 0f), new Vector3(5.12f, 1.24f, 4.20f), Vector3.zero, plasterMat);

            Mesh corbelMesh = MedievalBuildingMeshFactory.CreateCorbelMesh(0.18f, 0.30f, 0.24f);
            for (int c = -2; c <= 2; c++)
            {
                float cx = c * 1.12f;
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"JettyCorbelF_{c}", corbelMesh, new Vector3(cx, 1.98f, -1.94f), Quaternion.Euler(0f, 180f, 0f), timberMat);
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"JettyCorbelB_{c}", corbelMesh, new Vector3(cx, 1.98f, 1.94f), Quaternion.identity, timberMat);
            }

            // Half-timber vertical posts, wall beams & Tudor cross bracing on all facades
            for (int ix = -2; ix <= 2; ix++)
            {
                float px = ix * 1.24f;
                if (ix == -2 || ix == 2) px = ix * 1.25f;
                AddPart(p, PrimitiveType.Cube, $"TudorPostF_{ix}", new Vector3(px, 2.98f, -2.09f), new Vector3(0.16f, 1.28f, 0.10f), Vector3.zero, timberMat);
                AddPart(p, PrimitiveType.Cube, $"TudorPostB_{ix}", new Vector3(px, 2.98f, 2.09f), new Vector3(0.16f, 1.28f, 0.10f), Vector3.zero, timberMat);
            }
            for (int iz = -1; iz <= 1; iz += 2)
            {
                AddPart(p, PrimitiveType.Cube, $"TudorSidePost_{iz}L", new Vector3(-2.55f, 2.98f, iz * 1.05f), new Vector3(0.10f, 1.28f, 0.16f), Vector3.zero, timberMat);
                AddPart(p, PrimitiveType.Cube, $"TudorSidePost_{iz}R", new Vector3(2.55f, 2.98f, iz * 1.05f), new Vector3(0.10f, 1.28f, 0.16f), Vector3.zero, timberMat);
            }
            AddPart(p, PrimitiveType.Cube, "EavePlateF", new Vector3(0f, 3.57f, -2.10f), new Vector3(5.20f, 0.16f, 0.14f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "EavePlateB", new Vector3(0f, 3.57f, 2.10f), new Vector3(5.20f, 0.16f, 0.14f), Vector3.zero, timberMat);
            // X-braces flanking upper window
            AddPart(p, PrimitiveType.Cube, "TudorBraceLF", new Vector3(-1.87f, 2.98f, -2.09f), new Vector3(0.12f, 1.48f, 0.08f), new Vector3(0f, 0f, 40f), timberMat);
            AddPart(p, PrimitiveType.Cube, "TudorBraceRF", new Vector3(1.87f, 2.98f, -2.09f), new Vector3(0.12f, 1.48f, 0.08f), new Vector3(0f, 0f, -40f), timberMat);

            // Arched Grand Oak Portal + Iron Straps + Gabled Entrance Canopy
            AddSculptedArchedPortal(p, new Vector3(0f, 0.56f, -1.94f), 1.46f, 1.56f, stoneDark, oakPlank, ironMat, bronzeMat);
            // Entrance porch pitched canopy on oak brackets
            MedievalBuildingMeshFactory.CreateMeshObject(p, "PorchCanopyRoof",
                MedievalBuildingMeshFactory.CreateGableRoofMesh(2.02f, 0.92f, 0.44f, 0.10f, 0.06f),
                new Vector3(0f, 1.98f, -2.28f), Quaternion.identity, roofMat);

            // Windows with timber frames & shutters
            AddMedievalWindow(p, new Vector3(-1.48f, 1.50f, -1.96f), Quaternion.identity, winMat, timberMat, shutterMat, true);
            AddMedievalWindow(p, new Vector3(1.48f, 1.50f, -1.96f), Quaternion.identity, winMat, timberMat, shutterMat, true);
            AddMedievalWindow(p, new Vector3(0f, 2.98f, -2.12f), Quaternion.identity, winMat, timberMat, shutterMat, false);
            AddMedievalWindow(p, new Vector3(-2.42f, 1.50f, 0f), Quaternion.Euler(0f, 90f, 0f), winMat, timberMat, shutterMat, true);
            AddMedievalWindow(p, new Vector3(2.42f, 1.50f, 0f), Quaternion.Euler(0f, -90f, 0f), winMat, timberMat, shutterMat, true);

            // Hanging Heraldic Faction Tapestries flanking upper window (vertical drop)
            Mesh hangBanner = MedievalBuildingMeshFactory.CreateWavingPennantMesh(0.98f, 0.34f, true);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "FacadeBannerL", hangBanner, new Vector3(-0.92f, 3.44f, -2.18f), Quaternion.Euler(0f, 0f, -90f), bannerMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "FacadeBannerR", hangBanner, new Vector3(0.92f, 3.44f, -2.18f), Quaternion.Euler(0f, 0f, -90f), bannerMat);

            // Grand Terracotta Gable Roof + Flush Gables + Crossed Bargeboards + Ridge Cap
            AddSculptedGableRoof(p, 3.58f, 5.75f, 4.72f, 1.62f, 0.15f, roofMat, timberMat, plasterMat);

            // Projecting Gable Dormer Windows seated cleanly on left (-X) and right (+X) roof slopes
            AddRoofDormer(p, new Vector3(-1.58f, 4.30f, -0.92f), Quaternion.Euler(0f, 90f, 0f), plasterMat, roofMat, timberMat, winMat);
            AddRoofDormer(p, new Vector3(-1.58f, 4.30f, 0.92f), Quaternion.Euler(0f, 90f, 0f), plasterMat, roofMat, timberMat, winMat);
            AddRoofDormer(p, new Vector3(1.58f, 4.30f, -0.92f), Quaternion.Euler(0f, -90f, 0f), plasterMat, roofMat, timberMat, winMat);
            AddRoofDormer(p, new Vector3(1.58f, 4.30f, 0.92f), Quaternion.Euler(0f, -90f, 0f), plasterMat, roofMat, timberMat, winMat);

            // Octagonal Bell Lantern & Concave Spire atop roof ridge (y=5.12..)
            AddPart(p, PrimitiveType.Cube, "BelfryBase", new Vector3(0f, 5.10f, 0f), new Vector3(1.06f, 0.56f, 1.06f), Vector3.zero, plasterMat);
            for (int b = 0; b < 4; b++)
            {
                float a = (b * 90f + 45f) * Mathf.Deg2Rad;
                AddPart(p, PrimitiveType.Cube, $"BelfryBaseTrim_{b}", new Vector3(Mathf.Cos(a) * 0.68f, 5.10f, Mathf.Sin(a) * 0.68f), new Vector3(0.11f, 0.58f, 0.11f), Vector3.zero, timberMat);
                AddPart(p, PrimitiveType.Cube, $"BelfryPost_{b}", new Vector3(Mathf.Cos(a) * 0.52f, 5.68f, Mathf.Sin(a) * 0.52f), new Vector3(0.12f, 0.72f, 0.12f), Vector3.zero, timberMat);
            }
            MedievalBuildingMeshFactory.CreateMeshObject(p, "BronzeTownBell",
                MedievalBuildingMeshFactory.CreateMedievalBellMesh(0.24f, 0.36f),
                new Vector3(0f, 5.44f, 0f), Quaternion.identity, bronzeMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "BelfrySpire",
                MedievalBuildingMeshFactory.CreatePyramidalSpireMesh(1.26f, 1.26f, 1.38f, 8, 0.18f),
                new Vector3(0f, 6.02f, 0f), Quaternion.identity, roofMat);
            AddPart(p, PrimitiveType.Cylinder, "SpireFinialRod", new Vector3(0f, 7.52f, 0f), new Vector3(0.04f, 0.24f, 0.04f), Vector3.zero, ironMat);
            AddPart(p, PrimitiveType.Sphere, "SpireOrb", new Vector3(0f, 7.64f, 0f), Vector3.one * 0.14f, Vector3.zero, goldMat);

            // Tapered Stone Hearth Chimney + Clay Chimney Pots + Smoke
            MedievalBuildingMeshFactory.CreateMeshObject(p, "StoneChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.92f, 0.92f, 0.58f, 0.58f, 5.05f),
                new Vector3(1.88f, 0.54f, 1.15f), Quaternion.identity, stoneDark);
            AddPart(p, PrimitiveType.Cylinder, "ChimneyPotL", new Vector3(1.76f, 5.68f, 1.15f), new Vector3(0.14f, 0.16f, 0.14f), Vector3.zero, roofMat);
            AddPart(p, PrimitiveType.Cylinder, "ChimneyPotR", new Vector3(2.00f, 5.68f, 1.15f), new Vector3(0.14f, 0.16f, 0.14f), Vector3.zero, roofMat);
            refs.ChimneySmoke = CreateChimneySmoke(p, new Vector3(1.88f, 5.88f, 1.15f));

            // Courtyard Goods: Spoked Wooden Supply Cart, Staved Oak Barrels & Flagpole
            AddStavedBarrel(p, new Vector3(-2.12f, 0.88f, -2.38f), oakPlank, ironMat);
            AddCrate(p, new Vector3(2.12f, 0.81f, -2.38f), oakPlank, timberMat);
            AddWoodenSupplyCart(p, new Vector3(-2.46f, 0f, -1.85f), Quaternion.Euler(0f, 24f, 0f), oakPlank, timberMat, ironMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(-2.45f, 0.56f, -2.18f), 4.65f, bannerMat, goldMat, ironMat);
        }

        // ---- 2. WOODCUTTER (Authentic Log Forester's Cabin) ----

        private static void BuildWoodcutterComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material logMat = Palette.GetLit("WoodcutterLog", Palette.OakPlankWarm, 0.24f, 0f, "wood");
            Material darkTimber = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.25f, 0f, "timber_beam");
            Material barkMat = Palette.GetLit("LogBark", Palette.BarkWarm, 0.18f, 0f, "bark");
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.18f, 0f, "stone");
            Material roofMat = Palette.GetLit("RoofCedarShakes", Palette.RoofCedarWarm, 0.30f, 0f, "cedar_shakes", null, new Vector2(1.2f, 1.2f));
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.62f, 0f, null, Palette.WindowWarm * 0.45f);
            Material shutterMat = Palette.GetLit("ShutterRed", Palette.ShutterRed, 0.26f, 0f, "wood");
            Material steelMat = Palette.GetLit("AxeSteel", Palette.SteelPolished, 0.65f, 0.78f);
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.46f, 0.65f, "wrought_iron");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.26f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);

            AddBatteredStonePlinth(p, 3.18f, 2.78f, 0.36f, stoneDark);

            // Interlocking round cabin log courses with projecting saddle-notched corners
            AddPart(p, PrimitiveType.Cube, "CabinCoreWall", new Vector3(-0.18f, 0.96f, 0.08f), new Vector3(2.14f, 1.20f, 1.88f), Vector3.zero, logMat);
            Mesh logX = MedievalUnitMeshFactory.CreateRoughLogMesh(0.125f, 2.46f, 9);
            Mesh logZ = MedievalUnitMeshFactory.CreateRoughLogMesh(0.125f, 2.18f, 9);
            for (int row = 0; row < 5; row++)
            {
                float y = 0.48f + row * 0.23f;
                Material mRow = (row % 2 == 0) ? barkMat : darkTimber;
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"LogFront_{row}", logX, new Vector3(-0.18f, y, -0.84f), Quaternion.Euler(0f, 0f, 90f), mRow);
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"LogBack_{row}", logX, new Vector3(-0.18f, y, 1.00f), Quaternion.Euler(0f, 0f, 90f), mRow);
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"LogLeft_{row}", logZ, new Vector3(-1.24f, y + 0.11f, 0.08f), Quaternion.Euler(90f, 0f, 0f), logMat);
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"LogRight_{row}", logZ, new Vector3(0.88f, y + 0.11f, 0.08f), Quaternion.Euler(90f, 0f, 0f), logMat);
            }

            // Recessed Arched Plank Door & Shuttered Window
            AddSculptedArchedPortal(p, new Vector3(-0.18f, 0.36f, -0.92f), 0.74f, 1.06f, darkTimber, logMat, ironMat, goldMat);
            AddMedievalWindow(p, new Vector3(-0.84f, 1.05f, -0.94f), Quaternion.identity, winMat, darkTimber, shutterMat, false);

            // Steep Cedar-Shake Gable Roof + Front & Side Overhang (clean timber plank gable)
            AddSculptedGableRoof(p, 1.66f, 2.86f, 2.46f, 1.12f, 0.14f, roofMat, darkTimber, logMat, new Vector3(-0.18f, 0f, 0.08f));

            // Timber Woodshed Lean-To along Right Side (+X) sheltering Split Cordwood Stacks
            AddPart(p, PrimitiveType.Cube, "ShedPostF", new Vector3(1.38f, 0.86f, -0.76f), new Vector3(0.11f, 1.04f, 0.11f), Vector3.zero, darkTimber);
            AddPart(p, PrimitiveType.Cube, "ShedPostB", new Vector3(1.38f, 0.86f, 0.78f), new Vector3(0.11f, 1.04f, 0.11f), Vector3.zero, darkTimber);
            AddPart(p, PrimitiveType.Cube, "ShedRoof", new Vector3(1.18f, 1.44f, 0.01f), new Vector3(0.86f, 0.10f, 1.82f), new Vector3(0f, 0f, -22f), roofMat);

            Mesh stackLog = MedievalUnitMeshFactory.CreateRoughLogMesh(0.105f, 0.62f, 8);
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 3 - r; c++)
                {
                    MedievalBuildingMeshFactory.CreateMeshObject(p, $"Cordwood_{r}_{c}", stackLog,
                        new Vector3(1.20f, 0.46f + r * 0.18f, -0.25f + c * 0.22f + r * 0.11f),
                        Quaternion.Euler(0f, 6f, 90f), (c + r) % 2 == 0 ? barkMat : logMat);
                }
            }

            // Wooden Sawhorse holding Half-Cut Beam + Oak Chopping Block with Sculpted Bearded Felling Axe
            MedievalBuildingMeshFactory.CreateMeshObject(p, "Sawhorse",
                MedievalBuildingMeshFactory.CreateWoodenSawhorseMesh(0.76f, 0.44f),
                new Vector3(-1.12f, 0.36f, -1.08f), Quaternion.Euler(0f, 25f, 0f), darkTimber);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "SawLog", stackLog,
                new Vector3(-1.12f, 0.88f, -1.08f), Quaternion.Euler(0f, 25f, 90f), logMat);

            AddPart(p, PrimitiveType.Cylinder, "ChoppingBlock", new Vector3(0.56f, 0.56f, -1.18f), new Vector3(0.42f, 0.22f, 0.42f), Vector3.zero, barkMat);
            var axeAnchor = CreateChild(p, "EmbeddedAxe");
            axeAnchor.transform.localPosition = new Vector3(0.58f, 0.80f, -1.16f);
            axeAnchor.transform.localRotation = Quaternion.Euler(-48f, -35f, 12f);
            MedievalBuildingMeshFactory.CreateMeshObject(axeAnchor.transform, "AxeHaft",
                MedievalUnitMeshFactory.CreateShapedHaftMesh(0.48f, 0.024f), new Vector3(0f, 0f, -0.24f), Quaternion.identity, logMat);
            MedievalBuildingMeshFactory.CreateMeshObject(axeAnchor.transform, "AxeHead",
                MedievalUnitMeshFactory.CreateBeardedAxeBladeMesh(), Vector3.zero, Quaternion.Euler(0f, 0f, 180f), steelMat);

            // Tapered Stone Hearth Chimney + Smoke
            MedievalBuildingMeshFactory.CreateMeshObject(p, "StoneChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.54f, 0.54f, 0.36f, 0.36f, 2.75f),
                new Vector3(0.62f, 0.36f, 0.52f), Quaternion.identity, stoneDark);
            refs.ChimneySmoke = CreateChimneySmoke(p, new Vector3(0.62f, 3.22f, 0.52f));
            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.42f, 0.36f, 1.15f), 2.75f, bannerMat, goldMat, ironMat);
        }

        // ---- 3. STONE QUARRY (Master Mason's Lodge & Treadwheel Crane) ----

        private static void BuildStoneQuarryComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneLight = Palette.GetLit("StoneLight", Palette.GraniteLight, 0.24f, 0f, "stone", null, new Vector2(1.5f, 1.1f));
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.19f, 0f, "stone", null, new Vector2(1.4f, 1.1f));
            Material rockMat = Palette.GetLit("QuarryRawRock", Palette.GraniteMid, 0.20f, 0f, "rock");
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofSlateDeep", Palette.RoofSlateDeep, 0.34f, 0f, "slate_shingles", null, new Vector2(1.2f, 1.2f));
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.46f, 0.65f, "wrought_iron");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.26f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);

            AddBatteredStonePlinth(p, 3.55f, 3.15f, 0.36f, stoneDark);

            // Low Back Retaining Wall of Beveled Ashlar Blocks
            Mesh retainBlock = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.76f, 0.36f, 0.28f, 0.03f);
            for (int i = -1; i <= 1; i++)
            {
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"RetainingWall_{i}", retainBlock, new Vector3(i * 0.80f, 0.54f, 1.38f), Quaternion.identity, i == 0 ? stoneLight : stoneDark);
            }

            // Ashlar Masonry Workshop Shed with Quoins, Arched Portal & Slate Roof
            AddPart(p, PrimitiveType.Cube, "ShedWall", new Vector3(-0.72f, 0.96f, 0.18f), new Vector3(1.56f, 1.20f, 1.76f), Vector3.zero, stoneLight);
            AddCornerQuoins(p, new Vector3(-0.72f, 0f, 0.18f), 1.58f, 1.78f, 0.36f, 1.16f, 3, stoneDark);
            AddSculptedArchedPortal(p, new Vector3(-0.72f, 0.36f, -0.71f), 0.78f, 0.94f, stoneDark, plankMat, ironMat, goldMat);
            AddSculptedGableRoof(p, 1.58f, 1.92f, 2.08f, 0.82f, 0.13f, roofMat, timberMat, stoneLight, new Vector3(-0.72f, 0f, 0.18f));

            // Tapered Stone Forge Chimney
            MedievalBuildingMeshFactory.CreateMeshObject(p, "ForgeChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.46f, 0.46f, 0.30f, 0.30f, 2.38f),
                new Vector3(-1.22f, 0.36f, 0.68f), Quaternion.identity, stoneDark);
            refs.ChimneySmoke = CreateChimneySmoke(p, new Vector3(-1.22f, 2.84f, 0.68f));

            // Raw Sculpted Granite Boulder & Neatly Cut Beveled Ashlar Blocks
            Mesh rawMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(401, 0.46f, 0.46f, 0.42f, 0.24f, 0.32f);
            ToyTerrainMeshFactory.CreateMeshObject(p, "RawGraniteBoulder", rawMesh, new Vector3(0.45f, 0.36f, -0.84f), Quaternion.Euler(0f, 28f, 0f), rockMat);

            Mesh cutMesh = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.48f, 0.36f, 0.42f, 0.035f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "CutStone1", cutMesh, new Vector3(1.14f, 0.54f, -0.78f), Quaternion.Euler(0f, 18f, 0f), stoneLight);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "CutStone2", cutMesh, new Vector3(1.18f, 0.54f, -0.28f), Quaternion.Euler(0f, -12f, 0f), stoneLight);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "CutStone3", cutMesh, new Vector3(1.16f, 0.88f, -0.52f), Quaternion.Euler(0f, 8f, 0f), stoneDark);

            // Authentic Medieval Swivel Jib Crane with Windlass Wheel & Hanging Dressed Block (CranePivot animated)
            var craneObj = CreateChild(p, "CranePivot");
            craneObj.transform.localPosition = new Vector3(0.76f, 0.36f, 0.52f);
            refs.CranePivot = craneObj.transform;

            AddPart(craneObj.transform, PrimitiveType.Cylinder, "CraneMast", new Vector3(0f, 1.36f, 0f), new Vector3(0.22f, 1.36f, 0.22f), Vector3.zero, timberMat);
            AddPart(craneObj.transform, PrimitiveType.Cube, "CraneJib", new Vector3(0.64f, 2.48f, 0f), new Vector3(1.72f, 0.16f, 0.16f), new Vector3(0f, 0f, 14f), plankMat);
            AddPart(craneObj.transform, PrimitiveType.Cube, "CraneStrut", new Vector3(0.42f, 2.02f, 0f), new Vector3(0.95f, 0.12f, 0.12f), new Vector3(0f, 0f, 45f), timberMat);
            // Spoked windlass drum wheel mounted on side of crane mast
            MedievalBuildingMeshFactory.CreateMeshObject(craneObj.transform, "WindlassWheel",
                MedievalBuildingMeshFactory.CreateSpokedWheelMesh(0.38f, 0.06f, 0.09f, 8),
                new Vector3(0.08f, 0.96f, 0.16f), Quaternion.Euler(0f, 90f, 0f), plankMat);
            AddPart(craneObj.transform, PrimitiveType.Cylinder, "PulleyBlock", new Vector3(1.28f, 2.52f, 0f), new Vector3(0.14f, 0.05f, 0.14f), new Vector3(90f, 0f, 0f), ironMat);
            AddPart(craneObj.transform, PrimitiveType.Cylinder, "CraneRope", new Vector3(1.28f, 1.92f, 0f), new Vector3(0.035f, 0.62f, 0.035f), Vector3.zero, Palette.GetLit("Rope", Palette.StrawGold, 0.22f, 0f, "cloth"));
            MedievalBuildingMeshFactory.CreateMeshObject(craneObj.transform, "HangingBlock",
                MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.42f, 0.36f, 0.42f, 0.035f),
                new Vector3(1.28f, 1.18f, 0f), Quaternion.identity, stoneLight);

            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.44f, 0.36f, 1.24f), 2.65f, bannerMat, goldMat, ironMat);
        }

        // ---- 4. HUNTER'S LODGE (Woodland Ranger's Cottage) ----

        private static void BuildHunterLodgeComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.18f, 0f, "stone");
            Material plasterMat = Palette.GetLit("PlasterAged", Palette.PlasterAged, 0.20f, 0f, "plaster");
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofMossSlate", Palette.RoofMossSlate, 0.28f, 0f, "cedar_shakes", null, new Vector2(1.2f, 1.2f));
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.62f, 0f, null, Palette.WindowWarm * 0.45f);
            Material shutterMat = Palette.GetLit("ShutterGreen", Palette.ShutterGreen, 0.25f, 0f, "wood");
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.46f, 0.65f, "wrought_iron");
            Material leatherMat = Palette.GetLit("TanHide", Palette.LeatherTanned, 0.26f, 0f, "leather");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.26f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);

            AddBatteredStonePlinth(p, 3.35f, 2.95f, 0.36f, stoneDark);
            AddPart(p, PrimitiveType.Cube, "CabinWalls", new Vector3(0f, 0.96f, 0.16f), new Vector3(2.42f, 1.20f, 1.96f), Vector3.zero, plasterMat);

            // Half-timber posts & diagonal woodland braces on front & sides
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cube, $"FramePost_{ix}_{iz}", new Vector3(ix * 1.18f, 0.96f, 0.16f + iz * 0.96f), new Vector3(0.14f, 1.24f, 0.14f), Vector3.zero, timberMat);
                }
            }

            AddSculptedArchedPortal(p, new Vector3(0f, 0.36f, -0.89f), 0.74f, 1.04f, timberMat, plankMat, ironMat, goldMat);
            AddMedievalWindow(p, new Vector3(-0.78f, 1.04f, -0.84f), Quaternion.identity, winMat, timberMat, shutterMat, false);

            // Sculpted Stag-Head & Forked-Antler Trophy Mount proud of lintel above doorway
            var trophy = CreateChild(p, "StagTrophy");
            trophy.transform.localPosition = new Vector3(0f, 1.60f, -0.98f);
            trophy.transform.localRotation = Quaternion.Euler(-12f, 180f, 0f);
            trophy.transform.localScale = Vector3.one * 0.92f;
            Material deerMat = Palette.GetLit("DeerCoat", Palette.DeerCoatRich, 0.26f, 0f);
            Material antlerMat = Palette.GetLit("AntlerBone", Palette.AntlerBone, 0.32f, 0f);
            ToyTerrainMeshFactory.CreateMeshObject(trophy.transform, "StagHead", ToyTerrainMeshFactory.CreateSculptedDeerHeadMesh(), Vector3.zero, Quaternion.identity, deerMat);
            ToyTerrainMeshFactory.CreateMeshObject(trophy.transform, "AntlerL", ToyTerrainMeshFactory.CreateDeerAntlerMesh(true), new Vector3(-0.04f, 0.05f, -0.02f), Quaternion.identity, antlerMat);
            ToyTerrainMeshFactory.CreateMeshObject(trophy.transform, "AntlerR", ToyTerrainMeshFactory.CreateDeerAntlerMesh(false), new Vector3(0.04f, 0.05f, -0.02f), Quaternion.identity, antlerMat);

            AddSculptedGableRoof(p, 1.56f, 2.94f, 2.52f, 1.12f, 0.14f, roofMat, timberMat, plasterMat, new Vector3(0f, 0f, 0.16f));

            // Woven Straw Archery Butt on Wooden Tripod + Stuck Feathered Arrows
            AddPart(p, PrimitiveType.Cylinder, "TargetLegL", new Vector3(1.28f, 0.50f, -0.78f), new Vector3(0.07f, 0.52f, 0.07f), new Vector3(12f, 0f, 8f), timberMat);
            AddPart(p, PrimitiveType.Cylinder, "TargetLegR", new Vector3(1.52f, 0.50f, -0.78f), new Vector3(0.07f, 0.52f, 0.07f), new Vector3(12f, 0f, -8f), timberMat);
            AddPart(p, PrimitiveType.Cylinder, "TargetStraw", new Vector3(1.40f, 0.88f, -0.86f), new Vector3(0.56f, 0.09f, 0.56f), new Vector3(78f, -25f, 0f), Palette.GetLit("TargetWicker", Palette.StrawGold, 0.22f, 0f, "wicker"));
            AddPart(p, PrimitiveType.Cylinder, "TargetBull", new Vector3(1.36f, 0.88f, -0.92f), new Vector3(0.22f, 0.10f, 0.22f), new Vector3(78f, -25f, 0f), Palette.GetLit("Bull", Palette.TeamRed, 0.22f, 0f));
            AddPart(p, PrimitiveType.Cylinder, "StuckArrow", new Vector3(1.32f, 0.90f, -1.08f), new Vector3(0.025f, 0.24f, 0.025f), new Vector3(82f, -20f, 0f), plankMat);

            // Leather Tanning Rack & Hanging Cast-Iron Cauldron over Cobble Fire Hearth
            AddPart(p, PrimitiveType.Cube, "TanPostL", new Vector3(-1.38f, 0.78f, 0.10f), new Vector3(0.08f, 0.84f, 0.08f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "TanPostR", new Vector3(-1.38f, 0.78f, 0.82f), new Vector3(0.08f, 0.84f, 0.08f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "TanBar", new Vector3(-1.38f, 1.18f, 0.46f), new Vector3(0.07f, 0.07f, 0.82f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "TanHide", new Vector3(-1.38f, 0.84f, 0.46f), new Vector3(0.04f, 0.56f, 0.58f), Vector3.zero, leatherMat);

            Vector3 hearthCenter = new Vector3(-1.14f, 0.36f, -0.96f);
            Material cobbleMat = Palette.GetLit("HearthCobble", Palette.GraniteDark, 0.16f, 0f, "rock");
            for (int c = 0; c < 7; c++)
            {
                float ang = (c / 7f) * Mathf.PI * 2f;
                Vector3 sp = hearthCenter + new Vector3(Mathf.Cos(ang) * 0.26f, 0f, Mathf.Sin(ang) * 0.24f);
                Mesh stoneMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(710 + c, 0.095f, 0.085f, 0.085f, 0.25f, 0.30f);
                ToyTerrainMeshFactory.CreateMeshObject(p, $"HearthStone_{c}", stoneMesh, sp, Quaternion.Euler(0f, c * 50f, 0f), cobbleMat);
            }
            AddPart(p, PrimitiveType.Sphere, "EmberGlow", hearthCenter + Vector3.up * 0.07f, new Vector3(0.24f, 0.12f, 0.24f), Vector3.zero, Palette.GetLit("Ember", Palette.AccentGold, 0.45f, 0f, null, Palette.RoofTerracotta * 1.15f));
            for (int leg = 0; leg < 3; leg++)
            {
                float la = (leg / 3f) * Mathf.PI * 2f + 0.4f;
                AddPart(p, PrimitiveType.Cylinder, $"TripodLeg_{leg}", hearthCenter + new Vector3(Mathf.Cos(la) * 0.14f, 0.32f, Mathf.Sin(la) * 0.14f), new Vector3(0.03f, 0.36f, 0.03f), new Vector3(Mathf.Sin(la) * -22f, 0f, Mathf.Cos(la) * 22f), timberMat);
            }
            MedievalBuildingMeshFactory.CreateMeshObject(p, "IronCauldron",
                MedievalBuildingMeshFactory.CreateCauldronMesh(0.18f, 0.26f),
                hearthCenter + Vector3.up * 0.22f, Quaternion.identity, ironMat);

            // Tapered Stone Hearth Chimney + Smoke
            MedievalBuildingMeshFactory.CreateMeshObject(p, "StoneChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.54f, 0.54f, 0.38f, 0.38f, 2.75f),
                new Vector3(0.84f, 0.36f, 0.54f), Quaternion.identity, stoneDark);
            refs.ChimneySmoke = CreateChimneySmoke(p, new Vector3(0.84f, 3.22f, 0.54f));
            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.40f, 0.36f, 1.18f), 2.75f, bannerMat, goldMat, ironMat);
        }

        // ---- 5. FARM (Picturesque Medieval Thatch Farmhouse & Threshing Barn) ----

        private static void BuildFarmComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.18f, 0f, "stone");
            Material stoneLight = Palette.GetLit("StoneLight", Palette.GraniteLight, 0.22f, 0f, "stone");
            Material plasterMat = Palette.GetLit("PlasterWarm", Palette.PlasterWarm, 0.20f, 0f, "plaster");
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material thatchMat = Palette.GetLit("RoofThatchRich", Palette.ThatchGolden, 0.20f, 0f, "thatch", null, new Vector2(1.4f, 1.4f));
            Material ridgeThatchMat = Palette.GetLit("RoofThatchShadow", Palette.ThatchShadow, 0.18f, 0f, "thatch");
            Material wheatMat = Palette.GetLit("WheatSheafGold", Palette.WheatAmber, 0.22f, 0f, "thatch");
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.62f, 0f, null, Palette.WindowWarm * 0.45f);
            Material shutterMat = Palette.GetLit("ShutterGreen", Palette.ShutterGreen, 0.26f, 0f, "wood");
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.46f, 0.65f, "wrought_iron");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.26f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);

            AddBatteredStonePlinth(p, 3.85f, 3.35f, 0.38f, stoneDark);
            AddPart(p, PrimitiveType.Cube, "BarnWalls", new Vector3(-0.24f, 1.04f, 0.14f), new Vector3(2.82f, 1.34f, 2.32f), Vector3.zero, plasterMat);
            AddCornerQuoins(p, new Vector3(-0.24f, 0f, 0.14f), 2.84f, 2.34f, 0.38f, 1.28f, 3, stoneLight);

            // Heavy Tudor framing on Barn front
            AddPart(p, PrimitiveType.Cube, "BarnBeamMid", new Vector3(-0.24f, 1.66f, -1.03f), new Vector3(2.84f, 0.14f, 0.10f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "BarnPostL", new Vector3(-1.58f, 1.04f, -1.03f), new Vector3(0.14f, 1.34f, 0.10f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "BarnPostR", new Vector3(1.10f, 1.04f, -1.03f), new Vector3(0.14f, 1.34f, 0.10f), Vector3.zero, timberMat);

            // Arched Double Barn Carriage Doors + Iron Strap Hinges
            AddSculptedArchedPortal(p, new Vector3(-0.18f, 0.38f, -1.03f), 1.32f, 1.18f, timberMat, plankMat, ironMat, goldMat);
            AddPart(p, PrimitiveType.Cube, "DoubleDoorSeam", new Vector3(-0.18f, 0.88f, -1.05f), new Vector3(0.05f, 0.96f, 0.04f), Vector3.zero, timberMat);

            AddMedievalWindow(p, new Vector3(-1.22f, 1.14f, -1.04f), Quaternion.identity, winMat, timberMat, shutterMat, false);

            // Thick Golden Reed-Thatch Gable Roof + Projecting Hayloft Dormer with Pulley & Hanging Sheaf
            AddSculptedGableRoof(p, 1.72f, 3.38f, 2.78f, 1.28f, 0.20f, thatchMat, ridgeThatchMat, plasterMat, new Vector3(-0.24f, 0f, 0.14f));
            AddPart(p, PrimitiveType.Cube, "HayloftDoor", new Vector3(-0.24f, 2.18f, -1.16f), new Vector3(0.56f, 0.56f, 0.08f), Vector3.zero, plankMat);
            AddPart(p, PrimitiveType.Cube, "HoistBeam", new Vector3(-0.24f, 2.66f, -1.28f), new Vector3(0.12f, 0.12f, 0.62f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cylinder, "HoistRope", new Vector3(-0.24f, 2.38f, -1.52f), new Vector3(0.025f, 0.28f, 0.025f), Vector3.zero, Palette.GetLit("Rope", Palette.StrawGold, 0.2f, 0f));
            MedievalBuildingMeshFactory.CreateMeshObject(p, "HoistSheaf",
                MedievalBuildingMeshFactory.CreateTiedWheatSheafMesh(0.16f, 0.40f),
                new Vector3(-0.24f, 1.88f, -1.52f), Quaternion.identity, wheatMat);

            // Open Wagon Lean-To Sheltering Tied Hourglass Wheat Sheaves & 2-Wheeled Grain Cart
            AddPart(p, PrimitiveType.Cube, "LeanPost1", new Vector3(1.52f, 0.88f, -0.92f), new Vector3(0.12f, 1.04f, 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "LeanPost2", new Vector3(1.52f, 0.88f, 0.86f), new Vector3(0.12f, 1.04f, 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "LeanThatchRoof", new Vector3(1.36f, 1.48f, -0.02f), new Vector3(0.96f, 0.14f, 2.15f), new Vector3(0f, 0f, -20f), thatchMat);

            Mesh sheafMesh = MedievalBuildingMeshFactory.CreateTiedWheatSheafMesh(0.21f, 0.56f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "WheatSheaf1", sheafMesh, new Vector3(1.36f, 0.38f, -0.28f), Quaternion.Euler(0f, 12f, 0f), wheatMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "WheatSheaf2", sheafMesh, new Vector3(1.36f, 0.38f, 0.30f), Quaternion.Euler(0f, -18f, 0f), wheatMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "WheatSheaf3", sheafMesh, new Vector3(1.42f, 0.38f, 0.82f), Quaternion.Euler(4f, 40f, 0f), wheatMat);

            AddWoodenSupplyCart(p, new Vector3(-1.38f, 0f, -1.52f), Quaternion.Euler(0f, 34f, 0f), plankMat, timberMat, ironMat);
            AddStavedBarrel(p, new Vector3(1.38f, 0.65f, -1.24f), plankMat, ironMat);

            MedievalBuildingMeshFactory.CreateMeshObject(p, "FarmChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.50f, 0.50f, 0.36f, 0.36f, 2.78f),
                new Vector3(-1.12f, 0.38f, 0.68f), Quaternion.identity, stoneDark);
            refs.ChimneySmoke = CreateChimneySmoke(p, new Vector3(-1.12f, 3.24f, 0.68f));
            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.62f, 0.38f, 1.28f), 2.95f, bannerMat, goldMat, ironMat);
        }

        // ---- 6. FISHERMAN'S HUT (Riverside Angler's Cottage & Wooden Skiff) ----

        private static void BuildFishermanHutComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.18f, 0f, "stone");
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("WeatheredPlanks", Palette.OakWeathered, 0.26f, 0f, "wood");
            Material deckMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.25f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofTealSlate", Palette.RoofTealSlate, 0.32f, 0f, "slate_shingles", null, new Vector2(1.2f, 1.2f));
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.64f, 0f, null, Palette.WindowWarm * 0.48f);
            Material shutterMat = Palette.GetLit("ShutterGreen", Palette.ShutterGreen, 0.26f, 0f, "wood");
            Material fishMat = Palette.GetLit("DryFish", Palette.FishSilverBlue, 0.56f, 0.12f);
            Material fishFinMat = Palette.GetLit("DryFishFin", Palette.FishCoralFin, 0.34f, 0f);
            Material wickerMat = Palette.GetLit("WickerTrap", Palette.StrawGold, 0.22f, 0f, "wicker");
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.46f, 0.65f, "wrought_iron");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.26f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);

            AddBatteredStonePlinth(p, 3.25f, 2.85f, 0.36f, stoneDark);
            AddPart(p, PrimitiveType.Cube, "PierDeck", new Vector3(-0.10f, 0.40f, -0.02f), new Vector3(3.05f, 0.10f, 2.68f), Vector3.zero, deckMat);

            // Weathered Plank Cabin with Corner Timber Pilings
            AddPart(p, PrimitiveType.Cube, "CabinWalls", new Vector3(-0.18f, 1.00f, 0.14f), new Vector3(2.26f, 1.18f, 1.94f), Vector3.zero, plankMat);
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cylinder, $"CornerPiling_{ix}_{iz}", new Vector3(-0.18f + ix * 1.12f, 0.98f, 0.14f + iz * 0.96f), new Vector3(0.14f, 0.64f, 0.14f), Vector3.zero, timberMat);
                }
            }

            AddSculptedArchedPortal(p, new Vector3(-0.18f, 0.42f, -0.84f), 0.72f, 1.00f, timberMat, deckMat, ironMat, goldMat);
            AddMedievalWindow(p, new Vector3(-0.84f, 1.06f, -0.85f), Quaternion.identity, winMat, timberMat, shutterMat, true);
            AddLanternPost(p, new Vector3(0.32f, 0.44f, -0.98f), ironMat, winMat);

            AddSculptedGableRoof(p, 1.56f, 2.76f, 2.48f, 1.10f, 0.13f, roofMat, timberMat, plankMat, new Vector3(-0.18f, 0f, 0.14f));

            // Planked River Rowboat / Skiff on Wooden Cradles beside Hut (+X side) + Carved Oars
            MedievalBuildingMeshFactory.CreateMeshObject(p, "CradleF",
                MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.56f, 0.12f, 0.12f, 0.02f),
                new Vector3(1.26f, 0.50f, -0.10f), Quaternion.identity, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "CradleB",
                MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.56f, 0.12f, 0.12f, 0.02f),
                new Vector3(1.26f, 0.50f, 0.76f), Quaternion.identity, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "RiverSkiff",
                MedievalBuildingMeshFactory.CreateWoodenSkiffMesh(1.58f, 0.66f, 0.34f),
                new Vector3(1.26f, 0.54f, 0.34f), Quaternion.Euler(0f, -6f, 0f), deckMat);

            AddPart(p, PrimitiveType.Cylinder, "OarShaft", new Vector3(0.84f, 0.94f, -0.86f), new Vector3(0.04f, 0.66f, 0.04f), new Vector3(-16f, 0f, 14f), timberMat);
            AddPart(p, PrimitiveType.Cube, "OarBlade", new Vector3(0.98f, 0.48f, -0.96f), new Vector3(0.16f, 0.34f, 0.03f), new Vector3(-16f, 0f, 14f), deckMat);

            // Wooden Fish-Drying Rack forward-right with 3 Sculpted Silver-Blue Trout + Wicker Trap + Barrel
            AddPart(p, PrimitiveType.Cylinder, "RackPostL", new Vector3(1.14f, 0.88f, -1.04f), new Vector3(0.07f, 0.44f, 0.07f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cylinder, "RackPostR", new Vector3(1.14f, 0.88f, -0.36f), new Vector3(0.07f, 0.44f, 0.07f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cylinder, "RackBar", new Vector3(1.14f, 1.30f, -0.70f), new Vector3(0.05f, 0.42f, 0.05f), new Vector3(90f, 0f, 0f), deckMat);

            Mesh fishBody = ToyTerrainMeshFactory.CreateFishBodyMesh(0.36f, 0.12f, 0.09f);
            Mesh fishTail = ToyTerrainMeshFactory.CreateFishTailFinMesh(0.11f);
            for (int f = 0; f < 3; f++)
            {
                float fz = -0.92f + f * 0.22f;
                var fishHolder = CreateChild(p, $"DryTrout_{f}");
                fishHolder.transform.localPosition = new Vector3(1.14f, 1.06f, fz);
                fishHolder.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ToyTerrainMeshFactory.CreateMeshObject(fishHolder.transform, "Body", fishBody, Vector3.zero, Quaternion.identity, fishMat);
                ToyTerrainMeshFactory.CreateMeshObject(fishHolder.transform, "Tail", fishTail, new Vector3(0f, 0f, -0.17f), Quaternion.identity, fishFinMat);
            }

            MedievalBuildingMeshFactory.CreateMeshObject(p, "WickerTrap1",
                MedievalBuildingMeshFactory.CreateWickerTrapMesh(0.16f, 0.44f),
                new Vector3(1.06f, 0.56f, 0.96f), Quaternion.Euler(90f, 22f, 0f), wickerMat);
            AddStavedBarrel(p, new Vector3(-1.12f, 0.72f, -0.94f), deckMat, ironMat);

            MedievalBuildingMeshFactory.CreateMeshObject(p, "HutChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.46f, 0.46f, 0.30f, 0.30f, 2.55f),
                new Vector3(-0.82f, 0.42f, 0.54f), Quaternion.identity, stoneDark);
            refs.ChimneySmoke = CreateChimneySmoke(p, new Vector3(-0.82f, 3.06f, 0.54f));
            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.38f, 0.36f, 1.16f), 2.75f, bannerMat, goldMat, ironMat);
        }

        // ---- 7. BARRACKS (Fortified Medieval Garrison Hall & Armory) ----

        private static void BuildBarracksComplete(BuildingVisualRefs refs, Color teamColor, Color teamLight)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneLight = Palette.GetLit("StoneLight", Palette.GraniteLight, 0.24f, 0f, "stone", null, new Vector2(1.6f, 1.1f));
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.19f, 0f, "stone", null, new Vector2(1.5f, 1.1f));
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofSlateDeep", Palette.RoofSlateDeep, 0.34f, 0f, "slate_shingles", null, new Vector2(1.2f, 1.2f));
            Material plasterMat = Palette.GetLit("PlasterAged", Palette.PlasterAged, 0.20f, 0f, "plaster");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.26f, 0f, "cloth");
            Material stripeMat = Palette.GetLit("AwningStripe", teamColor, 0.26f, 0f, "stripe");
            Material steelMat = Palette.GetLit("SteelPolished", Palette.SteelPolished, 0.64f, 0.78f);
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.46f, 0.65f, "wrought_iron");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);
            Material slitMat = Palette.GetLit("ArrowSlit", Palette.EyeInk, 0.1f, 0f);
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.62f, 0f, null, Palette.WindowWarm * 0.45f);

            AddBatteredStonePlinth(p, 4.55f, 3.75f, 0.44f, stoneDark);

            // Lower Ashlar Masonry Keep + Quoins + Arched Portcullis Gatehouse Entrance
            AddPart(p, PrimitiveType.Cube, "HallBody", new Vector3(-0.36f, 1.14f, 0.20f), new Vector3(3.12f, 1.40f, 2.44f), Vector3.zero, stoneLight);
            AddCornerQuoins(p, new Vector3(-0.36f, 0f, 0.20f), 3.14f, 2.46f, 0.44f, 1.38f, 4, stoneDark);
            AddSculptedArchedPortal(p, new Vector3(-0.36f, 0.44f, -1.03f), 1.14f, 1.22f, stoneDark, plankMat, ironMat, goldMat);
            // Iron portcullis grille peeking under top of arch
            for (int px = -1; px <= 1; px++)
            {
                AddPart(p, PrimitiveType.Cube, $"PortcullisBar_{px}", new Vector3(-0.36f + px * 0.20f, 1.24f, -1.07f), new Vector3(0.04f, 0.44f, 0.04f), Vector3.zero, ironMat);
            }
            AddPart(p, PrimitiveType.Cube, "PortcullisCross", new Vector3(-0.36f, 1.16f, -1.07f), new Vector3(0.72f, 0.04f, 0.04f), Vector3.zero, ironMat);

            // Arrow slits + Guardhouse half-timbered upper loft
            AddPart(p, PrimitiveType.Cube, "BarracksSlitL", new Vector3(-1.38f, 1.26f, -1.03f), new Vector3(0.14f, 0.48f, 0.08f), Vector3.zero, slitMat);
            AddPart(p, PrimitiveType.Cube, "BarracksSlitR", new Vector3(0.66f, 1.26f, -1.03f), new Vector3(0.14f, 0.48f, 0.08f), Vector3.zero, slitMat);

            AddPart(p, PrimitiveType.Cube, "GuardLoftJetty", new Vector3(-0.36f, 1.88f, 0.20f), new Vector3(3.32f, 0.14f, 2.64f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "GuardLoftWalls", new Vector3(-0.36f, 2.18f, 0.20f), new Vector3(3.22f, 0.56f, 2.54f), Vector3.zero, plasterMat);

            AddSculptedGableRoof(p, 2.44f, 3.60f, 2.94f, 1.18f, 0.14f, roofMat, timberMat, plasterMat, new Vector3(-0.36f, 0f, 0.20f));
            AddRoofDormer(p, new Vector3(-1.02f, 3.06f, 0.20f), Quaternion.Euler(0f, 90f, 0f), plasterMat, roofMat, timberMat, winMat);

            // Heraldic Heater Shields Mounted cleanly below Jetty on Stone Facade + Tapered Hearth Chimney
            Mesh shieldMesh = MedievalBuildingMeshFactory.CreateHeaterShieldMesh(0.42f, 0.52f, 0.06f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "WallShieldL", shieldMesh, new Vector3(-1.38f, 1.48f, -1.08f), Quaternion.identity, bannerMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "WallShieldR", shieldMesh, new Vector3(0.66f, 1.48f, -1.08f), Quaternion.identity, bannerMat);

            MedievalBuildingMeshFactory.CreateMeshObject(p, "BarracksChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.56f, 0.56f, 0.38f, 0.38f, 3.35f),
                new Vector3(-1.46f, 0.44f, 0.96f), Quaternion.identity, stoneDark);
            refs.ChimneySmoke = CreateChimneySmoke(p, new Vector3(-1.46f, 3.88f, 0.96f));

            // Striped Training Pavilion Awning on Right Side (+X) + Forged Anvil
            AddPart(p, PrimitiveType.Cube, "AwningPost1", new Vector3(1.88f, 1.06f, -0.88f), new Vector3(0.14f, 1.42f, 0.14f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "AwningPost2", new Vector3(1.88f, 1.06f, 1.04f), new Vector3(0.14f, 1.42f, 0.14f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "AwningRoof", new Vector3(1.52f, 1.78f, 0.08f), new Vector3(1.16f, 0.10f, 2.25f), new Vector3(0f, 0f, -18f), stripeMat);

            AddPart(p, PrimitiveType.Cylinder, "AnvilStump", new Vector3(1.56f, 0.58f, 0.62f), new Vector3(0.32f, 0.16f, 0.32f), Vector3.zero, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "ForgeAnvil",
                MedievalBuildingMeshFactory.CreateAnvilMesh(0.54f, 0.30f),
                new Vector3(1.56f, 0.72f, 0.62f), Quaternion.Euler(0f, -35f, 0f), ironMat);

            // Armored Straw Training Quintain / Pell (TrainingDummyPivot preserved)
            var dummyPivot = CreateChild(p, "TrainingDummyPivot");
            dummyPivot.transform.localPosition = new Vector3(1.55f, 0.44f, -0.94f);
            refs.TrainingDummyPivot = dummyPivot.transform;
            AddPart(dummyPivot.transform, PrimitiveType.Cylinder, "DummyPost", new Vector3(0f, 0.55f, 0f), new Vector3(0.11f, 0.55f, 0.11f), Vector3.zero, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(dummyPivot.transform, "DummyTorso",
                MedievalBuildingMeshFactory.CreateTiedWheatSheafMesh(0.18f, 0.56f),
                new Vector3(0f, 0.56f, 0f), Quaternion.identity, Palette.GetLit("Straw", Palette.StrawGold, 0.22f, 0f, "thatch"));
            AddPart(dummyPivot.transform, PrimitiveType.Cube, "DummyArms", new Vector3(0f, 0.96f, 0f), new Vector3(0.86f, 0.11f, 0.11f), Vector3.zero, plankMat);
            MedievalBuildingMeshFactory.CreateMeshObject(dummyPivot.transform, "DummyBuckler",
                MedievalBuildingMeshFactory.CreateHeaterShieldMesh(0.30f, 0.36f, 0.05f),
                new Vector3(-0.36f, 0.96f, -0.07f), Quaternion.identity, bannerMat);
            MedievalBuildingMeshFactory.CreateMeshObject(dummyPivot.transform, "DummyHelm",
                MedievalUnitMeshFactory.CreateKettleHelmetMesh(),
                new Vector3(0f, 0.90f, 0f), Quaternion.identity, steelMat);

            // Weapon Rack with Sculpted Arming Broadswords & Bowed Heater Shield
            AddPart(p, PrimitiveType.Cube, "RackRail", new Vector3(-1.38f, 0.84f, -1.30f), new Vector3(0.96f, 0.09f, 0.09f), Vector3.zero, timberMat);
            for (int sw = 0; sw < 2; sw++)
            {
                var rackSword = CreateChild(p, $"RackSword_{sw}");
                rackSword.transform.localPosition = new Vector3(-1.58f + sw * 0.20f, 0.82f, -1.34f);
                rackSword.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                MedievalUnitMeshFactory.CreateMeshObject(rackSword.transform, "Blade",
                    MedievalUnitMeshFactory.CreateArmingSwordBladeMesh(0.46f, 0.038f, 0.018f), Vector3.zero, Quaternion.identity, steelMat);
                AddPart(rackSword.transform, PrimitiveType.Cube, "Guard", new Vector3(0f, 0f, -0.02f), new Vector3(0.18f, 0.03f, 0.04f), Vector3.zero, goldMat);
            }
            MedievalBuildingMeshFactory.CreateMeshObject(p, "RackShield", shieldMesh, new Vector3(-1.12f, 0.72f, -1.35f), Quaternion.identity, bannerMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.86f, 0.44f, 1.40f), 3.65f, bannerMat, goldMat, ironMat);
        }

        // ---- 8. DEFENSE TOWER (Authentic Medieval Stone Watchtower Keep) ----

        private static void BuildDefenseTowerComplete(BuildingVisualRefs refs, Color teamColor, Color teamLight)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneLight = Palette.GetLit("TowerStoneLight", Palette.GraniteLight, 0.24f, 0f, "stone", null, new Vector2(1.8f, 2.2f));
            Material stoneDark = Palette.GetLit("TowerStoneDark", Palette.GraniteDark, 0.19f, 0f, "stone", null, new Vector2(1.5f, 1.5f));
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material roofMat = Palette.GetLit("TowerRoofRich", Palette.RoofTerracottaRich, 0.34f, 0f, "terracotta_tiles", null, new Vector2(1.3f, 1.3f));
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.26f, 0f, "cloth");
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.46f, 0.65f, "wrought_iron");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);
            Material slitMat = Palette.GetLit("ArrowSlit", Palette.EyeInk, 0.1f, 0f);

            // Tall Battered Foundation + 4 Sloped Corner Buttresses
            AddBatteredStonePlinth(p, 3.16f, 3.16f, 0.58f, stoneDark);
            Mesh buttressMesh = MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.56f, 0.56f, 0.34f, 0.34f, 1.10f);
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    MedievalBuildingMeshFactory.CreateMeshObject(p, $"Buttress_{ix}_{iz}", buttressMesh, new Vector3(ix * 1.12f, 0.26f, iz * 1.12f), Quaternion.identity, stoneDark);
                }
            }

            // Ashlar Keep Shaft + Staggered Quoins + String Course Molding
            AddPart(p, PrimitiveType.Cube, "TowerShaft", new Vector3(0f, 1.82f, 0f), new Vector3(2.20f, 2.52f, 2.20f), Vector3.zero, stoneLight);
            AddCornerQuoins(p, Vector3.zero, 2.22f, 2.22f, 0.58f, 2.38f, 6, stoneDark);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "StringCourse",
                MedievalBuildingMeshFactory.CreateBeveledBlockMesh(2.38f, 0.16f, 2.38f, 0.04f),
                new Vector3(0f, 1.92f, 0f), Quaternion.identity, stoneDark);

            // Front Sculpted Stone Arch Portal + Recessed Arrow-Loop Embrasures on 4 Sides
            AddSculptedArchedPortal(p, new Vector3(0f, 0.58f, -1.11f), 0.82f, 1.06f, stoneDark, plankMat, ironMat, goldMat);
            AddPart(p, PrimitiveType.Cube, "SlitF", new Vector3(0f, 2.40f, -1.11f), new Vector3(0.14f, 0.56f, 0.08f), Vector3.zero, slitMat);
            AddPart(p, PrimitiveType.Cube, "SlitB", new Vector3(0f, 2.40f, 1.11f), new Vector3(0.14f, 0.56f, 0.08f), Vector3.zero, slitMat);
            AddPart(p, PrimitiveType.Cube, "SlitL", new Vector3(-1.11f, 2.40f, 0f), new Vector3(0.08f, 0.56f, 0.14f), Vector3.zero, slitMat);
            AddPart(p, PrimitiveType.Cube, "SlitR", new Vector3(1.11f, 2.40f, 0f), new Vector3(0.08f, 0.56f, 0.14f), Vector3.zero, slitMat);

            // Curved Heraldic Faction Heater Shields Hung on Keep Masonry
            Mesh heaterShield = MedievalBuildingMeshFactory.CreateHeaterShieldMesh(0.58f, 0.72f, 0.08f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "TowerShieldL", heaterShield, new Vector3(-1.15f, 1.56f, 0f), Quaternion.Euler(0f, 90f, 0f), bannerMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "TowerShieldR", heaterShield, new Vector3(1.15f, 1.56f, 0f), Quaternion.Euler(0f, -90f, 0f), bannerMat);

            // Carved Stone Machicolation Corbels Supporting Projecting Battlement Parapet
            Mesh corbelMesh = MedievalBuildingMeshFactory.CreateCorbelMesh(0.24f, 0.36f, 0.30f);
            for (int c = -1; c <= 1; c++)
            {
                float off = c * 0.76f;
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"CorbelN_{c}", corbelMesh, new Vector3(off, 2.74f, 1.08f), Quaternion.identity, stoneDark);
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"CorbelS_{c}", corbelMesh, new Vector3(off, 2.74f, -1.08f), Quaternion.Euler(0f, 180f, 0f), stoneDark);
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"CorbelE_{c}", corbelMesh, new Vector3(1.08f, 2.74f, off), Quaternion.Euler(0f, 90f, 0f), stoneDark);
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"CorbelW_{c}", corbelMesh, new Vector3(-1.08f, 2.74f, off), Quaternion.Euler(0f, -90f, 0f), stoneDark);
            }

            MedievalBuildingMeshFactory.CreateMeshObject(p, "BattlementDeck",
                MedievalBuildingMeshFactory.CreateBeveledBlockMesh(2.76f, 0.26f, 2.76f, 0.04f),
                new Vector3(0f, 3.16f, 0f), Quaternion.identity, stoneDark);
            AddPart(p, PrimitiveType.Cube, "SentryFloor", new Vector3(0f, 3.30f, 0f), new Vector3(2.38f, 0.08f, 2.38f), Vector3.zero, plankMat);

            // Perimeter Beveled Stone Crenellation Merlons + Coping Caps
            float mEdge = 1.24f;
            float[] merlonOffsets = { -mEdge, 0f, mEdge };
            for (int ix = 0; ix < merlonOffsets.Length; ix++)
            {
                for (int iz = 0; iz < merlonOffsets.Length; iz++)
                {
                    if (ix == 1 && iz == 1) continue;
                    bool isCorner = ix != 1 && iz != 1;
                    float mw = isCorner ? 0.44f : (ix == 1 ? 0.56f : 0.28f);
                    float md = isCorner ? 0.44f : (iz == 1 ? 0.56f : 0.28f);
                    MedievalBuildingMeshFactory.CreateMeshObject(p, $"Merlon_{ix}_{iz}",
                        MedievalBuildingMeshFactory.CreateBeveledBlockMesh(mw, 0.44f, md, 0.025f),
                        new Vector3(merlonOffsets[ix], 3.48f, merlonOffsets[iz]), Quaternion.identity, stoneLight);
                    MedievalBuildingMeshFactory.CreateMeshObject(p, $"MerlonCap_{ix}_{iz}",
                        MedievalBuildingMeshFactory.CreateBeveledBlockMesh(mw + 0.07f, 0.09f, md + 0.07f, 0.025f),
                        new Vector3(merlonOffsets[ix], 3.72f, merlonOffsets[iz]), Quaternion.identity, stoneDark);
                }
            }

            // Timber Watch-Turret Posts + Concave Pyramidal Terracotta Spire Roof + Pennant
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cube, $"SpirePost_{ix}_{iz}", new Vector3(ix * 0.88f, 3.60f, iz * 0.88f), new Vector3(0.16f, 0.68f, 0.16f), Vector3.zero, timberMat);
                }
            }
            AddPart(p, PrimitiveType.Cube, "EavesCollar", new Vector3(0f, 3.92f, 0f), new Vector3(2.24f, 0.14f, 2.24f), Vector3.zero, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "TurretSpireRoof",
                MedievalBuildingMeshFactory.CreatePyramidalSpireMesh(2.42f, 2.42f, 1.78f, 4, 0.20f),
                new Vector3(0f, 3.96f, 0f), Quaternion.identity, roofMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(0f, 5.66f, 0f), 1.68f, bannerMat, goldMat, ironMat);
        }

        // ---- Assault Contested Site (Crossed Medieval Broadswords & War Banner) ----

        private static void BuildAssaultSite(Transform p, Color teamColor, Color teamLight)
        {
            Material ringMat = Palette.GetUnlit("AssaultRing", Palette.AlertCoral);
            Material steelMat = Palette.GetLit("AssaultSteel", Palette.SteelPolished, 0.68f, 0.80f);
            Material goldMat = Palette.GetLit("AssaultGold", Palette.AccentGold, 0.58f, 0.55f);
            Material ironMat = Palette.GetLit("AssaultIron", Palette.IronForged, 0.46f, 0.65f, "wrought_iron");
            Material bannerMat = Palette.GetLit("AssaultBanner", teamColor, 0.28f, 0f, "cloth");
            Material cairnMat = Palette.GetLit("AssaultCairn", Palette.GraniteDark, 0.16f, 0f, "rock");
            Material stoneChipMat = Palette.GetLit("AssaultChip", Palette.GraniteLight, 0.18f, 0f, "rock");

            Mesh cairnMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(905, 0.64f, 0.38f, 0.58f, 0.28f, 0.30f);
            ToyTerrainMeshFactory.CreateMeshObject(p, "RockCairn", cairnMesh, Vector3.zero, Quaternion.identity, cairnMat);
            for (int i = 0; i < 4; i++)
            {
                float a = (i / 4f) * Mathf.PI * 2f + 0.5f;
                Mesh m = ToyTerrainMeshFactory.CreateFacetedRockMesh(910 + i, 0.24f, 0.18f, 0.22f, 0.25f, 0.32f);
                ToyTerrainMeshFactory.CreateMeshObject(p, $"CairnStone_{i}", m, new Vector3(Mathf.Cos(a) * 0.58f, 0f, Mathf.Sin(a) * 0.52f), Quaternion.Euler(0f, i * 75f, 0f), stoneChipMat);
            }
            Mesh ringMesh = ToyTerrainMeshFactory.CreateHollowRingMesh(1.42f, 1.72f, 0.045f, 28);
            ToyTerrainMeshFactory.CreateMeshObject(p, "AlertRing", ringMesh, Vector3.zero, Quaternion.identity, ringMat);

            // Two Crossed Sculpted Medieval Arming Broadswords thrust downward into the stone cairn
            Mesh bigBlade = MedievalUnitMeshFactory.CreateArmingSwordBladeMesh(1.62f, 0.11f, 0.045f);
            for (int s = 0; s < 2; s++)
            {
                float dir = s == 0 ? 1f : -1f;
                var sword = CreateChild(p, $"CrossedSword_{s}");
                sword.transform.localPosition = new Vector3(dir * 0.62f, 1.78f, 0f);
                sword.transform.localRotation = Quaternion.Euler(90f, 0f, dir * -32f);
                MedievalUnitMeshFactory.CreateMeshObject(sword.transform, "Blade", bigBlade, Vector3.zero, Quaternion.identity, steelMat);
                AddPart(sword.transform, PrimitiveType.Cube, "Crossguard", new Vector3(0f, 0f, 0f), new Vector3(0.56f, 0.08f, 0.09f), Vector3.zero, goldMat);
                AddPart(sword.transform, PrimitiveType.Cylinder, "Grip", new Vector3(0f, 0f, -0.18f), new Vector3(0.06f, 0.18f, 0.06f), new Vector3(90f, 0f, 0f), Palette.GetLit("AssaultGrip", Palette.LeatherDark, 0.25f, 0f, "leather"));
                AddPart(sword.transform, PrimitiveType.Sphere, "Pommel", new Vector3(0f, 0f, -0.36f), Vector3.one * 0.14f, Vector3.zero, goldMat);
            }

            AddFlagpole(p, new Vector3(0f, 0.25f, 0.55f), 2.95f, bannerMat, goldMat, ironMat);
        }

        // ---- Architectural Component Helpers ----

        private static void AddBatteredStonePlinth(Transform p, float w, float d, float h, Material darkStone)
        {
            Mesh plinth = MedievalBuildingMeshFactory.CreateBatteredPlinthMesh(w + 0.18f, d + 0.18f, w - 0.06f, d - 0.06f, h);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "BatteredPlinth", plinth, Vector3.zero, Quaternion.identity, darkStone);
        }

        private static void AddCornerQuoins(Transform p, Vector3 center, float w, float d, float baseY, float height, int courses, Material quoinMat)
        {
            float stepH = height / Mathf.Max(1, courses);
            float qh = stepH * 0.72f;
            float hw = w * 0.5f;
            float hd = d * 0.5f;
            Mesh qWideX = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.34f, qh, 0.22f, 0.025f);
            Mesh qWideZ = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.22f, qh, 0.34f, 0.025f);

            for (int c = 0; c < courses; c++)
            {
                float y = baseY + (c + 0.5f) * stepH;
                Mesh m = (c % 2) == 0 ? qWideX : qWideZ;
                for (int ix = -1; ix <= 1; ix += 2)
                {
                    for (int iz = -1; iz <= 1; iz += 2)
                    {
                        MedievalBuildingMeshFactory.CreateMeshObject(p, $"Quoin_{c}_{ix}_{iz}", m, center + new Vector3(ix * hw, y, iz * hd), Quaternion.identity, quoinMat);
                    }
                }
            }
        }

        private static void AddSculptedArchedPortal(
            Transform p, Vector3 basePos, float width, float height,
            Material stoneArchMat, Material doorWoodMat, Material ironMat, Material ringBrassMat)
        {
            Mesh portalMesh = MedievalBuildingMeshFactory.CreateStoneArchPortalMesh(width, height, 0.22f, 8);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "StoneArchPortal", portalMesh, basePos, Quaternion.identity, stoneArchMat);

            float innerW = width * 0.68f;
            float innerH = height * 0.86f;
            Mesh doorMesh = MedievalBuildingMeshFactory.CreateArchedDoorMesh(innerW, innerH, 0.08f, 8);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "OakArchedDoor", doorMesh, basePos + new Vector3(0f, 0.02f, 0.04f), Quaternion.identity, doorWoodMat);

            // Wrought-iron horizontal hinge straps + brass ring pulls
            AddPart(p, PrimitiveType.Cube, "DoorStrapLow", basePos + new Vector3(0f, innerH * 0.30f, -0.02f), new Vector3(innerW * 0.86f, 0.055f, 0.03f), Vector3.zero, ironMat);
            AddPart(p, PrimitiveType.Cube, "DoorStrapHigh", basePos + new Vector3(0f, innerH * 0.62f, -0.02f), new Vector3(innerW * 0.78f, 0.055f, 0.03f), Vector3.zero, ironMat);
            AddPart(p, PrimitiveType.Sphere, "DoorHandleRing", basePos + new Vector3(innerW * 0.22f, innerH * 0.46f, -0.05f), Vector3.one * 0.085f, Vector3.zero, ringBrassMat);
        }

        private static void AddSculptedGableRoof(
            Transform p, float baseY, float width, float depth, float ridgeHeight, float thickness,
            Material roofMat, Material timberMat, Material gableMat, Vector3? offset = null)
        {
            Vector3 off = offset ?? Vector3.zero;

            Mesh roofMesh = MedievalBuildingMeshFactory.CreateGableRoofMesh(width, depth, ridgeHeight, thickness, 0.14f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "GableRoof", roofMesh, off + new Vector3(0f, baseY, 0f), Quaternion.identity, roofMat);

            Mesh ridgeCap = MedievalBuildingMeshFactory.CreateRidgeCapMesh(depth + 0.14f, 0.12f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "RidgeCap", ridgeCap, off + new Vector3(0f, baseY + ridgeHeight + 0.02f, 0f), Quaternion.identity, roofMat);

            // Solid flush triangular gable wall prism (zero stair steps)
            Mesh gableWall = MedievalBuildingMeshFactory.CreateGableWallMesh(width * 0.84f, ridgeHeight * 0.94f, depth * 0.82f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "GableWall", gableWall, off + new Vector3(0f, baseY - 0.02f, 0f), Quaternion.identity, gableMat);

            // Crossed oak bargeboard trim framing front & back gables
            Mesh barge = MedievalBuildingMeshFactory.CreateBargeboardMesh(width * 0.98f, ridgeHeight, 0.09f, 0.14f, 0.18f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "BargeboardFront", barge, off + new Vector3(0f, baseY - 0.02f, -depth * 0.48f), Quaternion.identity, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "BargeboardBack", barge, off + new Vector3(0f, baseY - 0.02f, depth * 0.48f), Quaternion.identity, timberMat);
        }

        private static void AddRoofDormer(Transform p, Vector3 pos, Quaternion rot, Material wallMat, Material roofMat, Material timberMat, Material winMat)
        {
            var dormer = CreateChild(p, "RoofDormer");
            dormer.transform.localPosition = pos;
            dormer.transform.localRotation = rot;
            AddPart(dormer.transform, PrimitiveType.Cube, "DormerBox", Vector3.zero, new Vector3(0.68f, 0.56f, 0.64f), Vector3.zero, wallMat);
            AddPart(dormer.transform, PrimitiveType.Cube, "DormerGlass", new Vector3(0f, -0.02f, -0.33f), new Vector3(0.36f, 0.36f, 0.04f), Vector3.zero, winMat);
            AddPart(dormer.transform, PrimitiveType.Cube, "DormerFrame", new Vector3(0f, -0.02f, -0.31f), new Vector3(0.46f, 0.46f, 0.06f), Vector3.zero, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(dormer.transform, "DormerRoof",
                MedievalBuildingMeshFactory.CreateGableRoofMesh(0.84f, 0.78f, 0.40f, 0.08f, 0.04f),
                new Vector3(0f, 0.26f, -0.02f), Quaternion.identity, roofMat);
            MedievalBuildingMeshFactory.CreateMeshObject(dormer.transform, "DormerGable",
                MedievalBuildingMeshFactory.CreateGableWallMesh(0.68f, 0.36f, 0.62f),
                new Vector3(0f, 0.26f, 0f), Quaternion.identity, wallMat);
        }

        private static void AddMedievalWindow(Transform p, Vector3 pos, Quaternion rot, Material winMat, Material timberMat, Material shutterMat, bool flowerBox)
        {
            var winRoot = new GameObject("WindowUnit");
            winRoot.transform.SetParent(p, false);
            winRoot.transform.localPosition = pos;
            winRoot.transform.localRotation = rot;

            AddPart(winRoot.transform, PrimitiveType.Cube, "Frame", Vector3.zero, new Vector3(0.56f, 0.58f, 0.11f), Vector3.zero, timberMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "Glass", new Vector3(0f, 0f, -0.04f), new Vector3(0.40f, 0.42f, 0.06f), Vector3.zero, winMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "MullionV", new Vector3(0f, 0f, -0.06f), new Vector3(0.045f, 0.42f, 0.04f), Vector3.zero, timberMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "MullionH", new Vector3(0f, 0f, -0.06f), new Vector3(0.40f, 0.045f, 0.04f), Vector3.zero, timberMat);
            // Open painted wooden shutters flanking the frame
            AddPart(winRoot.transform, PrimitiveType.Cube, "ShutterL", new Vector3(-0.37f, 0f, -0.05f), new Vector3(0.18f, 0.52f, 0.05f), new Vector3(0f, -14f, 0f), shutterMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "ShutterR", new Vector3(0.37f, 0f, -0.05f), new Vector3(0.18f, 0.52f, 0.05f), new Vector3(0f, 14f, 0f), shutterMat);

            if (flowerBox)
            {
                AddPart(winRoot.transform, PrimitiveType.Cube, "Box", new Vector3(0f, -0.34f, -0.09f), new Vector3(0.62f, 0.14f, 0.18f), Vector3.zero, timberMat);
                AddPart(winRoot.transform, PrimitiveType.Sphere, "Flower1", new Vector3(-0.16f, -0.22f, -0.11f), Vector3.one * 0.12f, Vector3.zero, Palette.GetLit("FlowerPink", Palette.FlowerPink, 0.2f, 0f));
                AddPart(winRoot.transform, PrimitiveType.Sphere, "Flower2", new Vector3(0f, -0.21f, -0.12f), Vector3.one * 0.13f, Vector3.zero, Palette.GetLit("FlowerYellow", Palette.FlowerYellow, 0.2f, 0f));
                AddPart(winRoot.transform, PrimitiveType.Sphere, "Flower3", new Vector3(0.16f, -0.22f, -0.11f), Vector3.one * 0.12f, Vector3.zero, Palette.GetLit("FlowerPink", Palette.FlowerPink, 0.2f, 0f));
            }
        }

        private static void AddLanternPost(Transform p, Vector3 basePos, Material ironMat, Material winMat)
        {
            AddPart(p, PrimitiveType.Cylinder, "LanternPost", basePos + Vector3.up * 0.22f, new Vector3(0.05f, 0.22f, 0.05f), Vector3.zero, ironMat);
            AddPart(p, PrimitiveType.Cube, "LanternGlass", basePos + Vector3.up * 0.50f, new Vector3(0.14f, 0.16f, 0.14f), Vector3.zero, winMat);
            AddPart(p, PrimitiveType.Cube, "LanternCap", basePos + Vector3.up * 0.61f, new Vector3(0.20f, 0.06f, 0.20f), Vector3.zero, ironMat);
        }

        private static Transform AddFlagpole(Transform p, Vector3 basePos, float height, Material bannerMat, Material goldMat, Material ironMat)
        {
            Material poleMat = Palette.GetLit("FlagpoleOak", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            AddPart(p, PrimitiveType.Cylinder, "Flagpole", basePos + Vector3.up * (height * 0.5f), new Vector3(0.07f, height * 0.5f, 0.07f), Vector3.zero, poleMat);
            AddPart(p, PrimitiveType.Cylinder, "FlagpoleCollar", basePos + Vector3.up * 0.08f, new Vector3(0.12f, 0.08f, 0.12f), Vector3.zero, ironMat);
            AddPart(p, PrimitiveType.Sphere, "Finial", basePos + Vector3.up * height, Vector3.one * 0.15f, Vector3.zero, goldMat);

            var pivot = new GameObject("PennantPivot").transform;
            pivot.SetParent(p, false);
            pivot.localPosition = basePos + Vector3.up * (height - 0.28f);

            Mesh pennantMesh = MedievalBuildingMeshFactory.CreateWavingPennantMesh(1.06f, 0.44f, true);
            MedievalBuildingMeshFactory.CreateMeshObject(pivot, "WavingPennant", pennantMesh, Vector3.zero, Quaternion.identity, bannerMat);
            return pivot;
        }

        private static void AddStavedBarrel(Transform p, Vector3 pos, Material woodMat, Material ironMat)
        {
            Mesh barrelMesh = MedievalBuildingMeshFactory.CreateStavedBarrelMesh(0.22f, 0.18f, 0.62f, 12);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "StavedBarrel", barrelMesh, pos, Quaternion.identity, woodMat);
            AddPart(p, PrimitiveType.Cylinder, "HoopTop", pos + Vector3.up * 0.17f, new Vector3(0.41f, 0.03f, 0.41f), Vector3.zero, ironMat);
            AddPart(p, PrimitiveType.Cylinder, "HoopBot", pos - Vector3.up * 0.17f, new Vector3(0.41f, 0.03f, 0.41f), Vector3.zero, ironMat);
        }

        private static void AddWoodenSupplyCart(Transform p, Vector3 pos, Quaternion rot, Material plankMat, Material timberMat, Material ironMat)
        {
            var cart = CreateChild(p, "SupplyCart");
            cart.transform.localPosition = pos;
            cart.transform.localRotation = rot;
            AddPart(cart.transform, PrimitiveType.Cube, "CartBed", new Vector3(0f, 0.34f, 0f), new Vector3(0.76f, 0.12f, 1.04f), Vector3.zero, plankMat);
            AddPart(cart.transform, PrimitiveType.Cube, "CartSideL", new Vector3(-0.36f, 0.50f, 0f), new Vector3(0.06f, 0.26f, 1.04f), Vector3.zero, timberMat);
            AddPart(cart.transform, PrimitiveType.Cube, "CartSideR", new Vector3(0.36f, 0.50f, 0f), new Vector3(0.06f, 0.26f, 1.04f), Vector3.zero, timberMat);
            AddPart(cart.transform, PrimitiveType.Cube, "CartEndB", new Vector3(0f, 0.50f, 0.49f), new Vector3(0.76f, 0.26f, 0.06f), Vector3.zero, timberMat);
            AddPart(cart.transform, PrimitiveType.Cube, "CartHandleL", new Vector3(-0.26f, 0.30f, -0.78f), new Vector3(0.06f, 0.06f, 0.56f), new Vector3(12f, 0f, 0f), timberMat);
            AddPart(cart.transform, PrimitiveType.Cube, "CartHandleR", new Vector3(0.26f, 0.30f, -0.78f), new Vector3(0.06f, 0.06f, 0.56f), new Vector3(12f, 0f, 0f), timberMat);

            Mesh wheelMesh = MedievalBuildingMeshFactory.CreateSpokedWheelMesh(0.30f, 0.055f, 0.07f, 8);
            MedievalBuildingMeshFactory.CreateMeshObject(cart.transform, "WheelL", wheelMesh, new Vector3(-0.43f, 0.30f, 0.04f), Quaternion.identity, ironMat);
            MedievalBuildingMeshFactory.CreateMeshObject(cart.transform, "WheelR", wheelMesh, new Vector3(0.43f, 0.30f, 0.04f), Quaternion.identity, ironMat);
        }

        private static void AddCrate(Transform p, Vector3 pos, Material lightWood, Material darkWood)
        {
            AddPart(p, PrimitiveType.Cube, "Crate", pos, new Vector3(0.54f, 0.48f, 0.54f), new Vector3(0f, 14f, 0f), lightWood);
            AddPart(p, PrimitiveType.Cube, "CrateTrimTop", pos + Vector3.up * 0.21f, new Vector3(0.58f, 0.07f, 0.58f), new Vector3(0f, 14f, 0f), darkWood);
            AddPart(p, PrimitiveType.Cube, "CrateTrimBot", pos - Vector3.up * 0.20f, new Vector3(0.58f, 0.07f, 0.58f), new Vector3(0f, 14f, 0f), darkWood);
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

            // Immediately remove child collider so decorative visual parts never create extra physics shapes
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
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
