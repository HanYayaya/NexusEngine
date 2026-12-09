using System.Collections.Generic;

namespace VoxelWorld.Runtime
{
    public sealed class DynamicVoxelHandle
    {
        private readonly DynamicVoxelLayer m_Layer;
        private readonly List<DynamicVoxelEntry> m_Entries;
        private readonly DynamicVoxelObjectEntry m_ObjectEntry;
        private bool m_IsReleased;

        internal DynamicVoxelHandle(DynamicVoxelLayer layer, List<DynamicVoxelEntry> entries)
        {
            m_Layer = layer;
            m_Entries = entries;
        }

        internal DynamicVoxelHandle(DynamicVoxelLayer layer, DynamicVoxelObjectEntry objectEntry)
        {
            m_Layer = layer;
            m_ObjectEntry = objectEntry;
        }

        public bool IsReleased => m_IsReleased;

        public void Release()
        {
            if (m_IsReleased)
            {
                return;
            }

            m_IsReleased = true;
            if (m_Entries != null)
            {
                m_Layer.Release(m_Entries);
            }

            if (m_ObjectEntry != null)
            {
                m_Layer.Release(m_ObjectEntry);
            }
        }
    }
}
