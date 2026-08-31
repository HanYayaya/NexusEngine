using System.Collections.Generic;

namespace VoxelWorld.Runtime
{
    public sealed class DynamicVoxelChunk
    {
        private readonly Dictionary<int, List<DynamicVoxelEntry>> m_Buckets;

        public VoxelChunkCoordinate Coordinate { get; }
        public int BucketCount => m_Buckets.Count;

        internal DynamicVoxelChunk(VoxelChunkCoordinate coordinate)
        {
            Coordinate = coordinate;
            m_Buckets = new Dictionary<int, List<DynamicVoxelEntry>>();
        }

        internal DynamicVoxelEntry Add(VoxelCoordinate coordinate, int localIndex)
        {
            if (!m_Buckets.TryGetValue(localIndex, out List<DynamicVoxelEntry> entries))
            {
                entries = new List<DynamicVoxelEntry>();
                m_Buckets.Add(localIndex, entries);
            }

            DynamicVoxelEntry entry = new DynamicVoxelEntry(coordinate, this, localIndex);
            entries.Add(entry);
            return entry;
        }

        internal void Remove(DynamicVoxelEntry entry)
        {
            if (!m_Buckets.TryGetValue(entry.LocalIndex, out List<DynamicVoxelEntry> entries))
            {
                return;
            }

            entries.Remove(entry);
            if (entries.Count == 0)
            {
                m_Buckets.Remove(entry.LocalIndex);
            }
        }

        public bool IsSolid(int localIndex)
        {
            return m_Buckets.ContainsKey(localIndex);
        }

        internal IEnumerable<VoxelCoordinate> GetCoordinates()
        {
            foreach (List<DynamicVoxelEntry> entries in m_Buckets.Values)
            {
                if (entries.Count > 0)
                {
                    yield return entries[0].Coordinate;
                }
            }
        }
    }
}
