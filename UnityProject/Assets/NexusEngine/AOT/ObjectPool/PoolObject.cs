using System;

namespace NexusEngine.ObjectPool
{
    public abstract class PoolObject : IDisposable
    {
        internal Pool OwnerPool { get; set; }

        internal double ReturnTimeSeconds { get; set; }

        public void Dispose()
        {
            var pool = OwnerPool;
            if (pool == null) return;

            OwnerPool = null;
            OnPoolReturn();
            pool.Return(this);
        }

        internal void InternalPoolDestroy()
        {
            OwnerPool = null;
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
