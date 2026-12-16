namespace NexusEngine.Pooling
{
    public abstract class PoolObject
    {
        public long InstanceId { get; internal set; }
        public bool IsDisposed => InstanceId == 0;

        private protected void Recycle(bool cache = true)
        {
            if (IsDisposed) return;
            
            InstanceId = 0;
            
            OnRecycle();
            
            if (cache && ObjectPool.Instance != null)
            {
                ObjectPool.Instance.Return(this);
            }
            else
            {
                OnRelease();
            }
        }

        protected virtual void OnRecycle() { }
        protected internal virtual void OnRelease() { }
    }
}
