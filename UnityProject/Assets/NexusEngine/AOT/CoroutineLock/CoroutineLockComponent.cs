using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NexusEngine.Core;
using NexusEngine.Pooling;

namespace NexusEngine
{
    /// <summary>主线程协程锁。同一类型和 Key 按请求顺序获得锁，不支持重入。</summary>
    public sealed class CoroutineLockComponent : Entity, IAwake, IDestroy
    {
        private struct Entry
        {
            public long OwnerId;
            public Queue<UniTaskCompletionSource<CoroutineLock>> Waiters;
        }

        private readonly Dictionary<(int Type, long Key), Entry> m_Locks = new();
        private readonly Queue<(int Type, long Key)> m_Pending = new();
        private Action m_Dispatch;
        private long m_NextOwnerId;
        private bool m_Scheduled;

        public void Awake()
        {
            ObjectRef<CoroutineLockComponent> owner = this;
            m_Dispatch = () => owner.Value?.Dispatch();
        }

        public UniTask<CoroutineLock> Wait(int lockType, long key)
        {
            if (IsDisposed) throw new ObjectDisposedException(nameof(CoroutineLockComponent));

            var id = (lockType, key);
            if (!m_Locks.TryGetValue(id, out var entry))
            {
                entry.OwnerId = ++m_NextOwnerId;
                m_Locks.Add(id, entry);
                return UniTask.FromResult(new CoroutineLock(this, id, entry.OwnerId));
            }

            if (entry.Waiters == null)
            {
                entry.Waiters = new Queue<UniTaskCompletionSource<CoroutineLock>>();
                m_Locks[id] = entry;
            }

            var waiter = new UniTaskCompletionSource<CoroutineLock>();
            entry.Waiters.Enqueue(waiter);
            return waiter.Task;
        }

        internal void Release((int Type, long Key) id, long ownerId)
        {
            // 结构体可能被复制，旧凭证不能释放下一位持有者的锁。
            if (IsDisposed || !m_Locks.TryGetValue(id, out var entry) || entry.OwnerId != ownerId) return;
            if (entry.Waiters == null || entry.Waiters.Count == 0)
            {
                m_Locks.Remove(id);
                return;
            }

            // 交接期间保留字典项，后来的请求仍需排队。
            entry.OwnerId = 0;
            m_Locks[id] = entry;
            m_Pending.Enqueue(id);
            if (m_Scheduled) return;

            m_Scheduled = true;
            UniTask.Post(m_Dispatch);
        }

        private void Dispatch()
        {
            // TrySetResult 可能同步归还锁，用队列迭代交接，避免递归调用。
            long instanceId = InstanceId;
            while (InstanceId == instanceId && m_Pending.Count > 0)
            {
                var id = m_Pending.Dequeue();
                var entry = m_Locks[id];
                var waiter = entry.Waiters.Dequeue();
                entry.OwnerId = ++m_NextOwnerId;
                m_Locks[id] = entry;
                waiter.TrySetResult(new CoroutineLock(this, id, entry.OwnerId));
            }
            if (InstanceId == instanceId) m_Scheduled = false;
        }

        public void OnDestroy()
        {
            m_Scheduled = false;
            m_Dispatch = null;
            m_Pending.Clear();
            foreach (var entry in m_Locks.Values)
            {
                if (entry.Waiters == null) continue;
                while (entry.Waiters.Count > 0)
                {
                    entry.Waiters.Dequeue().TrySetCanceled();
                }
            }
            m_Locks.Clear();
        }
    }
}
