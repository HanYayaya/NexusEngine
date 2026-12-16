namespace NexusEngine.Pooling
{
    internal sealed class Pool
    {
        private struct PoolEntry
        {
            public PoolObject Value;
            public double RecycleTime;
        }

        private readonly PoolEntry[] m_Entries;
        private readonly double m_ExpireTime;
        private int m_Head;
        private int m_Count;

        internal Pool(PoolSettingAttribute setting)
        {
            m_Entries = new PoolEntry[setting.Capacity];
            m_ExpireTime = setting.ExpireTime;
        }

        internal PoolObject Fetch()
        {
            if (m_Count == 0) return null;
            int index = (m_Head + --m_Count) % m_Entries.Length;
            var value = m_Entries[index].Value;
            m_Entries[index] = default;
            return value;
        }

        internal bool Return(PoolObject value, double now)
        {
            if (m_Count == m_Entries.Length) return false;
            int index = (m_Head + m_Count) % m_Entries.Length;
            m_Entries[index] = new PoolEntry { Value = value, RecycleTime = now };
            ++m_Count;
            return true;
        }

        internal void ReleaseExpired(double now)
        {
            while (m_Count > 0 && now - m_Entries[m_Head].RecycleTime >= m_ExpireTime)
            {
                ReleaseFirst();
            }
        }

        internal void Clear()
        {
            while (m_Count > 0) ReleaseFirst();
            m_Head = 0;
        }

        private void ReleaseFirst()
        {
            var value = m_Entries[m_Head].Value;
            m_Entries[m_Head] = default;
            m_Head = (m_Head + 1) % m_Entries.Length;
            --m_Count;
            value.OnRelease();
        }
    }
}
