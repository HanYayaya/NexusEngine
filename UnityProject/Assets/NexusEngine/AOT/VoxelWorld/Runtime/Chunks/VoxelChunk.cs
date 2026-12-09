using System;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Fixed-size storage for the voxels belonging to one Chunk.
    /// </summary>
    public sealed class VoxelChunk
    {
        private readonly Vector3Int m_Size;
        private readonly VoxelData[] m_Voxels;

        public VoxelChunkCoordinate Coordinate { get; }

        public Vector3Int Size => m_Size;

        public int Volume => m_Voxels.Length;

        public VoxelChunk(VoxelChunkCoordinate coordinate, VoxelWorldSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            Coordinate = coordinate;
            m_Size = settings.ChunkSize;
            m_Voxels = new VoxelData[settings.ChunkVolume];
        }

        public VoxelData GetVoxel(VoxelLocalCoordinate coordinate)
        {
            return m_Voxels[GetIndex(coordinate)];
        }

        public bool TryGetVoxel(VoxelLocalCoordinate coordinate, out VoxelData data)
        {
            if (!coordinate.IsValid(m_Size))
            {
                data = default(VoxelData);
                return false;
            }

            data = m_Voxels[GetIndexUnchecked(coordinate)];
            return true;
        }

        public void SetVoxel(VoxelLocalCoordinate coordinate, VoxelData data)
        {
            m_Voxels[GetIndex(coordinate)] = data;
        }

        public bool TrySetVoxel(VoxelLocalCoordinate coordinate, VoxelData data)
        {
            if (!coordinate.IsValid(m_Size))
            {
                return false;
            }

            m_Voxels[GetIndexUnchecked(coordinate)] = data;
            return true;
        }

        private int GetIndex(VoxelLocalCoordinate coordinate)
        {
            if (!coordinate.IsValid(m_Size))
            {
                throw new ArgumentOutOfRangeException(nameof(coordinate), coordinate, "Local coordinate is outside the Chunk.");
            }

            return GetIndexUnchecked(coordinate);
        }

        private int GetIndexUnchecked(VoxelLocalCoordinate coordinate)
        {
            return coordinate.X + m_Size.x * (coordinate.Y + m_Size.y * coordinate.Z);
        }
    }
}
