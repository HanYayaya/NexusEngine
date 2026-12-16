using System;
using NexusEngine.Pooling;

namespace NexusEngine
{
    /// <summary>一次持锁的凭证。使用 using 在异步操作结束时归还。</summary>
    public readonly struct CoroutineLock : IDisposable
    {
        private readonly ObjectRef<CoroutineLockComponent> m_Owner;
        private readonly (int Type, long Key) m_Key;
        private readonly long m_OwnerId;

        internal CoroutineLock(CoroutineLockComponent owner, (int Type, long Key) key, long ownerId)
        {
            m_Owner = owner;
            m_Key = key;
            m_OwnerId = ownerId;
        }

        public void Dispose() => m_Owner.Value?.Release(m_Key, m_OwnerId);
    }
}
