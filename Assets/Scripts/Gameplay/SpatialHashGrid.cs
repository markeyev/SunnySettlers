using System.Collections.Generic;
using UnityEngine;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// Zero-allocation 2D XZ spatial hash grid for fast proximity and radius queries.
    /// </summary>
    public sealed class SpatialHashGrid<T>
    {
        private struct Entry
        {
            public T Item;
            public float X;
            public float Z;
            public int Cx;
            public int Cz;
        }

        private const int BucketCount = 1024;
        private const int BucketMask = BucketCount - 1;

        private readonly float _invCellSize;
        private readonly int[] _bucketHeads = new int[BucketCount];
        private Entry[] _entries;
        private int[] _next;
        private int _count;

        public int Count => _count;

        public SpatialHashGrid(float cellSize = 4f, int initialCapacity = 128)
        {
            float clampedCell = Mathf.Max(0.25f, cellSize);
            _invCellSize = 1f / clampedCell;
            int cap = Mathf.Max(16, initialCapacity);
            _entries = new Entry[cap];
            _next = new int[cap];
            Clear();
        }

        public void Clear()
        {
            for (int i = 0; i < BucketCount; i++)
            {
                _bucketHeads[i] = -1;
            }
            _count = 0;
        }

        public void Insert(T item, float x, float z)
        {
            if (_count >= _entries.Length)
            {
                int newCap = _entries.Length * 2;
                var newEntries = new Entry[newCap];
                var newNext = new int[newCap];
                System.Array.Copy(_entries, newEntries, _entries.Length);
                System.Array.Copy(_next, newNext, _next.Length);
                _entries = newEntries;
                _next = newNext;
            }

            int cx = Mathf.FloorToInt(x * _invCellSize);
            int cz = Mathf.FloorToInt(z * _invCellSize);
            int bucket = HashCell(cx, cz) & BucketMask;

            int idx = _count++;
            _entries[idx] = new Entry
            {
                Item = item,
                X = x,
                Z = z,
                Cx = cx,
                Cz = cz
            };
            _next[idx] = _bucketHeads[bucket];
            _bucketHeads[bucket] = idx;
        }

        public void QueryRadius(float x, float z, float radius, List<T> results)
        {
            results.Clear();
            if (_count == 0 || radius < 0f) return;

            float rSq = radius * radius;
            int minCx = Mathf.FloorToInt((x - radius) * _invCellSize);
            int maxCx = Mathf.FloorToInt((x + radius) * _invCellSize);
            int minCz = Mathf.FloorToInt((z - radius) * _invCellSize);
            int maxCz = Mathf.FloorToInt((z + radius) * _invCellSize);

            for (int cz = minCz; cz <= maxCz; cz++)
            {
                for (int cx = minCx; cx <= maxCx; cx++)
                {
                    int bucket = HashCell(cx, cz) & BucketMask;
                    for (int idx = _bucketHeads[bucket]; idx >= 0; idx = _next[idx])
                    {
                        Entry e = _entries[idx];
                        if (e.Cx != cx || e.Cz != cz) continue;
                        float dx = x - e.X;
                        float dz = z - e.Z;
                        if (dx * dx + dz * dz <= rSq)
                        {
                            results.Add(e.Item);
                        }
                    }
                }
            }
        }

        private static int HashCell(int cx, int cz)
        {
            unchecked
            {
                return (cx * 73856093) ^ (cz * 19349663);
            }
        }
    }

    /// <summary>
    /// SettlerUnit wrapper over SpatialHashGrid rebuilt once per frame in SettlementDirector.
    /// </summary>
    public sealed class UnitSpatialGrid
    {
        private readonly SpatialHashGrid<SettlerUnit> _grid;

        public UnitSpatialGrid(float cellSize = 4f, int initialCapacity = 128)
        {
            _grid = new SpatialHashGrid<SettlerUnit>(cellSize, initialCapacity);
        }

        public void Rebuild(List<SettlerUnit> units)
        {
            _grid.Clear();
            if (units == null) return;
            for (int i = 0; i < units.Count; i++)
            {
                SettlerUnit u = units[i];
                if (u == null || !u.IsAlive) continue;
                Vector3 pos = u.transform.position;
                _grid.Insert(u, pos.x, pos.z);
            }
        }

        public void QueryRadius(Vector3 pos, float radius, List<SettlerUnit> results)
        {
            _grid.QueryRadius(pos.x, pos.z, radius, results);
        }
    }
}
