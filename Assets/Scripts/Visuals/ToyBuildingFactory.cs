using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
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
        public Transform BellPivot;
        public ParticleSystem ChimneySmoke;
        public Renderer[] FactionBannerRenderers;
        public int VariantIndex = -1;
    }

    /// <summary>
    /// Constructs charming, natural ancient European medieval architecture matching each building's
    /// exact Wood/Stone construction cost, with compact organic silhouettes and zero door Z-fighting.
    /// Zero colliders are left on decorative child parts; only the BuildingInstance root holds a BoxCollider.
    /// </summary>
    public static class ToyBuildingFactory
    {
        public static BuildingVisualRefs Build(BuildingType type, Faction faction, Transform parent)
        {
            return Build(type, faction, parent, true, true, -1);
        }

        public static BuildingVisualRefs Build(BuildingType type, Faction faction, Transform parent, bool preferPrefab, bool combineStages, int variantIndex = -1)
        {
            if (preferPrefab)
            {
                GameObject prefab = Resources.Load<GameObject>($"Prefabs/Buildings/{type}");
                if (prefab != null)
                {
                    GameObject instance = Object.Instantiate(prefab, parent, false);
                    instance.name = $"Visual_{type}_{faction}";
                    var visualPrefab = instance.GetComponent<BuildingVisualPrefab>();
                    if (visualPrefab != null)
                    {
                        visualPrefab.StripChildColliders();
                        visualPrefab.ApplyFaction(faction);
                        int resolvedVariant = visualPrefab.ApplyVariant(variantIndex);
                        BuildingVisualRefs prefabRefs = visualPrefab.ToVisualRefs();
                        prefabRefs.VariantIndex = resolvedVariant;
                        if (combineStages)
                        {
                            CombineBuildingStages(prefabRefs);
                        }
                        return prefabRefs;
                    }

                    Object.DestroyImmediate(instance);
                }
            }

            var refs = new BuildingVisualRefs();
            var root = new GameObject($"Visual_{type}_{faction}");
            root.transform.SetParent(parent, false);
            refs.Root = root;

            BuildingSpec spec = GameConfig.GetSpec(type);
            float r = spec.FootprintRadius;
            bool usesStone = spec.StoneCost > 0 || type == BuildingType.TownHall;

            refs.Stage0Blueprint = CreateChild(root.transform, "Stage0_Blueprint");
            refs.Stage1Foundation = CreateChild(root.transform, "Stage1_Foundation");
            refs.Stage2Framing = CreateChild(root.transform, "Stage2_Framing");
            refs.Stage3Complete = CreateChild(root.transform, "Stage3_Complete");
            refs.AssaultFlagRoot = CreateChild(root.transform, "AssaultSite");

            Color teamColor = Palette.GetHeraldicColor(faction);
            Color teamLight = Palette.GetHeraldicColor(faction, true);

            BuildBlueprintStage(refs.Stage0Blueprint.transform, r, teamColor);
            BuildFoundationStage(refs.Stage1Foundation.transform, type, r, usesStone);
            BuildFramingStage(refs.Stage2Framing.transform, type, r, usesStone);

            switch (type)
            {
                case BuildingType.TownHall:
                    BuildTownHallComplete(refs, teamColor);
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
                    BuildBarracksComplete(refs, teamColor);
                    break;
                case BuildingType.DefenseTower:
                    BuildDefenseTowerComplete(refs, teamColor);
                    break;
                case BuildingType.Farm:
                    BuildFarmComplete(refs, teamColor);
                    break;
                case BuildingType.FishermanHut:
                    BuildFishermanHutComplete(refs, teamColor);
                    break;
                case BuildingType.PathfinderLodge:
                    BuildPathfinderLodgeComplete(refs, teamColor);
                    break;
                case BuildingType.MilitiaGarrison:
                    BuildMilitiaGarrisonComplete(refs, teamColor);
                    break;
            }

            if (type == BuildingType.DefenseTower)
            {
                BuildAssaultSite(refs.AssaultFlagRoot.transform, teamColor, teamLight);
            }

            if (combineStages)
            {
                CombineBuildingStages(refs);
            }

            return refs;
        }

        private static void CombineBuildingStages(BuildingVisualRefs refs)
        {
            if (refs == null) return;
            ProceduralMeshCombiner.CombineStaticHierarchy(refs.Stage0Blueprint.transform);
            ProceduralMeshCombiner.CombineStaticHierarchy(refs.Stage1Foundation.transform);
            ProceduralMeshCombiner.CombineStaticHierarchy(refs.Stage2Framing.transform);

            var stage3Excluded = new HashSet<Transform>();
            if (refs.PennantPivot != null) stage3Excluded.Add(refs.PennantPivot);
            if (refs.CranePivot != null) stage3Excluded.Add(refs.CranePivot);
            if (refs.TrainingDummyPivot != null) stage3Excluded.Add(refs.TrainingDummyPivot);
            if (refs.BellPivot != null) stage3Excluded.Add(refs.BellPivot);
            if (refs.ChimneySmoke != null) stage3Excluded.Add(refs.ChimneySmoke.transform);
            ProceduralMeshCombiner.CombineStaticHierarchy(refs.Stage3Complete.transform, stage3Excluded);

            if (refs.AssaultFlagRoot != null && refs.AssaultFlagRoot.transform.childCount > 0)
            {
                var assaultExcluded = new HashSet<Transform>();
                Transform pennant = refs.AssaultFlagRoot.transform.Find("PennantPivot");
                if (pennant != null) assaultExcluded.Add(pennant);
                ProceduralMeshCombiner.CombineStaticHierarchy(refs.AssaultFlagRoot.transform, assaultExcluded);
            }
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

        // ---- Cost-Aligned Construction Stages ----

        private static void BuildBlueprintStage(Transform parent, float r, Color teamColor)
        {
            float d = r * 0.64f;
            Material twineMat = Palette.GetUnlit("BlueprintRope", Palette.AccentGold);
            Material stakeMat = Palette.GetLit("StakeOak", Palette.OakBeamDark, 0.22f, 0f, "timber_beam");

            Mesh stakeMesh = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.10f, 0.90f, 0.10f, 0.025f);
            Mesh pegMesh = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.14f, 0.09f, 0.14f, 0.02f);

            Vector3[] corners =
            {
                new Vector3(-d, 0f, -d),
                new Vector3(d, 0f, -d),
                new Vector3(d, 0f, d),
                new Vector3(-d, 0f, d)
            };

            for (int i = 0; i < 4; i++)
            {
                MedievalBuildingMeshFactory.CreateMeshObject(parent, $"Stake_{i}", stakeMesh, corners[i] + Vector3.up * 0.28f, Quaternion.identity, stakeMat);
                MedievalBuildingMeshFactory.CreateMeshObject(parent, $"StakeCap_{i}", pegMesh, corners[i] + Vector3.up * 0.72f, Quaternion.identity, twineMat);
            }

            ProceduralMeshCombiner.SetShadowMode(AddPart(parent, PrimitiveType.Cube, "RopeN", new Vector3(0f, 0.54f, d), new Vector3(d * 2f, 0.035f, 0.035f), Vector3.zero, twineMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(AddPart(parent, PrimitiveType.Cube, "RopeS", new Vector3(0f, 0.54f, -d), new Vector3(d * 2f, 0.035f, 0.035f), Vector3.zero, twineMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(AddPart(parent, PrimitiveType.Cube, "RopeE", new Vector3(d, 0.54f, 0f), new Vector3(0.035f, 0.035f, d * 2f - 0.08f), Vector3.zero, twineMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(AddPart(parent, PrimitiveType.Cube, "RopeW", new Vector3(-d, 0.54f, 0f), new Vector3(0.035f, 0.035f, d * 2f - 0.08f), Vector3.zero, twineMat), ShadowCastingMode.Off, false);
        }

        private static void BuildFoundationStage(Transform parent, BuildingType type, float r, bool usesStone)
        {
            float w = r * 1.16f;
            float d = r * 1.06f;
            Material oakMat = Palette.GetLit("FrameOak", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("PlankFloor", Palette.OakPlankWarm, 0.26f, 0f, "wood");

            // Laid heavy oak sill-beams + plank deck (shortened E/W sill beams prevent coplanar corner overlap)
            AddPart(parent, PrimitiveType.Cube, "SillBeamN", new Vector3(0f, 0.10f, d * 0.44f), new Vector3(w, 0.16f, 0.18f), Vector3.zero, oakMat);
            AddPart(parent, PrimitiveType.Cube, "SillBeamS", new Vector3(0f, 0.10f, -d * 0.44f), new Vector3(w, 0.16f, 0.18f), Vector3.zero, oakMat);
            AddPart(parent, PrimitiveType.Cube, "SillBeamE", new Vector3(w * 0.44f, 0.10f, 0f), new Vector3(0.18f, 0.16f, Mathf.Max(0.2f, d - 0.22f)), Vector3.zero, oakMat);
            AddPart(parent, PrimitiveType.Cube, "SillBeamW", new Vector3(-w * 0.44f, 0.10f, 0f), new Vector3(0.18f, 0.16f, Mathf.Max(0.2f, d - 0.22f)), Vector3.zero, oakMat);
            AddPart(parent, PrimitiveType.Cube, "DeckPlanks", new Vector3(0f, 0.19f, 0f), new Vector3(w * 0.88f, 0.06f, d * 0.88f), Vector3.zero, plankMat);

            // Stacked felled logs waiting on site
            Mesh logMesh = MedievalUnitMeshFactory.CreateRoughLogMesh(0.105f, 0.86f);
            MedievalBuildingMeshFactory.CreateMeshObject(parent, "SpareLog1", logMesh, new Vector3(-w * 0.22f, 0.30f, d * 0.14f), Quaternion.Euler(0f, 12f, 90f), oakMat);
            MedievalBuildingMeshFactory.CreateMeshObject(parent, "SpareLog2", logMesh, new Vector3(-w * 0.22f, 0.30f, d * 0.32f), Quaternion.Euler(0f, -5f, 90f), plankMat);
            MedievalBuildingMeshFactory.CreateMeshObject(parent, "SpareLog3", logMesh, new Vector3(-w * 0.22f, 0.46f, d * 0.23f), Quaternion.Euler(0f, 4f, 90f), oakMat);

            // Only show dressed stone blocks on site if building actually costs Stone!
            if (usesStone)
            {
                Material stoneMat = Palette.GetLit("StoneFoundation", Palette.GraniteLight, 0.22f, 0f, "stone");
                Material stoneDark = Palette.GetLit("StoneTrim", Palette.GraniteDark, 0.18f, 0f, "stone");
                Mesh blockMesh = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.38f, 0.24f, 0.32f, 0.03f);
                MedievalBuildingMeshFactory.CreateMeshObject(parent, "DressedBlock1", blockMesh, new Vector3(w * 0.24f, 0.34f, -d * 0.18f), Quaternion.Euler(0f, 14f, 0f), stoneMat);
                MedievalBuildingMeshFactory.CreateMeshObject(parent, "DressedBlock2", blockMesh, new Vector3(w * 0.22f, 0.34f, d * 0.20f), Quaternion.Euler(0f, -18f, 0f), stoneDark);
            }
        }

        private static void BuildFramingStage(Transform parent, BuildingType type, float r, bool usesStone)
        {
            float w = r * 1.12f;
            float d = r * 1.02f;
            float h = type == BuildingType.DefenseTower ? 2.9f : (type == BuildingType.TownHall ? 2.6f : 1.75f);

            Material timberMat = Palette.GetLit("FrameOak", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("PlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material partialWallMat = usesStone
                ? Palette.GetLit("StoneFoundation", Palette.GraniteLight, 0.22f, 0f, "stone", null, new Vector2(1.4f, 1.0f))
                : plankMat;

            if (type == BuildingType.DefenseTower)
            {
                // Round/decagonal stone tower keep in progress + timber scaffold
                Material stoneDark = Palette.GetLit("StoneTrim", Palette.GraniteDark, 0.18f, 0f, "stone");
                MedievalBuildingMeshFactory.CreateMeshObject(parent, "PartialTower",
                    MedievalBuildingMeshFactory.CreateRoundTowerShaftMesh(1.08f, 0.98f, 1.85f, 10),
                    Vector3.zero, Quaternion.identity, partialWallMat);
                for (int i = 0; i < 4; i++)
                {
                    float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                    AddPart(parent, PrimitiveType.Cube, $"ScaffoldPost_{i}", new Vector3(Mathf.Cos(a) * 1.16f, 1.55f, Mathf.Sin(a) * 1.16f), new Vector3(0.14f, 3.1f, 0.14f), Vector3.zero, timberMat);
                    AddPart(parent, PrimitiveType.Cube, $"FootStone_{i}", new Vector3(Mathf.Cos(a) * 1.10f, 0.24f, Mathf.Sin(a) * 1.10f), new Vector3(0.32f, 0.48f, 0.32f), Vector3.zero, stoneDark);
                }
                return;
            }

            AddPart(parent, PrimitiveType.Cube, "FloorDeck", new Vector3(0f, 0.12f, 0f), new Vector3(w, 0.14f, d), Vector3.zero, plankMat);
            AddPart(parent, PrimitiveType.Cube, "PartialWalls", new Vector3(0f, 0.56f, 0f), new Vector3(w - 0.12f, 0.76f, d - 0.12f), Vector3.zero, partialWallMat);

            float cx = w * 0.45f;
            float cz = d * 0.45f;
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(parent, PrimitiveType.Cube, $"Post_{ix}_{iz}", new Vector3(ix * cx, 0.18f + h * 0.5f, iz * cz), new Vector3(0.18f, h, 0.18f), Vector3.zero, timberMat);
                    AddPart(parent, PrimitiveType.Cube, $"KneeBraceX_{ix}_{iz}", new Vector3(ix * (cx - 0.22f), 0.18f + h - 0.24f, iz * cz), new Vector3(0.10f, 0.56f, 0.10f), new Vector3(0f, 0f, ix * -42f), timberMat);
                }
            }

            float topY = 0.18f + h;
            AddPart(parent, PrimitiveType.Cube, "TopPlateN", new Vector3(0f, topY, cz), new Vector3(w, 0.16f, 0.16f), Vector3.zero, timberMat);
            AddPart(parent, PrimitiveType.Cube, "TopPlateS", new Vector3(0f, topY, -cz), new Vector3(w, 0.16f, 0.16f), Vector3.zero, timberMat);
            AddPart(parent, PrimitiveType.Cube, "TopPlateE", new Vector3(cx, topY, 0f), new Vector3(0.16f, 0.16f, Mathf.Max(0.2f, d - 0.20f)), Vector3.zero, timberMat);
            AddPart(parent, PrimitiveType.Cube, "TopPlateW", new Vector3(-cx, topY, 0f), new Vector3(0.16f, 0.16f, Mathf.Max(0.2f, d - 0.20f)), Vector3.zero, timberMat);

            float trussH = w * 0.42f;
            float halfW = w * 0.52f;
            float rafterLen = Mathf.Sqrt(halfW * halfW + trussH * trussH);
            float slopeDeg = Mathf.Atan2(trussH, halfW) * Mathf.Rad2Deg;
            for (int t = 0; t < 3; t++)
            {
                float tz = Mathf.Lerp(-cz * 0.85f, cz * 0.85f, t / 2f);
                AddPart(parent, PrimitiveType.Cube, $"TieBeam_{t}", new Vector3(0f, topY + 0.08f, tz), new Vector3(w * 0.96f, 0.12f, 0.12f), Vector3.zero, timberMat);
                AddPart(parent, PrimitiveType.Cube, $"KingPost_{t}", new Vector3(0f, topY + trussH * 0.5f, tz), new Vector3(0.12f, trussH, 0.12f), Vector3.zero, timberMat);
                AddPart(parent, PrimitiveType.Cube, $"RafterL_{t}", new Vector3(-halfW * 0.5f, topY + trussH * 0.5f, tz), new Vector3(rafterLen, 0.12f, 0.13f), new Vector3(0f, 0f, slopeDeg), timberMat);
                AddPart(parent, PrimitiveType.Cube, $"RafterR_{t}", new Vector3(halfW * 0.5f, topY + trussH * 0.5f, tz), new Vector3(rafterLen, 0.12f, 0.13f), new Vector3(0f, 0f, -slopeDeg), timberMat);
            }
            AddPart(parent, PrimitiveType.Cube, "RidgePole", new Vector3(0f, topY + trussH + 0.04f, 0f), new Vector3(0.14f, 0.14f, d + 0.22f), Vector3.zero, timberMat);

            // Wooden ladder leaning against front wall
            AddPart(parent, PrimitiveType.Cube, "LadderRailL", new Vector3(w * 0.16f - 0.16f, 0.96f, -cz - 0.24f), new Vector3(0.06f, 2.0f, 0.06f), new Vector3(-16f, 0f, 0f), plankMat);
            AddPart(parent, PrimitiveType.Cube, "LadderRailR", new Vector3(w * 0.16f + 0.16f, 0.96f, -cz - 0.24f), new Vector3(0.06f, 2.0f, 0.06f), new Vector3(-16f, 0f, 0f), plankMat);
            for (int rIdx = 0; rIdx < 5; rIdx++)
            {
                float frac = (rIdx + 1) / 6f;
                AddPart(parent, PrimitiveType.Cube, $"Rung_{rIdx}", new Vector3(w * 0.16f, frac * 1.75f, -cz - 0.48f + frac * 0.42f), new Vector3(0.34f, 0.045f, 0.045f), Vector3.zero, timberMat);
            }
        }

        // ---- 1. TOWN HALL (Asymmetrical L-Shaped Ancient Guildhall + Round Corner Stone Stair-Turret) ----

        private static void BuildTownHallComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneMat = Palette.GetLit("StoneLight", Palette.GraniteLight, 0.22f, 0f, "stone", null, new Vector2(1.6f, 1.2f));
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.18f, 0f, "stone", null, new Vector2(1.5f, 1.1f));
            Material plasterMat = Palette.GetLit("WattleDaub", Palette.WattleDaub, 0.18f, 0f, "plaster", null, new Vector2(1.5f, 1.5f));
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.22f, 0f, "timber_beam");
            Material oakPlank = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material roofMat = Palette.GetFactionRoofMaterial(teamColor);
            Material clayPotMat = Palette.GetLit("ClayChimneyPot", Palette.RoofTerracottaRich, 0.28f, 0f);
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.58f, 0f, null, Palette.WindowWarm * 0.45f);
            Material shutterMat = Palette.GetLit("ShutterGreen", Palette.ShutterGreen, 0.24f, 0f, "wood");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.24f, 0f, "cloth");
            Material bronzeMat = Palette.GetLit("BronzeBell", Palette.BronzeAged, 0.56f, 0.70f);
            Material goldMat = Palette.GetLit("GoldTrim", Palette.AccentGold, 0.55f, 0.55f);
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");

            // Main Hall Wing centered slightly left-back (-0.34, 0, 0.18) with compact ashlar footing
            Vector3 hallCenter = new Vector3(-0.34f, 0f, 0.18f);
            float hallW = 3.72f;
            float hallD = 2.86f;
            AddPart(p, PrimitiveType.Cube, "HallStoneBase", hallCenter + new Vector3(0f, 0.90f, 0f), new Vector3(hallW, 1.78f, hallD), Vector3.zero, stoneMat);
            AddCornerQuoins(p, hallCenter, hallW + 0.04f, hallD + 0.04f, 0.06f, 1.70f, 4, stoneDark, skipFrontRight: true);

            // Grand Stone Steps directly at portal (-0.34, 0, -1.25)
            float portalZ = hallCenter.z - hallD * 0.5f; // -1.25f exact front face
            AddPart(p, PrimitiveType.Cube, "GrandStep1", new Vector3(hallCenter.x, 0.09f, portalZ - 0.50f), new Vector3(1.66f, 0.18f, 0.54f), Vector3.zero, stoneDark);
            AddPart(p, PrimitiveType.Cube, "GrandStep2", new Vector3(hallCenter.x, 0.18f, portalZ - 0.28f), new Vector3(1.42f, 0.26f, 0.38f), Vector3.zero, stoneMat);
            AddLanternPost(p, new Vector3(hallCenter.x - 0.78f, 0.18f, portalZ - 0.58f), ironMat, winMat);
            AddLanternPost(p, new Vector3(hallCenter.x + 0.78f, 0.18f, portalZ - 0.58f), ironMat, winMat);

            // Strictly Proud Grand Stone Arch Portal & Recessed Double Oak Doors (ZERO Z-fighting!)
            AddSculptedArchedPortal(p, new Vector3(hallCenter.x, 0.28f, portalZ), 1.38f, 1.48f, stoneDark, oakPlank, ironMat, bronzeMat);
            AddPart(p, PrimitiveType.Cube, "DoubleDoorSeam", new Vector3(hallCenter.x, 0.84f, portalZ - 0.104f), new Vector3(0.04f, 1.12f, 0.02f), Vector3.zero, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "PorchCanopyRoof",
                MedievalBuildingMeshFactory.CreateGableRoofMesh(1.88f, 0.84f, 0.42f, 0.09f, 0.05f),
                new Vector3(hallCenter.x, 1.66f, portalZ - 0.34f), Quaternion.identity, roofMat);

            // Jettied Tudor Half-Timbered Upper Story supported on Carved Corbels
            float upperW = 4.02f;
            float upperD = 3.16f;
            AddPart(p, PrimitiveType.Cube, "JettyPlate", hallCenter + new Vector3(0f, 1.84f, 0f), new Vector3(upperW + 0.12f, 0.16f, upperD + 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "UpperWalls", hallCenter + new Vector3(0f, 2.48f, 0f), new Vector3(upperW, 1.20f, upperD), Vector3.zero, plasterMat);

            Mesh corbelMesh = MedievalBuildingMeshFactory.CreateCorbelMesh(0.16f, 0.26f, 0.20f);
            for (int c = -2; c <= 2; c++)
            {
                float cx = hallCenter.x + c * 0.86f;
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"JettyCorbelF_{c}", corbelMesh, new Vector3(cx, 1.52f, portalZ), Quaternion.Euler(0f, 180f, 0f), timberMat);
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"JettyCorbelB_{c}", corbelMesh, new Vector3(cx, 1.52f, hallCenter.z + hallD * 0.5f), Quaternion.identity, timberMat);
            }

            float upFrontZ = hallCenter.z - upperD * 0.5f;
            float upBackZ = hallCenter.z + upperD * 0.5f;
            for (int ix = -2; ix <= 2; ix++)
            {
                float px = hallCenter.x + ix * 0.96f;
                AddPart(p, PrimitiveType.Cube, $"TudorPostF_{ix}", new Vector3(px, 2.48f, upFrontZ - 0.02f), new Vector3(0.14f, 1.24f, 0.08f), Vector3.zero, timberMat);
                AddPart(p, PrimitiveType.Cube, $"TudorPostB_{ix}", new Vector3(px, 2.48f, upBackZ + 0.02f), new Vector3(0.14f, 1.24f, 0.08f), Vector3.zero, timberMat);
            }
            AddPart(p, PrimitiveType.Cube, "EavePlateF", new Vector3(hallCenter.x, 3.04f, upFrontZ - 0.02f), new Vector3(upperW + 0.08f, 0.15f, 0.10f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "EavePlateB", new Vector3(hallCenter.x, 3.04f, upBackZ + 0.02f), new Vector3(upperW + 0.08f, 0.15f, 0.10f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "TudorBraceLF", new Vector3(hallCenter.x - 1.44f, 2.48f, upFrontZ - 0.02f), new Vector3(0.11f, 1.32f, 0.07f), new Vector3(0f, 0f, 38f), timberMat);
            AddPart(p, PrimitiveType.Cube, "TudorBraceRF", new Vector3(hallCenter.x + 1.44f, 2.48f, upFrontZ - 0.02f), new Vector3(0.11f, 1.32f, 0.07f), new Vector3(0f, 0f, -38f), timberMat);

            // Windows & Vertical Heraldic Tapestries
            AddMedievalWindow(p, new Vector3(hallCenter.x - 1.18f, 1.12f, portalZ), Quaternion.identity, winMat, timberMat, shutterMat, true);
            AddMedievalWindow(p, new Vector3(hallCenter.x + 1.18f, 1.12f, portalZ), Quaternion.identity, winMat, timberMat, shutterMat, true);
            AddMedievalWindow(p, new Vector3(hallCenter.x, 2.48f, upFrontZ), Quaternion.identity, winMat, timberMat, shutterMat, false);
            AddMedievalWindow(p, new Vector3(hallCenter.x - hallW * 0.5f, 1.12f, hallCenter.z), Quaternion.Euler(0f, 90f, 0f), winMat, timberMat, shutterMat, true);

            Mesh hangBanner = MedievalBuildingMeshFactory.CreateWavingPennantMesh(0.92f, 0.30f, true);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "FacadeBannerL", hangBanner, new Vector3(hallCenter.x - 0.68f, 2.94f, upFrontZ - 0.09f), Quaternion.Euler(0f, 0f, -90f), bannerMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "FacadeBannerR", hangBanner, new Vector3(hallCenter.x + 0.68f, 2.94f, upFrontZ - 0.09f), Quaternion.Euler(0f, 0f, -90f), bannerMat);

            // Steep Bell-Cast Terracotta Gable Roof + Side Dormers + Octagonal Belfry Lantern & Bronze Bell
            AddSculptedGableRoof(p, 3.06f, 4.56f, 3.64f, 1.42f, 0.14f, roofMat, timberMat, plasterMat, hallCenter);
            AddRoofDormer(p, new Vector3(hallCenter.x - 1.24f, 3.74f, hallCenter.z - 0.72f), Quaternion.Euler(0f, 90f, 0f), plasterMat, roofMat, timberMat, winMat);
            AddRoofDormer(p, new Vector3(hallCenter.x + 1.24f, 3.74f, hallCenter.z + 0.64f), Quaternion.Euler(0f, -90f, 0f), plasterMat, roofMat, timberMat, winMat);

            AddPart(p, PrimitiveType.Cube, "BelfryBase", hallCenter + new Vector3(0f, 4.44f, 0f), new Vector3(0.94f, 0.52f, 0.94f), Vector3.zero, plasterMat);
            for (int b = 0; b < 4; b++)
            {
                float a = (b * 90f + 45f) * Mathf.Deg2Rad;
                AddPart(p, PrimitiveType.Cube, $"BelfryBaseTrim_{b}", hallCenter + new Vector3(Mathf.Cos(a) * 0.62f, 4.44f, Mathf.Sin(a) * 0.62f), new Vector3(0.10f, 0.54f, 0.10f), Vector3.zero, timberMat);
                AddPart(p, PrimitiveType.Cube, $"BelfryPost_{b}", hallCenter + new Vector3(Mathf.Cos(a) * 0.46f, 4.98f, Mathf.Sin(a) * 0.46f), new Vector3(0.11f, 0.66f, 0.11f), Vector3.zero, timberMat);
            }
            MedievalBuildingMeshFactory.CreateMeshObject(p, "BronzeTownBell",
                MedievalBuildingMeshFactory.CreateMedievalBellMesh(0.22f, 0.32f),
                hallCenter + new Vector3(0f, 4.74f, 0f), Quaternion.identity, bronzeMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "BelfrySpire",
                MedievalBuildingMeshFactory.CreatePyramidalSpireMesh(1.16f, 1.16f, 1.26f, 8, 0.16f),
                hallCenter + new Vector3(0f, 5.28f, 0f), Quaternion.identity, roofMat);

            // Asymmetrical Round Corner Stone Stair-Turret (+X, -Z corner) with Conical Terracotta Spire!
            Vector3 turretPos = new Vector3(1.88f, 0f, -0.78f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "CornerStairTurret",
                MedievalBuildingMeshFactory.CreateRoundTowerShaftMesh(0.84f, 0.72f, 3.88f, 10),
                turretPos, Quaternion.identity, stoneMat);
            AddPart(p, PrimitiveType.Cylinder, "TurretCollar", turretPos + new Vector3(0f, 3.84f, 0f), new Vector3(1.56f, 0.14f, 1.56f), Vector3.zero, stoneDark);
            Material slitMat = Palette.GetLit("ArrowSlit", Palette.EyeInk, 0.1f, 0f);
            AddPart(p, PrimitiveType.Cube, "TurretSlitF", turretPos + new Vector3(0f, 2.35f, -0.76f), new Vector3(0.12f, 0.44f, 0.08f), Vector3.zero, slitMat);
            AddPart(p, PrimitiveType.Cube, "TurretSlitR", turretPos + new Vector3(0.76f, 1.55f, 0f), new Vector3(0.08f, 0.44f, 0.12f), Vector3.zero, slitMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "TurretConicalSpire",
                MedievalBuildingMeshFactory.CreateConicalTurretRoofMesh(0.92f, 1.58f, 12, 0.16f),
                turretPos + new Vector3(0f, 3.92f, 0f), Quaternion.identity, roofMat);
            AddPart(p, PrimitiveType.Sphere, "TurretFinial", turretPos + new Vector3(0f, 5.52f, 0f), Vector3.one * 0.14f, Vector3.zero, goldMat);

            // Tapered Stone Hearth Chimney + Clay Pots + Smoke
            MedievalBuildingMeshFactory.CreateMeshObject(p, "StoneChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.78f, 0.78f, 0.50f, 0.50f, 4.78f),
                hallCenter + new Vector3(-1.42f, 0.02f, 0.96f), Quaternion.identity, stoneDark);
            AddPart(p, PrimitiveType.Cylinder, "ChimneyPotL", hallCenter + new Vector3(-1.52f, 4.88f, 0.96f), new Vector3(0.12f, 0.14f, 0.12f), Vector3.zero, clayPotMat);
            AddPart(p, PrimitiveType.Cylinder, "ChimneyPotR", hallCenter + new Vector3(-1.32f, 4.88f, 0.96f), new Vector3(0.12f, 0.14f, 0.12f), Vector3.zero, clayPotMat);
            refs.ChimneySmoke = CreateChimneySmoke(p, hallCenter + new Vector3(-1.42f, 5.06f, 0.96f));

            // Courtyard Supply Cart, Barrel, Crate & Flagpole
            AddStavedBarrel(p, new Vector3(-1.92f, 0.34f, -1.74f), oakPlank, ironMat);
            AddCrate(p, new Vector3(1.18f, 0.28f, -1.86f), oakPlank, timberMat);
            AddWoodenSupplyCart(p, new Vector3(-2.38f, 0.02f, -0.82f), Quaternion.Euler(0f, 22f, 0f), oakPlank, timberMat, ironMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(-2.12f, 0.04f, -1.62f), 4.45f, bannerMat, goldMat, ironMat);
        }

        // ---- 2. WOODCUTTER (2W, 0S -> 100% Wood Forester's Cabin, ZERO Stone!) ----

        private static void BuildWoodcutterComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material logMat = Palette.GetLit("WoodcutterLog", Palette.OakPlankWarm, 0.24f, 0f, "wood");
            Material darkTimber = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material weatheredLog = Palette.GetLit("WeatheredLog", Palette.WeatheredLog, 0.22f, 0f, "bark");
            Material roofMat = Palette.GetLit("RoofCedarShakes", Palette.RoofCedarWarm, 0.28f, 0f, "cedar_shakes", null, new Vector2(1.2f, 1.2f));
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.58f, 0f, null, Palette.WindowWarm * 0.45f);
            Material shutterMat = Palette.GetLit("ShutterRed", Palette.ShutterRed, 0.24f, 0f, "wood");
            Material steelMat = Palette.GetLit("AxeSteel", Palette.SteelPolished, 0.65f, 0.78f);
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material wattleMat = Palette.GetLit("WattleFence", Palette.MossyOak, 0.20f, 0f, "wattle_fence");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.24f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);

            // Compact notched round-log forester cabin offset left (-0.28, 0, 0.12) sitting on heavy oak sill logs
            Vector3 cab = new Vector3(-0.28f, 0f, 0.12f);
            float cw = 1.72f, cd = 1.54f;
            AddPart(p, PrimitiveType.Cube, "OakFloorDeck", cab + new Vector3(0f, 0.09f, 0f), new Vector3(cw + 0.18f, 0.14f, cd + 0.18f), Vector3.zero, darkTimber);
            AddPart(p, PrimitiveType.Cube, "CabinCore", cab + new Vector3(0f, 0.70f, 0f), new Vector3(cw, 1.12f, cd), Vector3.zero, logMat);

            Mesh logX = MedievalUnitMeshFactory.CreateRoughLogMesh(0.115f, cw + 0.34f, 9);
            Mesh logZ = MedievalUnitMeshFactory.CreateRoughLogMesh(0.115f, cd + 0.34f, 9);
            for (int row = 0; row < 5; row++)
            {
                float y = 0.24f + row * 0.21f;
                Material mRow = (row % 2 == 0) ? weatheredLog : darkTimber;
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"LogF_{row}", logX, cab + new Vector3(0f, y, -cd * 0.5f), Quaternion.Euler(0f, 0f, 90f), mRow);
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"LogB_{row}", logX, cab + new Vector3(0f, y, cd * 0.5f), Quaternion.Euler(0f, 0f, 90f), mRow);
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"LogL_{row}", logZ, cab + new Vector3(-cw * 0.5f, y + 0.10f, 0f), Quaternion.Euler(90f, 0f, 0f), logMat);
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"LogR_{row}", logZ, cab + new Vector3(cw * 0.5f, y + 0.10f, 0f), Quaternion.Euler(90f, 0f, 0f), logMat);
            }

            // Wooden-framed arched door & shuttered cottage window cleanly proud of log front
            float doorFaceZ = cab.z - cd * 0.5f - 0.10f;
            AddSculptedArchedPortal(p, new Vector3(cab.x + 0.22f, 0.16f, doorFaceZ), 0.68f, 0.98f, darkTimber, logMat, ironMat, goldMat);
            AddMedievalWindow(p, new Vector3(cab.x - 0.50f, 0.80f, doorFaceZ), Quaternion.identity, winMat, darkTimber, shutterMat, false);

            // Steep split-cedar roof + rustic WOODEN ridge smoke louver (ZERO stone!)
            AddSculptedGableRoof(p, 1.24f, cw + 0.66f, cd + 0.58f, 0.96f, 0.13f, roofMat, darkTimber, logMat, cab);
            AddPart(p, PrimitiveType.Cube, "WoodSmokeHood", cab + new Vector3(0.42f, 2.02f, 0.24f), new Vector3(0.32f, 0.44f, 0.32f), Vector3.zero, darkTimber);
            AddPart(p, PrimitiveType.Cube, "HoodCap", cab + new Vector3(0.42f, 2.28f, 0.24f), new Vector3(0.44f, 0.08f, 0.44f), Vector3.zero, roofMat);
            refs.ChimneySmoke = CreateChimneySmoke(p, cab + new Vector3(0.42f, 2.38f, 0.24f));

            // Curved timber woodshed lean-to sheltering split cordwood
            AddPart(p, PrimitiveType.Cube, "ShedPostF", new Vector3(1.16f, 0.62f, -0.58f), new Vector3(0.10f, 1.18f, 0.10f), Vector3.zero, darkTimber);
            AddPart(p, PrimitiveType.Cube, "ShedPostB", new Vector3(1.16f, 0.62f, 0.72f), new Vector3(0.10f, 1.18f, 0.10f), Vector3.zero, darkTimber);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "ShedCurvedRoof",
                MedievalBuildingMeshFactory.CreateCurvedRoofLeanToMesh(0.84f, 1.60f, 1.48f, 1.06f, 0.09f),
                new Vector3(0.92f, 0f, 0.08f), Quaternion.identity, roofMat);

            Mesh stackLog = MedievalUnitMeshFactory.CreateRoughLogMesh(0.095f, 0.58f, 8);
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 3 - r; c++)
                {
                    MedievalBuildingMeshFactory.CreateMeshObject(p, $"Cordwood_{r}_{c}", stackLog,
                        new Vector3(0.96f, 0.12f + r * 0.16f, -0.18f + c * 0.20f + r * 0.10f),
                        Quaternion.Euler(0f, 6f, 90f), (c + r) % 2 == 0 ? weatheredLog : logMat);
                }
            }

            // Wooden sawhorse + chopping stump with embedded axe + woven wattle fence corner
            MedievalBuildingMeshFactory.CreateMeshObject(p, "Sawhorse",
                MedievalBuildingMeshFactory.CreateWoodenSawhorseMesh(0.68f, 0.40f),
                new Vector3(-1.08f, 0.03f, -1.04f), Quaternion.Euler(0f, 28f, 0f), darkTimber);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "SawLog", stackLog,
                new Vector3(-1.08f, 0.51f, -1.04f), Quaternion.Euler(0f, 28f, 90f), logMat);

            AddPart(p, PrimitiveType.Cylinder, "ChoppingBlock", new Vector3(0.62f, 0.22f, -1.08f), new Vector3(0.38f, 0.22f, 0.38f), Vector3.zero, weatheredLog);
            var axeAnchor = CreateChild(p, "EmbeddedAxe");
            axeAnchor.transform.localPosition = new Vector3(0.64f, 0.48f, -1.06f);
            axeAnchor.transform.localRotation = Quaternion.Euler(-48f, -35f, 12f);
            MedievalBuildingMeshFactory.CreateMeshObject(axeAnchor.transform, "AxeHaft",
                MedievalUnitMeshFactory.CreateShapedHaftMesh(0.44f, 0.022f), new Vector3(0f, 0f, -0.22f), Quaternion.identity, logMat);
            MedievalBuildingMeshFactory.CreateMeshObject(axeAnchor.transform, "AxeHead",
                MedievalUnitMeshFactory.CreateBeardedAxeBladeMesh(), Vector3.zero, Quaternion.Euler(0f, 0f, 180f), steelMat);

            MedievalBuildingMeshFactory.CreateMeshObject(p, "WattleBack",
                MedievalBuildingMeshFactory.CreateWattleFenceSegmentMesh(1.15f, 0.52f),
                new Vector3(0.45f, 0f, 1.18f), Quaternion.Euler(0f, -12f, 0f), wattleMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.32f, 0.04f, 0.96f), 2.55f, bannerMat, goldMat, ironMat);
        }

        // ---- 3. STONE QUARRY (2W, 0S -> 100% Wooden Quarry Pavilion + Oak Jib Crane, ZERO Stone Building!) ----

        private static void BuildStoneQuarryComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material boardMat = Palette.GetLit("QuarryBoards", Palette.OakWeathered, 0.24f, 0f, "rough_boards");
            Material roofMat = Palette.GetLit("WoodShingleRoof", Palette.RoofCedarWarm, 0.28f, 0f, "cedar_shakes", null, new Vector2(1.2f, 1.2f));
            Material stoneLight = Palette.GetLit("QuarryOutputLight", Palette.GraniteLight, 0.22f, 0f, "stone");
            Material rockMat = Palette.GetLit("QuarryRawRock", Palette.GraniteMid, 0.20f, 0f, "rock");
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.24f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);

            // Open-sided 100% Wooden Carpenter/Mason Shelter Pavilion on left (-0.72, 0, 0.22)
            Vector3 sh = new Vector3(-0.72f, 0f, 0.22f);
            float sw = 1.48f, sd = 1.62f;
            AddPart(p, PrimitiveType.Cube, "WoodDeck", sh + new Vector3(0f, 0.08f, 0f), new Vector3(sw + 0.16f, 0.12f, sd + 0.16f), Vector3.zero, timberMat);
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cube, $"PavilionPost_{ix}_{iz}", sh + new Vector3(ix * sw * 0.44f, 0.72f, iz * sd * 0.44f), new Vector3(0.13f, 1.24f, 0.13f), Vector3.zero, timberMat);
                }
            }
            // Rough timber plank half-walls (left & back) keeping front open as an airy wooden mason workshop
            AddPart(p, PrimitiveType.Cube, "BackBoardWall", sh + new Vector3(0f, 0.70f, sd * 0.45f), new Vector3(sw * 0.94f, 1.12f, 0.09f), Vector3.zero, boardMat);
            AddPart(p, PrimitiveType.Cube, "LeftBoardWall", sh + new Vector3(-sw * 0.45f, 0.70f, 0f), new Vector3(0.09f, 1.12f, sd * 0.92f), Vector3.zero, boardMat);
            AddSculptedGableRoof(p, 1.30f, sw + 0.42f, sd + 0.40f, 0.74f, 0.11f, roofMat, timberMat, boardMat, sh);

            // Wooden mason tool bench & wooden mallet under the wooden pavilion
            AddPart(p, PrimitiveType.Cube, "WorkBenchTop", sh + new Vector3(0.10f, 0.56f, -0.10f), new Vector3(0.76f, 0.08f, 0.42f), Vector3.zero, plankMat);
            AddPart(p, PrimitiveType.Cube, "BenchLegL", sh + new Vector3(-0.20f, 0.34f, -0.10f), new Vector3(0.08f, 0.42f, 0.36f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "BenchLegR", sh + new Vector3(0.40f, 0.34f, -0.10f), new Vector3(0.08f, 0.42f, 0.36f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "ToolChest", sh + new Vector3(0.12f, 0.28f, 0.42f), new Vector3(0.46f, 0.30f, 0.32f), Vector3.zero, plankMat);

            // Quarried Stone OUTPUT sitting on wooden timber skids in the yard (not part of building!)
            AddPart(p, PrimitiveType.Cube, "SkidBeam1", new Vector3(1.06f, 0.08f, -0.58f), new Vector3(0.92f, 0.09f, 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "SkidBeam2", new Vector3(1.06f, 0.08f, -0.32f), new Vector3(0.92f, 0.09f, 0.12f), Vector3.zero, timberMat);
            Mesh rawMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(401, 0.42f, 0.40f, 0.38f, 0.24f, 0.32f);
            ToyTerrainMeshFactory.CreateMeshObject(p, "RawGraniteBoulder", rawMesh, new Vector3(0.36f, 0.04f, -0.82f), Quaternion.Euler(0f, 28f, 0f), rockMat);

            Mesh cutMesh = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.42f, 0.32f, 0.38f, 0.035f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "QuarriedBlock1", cutMesh, new Vector3(1.04f, 0.28f, -0.52f), Quaternion.Euler(0f, 16f, 0f), stoneLight);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "QuarriedBlock2", cutMesh, new Vector3(1.16f, 0.28f, -0.10f), Quaternion.Euler(0f, -14f, 0f), stoneLight);

            // Heavy Medieval Oak Treadwheel Swivel Crane (CranePivot animated) hoisting raw granite
            var craneObj = CreateChild(p, "CranePivot");
            craneObj.transform.localPosition = new Vector3(0.74f, 0f, 0.56f);
            refs.CranePivot = craneObj.transform;

            AddPart(craneObj.transform, PrimitiveType.Cube, "CraneCrossBaseA", new Vector3(0f, 0.06f, 0f), new Vector3(0.86f, 0.16f, 0.14f), Vector3.zero, timberMat);
            AddPart(craneObj.transform, PrimitiveType.Cube, "CraneCrossBaseB", new Vector3(0f, 0.06f, 0f), new Vector3(0.14f, 0.16f, 0.86f), Vector3.zero, timberMat);
            AddPart(craneObj.transform, PrimitiveType.Cylinder, "CraneMast", new Vector3(0f, 1.32f, 0f), new Vector3(0.20f, 1.28f, 0.20f), Vector3.zero, timberMat);
            AddPart(craneObj.transform, PrimitiveType.Cube, "CraneJib", new Vector3(0.62f, 2.42f, 0f), new Vector3(1.66f, 0.15f, 0.15f), new Vector3(0f, 0f, 14f), plankMat);
            AddPart(craneObj.transform, PrimitiveType.Cube, "CraneStrut", new Vector3(0.40f, 1.98f, 0f), new Vector3(0.92f, 0.11f, 0.11f), new Vector3(0f, 0f, 45f), timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(craneObj.transform, "WindlassWheel",
                MedievalBuildingMeshFactory.CreateSpokedWheelMesh(0.36f, 0.055f, 0.08f, 8),
                new Vector3(0.08f, 0.94f, 0.15f), Quaternion.Euler(0f, 90f, 0f), plankMat);
            AddPart(craneObj.transform, PrimitiveType.Cylinder, "PulleyBlock", new Vector3(1.24f, 2.46f, 0f), new Vector3(0.14f, 0.05f, 0.14f), new Vector3(90f, 0f, 0f), ironMat);
            AddPart(craneObj.transform, PrimitiveType.Cylinder, "CraneRope", new Vector3(1.24f, 1.88f, 0f), new Vector3(0.03f, 0.58f, 0.03f), Vector3.zero, Palette.GetLit("Rope", Palette.StrawGold, 0.22f, 0f, "cloth"));
            ToyTerrainMeshFactory.CreateMeshObject(craneObj.transform, "HoistedBoulder",
                ToyTerrainMeshFactory.CreateFacetedRockMesh(405, 0.24f, 0.22f, 0.22f, 0.22f, 0.28f),
                new Vector3(1.24f, 1.14f, 0f), Quaternion.identity, stoneLight);

            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.42f, 0.04f, 1.14f), 2.55f, bannerMat, goldMat, ironMat);
        }

        // ---- 4. HUNTER'S LODGE (2W, 1S -> Woodland Half-Timber Cottage + Modest Stone Hearth) ----

        private static void BuildHunterLodgeComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.18f, 0f, "stone");
            Material plasterMat = Palette.GetLit("WattleDaub", Palette.WattleDaub, 0.18f, 0f, "plaster");
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofMossSlate", Palette.RoofMossSlate, 0.28f, 0f, "cedar_shakes", null, new Vector2(1.2f, 1.2f));
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.58f, 0f, null, Palette.WindowWarm * 0.45f);
            Material shutterMat = Palette.GetLit("ShutterGreen", Palette.ShutterGreen, 0.24f, 0f, "wood");
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material leatherMat = Palette.GetLit("TanHide", Palette.LeatherTanned, 0.24f, 0f, "leather");
            Material wattleMat = Palette.GetLit("WattleFence", Palette.MossyOak, 0.20f, 0f, "wattle_fence");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.24f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);

            Vector3 cab = new Vector3(-0.08f, 0f, 0.16f);
            float cw = 1.96f, cd = 1.66f;
            AddPart(p, PrimitiveType.Cube, "OakSillFloor", cab + new Vector3(0f, 0.08f, 0f), new Vector3(cw + 0.12f, 0.14f, cd + 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "CabinWalls", cab + new Vector3(0f, 0.68f, 0f), new Vector3(cw, 1.12f, cd), Vector3.zero, plasterMat);

            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cube, $"FramePost_{ix}_{iz}", cab + new Vector3(ix * cw * 0.48f, 0.68f, iz * cd * 0.48f), new Vector3(0.13f, 1.16f, 0.13f), Vector3.zero, timberMat);
                }
            }

            float frontZ = cab.z - cd * 0.5f;
            AddSculptedArchedPortal(p, new Vector3(cab.x + 0.18f, 0.15f, frontZ), 0.70f, 0.98f, timberMat, plankMat, ironMat, goldMat);
            AddMedievalWindow(p, new Vector3(cab.x - 0.54f, 0.78f, frontZ), Quaternion.identity, winMat, timberMat, shutterMat, false);

            // Two rustic natural stepping stones leading to oak door
            Mesh stepMesh = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.42f, 0.07f, 0.30f, 0.025f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "StepStone1", stepMesh, new Vector3(cab.x + 0.18f, 0.05f, frontZ - 0.34f), Quaternion.Euler(0f, 8f, 0f), stoneDark);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "StepStone2", stepMesh, new Vector3(cab.x + 0.22f, 0.04f, frontZ - 0.70f), Quaternion.Euler(0f, -12f, 0f), stoneDark);

            // Stag-head & forked-antler trophy mounted over front door
            var trophy = CreateChild(p, "StagTrophy");
            trophy.transform.localPosition = new Vector3(cab.x + 0.18f, 1.32f, frontZ - 0.14f);
            trophy.transform.localRotation = Quaternion.Euler(-12f, 180f, 0f);
            trophy.transform.localScale = Vector3.one * 0.88f;
            Material deerMat = Palette.GetLit("DeerCoat", Palette.DeerCoatRich, 0.24f, 0f);
            Material antlerMat = Palette.GetLit("AntlerBone", Palette.AntlerBone, 0.30f, 0f);
            ToyTerrainMeshFactory.CreateMeshObject(trophy.transform, "StagHead", ToyTerrainMeshFactory.CreateSculptedDeerHeadMesh(), Vector3.zero, Quaternion.identity, deerMat);
            ToyTerrainMeshFactory.CreateMeshObject(trophy.transform, "AntlerL", ToyTerrainMeshFactory.CreateDeerAntlerMesh(true), new Vector3(-0.04f, 0.05f, -0.02f), Quaternion.identity, antlerMat);
            ToyTerrainMeshFactory.CreateMeshObject(trophy.transform, "AntlerR", ToyTerrainMeshFactory.CreateDeerAntlerMesh(false), new Vector3(0.04f, 0.05f, -0.02f), Quaternion.identity, antlerMat);

            AddSculptedGableRoof(p, 1.24f, cw + 0.62f, cd + 0.56f, 1.00f, 0.13f, roofMat, timberMat, plasterMat, cab);

            // Modest 1-Stone tapered fieldstone chimney + cobble firepit cauldron
            MedievalBuildingMeshFactory.CreateMeshObject(p, "FieldstoneChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.46f, 0.46f, 0.32f, 0.32f, 2.58f),
                new Vector3(cab.x + 0.68f, 0.02f, cab.z + 0.48f), Quaternion.identity, stoneDark);
            refs.ChimneySmoke = CreateChimneySmoke(p, new Vector3(cab.x + 0.68f, 2.70f, cab.z + 0.48f));

            // Archery Target Tripod + Leather Hide Frame + Cauldron Firepit
            AddPart(p, PrimitiveType.Cylinder, "TargetLegL", new Vector3(1.24f, 0.44f, -0.78f), new Vector3(0.06f, 0.46f, 0.06f), new Vector3(12f, 0f, 8f), timberMat);
            AddPart(p, PrimitiveType.Cylinder, "TargetLegR", new Vector3(1.46f, 0.44f, -0.78f), new Vector3(0.06f, 0.46f, 0.06f), new Vector3(12f, 0f, -8f), timberMat);
            AddPart(p, PrimitiveType.Cylinder, "TargetStraw", new Vector3(1.35f, 0.78f, -0.86f), new Vector3(0.50f, 0.08f, 0.50f), new Vector3(78f, -25f, 0f), Palette.GetLit("TargetWicker", Palette.StrawGold, 0.22f, 0f, "wicker"));
            AddPart(p, PrimitiveType.Cylinder, "TargetBull", new Vector3(1.31f, 0.78f, -0.91f), new Vector3(0.20f, 0.09f, 0.20f), new Vector3(78f, -25f, 0f), Palette.GetLit("Bull", Palette.TeamRed, 0.22f, 0f));
            AddPart(p, PrimitiveType.Cylinder, "StuckArrow", new Vector3(1.27f, 0.80f, -1.06f), new Vector3(0.022f, 0.22f, 0.022f), new Vector3(82f, -20f, 0f), plankMat);

            AddPart(p, PrimitiveType.Cube, "TanPostL", new Vector3(-1.28f, 0.56f, 0.14f), new Vector3(0.07f, 1.06f, 0.07f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "TanPostR", new Vector3(-1.28f, 0.56f, 0.78f), new Vector3(0.07f, 1.06f, 0.07f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "TanBar", new Vector3(-1.28f, 1.02f, 0.46f), new Vector3(0.06f, 0.06f, 0.72f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "TanHide", new Vector3(-1.28f, 0.68f, 0.46f), new Vector3(0.035f, 0.52f, 0.50f), Vector3.zero, leatherMat);

            Vector3 hearthCenter = new Vector3(-1.12f, 0.02f, -0.96f);
            Material cobbleMat = Palette.GetLit("HearthCobble", Palette.RiverCobble, 0.16f, 0f, "rock");
            for (int c = 0; c < 6; c++)
            {
                float ang = (c / 6f) * Mathf.PI * 2f;
                Vector3 sp = hearthCenter + new Vector3(Mathf.Cos(ang) * 0.23f, 0f, Mathf.Sin(ang) * 0.22f);
                Mesh stoneMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(710 + c, 0.085f, 0.075f, 0.080f, 0.25f, 0.30f);
                ToyTerrainMeshFactory.CreateMeshObject(p, $"HearthStone_{c}", stoneMesh, sp, Quaternion.Euler(0f, c * 55f, 0f), cobbleMat);
            }
            AddPart(p, PrimitiveType.Sphere, "EmberGlow", hearthCenter + Vector3.up * 0.06f, new Vector3(0.22f, 0.10f, 0.22f), Vector3.zero, Palette.GetLit("Ember", Palette.AccentGold, 0.45f, 0f, null, Palette.RoofTerracotta * 1.15f));
            for (int leg = 0; leg < 3; leg++)
            {
                float la = (leg / 3f) * Mathf.PI * 2f + 0.4f;
                AddPart(p, PrimitiveType.Cylinder, $"TripodLeg_{leg}", hearthCenter + new Vector3(Mathf.Cos(la) * 0.13f, 0.30f, Mathf.Sin(la) * 0.13f), new Vector3(0.028f, 0.34f, 0.028f), new Vector3(Mathf.Sin(la) * -22f, 0f, Mathf.Cos(la) * 22f), timberMat);
            }
            MedievalBuildingMeshFactory.CreateMeshObject(p, "IronCauldron",
                MedievalBuildingMeshFactory.CreateCauldronMesh(0.16f, 0.24f),
                hearthCenter + Vector3.up * 0.20f, Quaternion.identity, ironMat);

            MedievalBuildingMeshFactory.CreateMeshObject(p, "WattleBack",
                MedievalBuildingMeshFactory.CreateWattleFenceSegmentMesh(1.05f, 0.50f),
                new Vector3(0.70f, 0f, 1.16f), Quaternion.Euler(0f, 16f, 0f), wattleMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.26f, 0.04f, 1.10f), 2.55f, bannerMat, goldMat, ironMat);
        }

        // ---- 5. FARM (3W, 1S -> Compact L-Shaped Ancient Rounded-Thatch Farmhouse & Barn + Fieldstone Hearth) ----

        private static void BuildFarmComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.18f, 0f, "stone");
            Material cobbleMat = Palette.GetLit("FieldCobble", Palette.RiverCobble, 0.18f, 0f, "rock");
            Material plasterMat = Palette.GetLit("WattleDaub", Palette.WattleDaub, 0.18f, 0f, "plaster");
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material thatchMat = Palette.GetLit("RoofThatchWarm", Palette.ThatchWarm, 0.18f, 0f, "thatch", null, new Vector2(1.4f, 1.4f));
            Material wheatMat = Palette.GetLit("WheatSheafGold", Palette.WheatAmber, 0.22f, 0f, "thatch");
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.58f, 0f, null, Palette.WindowWarm * 0.45f);
            Material shutterMat = Palette.GetLit("ShutterGreen", Palette.ShutterGreen, 0.24f, 0f, "wood");
            Material wattleMat = Palette.GetLit("WattleFence", Palette.MossyOak, 0.20f, 0f, "wattle_fence");
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.24f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);

            // Compact Half-Timbered Farmhouse & Threshing Barn offset slightly left (-0.28, 0, 0.12)
            Vector3 barn = new Vector3(-0.28f, 0f, 0.12f);
            float bw = 2.28f, bd = 1.92f;
            AddPart(p, PrimitiveType.Cube, "OakSillFloor", barn + new Vector3(0f, 0.09f, 0f), new Vector3(bw + 0.10f, 0.14f, bd + 0.10f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "BarnWalls", barn + new Vector3(0f, 0.78f, 0f), new Vector3(bw, 1.24f, bd), Vector3.zero, plasterMat);

            // Modest 1-Stone natural fieldstone footing boulders tucked against front corners
            for (int ix = -1; ix <= 1; ix += 2)
            {
                Mesh cornerBoulder = ToyTerrainMeshFactory.CreateFacetedRockMesh(720 + ix, 0.22f, 0.16f, 0.20f, 0.22f, 0.25f);
                ToyTerrainMeshFactory.CreateMeshObject(p, $"CornerRock_{ix}", cornerBoulder, barn + new Vector3(ix * bw * 0.48f, 0.04f, -bd * 0.48f), Quaternion.Euler(0f, ix * 25f, 0f), cobbleMat);
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cube, $"BarnPost_{ix}_{iz}", barn + new Vector3(ix * bw * 0.48f, 0.78f, iz * bd * 0.48f), new Vector3(0.13f, 1.28f, 0.13f), Vector3.zero, timberMat);
                }
            }
            AddPart(p, PrimitiveType.Cube, "BarnBeamMid", barn + new Vector3(0f, 1.36f, -bd * 0.5f - 0.02f), new Vector3(bw + 0.06f, 0.13f, 0.08f), Vector3.zero, timberMat);

            // Recessed Arched Double Barn Doors (strictly proud, ZERO Z-fighting)
            float barnFrontZ = barn.z - bd * 0.5f;
            AddSculptedArchedPortal(p, new Vector3(barn.x + 0.24f, 0.16f, barnFrontZ), 1.12f, 1.08f, timberMat, plankMat, ironMat, goldMat);
            AddPart(p, PrimitiveType.Cube, "DoubleDoorSeam", new Vector3(barn.x + 0.24f, 0.64f, barnFrontZ - 0.104f), new Vector3(0.045f, 0.88f, 0.02f), Vector3.zero, timberMat);
            AddMedievalWindow(p, new Vector3(barn.x - 0.66f, 0.86f, barnFrontZ), Quaternion.identity, winMat, timberMat, shutterMat, true);

            // Organically Rounded Golden Reed-Thatch Roof with Deep Overhanging Brow!
            MedievalBuildingMeshFactory.CreateMeshObject(p, "RoundedThatchRoof",
                MedievalBuildingMeshFactory.CreateRoundedThatchRoofMesh(bw + 0.76f, bd + 0.68f, 1.22f, 0.24f),
                barn + new Vector3(0f, 1.34f, 0f), Quaternion.identity, thatchMat);

            // Projecting Front Hayloft Pulley Beam & Hanging Wheat Sheaf tucked cleanly under Brow
            AddPart(p, PrimitiveType.Cube, "HoistBeam", new Vector3(barn.x + 0.24f, 2.02f, barnFrontZ - 0.28f), new Vector3(0.11f, 0.11f, 0.56f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cylinder, "HoistRope", new Vector3(barn.x + 0.24f, 1.76f, barnFrontZ - 0.50f), new Vector3(0.022f, 0.24f, 0.022f), Vector3.zero, Palette.GetLit("Rope", Palette.StrawGold, 0.2f, 0f));
            MedievalBuildingMeshFactory.CreateMeshObject(p, "HoistSheaf",
                MedievalBuildingMeshFactory.CreateTiedWheatSheafMesh(0.15f, 0.38f),
                new Vector3(barn.x + 0.24f, 1.28f, barnFrontZ - 0.50f), Quaternion.identity, wheatMat);

            // Curved Side Thatch Wagon Lean-To + Stacked Wheat Sheaves + Grain Cart + Wattle Paddock Fence
            AddPart(p, PrimitiveType.Cube, "LeanPostF", new Vector3(1.24f, 0.62f, -0.68f), new Vector3(0.11f, 1.12f, 0.11f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "LeanPostB", new Vector3(1.24f, 0.62f, 0.76f), new Vector3(0.11f, 1.12f, 0.11f), Vector3.zero, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "LeanThatchRoof",
                MedievalBuildingMeshFactory.CreateCurvedRoofLeanToMesh(0.88f, 1.80f, 1.48f, 1.02f, 0.14f),
                new Vector3(1.00f, 0f, 0.04f), Quaternion.identity, thatchMat);

            Mesh sheafMesh = MedievalBuildingMeshFactory.CreateTiedWheatSheafMesh(0.19f, 0.52f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "WheatSheaf1", sheafMesh, new Vector3(1.06f, 0.04f, -0.22f), Quaternion.Euler(0f, 12f, 0f), wheatMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "WheatSheaf2", sheafMesh, new Vector3(1.06f, 0.04f, 0.34f), Quaternion.Euler(0f, -18f, 0f), wheatMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "WheatSheaf3", sheafMesh, new Vector3(1.12f, 0.04f, 0.84f), Quaternion.Euler(4f, 40f, 0f), wheatMat);

            AddWoodenSupplyCart(p, new Vector3(-1.32f, 0.02f, -1.28f), Quaternion.Euler(0f, 34f, 0f), plankMat, timberMat, ironMat);
            AddStavedBarrel(p, new Vector3(1.02f, 0.33f, -1.16f), plankMat, ironMat);

            MedievalBuildingMeshFactory.CreateMeshObject(p, "WattleBack",
                MedievalBuildingMeshFactory.CreateWattleFenceSegmentMesh(1.30f, 0.54f),
                new Vector3(0.65f, 0f, 1.44f), Quaternion.Euler(0f, -14f, 0f), wattleMat);

            // Modest 1-Stone fieldstone hearth chimney
            MedievalBuildingMeshFactory.CreateMeshObject(p, "FarmChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.46f, 0.46f, 0.32f, 0.32f, 2.66f),
                barn + new Vector3(-0.84f, 0.02f, 0.54f), Quaternion.identity, stoneDark);
            refs.ChimneySmoke = CreateChimneySmoke(p, barn + new Vector3(-0.84f, 2.76f, 0.54f));
            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.52f, 0.04f, 1.12f), 2.75f, bannerMat, goldMat, ironMat);
        }

        // ---- 6. FISHERMAN'S HUT (2W, 1S -> Weathered Wood Timber-Stilt Pier Cottage + Cobble Hearth & Skiff) ----

        private static void BuildFishermanHutComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material cobbleMat = Palette.GetLit("RiverCobbles", Palette.RiverCobble, 0.16f, 0f, "rock");
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.18f, 0f, "stone");
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("WeatheredPlanks", Palette.OakWeathered, 0.24f, 0f, "rough_boards");
            Material deckMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.25f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofTealSlate", Palette.RoofTealSlate, 0.30f, 0f, "slate_shingles", null, new Vector2(1.2f, 1.2f));
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.58f, 0f, null, Palette.WindowWarm * 0.48f);
            Material shutterMat = Palette.GetLit("ShutterGreen", Palette.ShutterGreen, 0.24f, 0f, "wood");
            Material fishMat = Palette.GetLit("DryFish", Palette.FishSilverBlue, 0.55f, 0.12f);
            Material fishFinMat = Palette.GetLit("DryFishFin", Palette.FishCoralFin, 0.32f, 0f);
            Material wickerMat = Palette.GetLit("WickerTrap", Palette.StrawGold, 0.22f, 0f, "wicker");
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.24f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);

            // Elevated Oak Stilt Deck anchored with modest natural river cobbles (`1 Stone`)
            Vector3 cab = new Vector3(-0.24f, 0f, 0.14f);
            float cw = 1.78f, cd = 1.54f;
            AddPart(p, PrimitiveType.Cube, "PierDeck", cab + new Vector3(0.08f, 0.24f, -0.10f), new Vector3(cw + 0.36f, 0.09f, cd + 0.42f), Vector3.zero, deckMat);
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 stiltPos = cab + new Vector3(ix * (cw * 0.52f), 0.12f, iz * (cd * 0.54f));
                    AddPart(p, PrimitiveType.Cylinder, $"DeckStilt_{ix}_{iz}", stiltPos, new Vector3(0.13f, 0.16f, 0.13f), Vector3.zero, timberMat);
                    Mesh cob = ToyTerrainMeshFactory.CreateFacetedRockMesh(740 + ix * 3 + iz, 0.18f, 0.12f, 0.17f, 0.22f, 0.28f);
                    ToyTerrainMeshFactory.CreateMeshObject(p, $"ShoreCobble_{ix}_{iz}", cob, new Vector3(stiltPos.x, 0.02f, stiltPos.z), Quaternion.Euler(0f, (ix + iz) * 30f, 0f), cobbleMat);
                }
            }

            // Weathered Vertical Plank Cabin
            AddPart(p, PrimitiveType.Cube, "CabinWalls", cab + new Vector3(0f, 0.84f, 0f), new Vector3(cw, 1.12f, cd), Vector3.zero, plankMat);
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cylinder, $"CornerPost_{ix}_{iz}", cab + new Vector3(ix * cw * 0.48f, 0.84f, iz * cd * 0.48f), new Vector3(0.11f, 0.58f, 0.11f), Vector3.zero, timberMat);
                }
            }

            float frontZ = cab.z - cd * 0.5f;
            AddSculptedArchedPortal(p, new Vector3(cab.x + 0.22f, 0.28f, frontZ), 0.68f, 0.96f, timberMat, deckMat, ironMat, goldMat);
            AddMedievalWindow(p, new Vector3(cab.x - 0.50f, 0.90f, frontZ), Quaternion.identity, winMat, timberMat, shutterMat, true);
            AddLanternPost(p, new Vector3(cab.x + 0.72f, 0.28f, frontZ - 0.20f), ironMat, winMat);

            AddSculptedGableRoof(p, 1.38f, cw + 0.58f, cd + 0.54f, 0.96f, 0.12f, roofMat, timberMat, plankMat, cab);

            // Modest 1-Stone river-stone chimney
            MedievalBuildingMeshFactory.CreateMeshObject(p, "HutChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.42f, 0.42f, 0.28f, 0.28f, 2.48f),
                cab + new Vector3(-0.62f, 0.10f, 0.46f), Quaternion.identity, stoneDark);
            refs.ChimneySmoke = CreateChimneySmoke(p, cab + new Vector3(-0.62f, 2.66f, 0.46f));

            // River Rowboat Skiff beside cabin + Drying Rack with Trout + Wicker Trap + Salt Barrel
            MedievalBuildingMeshFactory.CreateMeshObject(p, "CradleF",
                MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.52f, 0.10f, 0.10f, 0.02f),
                new Vector3(1.14f, 0.06f, -0.06f), Quaternion.identity, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "CradleB",
                MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.52f, 0.10f, 0.10f, 0.02f),
                new Vector3(1.14f, 0.06f, 0.72f), Quaternion.identity, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "RiverSkiff",
                MedievalBuildingMeshFactory.CreateWoodenSkiffMesh(1.48f, 0.62f, 0.32f),
                new Vector3(1.14f, 0.10f, 0.34f), Quaternion.Euler(0f, -8f, 0f), deckMat);

            AddPart(p, PrimitiveType.Cylinder, "OarShaft", new Vector3(0.76f, 0.64f, -0.82f), new Vector3(0.036f, 0.62f, 0.036f), new Vector3(-16f, 0f, 14f), timberMat);
            AddPart(p, PrimitiveType.Cube, "OarBlade", new Vector3(0.90f, 0.20f, -0.92f), new Vector3(0.14f, 0.32f, 0.03f), new Vector3(-16f, 0f, 14f), deckMat);

            AddPart(p, PrimitiveType.Cylinder, "RackPostL", new Vector3(1.06f, 0.50f, -1.04f), new Vector3(0.06f, 0.44f, 0.06f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cylinder, "RackPostR", new Vector3(1.06f, 0.50f, -0.40f), new Vector3(0.06f, 0.44f, 0.06f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cylinder, "RackBar", new Vector3(1.06f, 0.92f, -0.72f), new Vector3(0.045f, 0.40f, 0.045f), new Vector3(90f, 0f, 0f), deckMat);

            Mesh fishBody = ToyTerrainMeshFactory.CreateFishBodyMesh(0.34f, 0.11f, 0.085f);
            Mesh fishTail = ToyTerrainMeshFactory.CreateFishTailFinMesh(0.10f);
            for (int f = 0; f < 3; f++)
            {
                float fz = -0.92f + f * 0.20f;
                var fishHolder = CreateChild(p, $"DryTrout_{f}");
                fishHolder.transform.localPosition = new Vector3(1.06f, 0.70f, fz);
                fishHolder.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ToyTerrainMeshFactory.CreateMeshObject(fishHolder.transform, "Body", fishBody, Vector3.zero, Quaternion.identity, fishMat);
                ToyTerrainMeshFactory.CreateMeshObject(fishHolder.transform, "Tail", fishTail, new Vector3(0f, 0f, -0.16f), Quaternion.identity, fishFinMat);
            }

            MedievalBuildingMeshFactory.CreateMeshObject(p, "WickerTrap1",
                MedievalBuildingMeshFactory.CreateWickerTrapMesh(0.15f, 0.42f),
                new Vector3(0.98f, 0.18f, 1.12f), Quaternion.Euler(90f, 22f, 0f), wickerMat);
            AddStavedBarrel(p, new Vector3(-1.08f, 0.56f, -0.84f), deckMat, ironMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.26f, 0.04f, 1.06f), 2.55f, bannerMat, goldMat, ironMat);
        }

        // ---- 7. BARRACKS (3W, 2S -> Compact Stone Lower Keep + Overhanging Timber Guard Loft & Yard) ----

        private static void BuildBarracksComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneLight = Palette.GetLit("StoneLight", Palette.GraniteLight, 0.22f, 0f, "stone", null, new Vector2(1.5f, 1.1f));
            Material stoneDark = Palette.GetLit("StoneDark", Palette.GraniteDark, 0.18f, 0f, "stone", null, new Vector2(1.4f, 1.1f));
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material roofMat = Palette.GetLit("RoofSlateDeep", Palette.RoofSlateDeep, 0.32f, 0f, "slate_shingles", null, new Vector2(1.2f, 1.2f));
            Material plasterMat = Palette.GetLit("WattleDaub", Palette.WattleDaub, 0.18f, 0f, "plaster");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.24f, 0f, "cloth");
            Material stripeMat = Palette.GetLit("AwningStripe", teamColor, 0.24f, 0f, "stripe");
            Material steelMat = Palette.GetLit("SteelPolished", Palette.SteelPolished, 0.64f, 0.78f);
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);
            Material slitMat = Palette.GetLit("ArrowSlit", Palette.EyeInk, 0.1f, 0f);
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.58f, 0f, null, Palette.WindowWarm * 0.45f);

            // Balanced Stone Lower Keep (`2S`) + Heavy Overhanging Timber Upper Loft (`3W`)
            Vector3 keep = new Vector3(-0.34f, 0f, 0.16f);
            float kw = 2.48f, kd = 2.02f;
            AddPart(p, PrimitiveType.Cube, "HallStoneBase", keep + new Vector3(0f, 0.72f, 0f), new Vector3(kw, 1.40f, kd), Vector3.zero, stoneLight);
            AddCornerQuoins(p, keep, kw + 0.04f, kd + 0.04f, 0.04f, 1.36f, 4, stoneDark);

            float frontZ = keep.z - kd * 0.5f;
            AddSculptedArchedPortal(p, new Vector3(keep.x, 0.04f, frontZ), 1.04f, 1.16f, stoneDark, plankMat, ironMat, goldMat);
            for (int px = -1; px <= 1; px++)
            {
                AddPart(p, PrimitiveType.Cube, $"PortcullisBar_{px}", new Vector3(keep.x + px * 0.18f, 0.90f, frontZ - 0.10f), new Vector3(0.036f, 0.36f, 0.036f), Vector3.zero, ironMat);
            }
            AddPart(p, PrimitiveType.Cube, "PortcullisCross", new Vector3(keep.x, 0.82f, frontZ - 0.10f), new Vector3(0.64f, 0.036f, 0.036f), Vector3.zero, ironMat);

            AddPart(p, PrimitiveType.Cube, "BarracksSlitL", new Vector3(keep.x - 0.82f, 0.88f, frontZ - 0.02f), new Vector3(0.12f, 0.42f, 0.05f), Vector3.zero, slitMat);
            AddPart(p, PrimitiveType.Cube, "BarracksSlitR", new Vector3(keep.x + 0.82f, 0.88f, frontZ - 0.02f), new Vector3(0.12f, 0.42f, 0.05f), Vector3.zero, slitMat);

            // Overhanging Half-Timbered Guard Loft (`3 Wood`) on Corbels
            float loftW = kw + 0.24f, loftD = kd + 0.22f;
            AddPart(p, PrimitiveType.Cube, "GuardLoftJetty", keep + new Vector3(0f, 1.48f, 0f), new Vector3(loftW + 0.08f, 0.13f, loftD + 0.08f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "GuardLoftWalls", keep + new Vector3(0f, 1.84f, 0f), new Vector3(loftW, 0.62f, loftD), Vector3.zero, plasterMat);
            Mesh corbelMesh = MedievalBuildingMeshFactory.CreateCorbelMesh(0.14f, 0.22f, 0.16f);
            for (int c = -1; c <= 1; c++)
            {
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"LoftCorbel_{c}", corbelMesh, new Vector3(keep.x + c * 0.82f, 1.22f, frontZ), Quaternion.Euler(0f, 180f, 0f), timberMat);
            }
            for (int ix = -1; ix <= 1; ix += 2)
            {
                AddPart(p, PrimitiveType.Cube, $"LoftPost_{ix}", new Vector3(keep.x + ix * loftW * 0.48f, 1.84f, keep.z - loftD * 0.5f - 0.02f), new Vector3(0.12f, 0.66f, 0.07f), Vector3.zero, timberMat);
            }

            AddSculptedGableRoof(p, 2.14f, loftW + 0.48f, loftD + 0.46f, 1.06f, 0.13f, roofMat, timberMat, plasterMat, keep);
            AddRoofDormer(p, new Vector3(keep.x - 0.90f, 2.72f, keep.z), Quaternion.Euler(0f, 90f, 0f), plasterMat, roofMat, timberMat, winMat);

            Mesh shieldMesh = MedievalBuildingMeshFactory.CreateHeaterShieldMesh(0.36f, 0.44f, 0.055f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "WallShieldL", shieldMesh, new Vector3(keep.x - 0.86f, 1.12f, frontZ - 0.06f), Quaternion.identity, bannerMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "WallShieldR", shieldMesh, new Vector3(keep.x + 0.86f, 1.12f, frontZ - 0.06f), Quaternion.identity, bannerMat);

            MedievalBuildingMeshFactory.CreateMeshObject(p, "BarracksChimney",
                MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.48f, 0.48f, 0.34f, 0.34f, 3.16f),
                keep + new Vector3(-0.98f, 0.02f, 0.70f), Quaternion.identity, stoneDark);
            refs.ChimneySmoke = CreateChimneySmoke(p, keep + new Vector3(-0.98f, 3.24f, 0.70f));

            // Right-Side Timber Training Shelter with Curved Striped Canvas Awning + Anvil + Dummy
            AddPart(p, PrimitiveType.Cube, "AwningPost1", new Vector3(1.56f, 0.72f, -0.78f), new Vector3(0.12f, 1.40f, 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "AwningPost2", new Vector3(1.56f, 0.72f, 0.84f), new Vector3(0.12f, 1.40f, 0.12f), Vector3.zero, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "CurvedAwning",
                MedievalBuildingMeshFactory.CreateCurvedRoofLeanToMesh(0.92f, 1.88f, 1.56f, 1.24f, 0.08f),
                new Vector3(1.24f, 0f, 0.03f), Quaternion.identity, stripeMat);

            AddPart(p, PrimitiveType.Cylinder, "AnvilStump", new Vector3(1.32f, 0.18f, 0.44f), new Vector3(0.28f, 0.16f, 0.28f), Vector3.zero, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "ForgeAnvil",
                MedievalBuildingMeshFactory.CreateAnvilMesh(0.48f, 0.28f),
                new Vector3(1.32f, 0.34f, 0.44f), Quaternion.Euler(0f, -35f, 0f), ironMat);

            var dummyPivot = CreateChild(p, "TrainingDummyPivot");
            dummyPivot.transform.localPosition = new Vector3(1.32f, 0.02f, -0.82f);
            refs.TrainingDummyPivot = dummyPivot.transform;
            AddPart(dummyPivot.transform, PrimitiveType.Cylinder, "DummyPost", new Vector3(0f, 0.54f, 0f), new Vector3(0.10f, 0.54f, 0.10f), Vector3.zero, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(dummyPivot.transform, "DummyTorso",
                MedievalBuildingMeshFactory.CreateTiedWheatSheafMesh(0.16f, 0.52f),
                new Vector3(0f, 0.52f, 0f), Quaternion.identity, Palette.GetLit("Straw", Palette.StrawGold, 0.20f, 0f, "thatch"));
            AddPart(dummyPivot.transform, PrimitiveType.Cube, "DummyArms", new Vector3(0f, 0.90f, 0f), new Vector3(0.78f, 0.10f, 0.10f), Vector3.zero, plankMat);
            MedievalBuildingMeshFactory.CreateMeshObject(dummyPivot.transform, "DummyBuckler",
                MedievalBuildingMeshFactory.CreateHeaterShieldMesh(0.26f, 0.32f, 0.045f),
                new Vector3(-0.34f, 0.90f, -0.06f), Quaternion.identity, bannerMat);
            MedievalBuildingMeshFactory.CreateMeshObject(dummyPivot.transform, "DummyHelm",
                MedievalUnitMeshFactory.CreateKettleHelmetMesh(),
                new Vector3(0f, 0.84f, 0f), Quaternion.identity, steelMat);

            // Weapon Rack in front yard
            AddPart(p, PrimitiveType.Cube, "RackRail", new Vector3(-1.18f, 0.44f, -1.16f), new Vector3(0.88f, 0.08f, 0.08f), Vector3.zero, timberMat);
            for (int sw = 0; sw < 2; sw++)
            {
                var rackSword = CreateChild(p, $"RackSword_{sw}");
                rackSword.transform.localPosition = new Vector3(-1.38f + sw * 0.18f, 0.42f, -1.20f);
                rackSword.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                MedievalUnitMeshFactory.CreateMeshObject(rackSword.transform, "Blade",
                    MedievalUnitMeshFactory.CreateArmingSwordBladeMesh(0.42f, 0.036f, 0.016f), Vector3.zero, Quaternion.identity, steelMat);
                AddPart(rackSword.transform, PrimitiveType.Cube, "Guard", Vector3.zero, new Vector3(0.16f, 0.028f, 0.036f), Vector3.zero, goldMat);
            }
            MedievalBuildingMeshFactory.CreateMeshObject(p, "RackShield", shieldMesh, new Vector3(-0.98f, 0.34f, -1.21f), Quaternion.identity, bannerMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(-1.58f, 0.04f, 1.18f), 3.45f, bannerMat, goldMat, ironMat);
        }

        // ---- 8. DEFENSE TOWER (2W, 3S -> Circular/Decagonal Stone Keep + Timber Defensive Hoarding Gallery!) ----

        private static void BuildDefenseTowerComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneLight = Palette.GetLit("TowerStoneLight", Palette.GraniteLight, 0.22f, 0f, "stone", null, new Vector2(2.0f, 1.6f));
            Material stoneDark = Palette.GetLit("TowerStoneDark", Palette.GraniteDark, 0.18f, 0f, "stone", null, new Vector2(1.4f, 1.2f));
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material plankMat = Palette.GetLit("TowerHoardPlanks", Palette.OakPlankWarm, 0.24f, 0f, "wood");
            Material roofMat = Palette.GetFactionRoofMaterial(teamColor);
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.24f, 0f, "cloth");
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);
            Material slitMat = Palette.GetLit("ArrowSlit", Palette.EyeInk, 0.1f, 0f);

            // Round Battered Stone Keep seated organically in grass (NO bulky rectangular stone slab!)
            MedievalBuildingMeshFactory.CreateMeshObject(p, "RoundStoneKeep",
                MedievalBuildingMeshFactory.CreateRoundTowerShaftMesh(1.18f, 0.96f, 3.05f, 10),
                Vector3.zero, Quaternion.identity, stoneLight);

            // 4 Sloped Stone Footing Buttress Spurs anchoring Keep
            Mesh buttressMesh = MedievalBuildingMeshFactory.CreateTaperedChimneyMesh(0.46f, 0.46f, 0.28f, 0.28f, 1.04f);
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                MedievalBuildingMeshFactory.CreateMeshObject(p, $"KeepButtress_{i}", buttressMesh,
                    new Vector3(Mathf.Cos(a) * 1.02f, -0.02f, Mathf.Sin(a) * 1.02f), Quaternion.Euler(0f, i * 90f + 45f, 0f), stoneDark);
            }

            // Stone Portal cleanly proud on front arc + Splayed Arrow Slits + Side Heater Shields
            AddSculptedArchedPortal(p, new Vector3(0f, 0.04f, -1.04f), 0.78f, 1.06f, stoneDark, plankMat, ironMat, goldMat);
            for (int s = 0; s < 4; s++)
            {
                float a = s * 90f * Mathf.Deg2Rad;
                Vector3 slitPos = new Vector3(Mathf.Sin(a) * 0.99f, 2.08f, -Mathf.Cos(a) * 0.99f);
                AddPart(p, PrimitiveType.Cube, $"ArrowSlit_{s}", slitPos, new Vector3(0.12f, 0.50f, 0.08f), new Vector3(0f, -s * 90f, 0f), slitMat);
            }

            Mesh heaterShield = MedievalBuildingMeshFactory.CreateHeaterShieldMesh(0.48f, 0.58f, 0.065f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "TowerShieldL", heaterShield, new Vector3(-1.02f, 1.48f, 0f), Quaternion.Euler(0f, 90f, 0f), bannerMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "TowerShieldR", heaterShield, new Vector3(1.02f, 1.48f, 0f), Quaternion.Euler(0f, -90f, 0f), bannerMat);

            // Historical 2-Wood Projecting Timber Defensive Hoarding Gallery supported on Oak Corbels
            for (int i = 0; i < 8; i++)
            {
                float angDeg = i * 45f;
                float rad = angDeg * Mathf.Deg2Rad;
                AddPart(p, PrimitiveType.Cube, $"HoardCorbel_{i}",
                    new Vector3(Mathf.Sin(rad) * 1.02f, 2.94f, Mathf.Cos(rad) * 1.02f),
                    new Vector3(0.13f, 0.14f, 0.42f), new Vector3(-24f, angDeg, 0f), timberMat);
            }
            MedievalBuildingMeshFactory.CreateMeshObject(p, "TimberHoardingGallery",
                MedievalBuildingMeshFactory.CreateWoodenHoardingGalleryMesh(0.94f, 1.24f, 0.74f, 10),
                new Vector3(0f, 2.98f, 0f), Quaternion.identity, plankMat);
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                AddPart(p, PrimitiveType.Cube, $"HoardLoophole_{i}", new Vector3(Mathf.Cos(a) * 1.23f, 3.38f, Mathf.Sin(a) * 1.23f), new Vector3(0.14f, 0.22f, 0.14f), Vector3.zero, slitMat);
            }

            // Bell-Cast 12-Sided Conical Terracotta Watch Spire + Pennant
            MedievalBuildingMeshFactory.CreateMeshObject(p, "TowerConicalSpire",
                MedievalBuildingMeshFactory.CreateConicalTurretRoofMesh(1.42f, 1.72f, 12, 0.18f),
                new Vector3(0f, 3.70f, 0f), Quaternion.identity, roofMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(0f, 5.36f, 0f), 1.62f, bannerMat, goldMat, ironMat);
        }

        // ---- 9. PATHFINDER'S LODGE (2W, 0S -> 100% Wood Timber Lookout & Cartographer's Outpost) ----

        private static void BuildPathfinderLodgeComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material plankMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material logMat = Palette.GetLit("ScoutLogs", Palette.WeatheredLog, 0.22f, 0f, "bark");
            Material roofMat = Palette.GetLit("ScoutRoof", Palette.RoofCedarWarm, 0.28f, 0f, "cedar_shakes", null, new Vector2(1.2f, 1.2f));
            Material canopyMat = Palette.GetLit("ScoutCanopy", Palette.ScoutCloakMoss, 0.22f, 0f, "cloth");
            Material winMat = Palette.GetLit("WindowWarm", Palette.WindowWarm, 0.58f, 0f, null, Palette.WindowWarm * 0.45f);
            Material shutterMat = Palette.GetLit("ShutterGreen", Palette.ShutterGreen, 0.24f, 0f, "wood");
            Material parchmentMat = Palette.GetLit("ScoutMap", Palette.ScoutParchment, 0.22f, 0f, "cloth");
            Material brassMat = Palette.GetLit("BrassGear", Palette.BronzeAged, 0.58f, 0.65f);
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.24f, 0f, "cloth");
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.55f, 0.55f);

            // Main Scout Cabin on Left (-0.42, 0, 0.14)
            Vector3 cab = new Vector3(-0.42f, 0f, 0.14f);
            float cw = 1.62f, cd = 1.48f;
            AddPart(p, PrimitiveType.Cube, "DeckFloor", cab + new Vector3(0.08f, 0.09f, -0.06f), new Vector3(cw + 0.28f, 0.14f, cd + 0.28f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "CabinWalls", cab + new Vector3(0f, 0.68f, 0f), new Vector3(cw, 1.08f, cd), Vector3.zero, plankMat);

            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cube, $"CornerPost_{ix}_{iz}", cab + new Vector3(ix * cw * 0.48f, 0.68f, iz * cd * 0.48f), new Vector3(0.13f, 1.12f, 0.13f), Vector3.zero, timberMat);
                }
            }

            float frontZ = cab.z - cd * 0.5f;
            AddSculptedArchedPortal(p, new Vector3(cab.x + 0.18f, 0.16f, frontZ), 0.66f, 0.96f, timberMat, logMat, ironMat, goldMat);
            AddMedievalWindow(p, new Vector3(cab.x - 0.46f, 0.78f, frontZ), Quaternion.identity, winMat, timberMat, shutterMat, true);
            AddSculptedGableRoof(p, 1.22f, cw + 0.56f, cd + 0.54f, 0.88f, 0.12f, roofMat, timberMat, plankMat, cab);

            // Wooden ridge chimney louver + subtle campfire smoke
            AddPart(p, PrimitiveType.Cube, "WoodSmokeHood", cab + new Vector3(-0.34f, 1.98f, 0.24f), new Vector3(0.28f, 0.40f, 0.28f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "HoodCap", cab + new Vector3(-0.34f, 2.22f, 0.24f), new Vector3(0.38f, 0.08f, 0.38f), Vector3.zero, roofMat);
            refs.ChimneySmoke = CreateChimneySmoke(p, cab + new Vector3(-0.34f, 2.32f, 0.24f));

            // Right-Side Timber Crow's-Nest Lookout Tower (+0.96, 0, 0.24)
            Vector3 twr = new Vector3(0.96f, 0f, 0.24f);
            float tw = 1.06f, td = 1.06f;
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cube, $"LookoutStilt_{ix}_{iz}", twr + new Vector3(ix * 0.44f, 1.38f, iz * 0.44f), new Vector3(0.11f, 2.74f, 0.11f), Vector3.zero, timberMat);
                }
            }
            AddPart(p, PrimitiveType.Cube, "LookoutDeck", twr + new Vector3(0f, 1.66f, 0f), new Vector3(tw + 0.16f, 0.12f, td + 0.16f), Vector3.zero, plankMat);
            AddPart(p, PrimitiveType.Cube, "RailN", twr + new Vector3(0f, 2.02f, td * 0.5f), new Vector3(tw, 0.08f, 0.08f), Vector3.zero, logMat);
            AddPart(p, PrimitiveType.Cube, "RailS", twr + new Vector3(0f, 2.02f, -td * 0.5f), new Vector3(tw, 0.08f, 0.08f), Vector3.zero, logMat);
            AddPart(p, PrimitiveType.Cube, "RailE", twr + new Vector3(tw * 0.5f, 2.02f, 0f), new Vector3(0.08f, 0.08f, td - 0.10f), Vector3.zero, logMat);
            AddPart(p, PrimitiveType.Cube, "RailW", twr + new Vector3(-tw * 0.5f, 2.02f, 0f), new Vector3(0.08f, 0.08f, td - 0.10f), Vector3.zero, logMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "LookoutRoof",
                MedievalBuildingMeshFactory.CreatePyramidalSpireMesh(1.42f, 1.42f, 0.72f, 4, 0.12f),
                twr + new Vector3(0f, 2.72f, 0f), Quaternion.identity, roofMat);

            // Wooden ladder ascending to the crow's nest
            AddPart(p, PrimitiveType.Cube, "LadderL", twr + new Vector3(-0.18f, 0.86f, -0.68f), new Vector3(0.055f, 1.78f, 0.055f), new Vector3(-16f, 0f, 0f), logMat);
            AddPart(p, PrimitiveType.Cube, "LadderR", twr + new Vector3(0.18f, 0.86f, -0.68f), new Vector3(0.055f, 1.78f, 0.055f), new Vector3(-16f, 0f, 0f), logMat);
            for (int rIdx = 0; rIdx < 5; rIdx++)
            {
                float frac = (rIdx + 1) / 6f;
                AddPart(p, PrimitiveType.Cube, $"LadderRung_{rIdx}", twr + new Vector3(0f, frac * 1.62f, -0.90f + frac * 0.42f), new Vector3(0.38f, 0.045f, 0.045f), Vector3.zero, plankMat);
            }

            // Mounted Brass Spyglass on lookout parapet + Camp Cartography Map Table out front
            AddPart(p, PrimitiveType.Cylinder, "ParapetSpyglass", twr + new Vector3(-0.22f, 2.16f, -0.58f), new Vector3(0.06f, 0.24f, 0.06f), new Vector3(76f, 18f, 0f), brassMat);

            Vector3 mapTbl = new Vector3(0.84f, 0f, -0.96f);
            AddPart(p, PrimitiveType.Cube, "MapTableTop", mapTbl + new Vector3(0f, 0.44f, 0f), new Vector3(0.74f, 0.07f, 0.52f), Quaternion.Euler(0f, -16f, 0f).eulerAngles, plankMat);
            AddPart(p, PrimitiveType.Cube, "MapTableLegs", mapTbl + new Vector3(0f, 0.22f, 0f), new Vector3(0.56f, 0.40f, 0.36f), Quaternion.Euler(0f, -16f, 0f).eulerAngles, timberMat);
            ProceduralMeshCombiner.SetShadowMode(AddPart(p, PrimitiveType.Cube, "MapSheet", mapTbl + new Vector3(0f, 0.485f, 0f), new Vector3(0.56f, 0.022f, 0.38f), new Vector3(0f, -16f, 0f), parchmentMat), ShadowCastingMode.Off, true);
            ProceduralMeshCombiner.SetShadowMode(AddPart(p, PrimitiveType.Cylinder, "MapCompass", mapTbl + new Vector3(0.14f, 0.51f, -0.05f), new Vector3(0.11f, 0.025f, 0.11f), Vector3.zero, brassMat), ShadowCastingMode.Off, false);

            // Wooden Directional Waypost & Trail Lantern + Canopy Banner
            AddPart(p, PrimitiveType.Cylinder, "SignPost", new Vector3(-1.26f, 0.56f, -0.96f), new Vector3(0.09f, 0.56f, 0.09f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "SignBoardA", new Vector3(-1.08f, 0.96f, -0.96f), new Vector3(0.48f, 0.12f, 0.055f), new Vector3(0f, 18f, 0f), plankMat);
            AddPart(p, PrimitiveType.Cube, "SignBoardB", new Vector3(-1.42f, 0.78f, -0.96f), new Vector3(0.42f, 0.12f, 0.055f), new Vector3(0f, -24f, 0f), canopyMat);
            AddLanternPost(p, new Vector3(cab.x + 0.62f, 0.16f, frontZ - 0.18f), ironMat, winMat);

            refs.PennantPivot = AddFlagpole(p, twr + new Vector3(0.44f, 2.74f, 0.44f), 1.35f, bannerMat, goldMat, ironMat);
        }

        // ---- 10. CITIZEN MILITIA RESERVE BELLHOUSE (10W, 0S -> Timber Watch-Belfry & Rally Post) ----

        private static void BuildMilitiaGarrisonComplete(BuildingVisualRefs refs, Color teamColor)
        {
            Transform p = refs.Stage3Complete.transform;
            Material stoneDark = Palette.GetLit("MilitiaStone", Palette.GraniteDark, 0.18f, 0f, "stone", null, new Vector2(1.2f, 1.0f));
            Material plankMat = Palette.GetLit("OakPlankWarm", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material timberMat = Palette.GetLit("OakBeamDark", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material roofMat = Palette.GetFactionRoofMaterial(teamColor);
            Material plasterMat = Palette.GetLit("MilitiaPlaster", Palette.PlasterWarm, 0.18f, 0f, "plaster");
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material brassMat = Palette.GetLit("BrassBell", Palette.AccentGold, 0.62f, 0.72f);
            Material bannerMat = Palette.GetLit("Banner", teamColor, 0.24f, 0f, "cloth");
            Material shieldRimMat = Palette.GetLit("MilitiaShieldRim", Palette.SteelPolished, 0.56f, 0.72f);

            // Low Fieldstone Threshold Plinth + Timber Hall Base
            AddPart(p, PrimitiveType.Cube, "BaseCurb", new Vector3(0f, 0.11f, 0f), new Vector3(1.88f, 0.22f, 1.88f), Vector3.zero, stoneDark);
            AddPart(p, PrimitiveType.Cube, "HallWalls", new Vector3(0f, 0.76f, 0f), new Vector3(1.56f, 1.14f, 1.52f), Vector3.zero, plasterMat);

            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cube, $"MainPost_{ix}_{iz}", new Vector3(ix * 0.74f, 0.76f, iz * 0.72f), new Vector3(0.16f, 1.18f, 0.16f), Vector3.zero, timberMat);
                }
            }
            AddPart(p, PrimitiveType.Cube, "MidBeamF", new Vector3(0f, 1.32f, -0.74f), new Vector3(1.66f, 0.14f, 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "MidBeamB", new Vector3(0f, 1.32f, 0.74f), new Vector3(1.66f, 0.14f, 0.12f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "MidBeamL", new Vector3(-0.76f, 1.32f, 0f), new Vector3(0.12f, 0.14f, 1.60f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "MidBeamR", new Vector3(0.76f, 1.32f, 0f), new Vector3(0.12f, 0.14f, 1.60f), Vector3.zero, timberMat);

            // Front Arched Door & Flank Militia Weapon Rack + Painted Buckler Shields
            AddSculptedArchedPortal(p, new Vector3(0f, 0.20f, -0.78f), 0.74f, 0.96f, timberMat, plankMat, ironMat, brassMat);

            Mesh roundShield = MedievalBuildingMeshFactory.CreateHeaterShieldMesh(0.42f, 0.44f, 0.055f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "ShieldL", roundShield, new Vector3(-0.81f, 0.76f, 0f), Quaternion.Euler(0f, 90f, 0f), bannerMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "ShieldR", roundShield, new Vector3(0.81f, 0.76f, 0f), Quaternion.Euler(0f, -90f, 0f), bannerMat);
            AddPart(p, PrimitiveType.Cylinder, "DoorSpearL", new Vector3(-0.56f, 0.92f, -0.88f), new Vector3(0.045f, 0.85f, 0.045f), new Vector3(0f, 0f, 6f), plankMat);
            AddPart(p, PrimitiveType.Cube, "DoorSpearTipL", new Vector3(-0.65f, 1.78f, -0.88f), new Vector3(0.08f, 0.20f, 0.04f), new Vector3(0f, 0f, 6f), shieldRimMat);
            AddPart(p, PrimitiveType.Cylinder, "DoorSpearR", new Vector3(0.56f, 0.92f, -0.88f), new Vector3(0.045f, 0.85f, 0.045f), new Vector3(0f, 0f, -6f), plankMat);
            AddPart(p, PrimitiveType.Cube, "DoorSpearTipR", new Vector3(0.65f, 1.78f, -0.88f), new Vector3(0.08f, 0.20f, 0.04f), new Vector3(0f, 0f, -6f), shieldRimMat);

            // Lower Pyramidal Eaves Skirt + Open Timber Belfry Stage Supporting Swinging Brass Bell
            MedievalBuildingMeshFactory.CreateMeshObject(p, "HallRoofSkirt",
                MedievalBuildingMeshFactory.CreatePyramidalSpireMesh(2.05f, 2.02f, 0.72f, 4, 0.14f),
                new Vector3(0f, 1.34f, 0f), Quaternion.identity, roofMat);

            float belfryBaseY = 1.30f;
            float belfryTopY = 2.98f;
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    AddPart(p, PrimitiveType.Cube, $"BelfryPost_{ix}_{iz}",
                        new Vector3(ix * 0.44f, (belfryBaseY + belfryTopY) * 0.5f, iz * 0.44f),
                        new Vector3(0.13f, belfryTopY - belfryBaseY, 0.13f), Vector3.zero, timberMat);
                }
            }
            AddPart(p, PrimitiveType.Cube, "BelfrySillCurb", new Vector3(0f, 1.82f, 0f), new Vector3(1.06f, 0.14f, 1.06f), Vector3.zero, timberMat);
            AddPart(p, PrimitiveType.Cube, "BellCrossbeam", new Vector3(0f, belfryTopY - 0.06f, 0f), new Vector3(1.06f, 0.14f, 0.16f), Vector3.zero, timberMat);

            // Swinging Brass Garrison Bell Pivot (excluded from static combine so it rings when besieged)
            var bellPivotGo = new GameObject("BellPivot");
            bellPivotGo.transform.SetParent(p, false);
            bellPivotGo.transform.localPosition = new Vector3(0f, belfryTopY - 0.10f, 0f);
            refs.BellPivot = bellPivotGo.transform;

            AddPart(refs.BellPivot, PrimitiveType.Cube, "BellYoke", new Vector3(0f, -0.06f, 0f), new Vector3(0.24f, 0.11f, 0.18f), Vector3.zero, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(refs.BellPivot, "BrassBell",
                MedievalBuildingMeshFactory.CreateMedievalBellMesh(0.28f, 0.44f),
                new Vector3(0f, -0.52f, 0f), Quaternion.identity, brassMat);
            AddPart(refs.BellPivot, PrimitiveType.Sphere, "BellClapper", new Vector3(0f, -0.54f, 0f), new Vector3(0.13f, 0.13f, 0.13f), Vector3.zero, ironMat);

            // Steep Pitched Belfry Spire Roof + Pennant
            MedievalBuildingMeshFactory.CreateMeshObject(p, "BelfryRoof",
                MedievalBuildingMeshFactory.CreateConicalTurretRoofMesh(0.84f, 1.18f, 4, 0.12f),
                new Vector3(0f, belfryTopY - 0.02f, 0f), Quaternion.Euler(0f, 45f, 0f), roofMat);

            refs.PennantPivot = AddFlagpole(p, new Vector3(0f, belfryTopY + 1.12f, 0f), 1.32f, bannerMat, brassMat, ironMat);
        }

        // ---- Assault Contested Site (Crossed Broadswords & War Banner) ----

        private static void BuildAssaultSite(Transform p, Color teamColor, Color teamLight)
        {
            Material ringMat = Palette.GetUnlit("AssaultRing", Palette.AlertCoral);
            Material steelMat = Palette.GetLit("AssaultSteel", Palette.SteelPolished, 0.68f, 0.80f);
            Material goldMat = Palette.GetLit("AssaultGold", Palette.AccentGold, 0.56f, 0.55f);
            Material ironMat = Palette.GetLit("AssaultIron", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material bannerMat = Palette.GetLit("AssaultBanner", teamColor, 0.26f, 0f, "cloth");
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

            Mesh bigBlade = MedievalUnitMeshFactory.CreateArmingSwordBladeMesh(1.62f, 0.11f, 0.045f);
            for (int s = 0; s < 2; s++)
            {
                float dir = s == 0 ? 1f : -1f;
                var sword = CreateChild(p, $"CrossedSword_{s}");
                sword.transform.localPosition = new Vector3(dir * 0.62f, 1.78f, 0f);
                sword.transform.localRotation = Quaternion.Euler(90f, 0f, dir * -32f);
                MedievalUnitMeshFactory.CreateMeshObject(sword.transform, "Blade", bigBlade, Vector3.zero, Quaternion.identity, steelMat);
                AddPart(sword.transform, PrimitiveType.Cube, "Crossguard", Vector3.zero, new Vector3(0.56f, 0.08f, 0.09f), Vector3.zero, goldMat);
                AddPart(sword.transform, PrimitiveType.Cylinder, "Grip", new Vector3(0f, 0f, -0.18f), new Vector3(0.06f, 0.18f, 0.06f), new Vector3(90f, 0f, 0f), Palette.GetLit("AssaultGrip", Palette.LeatherDark, 0.25f, 0f, "leather"));
                AddPart(sword.transform, PrimitiveType.Sphere, "Pommel", new Vector3(0f, 0f, -0.36f), Vector3.one * 0.14f, Vector3.zero, goldMat);
            }

            AddFlagpole(p, new Vector3(0f, 0.25f, 0.55f), 2.95f, bannerMat, goldMat, ironMat);
        }

        // ---- Architectural Component Helpers ----

        private static void AddCornerQuoins(Transform p, Vector3 center, float w, float d, float baseY, float height, int courses, Material quoinMat, bool skipFrontRight = false)
        {
            float stepH = height / Mathf.Max(1, courses);
            float qh = stepH * 0.72f;
            float hw = w * 0.5f;
            float hd = d * 0.5f;
            Mesh qWideX = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.30f, qh, 0.20f, 0.025f);
            Mesh qWideZ = MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.20f, qh, 0.30f, 0.025f);

            for (int c = 0; c < courses; c++)
            {
                float y = baseY + (c + 0.5f) * stepH;
                Mesh m = (c % 2) == 0 ? qWideX : qWideZ;
                for (int ix = -1; ix <= 1; ix += 2)
                {
                    for (int iz = -1; iz <= 1; iz += 2)
                    {
                        if (skipFrontRight && ix == 1 && iz == -1) continue;
                        MedievalBuildingMeshFactory.CreateMeshObject(p, $"Quoin_{c}_{ix}_{iz}", m, center + new Vector3(ix * hw, y, iz * hd), Quaternion.identity, quoinMat);
                    }
                }
            }
        }

        /// <summary>
        /// Places an arched surround + dark recess + recessed oak plank door strictly proud of wallFacePos (-Z),
        /// eliminating Z-fighting across every building.
        /// </summary>
        private static void AddSculptedArchedPortal(
            Transform p, Vector3 wallFacePos, float width, float height,
            Material archMat, Material doorWoodMat, Material ironMat, Material ringBrassMat)
        {
            // Arch frame projects from +0.08 inside wall to -0.20 proud of wall
            Mesh portalMesh = MedievalBuildingMeshFactory.CreateStoneArchPortalMesh(width, height, 0.28f, 8);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "ArchPortal", portalMesh, wallFacePos + new Vector3(0f, 0f, -0.06f), Quaternion.identity, archMat);

            float innerW = width * 0.68f;
            float innerH = height * 0.86f;

            // Shadow recess backing cleanly in front of wall face (-0.03f)
            Mesh shadowBack = MedievalBuildingMeshFactory.CreateArchedDoorMesh(innerW + 0.04f, innerH + 0.03f, 0.02f, 8);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "DoorShadowBack", shadowBack, wallFacePos + new Vector3(0f, 0.01f, -0.03f), Quaternion.identity, Palette.GetLit("DoorShadow", Palette.EyeInk, 0.08f, 0f));

            // Oak door slab strictly proud of both wall & recess (-0.05f .. -0.10f) -> zero Z-fighting!
            Mesh doorMesh = MedievalBuildingMeshFactory.CreateArchedDoorMesh(innerW, innerH, 0.05f, 8);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "OakArchedDoor", doorMesh, wallFacePos + new Vector3(0f, 0.02f, -0.075f), Quaternion.identity, doorWoodMat);

            // Iron straps & brass ring strictly in front of oak door face (-0.112f / -0.132f)
            AddPart(p, PrimitiveType.Cube, "DoorStrapLow", wallFacePos + new Vector3(0f, innerH * 0.30f, -0.112f), new Vector3(innerW * 0.84f, 0.05f, 0.022f), Vector3.zero, ironMat);
            AddPart(p, PrimitiveType.Cube, "DoorStrapHigh", wallFacePos + new Vector3(0f, innerH * 0.62f, -0.112f), new Vector3(innerW * 0.76f, 0.05f, 0.022f), Vector3.zero, ironMat);
            AddPart(p, PrimitiveType.Sphere, "DoorHandleRing", wallFacePos + new Vector3(innerW * 0.22f, innerH * 0.46f, -0.130f), Vector3.one * 0.08f, Vector3.zero, ringBrassMat);
        }

        private static void AddSculptedGableRoof(
            Transform p, float baseY, float width, float depth, float ridgeHeight, float thickness,
            Material roofMat, Material timberMat, Material gableMat, Vector3? offset = null)
        {
            Vector3 off = offset ?? Vector3.zero;

            Mesh roofMesh = MedievalBuildingMeshFactory.CreateGableRoofMesh(width, depth, ridgeHeight, thickness, 0.14f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "GableRoof", roofMesh, off + new Vector3(0f, baseY, 0f), Quaternion.identity, roofMat);

            Mesh ridgeCap = MedievalBuildingMeshFactory.CreateRidgeCapMesh(depth + 0.12f, 0.11f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "RidgeCap", ridgeCap, off + new Vector3(0f, baseY + ridgeHeight + 0.02f, 0f), Quaternion.identity, roofMat);

            Mesh gableWall = MedievalBuildingMeshFactory.CreateGableWallMesh(width * 0.84f, ridgeHeight * 0.94f, depth * 0.82f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "GableWall", gableWall, off + new Vector3(0f, baseY - 0.02f, 0f), Quaternion.identity, gableMat);

            Mesh barge = MedievalBuildingMeshFactory.CreateBargeboardMesh(width * 0.98f, ridgeHeight, 0.085f, 0.13f, 0.16f);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "BargeboardFront", barge, off + new Vector3(0f, baseY - 0.02f, -depth * 0.48f), Quaternion.identity, timberMat);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "BargeboardBack", barge, off + new Vector3(0f, baseY - 0.02f, depth * 0.48f), Quaternion.identity, timberMat);
        }

        private static void AddRoofDormer(Transform p, Vector3 pos, Quaternion rot, Material wallMat, Material roofMat, Material timberMat, Material winMat)
        {
            var dormer = CreateChild(p, "RoofDormer");
            dormer.transform.localPosition = pos;
            dormer.transform.localRotation = rot;
            AddPart(dormer.transform, PrimitiveType.Cube, "DormerBox", Vector3.zero, new Vector3(0.62f, 0.52f, 0.58f), Vector3.zero, wallMat);
            AddPart(dormer.transform, PrimitiveType.Cube, "DormerFrame", new Vector3(0f, -0.02f, -0.31f), new Vector3(0.44f, 0.44f, 0.05f), Vector3.zero, timberMat);
            AddPart(dormer.transform, PrimitiveType.Cube, "DormerGlass", new Vector3(0f, -0.02f, -0.34f), new Vector3(0.32f, 0.32f, 0.03f), Vector3.zero, winMat);
            MedievalBuildingMeshFactory.CreateMeshObject(dormer.transform, "DormerRoof",
                MedievalBuildingMeshFactory.CreateGableRoofMesh(0.78f, 0.72f, 0.36f, 0.075f, 0.04f),
                new Vector3(0f, 0.24f, -0.02f), Quaternion.identity, roofMat);
            MedievalBuildingMeshFactory.CreateMeshObject(dormer.transform, "DormerGable",
                MedievalBuildingMeshFactory.CreateGableWallMesh(0.62f, 0.32f, 0.56f),
                new Vector3(0f, 0.24f, 0f), Quaternion.identity, wallMat);
        }

        private static void AddMedievalWindow(Transform p, Vector3 wallFacePos, Quaternion rot, Material winMat, Material timberMat, Material shutterMat, bool flowerBox)
        {
            var winRoot = new GameObject("WindowUnit");
            winRoot.transform.SetParent(p, false);
            winRoot.transform.localPosition = wallFacePos;
            winRoot.transform.localRotation = rot;

            // Proud of wall face along local -Z -> zero Z-fighting
            AddPart(winRoot.transform, PrimitiveType.Cube, "Frame", new Vector3(0f, 0f, -0.045f), new Vector3(0.54f, 0.54f, 0.09f), Vector3.zero, timberMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "Glass", new Vector3(0f, 0f, -0.088f), new Vector3(0.38f, 0.38f, 0.03f), Vector3.zero, winMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "MullionV", new Vector3(0f, 0f, -0.109f), new Vector3(0.042f, 0.38f, 0.024f), Vector3.zero, timberMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "MullionH", new Vector3(0f, 0f, -0.104f), new Vector3(0.38f, 0.042f, 0.018f), Vector3.zero, timberMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "ShutterL", new Vector3(-0.35f, 0f, -0.065f), new Vector3(0.17f, 0.48f, 0.045f), new Vector3(0f, -14f, 0f), shutterMat);
            AddPart(winRoot.transform, PrimitiveType.Cube, "ShutterR", new Vector3(0.35f, 0f, -0.065f), new Vector3(0.17f, 0.48f, 0.045f), new Vector3(0f, 14f, 0f), shutterMat);

            if (flowerBox)
            {
                AddPart(winRoot.transform, PrimitiveType.Cube, "Box", new Vector3(0f, -0.32f, -0.105f), new Vector3(0.58f, 0.13f, 0.16f), Vector3.zero, timberMat);
                ProceduralMeshCombiner.SetShadowMode(AddPart(winRoot.transform, PrimitiveType.Sphere, "Flower1", new Vector3(-0.15f, -0.21f, -0.125f), Vector3.one * 0.11f, Vector3.zero, Palette.GetLit("FlowerPink", Palette.FlowerPink, 0.2f, 0f)), ShadowCastingMode.Off, false);
                ProceduralMeshCombiner.SetShadowMode(AddPart(winRoot.transform, PrimitiveType.Sphere, "Flower2", new Vector3(0f, -0.20f, -0.135f), Vector3.one * 0.12f, Vector3.zero, Palette.GetLit("FlowerYellow", Palette.FlowerYellow, 0.2f, 0f)), ShadowCastingMode.Off, false);
                ProceduralMeshCombiner.SetShadowMode(AddPart(winRoot.transform, PrimitiveType.Sphere, "Flower3", new Vector3(0.15f, -0.21f, -0.125f), Vector3.one * 0.11f, Vector3.zero, Palette.GetLit("FlowerPink", Palette.FlowerPink, 0.2f, 0f)), ShadowCastingMode.Off, false);
            }
        }

        private static void AddLanternPost(Transform p, Vector3 basePos, Material ironMat, Material winMat)
        {
            AddPart(p, PrimitiveType.Cylinder, "LanternPost", basePos + Vector3.up * 0.22f, new Vector3(0.045f, 0.22f, 0.045f), Vector3.zero, ironMat);
            ProceduralMeshCombiner.SetShadowMode(AddPart(p, PrimitiveType.Cube, "LanternGlass", basePos + Vector3.up * 0.48f, new Vector3(0.13f, 0.15f, 0.13f), Vector3.zero, winMat), ShadowCastingMode.Off, false);
            AddPart(p, PrimitiveType.Cube, "LanternCap", basePos + Vector3.up * 0.59f, new Vector3(0.18f, 0.055f, 0.18f), Vector3.zero, ironMat);
        }

        private static Transform AddFlagpole(Transform p, Vector3 basePos, float height, Material bannerMat, Material goldMat, Material ironMat)
        {
            Material poleMat = Palette.GetLit("FlagpoleOak", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            AddPart(p, PrimitiveType.Cylinder, "Flagpole", basePos + Vector3.up * (height * 0.5f), new Vector3(0.065f, height * 0.5f, 0.065f), Vector3.zero, poleMat);
            AddPart(p, PrimitiveType.Cylinder, "FlagpoleCollar", basePos + Vector3.up * 0.08f, new Vector3(0.11f, 0.08f, 0.11f), Vector3.zero, ironMat);
            AddPart(p, PrimitiveType.Sphere, "Finial", basePos + Vector3.up * height, Vector3.one * 0.14f, Vector3.zero, goldMat);

            var pivot = new GameObject("PennantPivot").transform;
            pivot.SetParent(p, false);
            pivot.localPosition = basePos + Vector3.up * (height - 0.28f);

            Mesh pennantMesh = MedievalBuildingMeshFactory.CreateWavingPennantMesh(0.98f, 0.40f, true);
            MedievalBuildingMeshFactory.CreateMeshObject(pivot, "WavingPennant", pennantMesh, Vector3.zero, Quaternion.identity, bannerMat);
            return pivot;
        }

        private static void AddStavedBarrel(Transform p, Vector3 pos, Material woodMat, Material ironMat)
        {
            Mesh barrelMesh = MedievalBuildingMeshFactory.CreateStavedBarrelMesh(0.20f, 0.16f, 0.56f, 12);
            MedievalBuildingMeshFactory.CreateMeshObject(p, "StavedBarrel", barrelMesh, pos, Quaternion.identity, woodMat);
            AddPart(p, PrimitiveType.Cylinder, "HoopTop", pos + Vector3.up * 0.15f, new Vector3(0.37f, 0.026f, 0.37f), Vector3.zero, ironMat);
            AddPart(p, PrimitiveType.Cylinder, "HoopBot", pos - Vector3.up * 0.15f, new Vector3(0.37f, 0.026f, 0.37f), Vector3.zero, ironMat);
        }

        private static void AddWoodenSupplyCart(Transform p, Vector3 pos, Quaternion rot, Material plankMat, Material timberMat, Material ironMat)
        {
            var cart = CreateChild(p, "SupplyCart");
            cart.transform.localPosition = pos;
            cart.transform.localRotation = rot;
            AddPart(cart.transform, PrimitiveType.Cube, "CartBed", new Vector3(0f, 0.32f, 0f), new Vector3(0.62f, 0.11f, 0.90f), Vector3.zero, plankMat);
            AddPart(cart.transform, PrimitiveType.Cube, "CartSideL", new Vector3(-0.33f, 0.46f, 0f), new Vector3(0.055f, 0.24f, 0.96f), Vector3.zero, timberMat);
            AddPart(cart.transform, PrimitiveType.Cube, "CartSideR", new Vector3(0.33f, 0.46f, 0f), new Vector3(0.055f, 0.24f, 0.96f), Vector3.zero, timberMat);
            AddPart(cart.transform, PrimitiveType.Cube, "CartEndB", new Vector3(0f, 0.455f, 0.445f), new Vector3(0.605f, 0.22f, 0.055f), Vector3.zero, timberMat);
            AddPart(cart.transform, PrimitiveType.Cube, "CartHandleL", new Vector3(-0.24f, 0.28f, -0.72f), new Vector3(0.055f, 0.055f, 0.50f), new Vector3(12f, 0f, 0f), timberMat);
            AddPart(cart.transform, PrimitiveType.Cube, "CartHandleR", new Vector3(0.24f, 0.28f, -0.72f), new Vector3(0.055f, 0.055f, 0.50f), new Vector3(12f, 0f, 0f), timberMat);

            Mesh wheelMesh = MedievalBuildingMeshFactory.CreateSpokedWheelMesh(0.28f, 0.05f, 0.065f, 8);
            MedievalBuildingMeshFactory.CreateMeshObject(cart.transform, "WheelL", wheelMesh, new Vector3(-0.39f, 0.28f, 0.04f), Quaternion.identity, ironMat);
            MedievalBuildingMeshFactory.CreateMeshObject(cart.transform, "WheelR", wheelMesh, new Vector3(0.39f, 0.28f, 0.04f), Quaternion.identity, ironMat);
        }

        private static void AddCrate(Transform p, Vector3 pos, Material lightWood, Material darkWood)
        {
            // Keep top & bottom iron/oak bands strictly recessed below/above Crate Y bounds to eliminate coplanar Z-fighting
            AddPart(p, PrimitiveType.Cube, "Crate", pos, new Vector3(0.50f, 0.44f, 0.50f), new Vector3(0f, 14f, 0f), lightWood);
            AddPart(p, PrimitiveType.Cube, "CrateTrimTop", pos + Vector3.up * 0.165f, new Vector3(0.54f, 0.058f, 0.54f), new Vector3(0f, 14f, 0f), darkWood);
            AddPart(p, PrimitiveType.Cube, "CrateTrimBot", pos - Vector3.up * 0.165f, new Vector3(0.54f, 0.058f, 0.54f), new Vector3(0f, 14f, 0f), darkWood);
            AddPart(p, PrimitiveType.Cube, "CrateLid", pos + Vector3.up * 0.229f, new Vector3(0.44f, 0.030f, 0.44f), new Vector3(0f, 14f, 0f), darkWood);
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
