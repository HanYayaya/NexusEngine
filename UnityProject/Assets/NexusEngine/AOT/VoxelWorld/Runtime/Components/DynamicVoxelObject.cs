using System.Collections.Generic;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Voxel World/Dynamic Voxel Object")]
    public sealed class DynamicVoxelObject : MonoBehaviour
    {
        [SerializeField]
        private DynamicVoxelAsset m_Asset;

        [SerializeField]
        private bool m_ShowBakedInSceneView;

        [System.NonSerialized]
        private DynamicVoxelHandle m_Handle;

        [System.NonSerialized]
        private VoxelWorld m_BoundWorld;

        public DynamicVoxelAsset Asset => m_Asset;
        public int BakedVoxelCount => m_Asset == null ? 0 : m_Asset.VoxelCount;
        public VoxelWorldSettings Settings => m_Asset == null ? null : m_Asset.Settings;
        public bool ShowBakedInSceneView => m_ShowBakedInSceneView;

        private bool IsRegistered => m_Handle != null && !m_Handle.IsReleased;

        private void OnValidate()
        {
            Release();
        }

        private void OnEnable()
        {
            // Re-enable an object that has already been explicitly bound.
            Activate();
        }

        private void OnDisable()
        {
            Release();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void SetAsset(DynamicVoxelAsset asset)
        {
            if (m_Asset == asset)
            {
                return;
            }

            Release();
            m_Asset = asset;
            if (m_BoundWorld != null)
            {
                Bind(m_BoundWorld);
            }
        }

        public IEnumerable<VoxelCoordinate> GetBakedVoxels()
        {
            return m_Asset == null
                ? System.Array.Empty<VoxelCoordinate>()
                : m_Asset.GetVoxels();
        }

        public void SetBakedVoxels(IEnumerable<VoxelCoordinate> coordinates)
        {
            if (m_Asset == null)
            {
                throw new System.InvalidOperationException("DynamicVoxelObject does not reference a DynamicVoxelAsset.");
            }

            m_Asset.SetVoxels(coordinates);
        }

        public void Bind(VoxelWorld world)
        {
            // Binding is the only entry point that associates this object with
            // a world. OnEnable only restores an existing binding.
            if (world == null)
            {
                throw new System.ArgumentNullException(nameof(world));
            }

            if (m_BoundWorld != world)
            {
                Release();
                m_BoundWorld = world;
            }

            Activate();
        }

        public void Unbind()
        {
            Release();
            m_BoundWorld = null;
        }

        public void Release()
        {
            if (m_Handle == null)
            {
                return;
            }

            m_Handle.Release();
            m_Handle = null;
        }

        private void Activate()
        {
            if (!isActiveAndEnabled
                || IsRegistered
                || m_BoundWorld == null
                || m_Asset == null
                || m_Asset.VoxelCount == 0)
            {
                return;
            }

            m_Handle = m_BoundWorld.DynamicLayer.AddObject(
                m_Asset.Settings,
                m_Asset.GetVoxels(),
                transform);
        }
    }
}
