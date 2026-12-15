using System;

namespace NexusEngine
{
    /// <summary>一次持锁的凭证。使用 using 在异步操作结束时归还。</summary>
    public readonly struct CoroutineLock : IDisposable
    {
        private readonly CoroutineLockManager m_Manager;
        private readonly (int Type, long Key) m_Key;
        private readonly long m_OwnerId;

        internal CoroutineLock(CoroutineLockManager manager, (int Type, long Key) key, long ownerId)
        {
            m_Manager = manager;
            m_Key = key;
            m_OwnerId = ownerId;
        }

        public void Dispose() => m_Manager?.Release(m_Key, m_OwnerId);
    }
}
