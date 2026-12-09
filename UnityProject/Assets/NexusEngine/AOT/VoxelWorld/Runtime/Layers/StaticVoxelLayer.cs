using System;
using System.Collections.Generic;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    public sealed class StaticVoxelLayer
    {
        private readonly Dictionary<ColumnKey, List<StaticSpan>> m_Columns;

        public StaticVoxelLayer(StaticVoxelAsset asset) : this(asset == null ? null : asset.Settings, asset == null ? null : asset.StaticRegions)
        {
        }

        private StaticVoxelLayer(VoxelWorldSettings settings, IEnumerable<StaticSpanRegion> regions)
        {
            Settings = settings;
            m_Columns = new Dictionary<ColumnKey, List<StaticSpan>>();
            if (regions == null) return;

            foreach (StaticSpanRegion region in regions)
            {
                if (region == null || region.Columns == null) continue;

                foreach (StaticSpanColumn column in region.Columns)
                {
                    if (column == null) continue;

                    IReadOnlyList<StaticSpan> serializedSpans = region.GetSpans(column);
                    if (serializedSpans == null || serializedSpans.Count == 0) continue;

                    List<StaticSpan> spans = new List<StaticSpan>(serializedSpans);
                    spans.Sort((left, right) => left.MinY.CompareTo(right.MinY));
                    m_Columns[new ColumnKey(column.X, column.Z)] = spans;
                }
            }
        }

        public VoxelWorldSettings Settings { get; }

        public bool IsSolid(VoxelCoordinate coordinate)
        {
            if (!m_Columns.TryGetValue(new ColumnKey(coordinate.X, coordinate.Z), out List<StaticSpan> spans))
            {
                return false;
            }

            for (int i = 0; i < spans.Count; i++)
            {
                if (spans[i].Contains(coordinate.Y))
                {
                    return true;
                }

                if (spans[i].MinY > coordinate.Y)
                {
                    break;
                }
            }

            return false;
        }

        internal bool IsBlocked(
            IVoxelShape shape,
            Vector3 offset,
            Matrix4x4 localToWorld,
            Matrix4x4 worldToLocal)
        {
            if (Settings == null || m_Columns.Count == 0)
            {
                return false;
            }

            Bounds queryBounds = VoxelGeometryUtility.GetOffsetBounds(shape, offset);
            Bounds localBounds = VoxelGeometryUtility.TransformBounds(worldToLocal, queryBounds);
            VoxelCoordinate minCoordinate = Settings.WorldToVoxel(localBounds.min);
            VoxelCoordinate maxCoordinate = Settings.WorldToVoxel(localBounds.max);
            for (int z = minCoordinate.Z; z <= maxCoordinate.Z; z++)
            {
                for (int x = minCoordinate.X; x <= maxCoordinate.X; x++)
                {
                    if (!m_Columns.TryGetValue(new ColumnKey(x, z), out List<StaticSpan> spans))
                    {
                        continue;
                    }

                    for (int spanIndex = 0; spanIndex < spans.Count; spanIndex++)
                    {
                        StaticSpan span = spans[spanIndex];
                        int minY = Mathf.Max(minCoordinate.Y, span.MinY);
                        int maxY = Mathf.Min(maxCoordinate.Y, span.MaxY - 1);
                        for (int y = minY; y <= maxY; y++)
                        {
                            VoxelCoordinate coordinate = new VoxelCoordinate(x, y, z);
                            Bounds voxelBounds = VoxelGeometryUtility.GetVoxelWorldBounds(
                                coordinate,
                                Settings,
                                localToWorld);
                            if (shape.Intersects(voxelBounds, offset))
                            {
                                return true;
                            }
                        }
                    }
                }
            }

            return false;
        }

        internal bool IsBlocked<TShape>(
            in TShape shape,
            Vector3 offset,
            Matrix4x4 localToWorld,
            Matrix4x4 worldToLocal)
            where TShape : struct, IVoxelShape
        {
            if (Settings == null || m_Columns.Count == 0)
            {
                return false;
            }

            Bounds queryBounds = VoxelGeometryUtility.GetOffsetBounds(in shape, offset);
            Bounds localBounds = VoxelGeometryUtility.TransformBounds(worldToLocal, queryBounds);
            VoxelCoordinate minCoordinate = Settings.WorldToVoxel(localBounds.min);
            VoxelCoordinate maxCoordinate = Settings.WorldToVoxel(localBounds.max);
            for (int z = minCoordinate.Z; z <= maxCoordinate.Z; z++)
            {
                for (int x = minCoordinate.X; x <= maxCoordinate.X; x++)
                {
                    if (!m_Columns.TryGetValue(new ColumnKey(x, z), out List<StaticSpan> spans))
                    {
                        continue;
                    }

                    for (int spanIndex = 0; spanIndex < spans.Count; spanIndex++)
                    {
                        StaticSpan span = spans[spanIndex];
                        int minY = Mathf.Max(minCoordinate.Y, span.MinY);
                        int maxY = Mathf.Min(maxCoordinate.Y, span.MaxY - 1);
                        for (int y = minY; y <= maxY; y++)
                        {
                            VoxelCoordinate coordinate = new VoxelCoordinate(x, y, z);
                            Bounds voxelBounds = VoxelGeometryUtility.GetVoxelWorldBounds(
                                coordinate,
                                Settings,
                                localToWorld);
                            if (shape.Intersects(voxelBounds, offset))
                            {
                                return true;
                            }
                        }
                    }
                }
            }

            return false;
        }

        internal IEnumerable<VoxelCoordinate> GetSolidVoxels()
        {
            foreach (KeyValuePair<ColumnKey, List<StaticSpan>> pair in m_Columns)
            {
                for (int i = 0; i < pair.Value.Count; i++)
                {
                    StaticSpan span = pair.Value[i];
                    for (int y = span.MinY; y < span.MaxY; y++)
                    {
                        yield return new VoxelCoordinate(pair.Key.X, y, pair.Key.Z);
                    }
                }
            }
        }

        public void Clear()
        {
            m_Columns.Clear();
        }

        internal readonly struct ColumnKey : IEquatable<ColumnKey>
        {
            public readonly int X;
            public readonly int Z;

            public ColumnKey(int x, int z)
            {
                X = x;
                Z = z;
            }

            public bool Equals(ColumnKey other)
            {
                return X == other.X && Z == other.Z;
            }

            public override bool Equals(object obj)
            {
                return obj is ColumnKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (X * 397) ^ Z;
                }
            }
        }
    }
}
