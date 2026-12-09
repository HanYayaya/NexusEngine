using System;
using System.Collections.Generic;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Mutable dynamic voxel storage grouped by compatible grid settings.
    /// </summary>
    public sealed class DynamicVoxelLayer
    {
        private readonly List<DynamicVoxelGridGroup> m_Groups;
        private readonly List<DynamicVoxelObjectEntry> m_ObjectEntries;

        public DynamicVoxelLayer()
        {
            m_Groups = new List<DynamicVoxelGridGroup>();
            m_ObjectEntries = new List<DynamicVoxelObjectEntry>();
        }

        /// <summary>
        /// Adds coordinates in the supplied grid space. Coordinates are local to
        /// the supplied settings; gameplay code should prefer AddWorld when it
        /// already has continuous world positions.
        /// </summary>
        public DynamicVoxelHandle Add(VoxelWorldSettings settings, IEnumerable<VoxelCoordinate> coordinates)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (coordinates == null)
            {
                throw new ArgumentNullException(nameof(coordinates));
            }

            DynamicVoxelGridGroup group = GetOrCreateGroup(settings);
            List<DynamicVoxelEntry> entries = new List<DynamicVoxelEntry>();
            foreach (VoxelCoordinate coordinate in coordinates)
            {
                group.Add(coordinate, entries);
            }

            return new DynamicVoxelHandle(this, entries);
        }

        /// <summary>
        /// Adds solid voxels from world positions using the supplied grid settings.
        /// </summary>
        public DynamicVoxelHandle AddWorld(VoxelWorldSettings settings, IEnumerable<Vector3> worldPositions)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (worldPositions == null)
            {
                throw new ArgumentNullException(nameof(worldPositions));
            }

            List<VoxelCoordinate> coordinates = new List<VoxelCoordinate>();
            foreach (Vector3 worldPosition in worldPositions)
            {
                coordinates.Add(settings.WorldToVoxel(worldPosition));
            }

            return Add(settings, coordinates);
        }

        /// <summary>
        /// Registers local voxels owned by a scene object. The object transform
        /// is read at query time, so moving or rotating the object does not
        /// require rebuilding its voxel coordinates.
        /// </summary>
        internal DynamicVoxelHandle AddObject(
            VoxelWorldSettings settings,
            IEnumerable<VoxelCoordinate> coordinates,
            Transform transform)
        {
            DynamicVoxelObjectEntry entry = new DynamicVoxelObjectEntry(settings, coordinates, transform);
            if (entry.IsActive)
            {
                m_ObjectEntries.Add(entry);
            }

            return new DynamicVoxelHandle(this, entry);
        }

        public bool IsSolid(Vector3 worldPosition)
        {
            for (int i = 0; i < m_ObjectEntries.Count; i++)
            {
                if (m_ObjectEntries[i].IsSolid(worldPosition))
                {
                    return true;
                }
            }

            for (int i = 0; i < m_Groups.Count; i++)
            {
                if (m_Groups[i].IsSolid(worldPosition))
                {
                    return true;
                }
            }

            return false;
        }

        internal bool IsBlocked(IVoxelShape shape, Vector3 offset)
        {
            for (int i = 0; i < m_ObjectEntries.Count; i++)
            {
                if (m_ObjectEntries[i].IsBlocked(shape, offset))
                {
                    return true;
                }
            }

            for (int i = 0; i < m_Groups.Count; i++)
            {
                if (m_Groups[i].IsBlocked(shape, offset))
                {
                    return true;
                }
            }

            return false;
        }

        internal bool IsBlocked<TShape>(in TShape shape, Vector3 offset)
            where TShape : struct, IVoxelShape
        {
            for (int i = 0; i < m_ObjectEntries.Count; i++)
            {
                if (m_ObjectEntries[i].IsBlocked(in shape, offset))
                {
                    return true;
                }
            }

            for (int i = 0; i < m_Groups.Count; i++)
            {
                if (m_Groups[i].IsBlocked(in shape, offset))
                {
                    return true;
                }
            }

            return false;
        }

        internal IEnumerable<VoxelCoordinate> GetSolidVoxels()
        {
            for (int i = 0; i < m_Groups.Count; i++)
            {
                foreach (VoxelCoordinate coordinate in m_Groups[i].GetSolidVoxels())
                {
                    yield return coordinate;
                }
            }
        }

        public void Clear()
        {
            m_Groups.Clear();
            m_ObjectEntries.Clear();
        }

        internal void Release(List<DynamicVoxelEntry> entries)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                DynamicVoxelEntry entry = entries[i];
                if (!entry.IsActive)
                {
                    continue;
                }

                entry.IsActive = false;
                entry.Chunk.Remove(entry);
            }

            entries.Clear();
        }

        internal void Release(DynamicVoxelObjectEntry entry)
        {
            if (entry == null || !entry.IsActive)
            {
                return;
            }

            entry.IsActive = false;
            m_ObjectEntries.Remove(entry);
        }

        private DynamicVoxelGridGroup GetOrCreateGroup(VoxelWorldSettings settings)
        {
            for (int i = 0; i < m_Groups.Count; i++)
            {
                if (m_Groups[i].Matches(settings))
                {
                    return m_Groups[i];
                }
            }

            DynamicVoxelGridGroup group = new DynamicVoxelGridGroup(settings);
            m_Groups.Add(group);
            return group;
        }
    }

    /// <summary>
    /// Mutable dynamic voxel storage for one compatible grid configuration.
    /// </summary>
    internal sealed class DynamicVoxelGridGroup
    {
        private readonly VoxelWorldSettings m_Settings;
        private readonly Dictionary<VoxelChunkCoordinate, DynamicVoxelChunk> m_Chunks;

        internal DynamicVoxelGridGroup(VoxelWorldSettings settings)
        {
            m_Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            m_Chunks = new Dictionary<VoxelChunkCoordinate, DynamicVoxelChunk>();
        }

        internal VoxelWorldSettings Settings => m_Settings;

        internal void Add(VoxelCoordinate coordinate, List<DynamicVoxelEntry> entries)
        {
            VoxelChunkCoordinate chunkCoordinate = coordinate.ToChunkCoordinate(m_Settings);
            VoxelLocalCoordinate localCoordinate = coordinate.ToLocalCoordinate(m_Settings);
            if (!m_Chunks.TryGetValue(chunkCoordinate, out DynamicVoxelChunk chunk))
            {
                chunk = new DynamicVoxelChunk(chunkCoordinate);
                m_Chunks.Add(chunkCoordinate, chunk);
            }

            int localIndex = localCoordinate.X
                + m_Settings.ChunkSize.x * (localCoordinate.Y + m_Settings.ChunkSize.y * localCoordinate.Z);
            DynamicVoxelEntry entry = chunk.Add(coordinate, localIndex);
            if (entries != null)
            {
                entries.Add(entry);
            }
        }

        internal bool IsSolid(Vector3 worldPosition)
        {
            VoxelCoordinate coordinate = m_Settings.WorldToVoxel(worldPosition);
            VoxelChunkCoordinate chunkCoordinate = coordinate.ToChunkCoordinate(m_Settings);
            if (!m_Chunks.TryGetValue(chunkCoordinate, out DynamicVoxelChunk chunk))
            {
                return false;
            }

            VoxelLocalCoordinate local = coordinate.ToLocalCoordinate(m_Settings);
            int localIndex = local.X
                + m_Settings.ChunkSize.x * (local.Y + m_Settings.ChunkSize.y * local.Z);
            return chunk.IsSolid(localIndex);
        }

        internal bool IsBlocked(IVoxelShape shape, Vector3 offset)
        {
            if (m_Chunks.Count == 0)
            {
                return false;
            }

            Bounds queryBounds = VoxelGeometryUtility.GetOffsetBounds(shape, offset);
            VoxelCoordinate minCoordinate = m_Settings.WorldToVoxel(queryBounds.min);
            VoxelCoordinate maxCoordinate = m_Settings.WorldToVoxel(queryBounds.max);
            VoxelChunkCoordinate minChunk = minCoordinate.ToChunkCoordinate(m_Settings);
            VoxelChunkCoordinate maxChunk = maxCoordinate.ToChunkCoordinate(m_Settings);
            for (int z = minChunk.Z; z <= maxChunk.Z; z++)
            {
                for (int y = minChunk.Y; y <= maxChunk.Y; y++)
                {
                    for (int x = minChunk.X; x <= maxChunk.X; x++)
                    {
                        if (!m_Chunks.TryGetValue(new VoxelChunkCoordinate(x, y, z), out DynamicVoxelChunk chunk))
                        {
                            continue;
                        }

                        foreach (VoxelCoordinate coordinate in chunk.GetCoordinates())
                        {
                            if (coordinate.X < minCoordinate.X || coordinate.X > maxCoordinate.X
                                || coordinate.Y < minCoordinate.Y || coordinate.Y > maxCoordinate.Y
                                || coordinate.Z < minCoordinate.Z || coordinate.Z > maxCoordinate.Z)
                            {
                                continue;
                            }

                            Bounds voxelBounds = VoxelGeometryUtility.GetVoxelWorldBounds(
                                coordinate,
                                m_Settings,
                                Matrix4x4.identity);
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

        internal bool IsBlocked<TShape>(in TShape shape, Vector3 offset)
            where TShape : struct, IVoxelShape
        {
            if (m_Chunks.Count == 0)
            {
                return false;
            }

            Bounds queryBounds = VoxelGeometryUtility.GetOffsetBounds(in shape, offset);
            VoxelCoordinate minCoordinate = m_Settings.WorldToVoxel(queryBounds.min);
            VoxelCoordinate maxCoordinate = m_Settings.WorldToVoxel(queryBounds.max);
            VoxelChunkCoordinate minChunk = minCoordinate.ToChunkCoordinate(m_Settings);
            VoxelChunkCoordinate maxChunk = maxCoordinate.ToChunkCoordinate(m_Settings);
            for (int z = minChunk.Z; z <= maxChunk.Z; z++)
            {
                for (int y = minChunk.Y; y <= maxChunk.Y; y++)
                {
                    for (int x = minChunk.X; x <= maxChunk.X; x++)
                    {
                        if (!m_Chunks.TryGetValue(new VoxelChunkCoordinate(x, y, z), out DynamicVoxelChunk chunk))
                        {
                            continue;
                        }

                        foreach (VoxelCoordinate coordinate in chunk.GetCoordinates())
                        {
                            if (coordinate.X < minCoordinate.X || coordinate.X > maxCoordinate.X
                                || coordinate.Y < minCoordinate.Y || coordinate.Y > maxCoordinate.Y
                                || coordinate.Z < minCoordinate.Z || coordinate.Z > maxCoordinate.Z)
                            {
                                continue;
                            }

                            Bounds voxelBounds = VoxelGeometryUtility.GetVoxelWorldBounds(
                                coordinate,
                                m_Settings,
                                Matrix4x4.identity);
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
            foreach (DynamicVoxelChunk chunk in m_Chunks.Values)
            {
                foreach (VoxelCoordinate coordinate in chunk.GetCoordinates())
                {
                    yield return coordinate;
                }
            }
        }

        internal void Clear()
        {
            m_Chunks.Clear();
        }

        internal bool Matches(VoxelWorldSettings settings)
        {
            return settings != null
                && m_Settings.VoxelSize == settings.VoxelSize
                && m_Settings.ChunkSize == settings.ChunkSize
                && m_Settings.WorldOrigin == settings.WorldOrigin;
        }
    }
}
