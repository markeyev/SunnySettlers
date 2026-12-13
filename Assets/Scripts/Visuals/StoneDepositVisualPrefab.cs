using UnityEngine;
using SunnySettlers.World;

namespace SunnySettlers.Visuals
{
    /// <summary>
    /// Authoring contract attached to stone deposit prefabs under
    /// Assets/Resources/Prefabs/World/StoneDeposit_Large.prefab and StoneDeposit_Small.prefab.
    /// Separates active quarry blocks &amp; monolith chunks from flat depleted rubble scars.
    /// </summary>
    public class StoneDepositVisualPrefab : MonoBehaviour
    {
        public bool isLargeDeposit;
        public GameObject activeBaseGroup;
        public Transform[] rockChunks;
        public GameObject depletedBaseGroup;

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

        public void ApplyRemainingState(int remaining, int maxAmount, bool spawnBreakFx = false)
        {
            bool hasStone = remaining > 0;

            if (activeBaseGroup != null)
            {
                activeBaseGroup.SetActive(hasStone);
            }

            if (depletedBaseGroup != null)
            {
                depletedBaseGroup.SetActive(!hasStone);
            }

            if (rockChunks == null || rockChunks.Length == 0)
            {
                return;
            }

            int visibleChunks = !hasStone
                ? 0
                : Mathf.Clamp(Mathf.CeilToInt(((float)remaining / Mathf.Max(1, maxAmount)) * rockChunks.Length), 1, rockChunks.Length);

            for (int i = 0; i < rockChunks.Length; i++)
            {
                Transform chunk = rockChunks[i];
                if (chunk == null) continue;

                bool shouldShow = i < visibleChunks;
                if (spawnBreakFx && chunk.gameObject.activeSelf && !shouldShow)
                {
                    FloatingFeedback.SpawnBurst(chunk.position + Vector3.up * 0.25f, Core.Palette.StoneLight, 8, 2.9f, 0.14f);
                }
                chunk.gameObject.SetActive(shouldShow);
            }
        }
    }
}
