using System.Collections.Generic;
using UnityEngine;
using VoxelWorld.Runtime;
using RuntimeVoxelWorld = VoxelWorld.Runtime.VoxelWorld;

namespace VoxelWorld.Editor
{
    internal sealed class VoxelWorldBakeContext
    {
        private readonly DynamicVoxelObject m_TargetDynamicObject;
        private readonly bool m_CollectDynamic;
        private readonly VoxelWorldSettings m_Settings;
        private readonly HashSet<VoxelCoordinate> m_StaticVoxels = new HashSet<VoxelCoordinate>();
        private readonly Dictionary<DynamicVoxelObject, HashSet<VoxelCoordinate>> m_DynamicVoxels
            = new Dictionary<DynamicVoxelObject, HashSet<VoxelCoordinate>>();

        public VoxelWorldBakeContext(VoxelWorldData data)
            : this(data, null, true)
        {
        }

        public VoxelWorldBakeContext(VoxelWorldData data, DynamicVoxelObject targetDynamicObject)
            : this(data, targetDynamicObject, true)
        {
        }

        public VoxelWorldBakeContext(VoxelWorldData data, DynamicVoxelObject targetDynamicObject, bool collectDynamic)
        {
            m_TargetDynamicObject = targetDynamicObject;
            m_CollectDynamic = collectDynamic;
            if (data == null)
            {
                throw new System.ArgumentNullException(nameof(data));
            }

            m_Settings = targetDynamicObject != null
                ? targetDynamicObject.Settings
                : data.StaticAsset == null ? throw new System.InvalidOperationException("VoxelWorldData does not reference a StaticVoxelAsset.") : data.StaticAsset.Settings;
        }

        public VoxelWorldBakeContext(VoxelWorldSettings settings, DynamicVoxelObject targetDynamicObject)
        {
            if (settings == null)
            {
                throw new System.ArgumentNullException(nameof(settings));
            }

            if (targetDynamicObject == null)
            {
                throw new System.ArgumentNullException(nameof(targetDynamicObject));
            }

            m_TargetDynamicObject = targetDynamicObject;
            m_CollectDynamic = true;
            m_Settings = settings;
        }

        public DynamicVoxelObject TargetDynamicObject => m_TargetDynamicObject;
        public VoxelWorldSettings Settings => m_Settings;

        public void Add(Component source, VoxelCoordinate coordinate)
        {
            DynamicVoxelObject dynamicObject = source == null
                ? null
                : source.GetComponentInParent<DynamicVoxelObject>();
            if (m_TargetDynamicObject != null && dynamicObject != m_TargetDynamicObject)
            {
                return;
            }

            if (dynamicObject != null && !m_CollectDynamic)
            {
                return;
            }

            if (dynamicObject == null)
            {
                m_StaticVoxels.Add(coordinate);
                return;
            }

            if (!m_DynamicVoxels.TryGetValue(dynamicObject, out HashSet<VoxelCoordinate> voxels))
            {
                voxels = new HashSet<VoxelCoordinate>();
                m_DynamicVoxels.Add(dynamicObject, voxels);
            }

            voxels.Add(coordinate);
        }

        public void Apply(RuntimeVoxelWorld world)
        {
            if (world != null)
            {
                foreach (VoxelCoordinate coordinate in m_StaticVoxels)
                {
                    world.SetVoxel(coordinate, VoxelData.Solid);
                }
            }

            foreach (KeyValuePair<DynamicVoxelObject, HashSet<VoxelCoordinate>> pair in m_DynamicVoxels)
            {
                pair.Key.SetBakedVoxels(pair.Value);
            }
        }
    }
}
