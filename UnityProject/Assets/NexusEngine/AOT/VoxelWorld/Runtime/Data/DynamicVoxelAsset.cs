using System;
using System.Collections.Generic;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Editor-baked voxel data for one dynamic object or special region.
    /// </summary>
    [CreateAssetMenu(fileName = "DynamicVoxelAsset", menuName = "Voxel World/Dynamic Voxel Asset")]
    public sealed class DynamicVoxelAsset : ScriptableObject
    {
        [SerializeField]
        private VoxelWorldSettings m_Settings = new VoxelWorldSettings();

        [SerializeField]
        private List<SerializedVoxel> m_Voxels = new List<SerializedVoxel>();

        public VoxelWorldSettings Settings => m_Settings;
        public int VoxelCount => m_Voxels == null ? 0 : m_Voxels.Count;

        public IEnumerable<VoxelCoordinate> GetVoxels()
        {
            if (m_Voxels == null)
            {
                yield break;
            }

            for (int i = 0; i < m_Voxels.Count; i++)
            {
                yield return m_Voxels[i].ToCoordinate();
            }
        }

        public void SetVoxels(IEnumerable<VoxelCoordinate> coordinates)
        {
            if (coordinates == null)
            {
                throw new ArgumentNullException(nameof(coordinates));
            }

            if (m_Voxels == null)
            {
                m_Voxels = new List<SerializedVoxel>();
            }

            m_Voxels.Clear();
            foreach (VoxelCoordinate coordinate in coordinates)
            {
                m_Voxels.Add(new SerializedVoxel(coordinate));
            }
        }

        [Serializable]
        private struct SerializedVoxel
        {
            [SerializeField]
            private int m_X;

            [SerializeField]
            private int m_Y;

            [SerializeField]
            private int m_Z;

            public SerializedVoxel(VoxelCoordinate coordinate)
            {
                m_X = coordinate.X;
                m_Y = coordinate.Y;
                m_Z = coordinate.Z;
            }

            public VoxelCoordinate ToCoordinate()
            {
                return new VoxelCoordinate(m_X, m_Y, m_Z);
            }
        }
    }
}
