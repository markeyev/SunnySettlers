using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.Editor
{
    /// <summary>
    /// Converts procedural C# buildings into editable Unity Prefabs with persisted .mat, .png, and .asset meshes,
    /// and prepares edited workbench instances for clean prefab saving.
    /// </summary>
    public static class BuildingAssetBaker
    {
        public const string PrefabResourcesFolder = "Assets/Resources/Prefabs/Buildings";
        public const string SharedTexturesFolder = "Assets/Art/Textures";
        public const string SharedMaterialsFolder = "Assets/Art/Materials";
        public const string BuildingsArtFolder = "Assets/Art/Buildings";

        public const string BannerBlueMatPath = SharedMaterialsFolder + "/M_Banner_Blue.mat";
        public const string AwningStripeBlueMatPath = SharedMaterialsFolder + "/M_AwningStripe_Blue.mat";
        public const string AssaultBannerBlueMatPath = SharedMaterialsFolder + "/M_AssaultBanner_Blue.mat";
        public const string FactionRoofBlueMatPath = SharedMaterialsFolder + "/M_FactionRoof_Blue.mat";

        public static string GetPrefabPath(BuildingType type)
        {
            return $"{PrefabResourcesFolder}/{type}.prefab";
        }

        public static bool HasBakedPrefab(BuildingType type)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(GetPrefabPath(type)) != null;
        }

        public static bool RevertBuildingToProcedural(BuildingType type)
        {
            string path = GetPrefabPath(type);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return false;
            bool deleted = AssetDatabase.DeleteAsset(path);
            AssetDatabase.SaveAssets();
            return deleted;
        }

        public static GameObject BakeBuildingToPrefab(BuildingType type, bool overwrite = true)
        {
            string prefabPath = GetPrefabPath(type);
            if (!overwrite)
            {
                GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (existing != null) return existing;
            }

            EnsureFolderTree(PrefabResourcesFolder);
            EnsureFolderTree(SharedTexturesFolder);
            EnsureFolderTree(SharedMaterialsFolder);
            string meshFolder = $"{BuildingsArtFolder}/{type}/Meshes";
            EnsureFolderTree(meshFolder);

            var tempParent = new GameObject($"__BakeTemp_{type}");
            try
            {
                BuildingVisualRefs refs = ToyBuildingFactory.Build(
                    type,
                    Faction.Blue,
                    tempParent.transform,
                    preferPrefab: false,
                    combineStages: false);

                if (refs == null || refs.Root == null)
                {
                    throw new InvalidOperationException($"ToyBuildingFactory returned null for {type}.");
                }

                refs.Root.name = type.ToString();

                // Strip any accidental colliders from primitives
                foreach (Collider col in refs.Root.GetComponentsInChildren<Collider>(true))
                {
                    if (col != null) UnityEngine.Object.DestroyImmediate(col);
                }

                var matCache = new Dictionary<Material, Material>();
                var texCache = new Dictionary<Texture2D, Texture2D>();
                var meshCache = new Dictionary<Mesh, Mesh>();
                var usedMeshNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // Persist materials & textures on all renderers
                Renderer[] renderers = refs.Root.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer rend = renderers[r];
                    if (rend == null) continue;
                    Material[] mats = rend.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;

                    bool changed = false;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material persisted = PersistMaterial(mats[m], matCache, texCache);
                        if (persisted != null && persisted != mats[m])
                        {
                            mats[m] = persisted;
                            changed = true;
                        }
                    }

                    if (changed)
                    {
                        rend.sharedMaterials = mats;
                    }
                }

                // Persist procedural meshes (keeping Unity built-in primitives untouched)
                MeshFilter[] filters = refs.Root.GetComponentsInChildren<MeshFilter>(true);
                for (int f = 0; f < filters.Length; f++)
                {
                    MeshFilter mf = filters[f];
                    if (mf == null || mf.sharedMesh == null) continue;
                    Mesh persistedMesh = PersistMesh(mf.sharedMesh, meshFolder, meshCache, usedMeshNames);
                    if (persistedMesh != null && persistedMesh != mf.sharedMesh)
                    {
                        mf.sharedMesh = persistedMesh;
                    }
                }

                // Attach and wire BuildingVisualPrefab contract
                var visualPrefab = refs.Root.GetComponent<BuildingVisualPrefab>();
                if (visualPrefab == null)
                {
                    visualPrefab = refs.Root.AddComponent<BuildingVisualPrefab>();
                }
                visualPrefab.buildingType = type;
                visualPrefab.stage0Blueprint = refs.Stage0Blueprint;
                visualPrefab.stage1Foundation = refs.Stage1Foundation;
                visualPrefab.stage2Framing = refs.Stage2Framing;
                visualPrefab.stage3Complete = refs.Stage3Complete;
                visualPrefab.assaultFlagRoot = refs.AssaultFlagRoot;
                visualPrefab.pennantPivot = refs.PennantPivot;
                visualPrefab.cranePivot = refs.CranePivot;
                visualPrefab.trainingDummyPivot = refs.TrainingDummyPivot;
                visualPrefab.bellPivot = refs.BellPivot;
                visualPrefab.chimneySmoke = refs.ChimneySmoke;
                visualPrefab.factionTintSlots = ScanFactionTintSlots(refs.Root);

                // Normalize stage visibility for clean workbench/prefab authoring
                SetCleanCompleteStage(visualPrefab);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(refs.Root, prefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[BuildingAssetBaker] Baked {type} -> {prefabPath}");
                return savedPrefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempParent);
            }
        }

        public static void PrepareInstanceForPrefabSave(GameObject instanceRoot)
        {
            if (instanceRoot == null) return;

            var visualPrefab = instanceRoot.GetComponent<BuildingVisualPrefab>();
            if (visualPrefab == null)
            {
                visualPrefab = instanceRoot.AddComponent<BuildingVisualPrefab>();
            }

            visualPrefab.StripChildColliders();

            // Restore Blue asset materials onto faction slots so runtime Red previews are never serialized into the prefab
            Material bannerBlue = AssetDatabase.LoadAssetAtPath<Material>(BannerBlueMatPath);
            Material stripeBlue = AssetDatabase.LoadAssetAtPath<Material>(AwningStripeBlueMatPath);
            Material assaultBlue = AssetDatabase.LoadAssetAtPath<Material>(AssaultBannerBlueMatPath);
            Material roofBlue = AssetDatabase.LoadAssetAtPath<Material>(FactionRoofBlueMatPath);

            var handled = new HashSet<(Renderer, int)>();
            if (visualPrefab.factionTintSlots != null)
            {
                for (int i = 0; i < visualPrefab.factionTintSlots.Length; i++)
                {
                    FactionTintSlot slot = visualPrefab.factionTintSlots[i];
                    if (slot.renderer == null || slot.materialIndex < 0) continue;
                    Material[] mats = slot.renderer.sharedMaterials;
                    if (mats == null || slot.materialIndex >= mats.Length) continue;

                    Material blueAsset = GetBlueFactionMaterial(slot.style, bannerBlue, stripeBlue, assaultBlue, roofBlue);
                    if (blueAsset != null)
                    {
                        mats[slot.materialIndex] = blueAsset;
                        slot.renderer.sharedMaterials = mats;
                    }
                    handled.Add((slot.renderer, slot.materialIndex));
                }
            }

            Renderer[] allRenderers = instanceRoot.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < allRenderers.Length; r++)
            {
                Renderer rend = allRenderers[r];
                if (rend == null || rend is ParticleSystemRenderer) continue;

                Material[] mats = rend.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (handled.Contains((rend, m)) || mats[m] == null) continue;

                    if (BuildingVisualPrefab.TryInferFactionStyle(mats[m].name, out FactionMaterialStyle style))
                    {
                        Material blueAsset = GetBlueFactionMaterial(style, bannerBlue, stripeBlue, assaultBlue, roofBlue);
                        if (blueAsset != null)
                        {
                            mats[m] = blueAsset;
                            changed = true;
                        }
                    }
                }
                if (changed)
                {
                    rend.sharedMaterials = mats;
                }
            }

            // Re-scan all renderers so any newly added banner/shield parts are tracked
            visualPrefab.factionTintSlots = ScanFactionTintSlots(instanceRoot);
            visualPrefab.variantRoots = visualPrefab.DiscoverVariantRoots();
            SetCleanCompleteStage(visualPrefab);
            EditorUtility.SetDirty(visualPrefab);
        }

        private static Material GetBlueFactionMaterial(
            FactionMaterialStyle style,
            Material bannerBlue,
            Material stripeBlue,
            Material assaultBlue,
            Material roofBlue)
        {
            switch (style)
            {
                case FactionMaterialStyle.AwningStripe: return stripeBlue;
                case FactionMaterialStyle.AssaultBanner: return assaultBlue;
                case FactionMaterialStyle.FactionRoof: return roofBlue;
                case FactionMaterialStyle.BannerCloth:
                default: return bannerBlue;
            }
        }

        private static FactionTintSlot[] ScanFactionTintSlots(GameObject root)
        {
            var slots = new List<FactionTintSlot>();
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer rend = renderers[r];
                if (rend == null || rend is ParticleSystemRenderer) continue;
                Material[] mats = rend.sharedMaterials;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    if (BuildingVisualPrefab.TryInferFactionStyle(mat.name, out FactionMaterialStyle style))
                    {
                        slots.Add(new FactionTintSlot
                        {
                            renderer = rend,
                            materialIndex = m,
                            style = style
                        });
                    }
                }
            }
            return slots.ToArray();
        }

        private static void SetCleanCompleteStage(BuildingVisualPrefab visualPrefab)
        {
            if (visualPrefab.stage0Blueprint != null) visualPrefab.stage0Blueprint.SetActive(false);
            if (visualPrefab.stage1Foundation != null) visualPrefab.stage1Foundation.SetActive(false);
            if (visualPrefab.stage2Framing != null) visualPrefab.stage2Framing.SetActive(false);
            if (visualPrefab.stage3Complete != null) visualPrefab.stage3Complete.SetActive(true);
            if (visualPrefab.assaultFlagRoot != null) visualPrefab.assaultFlagRoot.SetActive(false);

            if (visualPrefab.VariantCount > 0)
            {
                visualPrefab.ApplyVariant(0);
            }

            if (visualPrefab.chimneySmoke != null)
            {
                visualPrefab.chimneySmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        internal static Material PersistMaterialWithResolver(
            Material mat,
            Dictionary<Material, Material> matCache,
            Dictionary<Texture2D, Texture2D> texCache,
            Func<Material, Texture2D, string> pathResolver)
        {
            if (mat == null) return null;
            if (AssetDatabase.Contains(mat)) return mat;
            if (matCache.TryGetValue(mat, out Material cached) && cached != null) return cached;

            Texture2D persistedTex = null;
            if (mat.HasProperty("_BaseMap"))
            {
                Texture2D rawTex = mat.GetTexture("_BaseMap") as Texture2D;
                if (rawTex != null && rawTex != Texture2D.whiteTexture)
                {
                    persistedTex = PersistTexture(rawTex, texCache);
                }
            }

            string matPath = pathResolver(mat, persistedTex);
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null)
            {
                matCache[mat] = existing;
                return existing;
            }

            var copy = new Material(mat)
            {
                name = Path.GetFileNameWithoutExtension(matPath)
            };

            if (persistedTex != null && copy.HasProperty("_BaseMap"))
            {
                Vector2 scale = mat.GetTextureScale("_BaseMap");
                Vector2 offset = mat.GetTextureOffset("_BaseMap");
                copy.SetTexture("_BaseMap", persistedTex);
                copy.SetTextureScale("_BaseMap", scale);
                copy.SetTextureOffset("_BaseMap", offset);
            }

            AssetDatabase.CreateAsset(copy, matPath);
            Material loaded = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            matCache[mat] = loaded;
            return loaded;
        }

        private static Material PersistMaterial(
            Material mat,
            Dictionary<Material, Material> matCache,
            Dictionary<Texture2D, Texture2D> texCache)
        {
            return PersistMaterialWithResolver(mat, matCache, texCache, ResolveMaterialAssetPath);
        }

        internal static string ResolveSharedMaterialAssetPath(Material mat, Texture2D persistedTex)
        {
            string baseName = SanitizeFileName(string.IsNullOrEmpty(mat.name) ? "Material" : mat.name);
            string colorTag = mat.HasProperty("_BaseColor")
                ? ColorUtility.ToHtmlStringRGBA(mat.GetColor("_BaseColor"))
                : "00000000";
            string texTag = persistedTex != null ? persistedTex.name : "solid";
            float smooth = mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0f;
            float metal = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
            Vector2 uv = mat.HasProperty("_BaseMap") ? mat.GetTextureScale("_BaseMap") : Vector2.one;
            string sig = $"{baseName}|{colorTag}|{texTag}|{smooth:F2}|{metal:F2}|{uv.x:F2}x{uv.y:F2}|{mat.shader.name}";
            string hash = ShortHash(sig);
            return $"{SharedMaterialsFolder}/{baseName}_{hash}.mat";
        }

        private static string ResolveMaterialAssetPath(Material mat, Texture2D persistedTex)
        {
            if (BuildingVisualPrefab.TryInferFactionStyle(mat.name, out FactionMaterialStyle style))
            {
                switch (style)
                {
                    case FactionMaterialStyle.AwningStripe: return AwningStripeBlueMatPath;
                    case FactionMaterialStyle.AssaultBanner: return AssaultBannerBlueMatPath;
                    case FactionMaterialStyle.FactionRoof: return FactionRoofBlueMatPath;
                    case FactionMaterialStyle.BannerCloth:
                    default: return BannerBlueMatPath;
                }
            }

            return ResolveSharedMaterialAssetPath(mat, persistedTex);
        }

        internal static Texture2D PersistTexture(Texture2D rawTex, Dictionary<Texture2D, Texture2D> texCache)
        {
            if (rawTex == null) return null;
            if (AssetDatabase.Contains(rawTex)) return rawTex;
            if (texCache.TryGetValue(rawTex, out Texture2D cached) && cached != null) return cached;

            string rawName = string.IsNullOrEmpty(rawTex.name) ? "Pattern" : rawTex.name;
            if (rawName.StartsWith("Tex_", StringComparison.OrdinalIgnoreCase))
            {
                rawName = rawName.Substring(4);
            }
            string fileName = $"Pat_{SanitizeFileName(rawName)}.png";
            string assetPath = $"{SharedTexturesFolder}/{fileName}";

            if (!File.Exists(assetPath))
            {
                byte[] pngBytes = EncodeTextureToPng(rawTex);
                File.WriteAllBytes(assetPath, pngBytes);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = true;
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.mipmapEnabled = true;
                    importer.anisoLevel = 4;
                    importer.SaveAndReimport();
                }
            }

            Texture2D loaded = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            texCache[rawTex] = loaded;
            return loaded;
        }

        private static byte[] EncodeTextureToPng(Texture2D source)
        {
            if (source.isReadable)
            {
                return source.EncodeToPNG();
            }

            RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var readable = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            readable.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            readable.Apply();
            byte[] bytes = readable.EncodeToPNG();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(readable);
            return bytes;
        }

        internal static Mesh PersistMesh(
            Mesh mesh,
            string meshFolder,
            Dictionary<Mesh, Mesh> meshCache,
            HashSet<string> usedMeshNames)
        {
            if (mesh == null) return null;
            if (AssetDatabase.Contains(mesh)) return mesh;
            if (meshCache.TryGetValue(mesh, out Mesh cached) && cached != null) return cached;

            string baseName = SanitizeFileName(string.IsNullOrEmpty(mesh.name) ? "Mesh" : mesh.name);
            string candidate = baseName;
            int idx = 1;
            while (!usedMeshNames.Add(candidate))
            {
                candidate = $"{baseName}_{idx++}";
            }

            string meshPath = $"{meshFolder}/{candidate}.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null)
            {
                AssetDatabase.DeleteAsset(meshPath);
            }

            Mesh copy = UnityEngine.Object.Instantiate(mesh);
            copy.name = candidate;
            AssetDatabase.CreateAsset(copy, meshPath);
            Mesh loaded = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            meshCache[mesh] = loaded;
            return loaded;
        }

        internal static void EnsureFolderTree(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        internal static string SanitizeFileName(string raw)
        {
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                {
                    sb.Append(c);
                }
                else if (c == ' ' || c == '.')
                {
                    sb.Append('_');
                }
            }
            string result = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(result) ? "Asset" : result;
        }

        internal static string ShortHash(string input)
        {
            using var sha = SHA256.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
            return BitConverter.ToString(bytes, 0, 3).Replace("-", "").ToLowerInvariant();
        }
    }
}
