using System;
using System.Collections.Generic;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Scene data provider for a voxel world. This component references the
    /// preprocessed static asset and the dynamic voxel objects in the scene; it
    /// does not create or own a runtime <see cref="VoxelWorld"/>.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Voxel World/Voxel World Data")]
    public sealed class VoxelWorldData : MonoBehaviour
    {
        [SerializeField]
        private StaticVoxelAsset m_StaticAsset;

        [SerializeField]
        private DynamicVoxelObject[] m_DynamicObjects = Array.Empty<DynamicVoxelObject>();

        [SerializeField]
        private bool m_ShowInSceneView = true;

        [SerializeField]
        private bool m_ShowSelectedObjectsOnly;

        public StaticVoxelAsset StaticAsset => m_StaticAsset;

        public IReadOnlyList<DynamicVoxelObject> DynamicObjects =>
            m_DynamicObjects ?? Array.Empty<DynamicVoxelObject>();

        public bool ShowInSceneView => m_ShowInSceneView;

        public bool ShowSelectedObjectsOnly => m_ShowSelectedObjectsOnly;

        public void SetDynamicObjects(IEnumerable<DynamicVoxelObject> dynamicObjects)
        {
            if (dynamicObjects == null)
            {
                m_DynamicObjects = Array.Empty<DynamicVoxelObject>();
                return;
            }

            List<DynamicVoxelObject> uniqueObjects = new List<DynamicVoxelObject>();
            foreach (DynamicVoxelObject dynamicObject in dynamicObjects)
            {
                if (dynamicObject != null && !uniqueObjects.Contains(dynamicObject))
                {
                    uniqueObjects.Add(dynamicObject);
                }
            }

            m_DynamicObjects = uniqueObjects.ToArray();
        }
    }
}
