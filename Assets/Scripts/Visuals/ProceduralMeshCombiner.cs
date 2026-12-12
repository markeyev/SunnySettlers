using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SunnySettlers.Visuals
{
    /// <summary>
    /// Combines static procedural and primitive child meshes sharing identical material and shadow state
    /// into consolidated runtime meshes to dramatically cut draw calls and culling overhead while keeping
    /// dynamic/animated pivot hierarchies intact. Zero colliders are created; all combined meshes are tracked
    /// for clean lifecycle disposal.
    /// </summary>
    public static class ProceduralMeshCombiner
    {
        private readonly struct BatchKey : System.IEquatable<BatchKey>
        {
            public readonly Material Material;
            public readonly ShadowCastingMode Shadows;
            public readonly bool ReceiveShadows;

            public BatchKey(Material material, ShadowCastingMode shadows, bool receiveShadows)
            {
                Material = material;
                Shadows = shadows;
                ReceiveShadows = receiveShadows;
            }

            public bool Equals(BatchKey other)
            {
                return ReferenceEquals(Material, other.Material)
                    && Shadows == other.Shadows
                    && ReceiveShadows == other.ReceiveShadows;
            }

            public override bool Equals(object obj) => obj is BatchKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = Material != null ? Material.GetHashCode() : 0;
                    h = (h * 397) ^ (int)Shadows;
                    h = (h * 397) ^ (ReceiveShadows ? 1 : 0);
                    return h;
                }
            }
        }

        private static readonly List<Mesh> TrackedMeshes = new List<Mesh>();

        public static void ClearCache()
        {
            for (int i = TrackedMeshes.Count - 1; i >= 0; i--)
            {
                Mesh m = TrackedMeshes[i];
                if (m != null)
                {
                    if (Application.isPlaying) Object.Destroy(m);
                    else Object.DestroyImmediate(m);
                }
            }
            TrackedMeshes.Clear();
        }

        public static void DestroyOwnedMeshes(List<Mesh> meshes)
        {
            if (meshes == null) return;
            for (int i = meshes.Count - 1; i >= 0; i--)
            {
                Mesh m = meshes[i];
                if (m != null)
                {
                    if (Application.isPlaying) Object.Destroy(m);
                    else Object.DestroyImmediate(m);
                }
            }
            meshes.Clear();
        }

        public static void SetShadowMode(GameObject go, ShadowCastingMode mode, bool receiveShadows = true)
        {
            if (go == null) return;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.shadowCastingMode = mode;
                r.receiveShadows = receiveShadows;
            }
        }

        public static void SetShadowsOffRecursive(Transform root)
        {
            if (root == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        /// <summary>
        /// Combines static child renderers under <paramref name="root"/> grouped by (Material, ShadowCastingMode, receiveShadows).
        /// Skips any subtree rooted in <paramref name="excludedRoots"/> as well as inactive child branches,
        /// ParticleSystems, and Colliders.
        /// </summary>
        public static void CombineStaticHierarchy(
            Transform root,
            HashSet<Transform> excludedRoots = null,
            bool trackForGlobalCleanup = true,
            List<Mesh> localOwnedMeshes = null)
        {
            if (root == null) return;

            var protectedNodes = new HashSet<Transform> { root };
            if (excludedRoots != null)
            {
                foreach (Transform ex in excludedRoots)
                {
                    if (ex == null) continue;
                    Transform cur = ex;
                    while (cur != null)
                    {
                        protectedNodes.Add(cur);
                        if (cur == root) break;
                        cur = cur.parent;
                    }
                }
            }

            var groups = new Dictionary<BatchKey, List<MeshFilter>>();
            CollectEligibleFilters(root, root, excludedRoots, protectedNodes, groups);

            if (groups.Count == 0) return;

            Matrix4x4 rootWorldToLocal = root.worldToLocalMatrix;
            bool combinedAny = false;

            foreach (var kvp in groups)
            {
                List<MeshFilter> filters = kvp.Value;
                if (filters.Count < 2) continue;

                int totalVerts = 0;
                var combines = new List<CombineInstance>(filters.Count);
                for (int i = 0; i < filters.Count; i++)
                {
                    MeshFilter mf = filters[i];
                    if (mf == null || mf.sharedMesh == null) continue;
                    Mesh m = mf.sharedMesh;
                    if (m.vertexCount == 0 || m.subMeshCount != 1 || !m.isReadable) continue;

                    totalVerts += m.vertexCount;
                    combines.Add(new CombineInstance
                    {
                        mesh = m,
                        subMeshIndex = 0,
                        transform = rootWorldToLocal * mf.transform.localToWorldMatrix
                    });
                }

                if (combines.Count < 2) continue;

                var combinedMesh = new Mesh
                {
                    name = $"Combined_{SanitizeName(kvp.Key.Material != null ? kvp.Key.Material.name : "Mat")}"
                };
                if (totalVerts > 65000)
                {
                    combinedMesh.indexFormat = IndexFormat.UInt32;
                }
                combinedMesh.CombineMeshes(combines.ToArray(), true, true);
                combinedMesh.RecalculateBounds();

                if (localOwnedMeshes != null)
                {
                    localOwnedMeshes.Add(combinedMesh);
                }
                else if (trackForGlobalCleanup)
                {
                    TrackedMeshes.Add(combinedMesh);
                }

                var holder = new GameObject(combinedMesh.name);
                holder.transform.SetParent(root, false);
                var newMf = holder.AddComponent<MeshFilter>();
                newMf.sharedMesh = combinedMesh;
                var newMr = holder.AddComponent<MeshRenderer>();
                newMr.sharedMaterial = kvp.Key.Material;
                newMr.shadowCastingMode = kvp.Key.Shadows;
                newMr.receiveShadows = kvp.Key.ReceiveShadows;
                protectedNodes.Add(holder.transform);

                for (int i = 0; i < filters.Count; i++)
                {
                    MeshFilter mf = filters[i];
                    if (mf == null) continue;
                    MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null) Object.DestroyImmediate(mr);
                    Object.DestroyImmediate(mf);
                }

                combinedAny = true;
            }

            if (combinedAny)
            {
                PruneEmptyAncestors(root, protectedNodes);
            }
        }

        private static void CollectEligibleFilters(
            Transform root,
            Transform current,
            HashSet<Transform> excludedRoots,
            HashSet<Transform> protectedNodes,
            Dictionary<BatchKey, List<MeshFilter>> groups)
        {
            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);
                if (child == null) continue;
                if (excludedRoots != null && excludedRoots.Contains(child)) continue;
                if (!child.gameObject.activeSelf) continue;

                bool keepBranch = child.GetComponent<ParticleSystem>() != null
                    || child.GetComponent<Collider>() != null
                    || child.GetComponent<AudioSource>() != null;
                if (keepBranch)
                {
                    ProtectWithAncestors(root, child, protectedNodes);
                    continue;
                }

                MeshFilter mf = child.GetComponent<MeshFilter>();
                MeshRenderer mr = child.GetComponent<MeshRenderer>();
                if (mf != null
                    && mr != null
                    && mf.sharedMesh != null
                    && mf.sharedMesh.isReadable
                    && mf.sharedMesh.subMeshCount == 1
                    && mr.sharedMaterials != null
                    && mr.sharedMaterials.Length == 1
                    && mr.sharedMaterial != null)
                {
                    var key = new BatchKey(mr.sharedMaterial, mr.shadowCastingMode, mr.receiveShadows);
                    if (!groups.TryGetValue(key, out List<MeshFilter> list))
                    {
                        list = new List<MeshFilter>();
                        groups[key] = list;
                    }
                    list.Add(mf);
                }

                CollectEligibleFilters(root, child, excludedRoots, protectedNodes, groups);
            }
        }

        private static void ProtectWithAncestors(Transform root, Transform node, HashSet<Transform> protectedNodes)
        {
            Transform cur = node;
            while (cur != null)
            {
                protectedNodes.Add(cur);
                if (cur == root) break;
                cur = cur.parent;
            }
        }

        private static void PruneEmptyAncestors(Transform root, HashSet<Transform> protectedNodes)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                if (child == null) continue;
                PruneEmptyAncestors(child, protectedNodes);

                if (!protectedNodes.Contains(child)
                    && child.childCount == 0
                    && child.GetComponents<Component>().Length <= 1)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        private static string SanitizeName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Mesh";
            return raw.Length <= 28 ? raw : raw.Substring(0, 28);
        }
    }
}
