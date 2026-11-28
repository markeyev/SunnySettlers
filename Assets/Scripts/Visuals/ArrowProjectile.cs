using System;
using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Visuals
{
    /// <summary>
    /// Flies a miniature feathered toy arrow along a parabolic arc and invokes hit callback on arrival.
    /// </summary>
    public class ArrowProjectile : MonoBehaviour
    {
        private Vector3 _start;
        private Vector3 _end;
        private float _duration;
        private float _elapsed;
        private float _arcHeight;
        private Action _onArrive;
        private bool _initialized;

        public static void Spawn(Vector3 start, Vector3 end, float speed, Action onArrive)
        {
            var go = new GameObject("ToyArrow");
            go.transform.position = start;

            Material shaftMat = Palette.GetLit("ArrowWood", Palette.TimberLight, 0.3f, 0f);
            Material fletchMat = Palette.GetLit("ArrowFletch", Palette.TeamRedLight, 0.25f, 0f);
            Material tipMat = Palette.GetLit("ArrowTip", Palette.SteelBright, 0.7f, 0.75f);

            ToyBuildingFactory.AddPart(go.transform, PrimitiveType.Cylinder, "Shaft", Vector3.zero, new Vector3(0.04f, 0.28f, 0.04f), new Vector3(90f, 0f, 0f), shaftMat);
            ToyBuildingFactory.AddPart(go.transform, PrimitiveType.Cube, "Tip", new Vector3(0f, 0f, 0.30f), new Vector3(0.07f, 0.07f, 0.12f), new Vector3(0f, 0f, 45f), tipMat);
            ToyBuildingFactory.AddPart(go.transform, PrimitiveType.Cube, "Fletch", new Vector3(0f, 0f, -0.26f), new Vector3(0.11f, 0.02f, 0.14f), Vector3.zero, fletchMat);

            var proj = go.AddComponent<ArrowProjectile>();
            proj._start = start;
            proj._end = end;
            float dist = Vector3.Distance(start, end);
            proj._duration = Mathf.Max(0.16f, dist / Mathf.Max(1f, speed));
            proj._arcHeight = Mathf.Clamp(dist * 0.18f, 0.4f, 2.5f);
            proj._onArrive = onArrive;
            proj._initialized = true;
        }

        private void Update()
        {
            if (!_initialized) return;

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);

            Vector3 pos = Vector3.Lerp(_start, _end, t);
            pos.y += Mathf.Sin(t * Mathf.PI) * _arcHeight;

            Vector3 dir = pos - transform.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized);
            }
            transform.position = pos;

            if (t >= 1f)
            {
                _onArrive?.Invoke();
                Destroy(gameObject);
            }
        }
    }
}
