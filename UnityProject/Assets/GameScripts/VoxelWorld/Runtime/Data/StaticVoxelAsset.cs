using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    [CreateAssetMenu(fileName = "StaticVoxelAsset", menuName = "Voxel World/Static Voxel Asset")]
    public sealed class StaticVoxelAsset : ScriptableObject
    {
        [SerializeField]
        private VoxelWorldSettings m_Settings = new VoxelWorldSettings();

        [SerializeField]
        private List<StaticSpanRegion> m_StaticRegions = new List<StaticSpanRegion>();

        public VoxelWorldSettings Settings => m_Settings;
        public IReadOnlyList<StaticSpanRegion> StaticRegions => m_StaticRegions;

        public void Clear()
        {
            if (m_StaticRegions == null)
            {
                m_StaticRegions = new List<StaticSpanRegion>();
                return;
            }

            m_StaticRegions.Clear();
        }

        public void CaptureFromWorld(VoxelWorld world)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            VoxelWorldSettings settings = world.StaticLayer.Settings;
            m_Settings = new VoxelWorldSettings(settings);
            m_StaticRegions = BuildStaticRegions(world.GetBuildSolidVoxels(), settings);
        }

        private static List<StaticSpanRegion> BuildStaticRegions(IEnumerable<VoxelCoordinate> voxels, VoxelWorldSettings settings)
        {
            Dictionary<StaticVoxelLayer.ColumnKey, HashSet<int>> columns = new Dictionary<StaticVoxelLayer.ColumnKey, HashSet<int>>();
            foreach (VoxelCoordinate coordinate in voxels)
            {
                StaticVoxelLayer.ColumnKey key = new StaticVoxelLayer.ColumnKey(coordinate.X, coordinate.Z);
                if (!columns.TryGetValue(key, out HashSet<int> ys))
                {
                    ys = new HashSet<int>();
                    columns.Add(key, ys);
                }

                ys.Add(coordinate.Y);
            }

            Dictionary<Vector2Int, RegionBuildData> regions = new Dictionary<Vector2Int, RegionBuildData>();
            foreach (KeyValuePair<StaticVoxelLayer.ColumnKey, HashSet<int>> pair in columns)
            {
                List<int> sortedY = new List<int>(pair.Value);
                sortedY.Sort();
                List<StaticSpan> spans = new List<StaticSpan>();
                int start = sortedY[0];
                int previous = start;
                for (int i = 1; i < sortedY.Count; i++)
                {
                    int current = sortedY[i];
                    if (current <= previous + 1)
                    {
                        previous = current;
                        continue;
                    }

                    spans.Add(new StaticSpan(start, previous + 1));
                    start = current;
                    previous = current;
                }

                spans.Add(new StaticSpan(start, previous + 1));
                VoxelChunkCoordinate chunk = new VoxelCoordinate(pair.Key.X, 0, pair.Key.Z).ToChunkCoordinate(settings);
                Vector2Int regionKey = new Vector2Int(chunk.X, chunk.Z);
                if (!regions.TryGetValue(regionKey, out RegionBuildData regionData))
                {
                    regionData = new RegionBuildData();
                    regions.Add(regionKey, regionData);
                }

                string spanKey = BuildSpanKey(spans);
                if (!regionData.SpanArrayIndices.TryGetValue(spanKey, out int spanArrayIndex))
                {
                    spanArrayIndex = regionData.SpanArrays.Count;
                    regionData.SpanArrayIndices.Add(spanKey, spanArrayIndex);
                    regionData.SpanArrays.Add(new StaticSpanArray(spans));
                }

                regionData.Columns.Add(new StaticSpanColumn(pair.Key.X, pair.Key.Z, spanArrayIndex));
            }

            List<StaticSpanRegion> result = new List<StaticSpanRegion>();
            foreach (KeyValuePair<Vector2Int, RegionBuildData> pair in regions)
            {
                pair.Value.Columns.Sort((left, right) =>
                {
                    int value = left.X.CompareTo(right.X);
                    return value != 0 ? value : left.Z.CompareTo(right.Z);
                });
                result.Add(new StaticSpanRegion(
                    pair.Key.x,
                    pair.Key.y,
                    pair.Value.SpanArrays,
                    pair.Value.Columns));
            }

            result.Sort((left, right) =>
            {
                int value = left.RegionX.CompareTo(right.RegionX);
                return value != 0 ? value : left.RegionZ.CompareTo(right.RegionZ);
            });
            return result;
        }

        private static string BuildSpanKey(List<StaticSpan> spans)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < spans.Count; i++)
            {
                StaticSpan span = spans[i];
                builder.Append(span.MinY).Append(':').Append(span.MaxY).Append(':').Append(span.CustomData).Append(';');
            }

            return builder.ToString();
        }

        private sealed class RegionBuildData
        {
            public readonly List<StaticSpanArray> SpanArrays = new List<StaticSpanArray>();
            public readonly List<StaticSpanColumn> Columns = new List<StaticSpanColumn>();
            public readonly Dictionary<string, int> SpanArrayIndices = new Dictionary<string, int>();
        }
    }
}
