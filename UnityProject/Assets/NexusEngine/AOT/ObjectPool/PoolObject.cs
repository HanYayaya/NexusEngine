using System;
using System.Threading;

namespace NexusEngine.ObjectPool
{
    public abstract class PoolObject : IDisposable
    {
        private static long s_InstanceId;

        public long InstanceId { get; private set; }

        internal Pool OwnerPool { get; set; }

        internal double ReturnTimeSeconds { get; set; }

        internal void BindPool(Pool pool)
        {
            OwnerPool = pool;
            InstanceId = Interlocked.Increment(ref s_InstanceId);
        }

        public void Dispose()
        {
            var pool = OwnerPool;
            if (pool == null) return;

            OwnerPool = null;
            InstanceId = 0;
            OnPoolReturn();
            pool.Return(this);
        }

        internal void InternalPoolDestroy()
        {
            OwnerPool = null;
            InstanceId = 0;
            ReturnTimeSeconds = 0d;
            
            OnPoolDestroy();
        }

        protected virtual void OnPoolReturn()
        {
        }

        protected virtual void OnPoolDestroy()
        {
        }
    }
}
