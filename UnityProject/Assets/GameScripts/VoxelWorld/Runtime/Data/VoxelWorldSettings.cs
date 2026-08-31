using System;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Serializable and runtime-readonly coordinate rules for one voxel grid.
    /// </summary>
    [Serializable]
    public sealed class VoxelWorldSettings
    {
        public static readonly Vector3 DefaultVoxelSize = new Vector3(0.5f, 0.1f, 0.5f);
        public static readonly Vector3Int DefaultChunkSize = new Vector3Int(16, 32, 16);

        [SerializeField]
        private Vector3 m_VoxelSize = DefaultVoxelSize;

        [SerializeField]
        private Vector3Int m_ChunkSize = DefaultChunkSize;

        [SerializeField]
        private Vector3 m_WorldOrigin;

        public Vector3 VoxelSize => m_VoxelSize;
        public Vector3Int ChunkSize => m_ChunkSize;
        public Vector3 WorldOrigin => m_WorldOrigin;
        public Vector3 ChunkWorldSize => Vector3.Scale(m_VoxelSize, new Vector3(m_ChunkSize.x, m_ChunkSize.y, m_ChunkSize.z));
        public int ChunkVolume => checked(m_ChunkSize.x * m_ChunkSize.y * m_ChunkSize.z);

        public VoxelWorldSettings()
        {
        }

        public VoxelWorldSettings(
            Vector3 voxelSize,
            Vector3Int chunkSize,
            Vector3? worldOrigin = null)
        {
            m_VoxelSize = voxelSize;
            m_ChunkSize = chunkSize;
            m_WorldOrigin = worldOrigin ?? Vector3.zero;
            Validate();
        }

        public VoxelWorldSettings(VoxelWorldSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            m_VoxelSize = settings.m_VoxelSize;
            m_ChunkSize = settings.m_ChunkSize;
            m_WorldOrigin = settings.m_WorldOrigin;
            Validate();
        }

        public void Validate()
        {
            if (!IsFinitePositive(m_VoxelSize.x)
                || !IsFinitePositive(m_VoxelSize.y)
                || !IsFinitePositive(m_VoxelSize.z))
            {
                throw new ArgumentOutOfRangeException(nameof(VoxelSize), m_VoxelSize, "Voxel size must be finite and greater than zero.");
            }

            if (m_ChunkSize.x <= 0 || m_ChunkSize.y <= 0 || m_ChunkSize.z <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ChunkSize), m_ChunkSize, "Chunk size must be greater than zero.");
            }

            checked
            {
                _ = m_ChunkSize.x * m_ChunkSize.y * m_ChunkSize.z;
            }
        }

        public Vector3 VoxelToWorldMin(VoxelCoordinate coordinate)
        {
            return m_WorldOrigin + new Vector3(
                coordinate.X * m_VoxelSize.x,
                coordinate.Y * m_VoxelSize.y,
                coordinate.Z * m_VoxelSize.z);
        }

        public Vector3 VoxelToWorldCenter(VoxelCoordinate coordinate)
        {
            return VoxelToWorldMin(coordinate) + m_VoxelSize * 0.5f;
        }

        public VoxelCoordinate WorldToVoxel(Vector3 worldPosition)
        {
            Vector3 localPosition = worldPosition - m_WorldOrigin;
            return new VoxelCoordinate(
                Mathf.FloorToInt(localPosition.x / m_VoxelSize.x),
                Mathf.FloorToInt(localPosition.y / m_VoxelSize.y),
                Mathf.FloorToInt(localPosition.z / m_VoxelSize.z));
        }

        public Vector3 ChunkToWorldMin(VoxelChunkCoordinate coordinate)
        {
            Vector3 chunkWorldSize = ChunkWorldSize;
            return m_WorldOrigin + new Vector3(
                coordinate.X * chunkWorldSize.x,
                coordinate.Y * chunkWorldSize.y,
                coordinate.Z * chunkWorldSize.z);
        }

        public Bounds ChunkToWorldBounds(VoxelChunkCoordinate coordinate)
        {
            Vector3 min = ChunkToWorldMin(coordinate);
            Vector3 size = ChunkWorldSize;
            return new Bounds(min + size * 0.5f, size);
        }

        private static bool IsFinitePositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        }
    }
}
