using System;
using System.Collections.Generic;
using UnityEngine;

namespace SunnySettlers.Visuals
{
    /// <summary>
    /// Authoring contract attached to baked tree prefabs under
    /// Assets/Resources/Prefabs/World/Tree_&lt;Family&gt;.prefab.
    /// Exposes curated Option A morphological &amp; detail variants (Variant_0..N).
    /// </summary>
    public class TreeVisualPrefab : MonoBehaviour
    {
        public string treeFamily;
        public GameObject[] variantRoots;

        public int VariantCount => variantRoots != null ? variantRoots.Length : 0;
        public int ActiveVariantIndex { get; private set; } = -1;

        public void StripChildColliders()
        {
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    DestroyImmediate(colliders[i]);
                }
            }
        }

        public int ApplyVariant(int variantIndex)
        {
            if (variantRoots == null || variantRoots.Length == 0)
            {
                ActiveVariantIndex = -1;
                return -1;
            }

            int resolved = variantIndex < 0
                ? UnityEngine.Random.Range(0, variantRoots.Length)
                : ((variantIndex % variantRoots.Length) + variantRoots.Length) % variantRoots.Length;

            for (int i = 0; i < variantRoots.Length; i++)
            {
                if (variantRoots[i] != null)
                {
                    variantRoots[i].SetActive(i == resolved);
                }
            }

            ActiveVariantIndex = resolved;
            return resolved;
        }

        public void PruneInactiveVariants()
        {
            if (variantRoots == null || variantRoots.Length == 0 || ActiveVariantIndex < 0)
            {
                return;
            }

            GameObject activeGo = ActiveVariantIndex < variantRoots.Length ? variantRoots[ActiveVariantIndex] : null;
            for (int i = 0; i < variantRoots.Length; i++)
            {
                GameObject go = variantRoots[i];
                if (go == null || i == ActiveVariantIndex) continue;
                if (Application.isPlaying)
                {
                    Destroy(go);
                }
                else
                {
                    DestroyImmediate(go);
                }
            }

            variantRoots = activeGo != null ? new[] { activeGo } : Array.Empty<GameObject>();
            ActiveVariantIndex = activeGo != null ? 0 : -1;
        }

        public GameObject[] DiscoverVariantRoots()
        {
            var found = new List<(int order, string name, GameObject go)>();
            Transform t = transform;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform child = t.GetChild(i);
                if (child == null || !child.name.StartsWith("Variant_", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string suffix = child.name.Substring("Variant_".Length);
                int order = int.TryParse(suffix, out int parsed) ? parsed : int.MaxValue;
                found.Add((order, child.name, child.gameObject));
            }

            found.Sort((a, b) =>
            {
                int cmp = a.order.CompareTo(b.order);
                return cmp != 0 ? cmp : string.CompareOrdinal(a.name, b.name);
            });

            var result = new GameObject[found.Count];
            for (int i = 0; i < found.Count; i++)
            {
                result[i] = found[i].go;
            }
            return result;
        }
    }
}
