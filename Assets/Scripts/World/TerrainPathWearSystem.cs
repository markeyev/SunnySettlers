using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SunnySettlers.World
{
    /// <summary>
    /// Tracks unit footsteps across a fixed 256x256 terrain grid (~0.75m/cell) with zero runtime GC allocations.
    /// Cells walked 20 or more times (&gt;= 20 passes) wear into sandy footpaths that last 3 minutes from the most recent pass.
    /// </summary>
    public sealed class TerrainPathWearSystem : IDisposable
    {
        public const int GridSize = 256;
        public const int CellCount = GridSize * GridSize;
        public const float DefaultHalfSpan = 96f;
        public const int MinPassesToShow = 20;
        public const int FullWearPasses = 32;
        public const float PathDurationSeconds = 180f;
        public const float FadeOutSeconds = 20f;
        public const float UploadIntervalSeconds = 0.25f;

        private readonly int _gridSize;
        private readonly int _cellCount;
        private readonly float _halfSpan;
        private readonly float _worldToGridScale;
        private readonly bool _useR8;

        private readonly byte[] _passCount;
        private readonly float[] _lastStepTime;
        private readonly byte[] _maskPixels;
        private readonly int[] _activeCells;
        private readonly bool[] _isActive;

        private int _activeCount;
        private float _uploadTimer;
        private bool _dirty;
        private Texture2D _wearTexture;

        public Texture2D WearTexture => _wearTexture;
        public int ActiveCellCount => _activeCount;
        public bool HasGpuTexture => _wearTexture != null;

        public TerrainPathWearSystem(float halfSpan = DefaultHalfSpan, int gridResolution = GridSize)
        {
            _gridSize = Mathf.Clamp(gridResolution, 64, 512);
            _cellCount = _gridSize * _gridSize;
            _passCount = new byte[_cellCount];
            _lastStepTime = new float[_cellCount];
            _activeCells = new int[_cellCount];
            _isActive = new bool[_cellCount];

            _halfSpan = Mathf.Max(8f, halfSpan);
            _worldToGridScale = _gridSize / (_halfSpan * 2f);
            bool headless = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
            _useR8 = headless || SystemInfo.SupportsTextureFormat(TextureFormat.R8);
            TextureFormat fmt = _useR8 ? TextureFormat.R8 : TextureFormat.RGBA32;
            _maskPixels = new byte[_useR8 ? _cellCount : _cellCount * 4];

            if (!headless)
            {
                _wearTexture = new Texture2D(_gridSize, _gridSize, fmt, false, true)
                {
                    name = "T_TerrainPathWearMask",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    anisoLevel = 4
                };
                _wearTexture.LoadRawTextureData(_maskPixels);
                _wearTexture.Apply(false, false);
            }
        }

        public byte GetMaskByte(Vector3 worldPos)
        {
            if (!TryWorldToCell(worldPos, out _, out _, out int cell)) return 0;
            return _useR8 ? _maskPixels[cell] : _maskPixels[cell * 4];
        }

        public bool TryWorldToCell(Vector3 worldPos, out int ix, out int iz, out int cellIndex)
        {
            ix = Mathf.FloorToInt((worldPos.x + _halfSpan) * _worldToGridScale);
            iz = Mathf.FloorToInt((worldPos.z + _halfSpan) * _worldToGridScale);
            if ((uint)ix >= _gridSize || (uint)iz >= _gridSize)
            {
                cellIndex = -1;
                return false;
            }

            cellIndex = iz * _gridSize + ix;
            return true;
        }

        public byte GetPassCount(Vector3 worldPos)
        {
            if (!TryWorldToCell(worldPos, out _, out _, out int cell)) return 0;
            return _passCount[cell];
        }

        public bool RecordStep(ref int lastCellIndex, Vector3 worldPos, float matchTime)
        {
            if (!TryWorldToCell(worldPos, out _, out _, out int cell))
            {
                lastCellIndex = -1;
                return false;
            }

            if (cell == lastCellIndex)
            {
                return false;
            }

            lastCellIndex = cell;

            if (_passCount[cell] > 0 && matchTime - _lastStepTime[cell] >= PathDurationSeconds)
            {
                _passCount[cell] = 0;
            }

            if (_passCount[cell] < byte.MaxValue)
            {
                _passCount[cell]++;
            }

            _lastStepTime[cell] = matchTime;

            if (!_isActive[cell])
            {
                _isActive[cell] = true;
                _activeCells[_activeCount++] = cell;
            }

            if (_passCount[cell] >= MinPassesToShow)
            {
                _dirty = true;
            }

            return true;
        }

        public void StampPreviewPath(Vector3 start, Vector3 end, int passes, float stepTime, float stepSpacing = 0.45f)
        {
            Vector3 delta = end - start;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.05f || passes <= 0) return;

            Vector3 dir = delta / dist;
            Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
            int samples = Mathf.Max(2, Mathf.CeilToInt(dist / Mathf.Max(0.2f, stepSpacing)));

            for (int p = 0; p < passes; p++)
            {
                int lastCell = -1;
                float phase = p * 1.37f;
                float sideBias = ((p % 3) - 1) * 0.14f;
                for (int s = 0; s <= samples; s++)
                {
                    float t = s / (float)samples;
                    float arc = Mathf.Sin(t * Mathf.PI) * 0.85f;
                    float wobble = Mathf.Sin(t * 9.5f + phase) * 0.12f + sideBias;
                    Vector3 pt = Vector3.Lerp(start, end, t) + perp * (arc + wobble);
                    RecordStep(ref lastCell, pt, stepTime);
                }
            }
        }

        public void StampCurvedPreviewPath(Vector3[] waypoints, int passes, float stepTime, float lateralJitter = 0.18f)
        {
            if (waypoints == null || waypoints.Length < 2 || passes <= 0) return;

            for (int p = 0; p < passes; p++)
            {
                int lastCell = -1;
                float phase = p * 1.73f;
                float laneOffset = ((p % 3) - 1) * (lateralJitter * 0.55f);

                for (int w = 0; w < waypoints.Length - 1; w++)
                {
                    Vector3 a = waypoints[w];
                    Vector3 b = waypoints[w + 1];
                    Vector3 seg = b - a;
                    seg.y = 0f;
                    float segLen = seg.magnitude;
                    if (segLen < 0.01f) continue;

                    Vector3 perp = new Vector3(-seg.z, 0f, seg.x) / segLen;
                    int steps = Mathf.Max(2, Mathf.CeilToInt(segLen / 0.35f));
                    for (int s = 0; s <= steps; s++)
                    {
                        float t = s / (float)steps;
                        float wobble = Mathf.Sin((w + t) * 5.2f + phase) * lateralJitter + laneOffset;
                        Vector3 pos = Vector3.Lerp(a, b, t) + perp * wobble;
                        RecordStep(ref lastCell, pos, stepTime);
                    }
                }
            }
        }

        public void Tick(float matchTime, float dt, bool forceUpload = false)
        {
            _uploadTimer += dt;
            if (!forceUpload && _uploadTimer < UploadIntervalSeconds)
            {
                return;
            }
            _uploadTimer = 0f;

            bool needsUpload = forceUpload || _dirty;
            bool hasVisibleTrail = false;

            int i = 0;
            while (i < _activeCount)
            {
                int cell = _activeCells[i];
                float age = matchTime - _lastStepTime[cell];
                if (age >= PathDurationSeconds)
                {
                    if (_passCount[cell] >= MinPassesToShow)
                    {
                        needsUpload = true;
                    }
                    _passCount[cell] = 0;
                    _isActive[cell] = false;
                    _activeCells[i] = _activeCells[--_activeCount];
                    continue;
                }

                if (_passCount[cell] >= MinPassesToShow)
                {
                    hasVisibleTrail = true;
                    if (age >= PathDurationSeconds - FadeOutSeconds)
                    {
                        needsUpload = true;
                    }
                }

                i++;
            }

            if (!needsUpload)
            {
                return;
            }

            _dirty = false;
            Array.Clear(_maskPixels, 0, _maskPixels.Length);

            if (hasVisibleTrail)
            {
                for (int k = 0; k < _activeCount; k++)
                {
                    int cell = _activeCells[k];
                    byte passes = _passCount[cell];
                    if (passes < MinPassesToShow) continue;

                    float age = matchTime - _lastStepTime[cell];
                    float remaining = PathDurationSeconds - age;
                    if (remaining <= 0f) continue;

                    float fade = remaining < FadeOutSeconds ? Mathf.Clamp01(remaining / FadeOutSeconds) : 1f;
                    float tPasses = Mathf.Clamp01((passes - MinPassesToShow) / (float)Mathf.Max(1, FullWearPasses - MinPassesToShow));
                    float centerStrength = Mathf.Lerp(0.56f, 1.0f, tPasses) * fade;

                    int cx = cell % _gridSize;
                    int cz = cell / _gridSize;
                    StampKernel(cx, cz, centerStrength);
                }
            }

            if (_wearTexture != null)
            {
                _wearTexture.LoadRawTextureData(_maskPixels);
                _wearTexture.Apply(false, false);
            }
        }

        private void StampKernel(int cx, int cz, float centerStrength)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                int z = cz + dz;
                if ((uint)z >= _gridSize) continue;

                int rowOffset = z * _gridSize;
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = cx + dx;
                    if ((uint)x >= _gridSize) continue;

                    int distSq = dx * dx + dz * dz;
                    float weight = distSq == 0 ? 1.0f : (distSq == 1 ? 0.62f : 0.34f);
                    byte val = (byte)Mathf.Clamp(Mathf.RoundToInt(centerStrength * weight * 255f), 0, 255);
                    if (val == 0) continue;

                    int idx = rowOffset + x;
                    if (_useR8)
                    {
                        if (val > _maskPixels[idx]) _maskPixels[idx] = val;
                    }
                    else
                    {
                        int p = idx * 4;
                        if (val > _maskPixels[p])
                        {
                            _maskPixels[p] = val;
                            _maskPixels[p + 1] = val;
                            _maskPixels[p + 2] = val;
                            _maskPixels[p + 3] = 255;
                        }
                    }
                }
            }
        }

        public void Clear()
        {
            Array.Clear(_passCount, 0, _passCount.Length);
            Array.Clear(_lastStepTime, 0, _lastStepTime.Length);
            Array.Clear(_isActive, 0, _isActive.Length);
            Array.Clear(_maskPixels, 0, _maskPixels.Length);
            _activeCount = 0;
            _dirty = false;

            if (_wearTexture != null)
            {
                _wearTexture.LoadRawTextureData(_maskPixels);
                _wearTexture.Apply(false, false);
            }
        }

        public void Dispose()
        {
            if (_wearTexture != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_wearTexture);
                else UnityEngine.Object.DestroyImmediate(_wearTexture);
                _wearTexture = null;
            }
        }
    }
}
