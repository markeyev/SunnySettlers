using System;
using UnityEditor;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.Editor
{
    /// <summary>
    /// Dockable Editor window for baking procedural buildings and units into editable prefabs,
    /// previewing stages, poses, tools, and factions live, and saving Scene View / ProBuilder edits.
    /// </summary>
    public class BuildingWorkbenchWindow : EditorWindow
    {
        private enum AssetTab
        {
            Buildings = 0,
            Units = 1
        }

        private AssetTab _activeTab = AssetTab.Buildings;
        private BuildingType _selectedType = BuildingType.Woodcutter;
        private BuildingState _previewStage = BuildingState.Complete;
        private Faction _previewFaction = Faction.Blue;
        private int _previewVariant = 0;

        private UnitType _selectedUnit = UnitType.Pathfinder;
        private Faction _unitFaction = Faction.Blue;
        private UnitGender _unitGender = UnitGender.Male;
        private int _unitLook = 0;
        private string _unitPose = "Neutral";
        private ResourceType? _unitCargo;
        private GathererRole _gathererRole = GathererRole.Woodcutter;
        private bool _builderUseHammer = true;
        private bool _fishingLineActive;

        private string _statusMessage = "Open Workbench Scene, select an asset, and click Load or Bake.";
        private Vector2 _scroll;

        [MenuItem("SunnySettlers/Building Asset Workbench")]
        public static void OpenWindow()
        {
            var win = GetWindow<BuildingWorkbenchWindow>("Asset Workbench");
            win.minSize = new Vector2(360f, 480f);
            win.Show();
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.LabelField("Sunny Settlers — Live Asset Workbench", EditorStyles.boldLabel);
            EditorGUILayout.Space(4f);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Open Workbench Scene", GUILayout.Height(26f)))
                {
                    RunDeferred(() =>
                    {
                        BuildingAssetWorkbench.OpenOrCreateWorkbenchScene();
                        _statusMessage = $"Opened {BuildingAssetWorkbench.WorkbenchScenePath}";
                    });
                }

                if (GUILayout.Button("Open ProBuilder", GUILayout.Height(26f)))
                {
                    RunDeferred(() =>
                    {
                        if (!EditorApplication.ExecuteMenuItem("Tools/ProBuilder/ProBuilder Window"))
                        {
                            _statusMessage = "ProBuilder menu not found. Ensure com.unity.probuilder is installed.";
                        }
                    });
                }
            }

            EditorGUILayout.Space(6f);
            _activeTab = (AssetTab)GUILayout.Toolbar((int)_activeTab, new[] { "Buildings", "Units" }, GUILayout.Height(24f));
            EditorGUILayout.Space(6f);

            if (_activeTab == AssetTab.Buildings)
            {
                DrawBuildingsTab();
            }
            else
            {
                DrawUnitsTab();
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.HelpBox(_statusMessage, MessageType.Info);

            EditorGUILayout.HelpBox(
                "Co-Editing Tips:\n" +
                "- Expand the asset under ActiveAssetRoot in Hierarchy.\n" +
                "- Move/rotate/scale child parts, edit meshes with ProBuilder, or tweak materials in Assets/Art/Materials/.\n" +
                "- Click 'Save Workbench Edits -> Prefab' when happy (Blue materials & neutral/complete state restore cleanly).",
                MessageType.None);

            EditorGUILayout.EndScrollView();
        }

        private void DrawBuildingsTab()
        {
            EditorGUILayout.LabelField("Buildings (Prefab Override vs Procedural C#)", EditorStyles.boldLabel);

            BuildingType[] allTypes = (BuildingType[])Enum.GetValues(typeof(BuildingType));
            for (int i = 0; i < allTypes.Length; i++)
            {
                BuildingType type = allTypes[i];
                bool hasPrefab = BuildingAssetBaker.HasBakedPrefab(type);
                bool selected = type == _selectedType;

                using (new EditorGUILayout.HorizontalScope(selected ? EditorStyles.helpBox : GUIStyle.none))
                {
                    if (GUILayout.Toggle(selected, type.ToString(), EditorStyles.radioButton, GUILayout.Width(160f)))
                    {
                        _selectedType = type;
                    }

                    DrawStatusBadge(hasPrefab);

                    if (GUILayout.Button("Load", GUILayout.Width(58f)))
                    {
                        BuildingType captured = type;
                        RunDeferred(() =>
                        {
                            _selectedType = captured;
                            BuildingAssetWorkbench.LoadBuildingOnWorkbench(captured);
                            _previewStage = BuildingState.Complete;
                            _previewFaction = Faction.Blue;
                            _previewVariant = 0;
                            _statusMessage = $"Loaded {captured} on workbench.";
                        });
                    }
                }
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField($"Selected: {_selectedType}", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Load on Workbench", GUILayout.Height(26f)))
                {
                    BuildingType captured = _selectedType;
                    RunDeferred(() =>
                    {
                        BuildingAssetWorkbench.LoadBuildingOnWorkbench(captured);
                        _previewStage = BuildingState.Complete;
                        _previewFaction = Faction.Blue;
                        _previewVariant = 0;
                        _statusMessage = $"Loaded {captured}.";
                    });
                }

                if (GUILayout.Button("Bake C# -> Editable Prefab", GUILayout.Height(26f)))
                {
                    BuildingType captured = _selectedType;
                    RunDeferred(() =>
                    {
                        bool ok = !BuildingAssetBaker.HasBakedPrefab(captured)
                            || EditorUtility.DisplayDialog(
                                "Overwrite Baked Prefab?",
                                $"Overwrite {BuildingAssetBaker.GetPrefabPath(captured)} from procedural C#?",
                                "Overwrite",
                                "Cancel");
                        if (ok)
                        {
                            BuildingAssetBaker.BakeBuildingToPrefab(captured, overwrite: true);
                            BuildingAssetWorkbench.LoadBuildingOnWorkbench(captured);
                            _previewStage = BuildingState.Complete;
                            _previewFaction = Faction.Blue;
                            _previewVariant = 0;
                            _statusMessage = $"Baked {captured} prefab and loaded on workbench.";
                        }
                    });
                }
            }

            GUI.backgroundColor = new Color(0.55f, 0.90f, 0.58f);
            if (GUILayout.Button("Save Workbench Edits -> Prefab", GUILayout.Height(30f)))
            {
                RunDeferred(() =>
                {
                    _statusMessage = BuildingAssetWorkbench.SaveActiveWorkbenchPrefab();
                });
            }
            GUI.backgroundColor = Color.white;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Bake All 10 Buildings"))
                {
                    BuildingType captured = _selectedType;
                    RunDeferred(() =>
                    {
                        if (EditorUtility.DisplayDialog(
                            "Bake All 10 Buildings?",
                            "This creates/overwrites prefabs under Assets/Resources/Prefabs/Buildings/ for all 10 building types.",
                            "Bake All",
                            "Cancel"))
                        {
                            for (int i = 0; i < allTypes.Length; i++)
                            {
                                BuildingAssetBaker.BakeBuildingToPrefab(allTypes[i], overwrite: true);
                            }
                            BuildingAssetWorkbench.LoadBuildingOnWorkbench(captured);
                            _statusMessage = "Baked all 10 buildings to editable prefabs.";
                        }
                    });
                }

                GUI.enabled = BuildingAssetBaker.HasBakedPrefab(_selectedType);
                if (GUILayout.Button("Revert to Procedural C#"))
                {
                    BuildingType captured = _selectedType;
                    RunDeferred(() =>
                    {
                        if (EditorUtility.DisplayDialog(
                            "Revert to Procedural C#?",
                            $"Delete {BuildingAssetBaker.GetPrefabPath(captured)} so {captured} uses procedural C# again?",
                            "Delete Prefab",
                            "Cancel"))
                        {
                            BuildingAssetBaker.RevertBuildingToProcedural(captured);
                            BuildingAssetWorkbench.LoadBuildingOnWorkbench(captured);
                            _statusMessage = $"Reverted {captured} to procedural C#.";
                        }
                    });
                }
                GUI.enabled = true;
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Live Preview Toggles", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawStageButton("Complete", BuildingState.Complete, 1f);
                DrawStageButton("Framing", BuildingState.UnderConstruction, 0.6f);
                DrawStageButton("Foundation", BuildingState.UnderConstruction, 0.2f);
                DrawStageButton("Blueprint", BuildingState.Blueprint, 0f);
                DrawStageButton("Assault", BuildingState.AssaultContested, 0f);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Toggle(_previewFaction == Faction.Blue, "Preview Blue", EditorStyles.miniButtonLeft) && _previewFaction != Faction.Blue)
                {
                    _previewFaction = Faction.Blue;
                    BuildingAssetWorkbench.SetPreviewFaction(Faction.Blue);
                    _statusMessage = "Previewing Blue faction heraldry.";
                }
                if (GUILayout.Toggle(_previewFaction == Faction.Red, "Preview Red", EditorStyles.miniButtonRight) && _previewFaction != Faction.Red)
                {
                    _previewFaction = Faction.Red;
                    BuildingAssetWorkbench.SetPreviewFaction(Faction.Red);
                    _statusMessage = "Previewing Red faction heraldry.";
                }
            }

            int variantCount = BuildingAssetWorkbench.GetActiveBuildingVariantCount();
            if (variantCount > 0)
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField($"Building Variants ({variantCount})", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int v = 0; v < variantCount; v++)
                    {
                        GUIStyle style = v == 0 ? EditorStyles.miniButtonLeft : EditorStyles.miniButtonMid;
                        bool active = _previewVariant == v;
                        if (GUILayout.Toggle(active, $"V{v}", style) && !active)
                        {
                            _previewVariant = BuildingAssetWorkbench.SetPreviewVariant(v);
                            _statusMessage = $"Previewing variant V{_previewVariant}.";
                        }
                    }

                    if (GUILayout.Button("Random", EditorStyles.miniButtonRight, GUILayout.Width(68f)))
                    {
                        _previewVariant = BuildingAssetWorkbench.SetPreviewVariant(-1);
                        _statusMessage = $"Randomized variant -> V{_previewVariant}.";
                    }
                }
            }
        }

        private void DrawUnitsTab()
        {
            EditorGUILayout.LabelField("Units (Prefab Override vs Procedural C#)", EditorStyles.boldLabel);

            UnitType[] allUnits = (UnitType[])Enum.GetValues(typeof(UnitType));
            for (int i = 0; i < allUnits.Length; i++)
            {
                UnitType type = allUnits[i];
                bool hasPrefab = UnitAssetBaker.HasBakedPrefab(type);
                bool selected = type == _selectedUnit;

                using (new EditorGUILayout.HorizontalScope(selected ? EditorStyles.helpBox : GUIStyle.none))
                {
                    if (GUILayout.Toggle(selected, type.ToString(), EditorStyles.radioButton, GUILayout.Width(160f)))
                    {
                        _selectedUnit = type;
                    }

                    DrawStatusBadge(hasPrefab);

                    if (GUILayout.Button("Load", GUILayout.Width(58f)))
                    {
                        UnitType captured = type;
                        RunDeferred(() =>
                        {
                            _selectedUnit = captured;
                            BuildingAssetWorkbench.LoadUnitOnWorkbench(captured);
                            _unitFaction = Faction.Blue;
                            _unitGender = UnitGender.Male;
                            _unitLook = 0;
                            _unitPose = "Neutral";
                            _unitCargo = null;
                            _statusMessage = $"Loaded unit {captured} on workbench.";
                        });
                    }
                }
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField($"Selected Unit: {_selectedUnit}", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Load on Workbench", GUILayout.Height(26f)))
                {
                    UnitType captured = _selectedUnit;
                    RunDeferred(() =>
                    {
                        BuildingAssetWorkbench.LoadUnitOnWorkbench(captured);
                        _unitFaction = Faction.Blue;
                        _unitGender = UnitGender.Male;
                        _unitLook = 0;
                        _unitPose = "Neutral";
                        _unitCargo = null;
                        _statusMessage = $"Loaded unit {captured}.";
                    });
                }

                if (GUILayout.Button("Bake C# -> Editable Prefab", GUILayout.Height(26f)))
                {
                    UnitType captured = _selectedUnit;
                    RunDeferred(() =>
                    {
                        bool ok = !UnitAssetBaker.HasBakedPrefab(captured)
                            || EditorUtility.DisplayDialog(
                                "Overwrite Baked Unit Prefab?",
                                $"Overwrite {UnitAssetBaker.GetPrefabPath(captured)} from procedural C#?",
                                "Overwrite",
                                "Cancel");
                        if (ok)
                        {
                            UnitAssetBaker.BakeUnitToPrefab(captured, overwrite: true);
                            BuildingAssetWorkbench.LoadUnitOnWorkbench(captured);
                            _unitFaction = Faction.Blue;
                            _unitGender = UnitGender.Male;
                            _unitLook = 0;
                            _unitPose = "Neutral";
                            _unitCargo = null;
                            _statusMessage = $"Baked unit {captured} prefab and loaded on workbench.";
                        }
                    });
                }
            }

            GUI.backgroundColor = new Color(0.55f, 0.90f, 0.58f);
            if (GUILayout.Button("Save Workbench Edits -> Prefab", GUILayout.Height(30f)))
            {
                RunDeferred(() =>
                {
                    _statusMessage = BuildingAssetWorkbench.SaveActiveUnitPrefab();
                });
            }
            GUI.backgroundColor = Color.white;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Bake All 9 Units"))
                {
                    UnitType captured = _selectedUnit;
                    RunDeferred(() =>
                    {
                        if (EditorUtility.DisplayDialog(
                            "Bake All 9 Units?",
                            "This creates/overwrites prefabs under Assets/Resources/Prefabs/Units/ for all 9 unit types.",
                            "Bake All",
                            "Cancel"))
                        {
                            for (int i = 0; i < allUnits.Length; i++)
                            {
                                UnitAssetBaker.BakeUnitToPrefab(allUnits[i], overwrite: true);
                            }
                            BuildingAssetWorkbench.LoadUnitOnWorkbench(captured);
                            _statusMessage = "Baked all 9 units to editable prefabs.";
                        }
                    });
                }

                GUI.enabled = UnitAssetBaker.HasBakedPrefab(_selectedUnit);
                if (GUILayout.Button("Revert to Procedural C#"))
                {
                    UnitType captured = _selectedUnit;
                    RunDeferred(() =>
                    {
                        if (EditorUtility.DisplayDialog(
                            "Revert Unit to Procedural C#?",
                            $"Delete {UnitAssetBaker.GetPrefabPath(captured)} so {captured} uses procedural C# again?",
                            "Delete Prefab",
                            "Cancel"))
                        {
                            UnitAssetBaker.RevertUnitToProcedural(captured);
                            BuildingAssetWorkbench.LoadUnitOnWorkbench(captured);
                            _statusMessage = $"Reverted unit {captured} to procedural C#.";
                        }
                    });
                }
                GUI.enabled = true;
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Live Unit Preview Toggles", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Toggle(_unitFaction == Faction.Blue, "Preview Blue", EditorStyles.miniButtonLeft) && _unitFaction != Faction.Blue)
                {
                    _unitFaction = Faction.Blue;
                    BuildingAssetWorkbench.SetUnitPreviewFaction(Faction.Blue);
                    _statusMessage = "Previewing Blue unit livery.";
                }
                if (GUILayout.Toggle(_unitFaction == Faction.Red, "Preview Red", EditorStyles.miniButtonRight) && _unitFaction != Faction.Red)
                {
                    _unitFaction = Faction.Red;
                    BuildingAssetWorkbench.SetUnitPreviewFaction(Faction.Red);
                    _statusMessage = "Previewing Red unit livery.";
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Toggle(_unitGender == UnitGender.Male, "Man", EditorStyles.miniButtonLeft) && _unitGender != UnitGender.Male)
                {
                    _unitGender = UnitGender.Male;
                    BuildingAssetWorkbench.SetUnitPreviewGender(UnitGender.Male);
                    _statusMessage = "Previewing Man.";
                }
                if (GUILayout.Toggle(_unitGender == UnitGender.Female, "Woman", EditorStyles.miniButtonRight) && _unitGender != UnitGender.Female)
                {
                    _unitGender = UnitGender.Female;
                    BuildingAssetWorkbench.SetUnitPreviewGender(UnitGender.Female);
                    _statusMessage = "Previewing Woman.";
                }
            }

            int lookCount = BuildingAssetWorkbench.GetActiveUnitLookCount();
            if (lookCount > 0)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int v = 0; v < lookCount; v++)
                    {
                        GUIStyle style = v == 0 ? EditorStyles.miniButtonLeft : EditorStyles.miniButtonMid;
                        bool active = _unitLook == v;
                        if (GUILayout.Toggle(active, $"V{v}", style) && !active)
                        {
                            _unitLook = BuildingAssetWorkbench.SetUnitPreviewLook(v);
                            _statusMessage = $"Previewing Look V{_unitLook}.";
                        }
                    }

                    if (GUILayout.Button("Random", EditorStyles.miniButtonRight, GUILayout.Width(68f)))
                    {
                        _unitLook = BuildingAssetWorkbench.SetUnitPreviewLook(-1);
                        _statusMessage = $"Randomized Look -> V{_unitLook}.";
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawPoseButton("Neutral");
                DrawPoseButton("Walk");
                DrawPoseButton("Carry");
                DrawPoseButton("Swing");
                DrawPoseButton("Spyglass");
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawCargoButton("No Cargo", null);
                DrawCargoButton("Wood", ResourceType.Wood);
                DrawCargoButton("Stone", ResourceType.Stone);
                DrawCargoButton("Food", ResourceType.Food);
            }

            if (_selectedUnit == UnitType.Gatherer)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Toggle(_gathererRole == GathererRole.Woodcutter, "Woodcutter Kit", EditorStyles.miniButtonLeft) && _gathererRole != GathererRole.Woodcutter)
                    {
                        _gathererRole = GathererRole.Woodcutter;
                        BuildingAssetWorkbench.SetUnitPreviewGathererRole(GathererRole.Woodcutter);
                    }
                    if (GUILayout.Toggle(_gathererRole == GathererRole.Stonemason, "Stonemason Kit", EditorStyles.miniButtonRight) && _gathererRole != GathererRole.Stonemason)
                    {
                        _gathererRole = GathererRole.Stonemason;
                        BuildingAssetWorkbench.SetUnitPreviewGathererRole(GathererRole.Stonemason);
                    }
                }
            }
            else if (_selectedUnit == UnitType.Builder)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Toggle(_builderUseHammer, "Hammer", EditorStyles.miniButtonLeft) && !_builderUseHammer)
                    {
                        _builderUseHammer = true;
                        BuildingAssetWorkbench.SetUnitPreviewBuilderHammer(true);
                    }
                    if (GUILayout.Toggle(!_builderUseHammer, "Saw", EditorStyles.miniButtonRight) && _builderUseHammer)
                    {
                        _builderUseHammer = false;
                        BuildingAssetWorkbench.SetUnitPreviewBuilderHammer(false);
                    }
                }
            }
            else if (_selectedUnit == UnitType.Fisherman)
            {
                bool nextLine = GUILayout.Toggle(_fishingLineActive, "Show Fishing Line & Bobber", EditorStyles.miniButton);
                if (nextLine != _fishingLineActive)
                {
                    _fishingLineActive = nextLine;
                    BuildingAssetWorkbench.SetUnitPreviewFishingLine(_fishingLineActive);
                }
            }
        }

        private void DrawStatusBadge(bool hasPrefab)
        {
            GUIStyle badgeStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                normal = { textColor = hasPrefab ? new Color(0.28f, 0.78f, 0.36f) : new Color(0.75f, 0.75f, 0.75f) },
                fontStyle = FontStyle.Bold
            };
            GUILayout.Label(hasPrefab ? "[PREFAB]" : "[C#]", badgeStyle, GUILayout.Width(68f));
        }

        private void DrawStageButton(string label, BuildingState stage, float progress)
        {
            bool active = _previewStage == stage && (stage != BuildingState.UnderConstruction || (label == "Framing" ? progress >= 0.45f : progress < 0.45f));
            GUI.backgroundColor = active ? new Color(0.85f, 0.92f, 1f) : Color.white;
            if (GUILayout.Button(label, EditorStyles.miniButton))
            {
                _previewStage = stage;
                BuildingAssetWorkbench.SetPreviewStage(stage, progress);
                _statusMessage = $"Previewing stage: {label}";
            }
            GUI.backgroundColor = Color.white;
        }

        private void DrawPoseButton(string poseName)
        {
            bool active = _unitPose == poseName;
            GUI.backgroundColor = active ? new Color(0.85f, 0.92f, 1f) : Color.white;
            if (GUILayout.Button(poseName, EditorStyles.miniButton))
            {
                _unitPose = poseName;
                BuildingAssetWorkbench.SetUnitPreviewPose(poseName);
                _statusMessage = $"Previewing pose: {poseName}";
            }
            GUI.backgroundColor = Color.white;
        }

        private void DrawCargoButton(string label, ResourceType? cargo)
        {
            bool active = _unitCargo == cargo;
            GUI.backgroundColor = active ? new Color(0.85f, 0.92f, 1f) : Color.white;
            if (GUILayout.Button(label, EditorStyles.miniButton))
            {
                _unitCargo = cargo;
                BuildingAssetWorkbench.SetUnitPreviewCarry(cargo);
                _statusMessage = cargo.HasValue ? $"Previewing cargo: {cargo.Value}" : "Cargo hidden.";
            }
            GUI.backgroundColor = Color.white;
        }

        private void RunDeferred(Action action)
        {
            EditorApplication.delayCall += () =>
            {
                action?.Invoke();
                Repaint();
            };
        }
    }
}
