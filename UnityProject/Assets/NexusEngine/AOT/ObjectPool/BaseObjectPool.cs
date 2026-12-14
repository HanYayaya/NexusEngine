using System;
using System.Collections.Generic;

namespace NexusEngine.ObjectPool
{
    public abstract class BaseObjectPool : IDisposable
    {
        private readonly Dictionary<Type, Pool> m_Pools = new Dictionary<Type, Pool>();
        private double m_IdleSeconds;
        private double m_CurrentSeconds;

        internal double CurrentSeconds => m_CurrentSeconds;

        protected internal bool IsDisposed { get; private set; }

        protected virtual double ClearSeconds => 60d;

        protected virtual bool AutoClearEnabled => false;

        public virtual void Update(double deltaSeconds)
        {
            m_CurrentSeconds += deltaSeconds;

            if (AutoClearEnabled)
            {
                m_IdleSeconds += deltaSeconds;
                if (m_IdleSeconds >= ClearSeconds)
                {
                    ClearAll();
                    return;
                }
            }

            foreach (var pool in m_Pools.Values)
            {
                pool.Update(m_CurrentSeconds);
            }
        }

        public int GetTypeCount<T>() where T : PoolObject
        {
            return m_Pools.TryGetValue(typeof(T), out var pool) ? pool.Count : 0;
        }

        public T Get<T>() where T : PoolObject
        {
            var poolType = typeof(T);
            if (!m_Pools.TryGetValue(poolType, out var pool))
            {
                pool = new Pool(poolType, this);
                m_Pools.Add(poolType, pool);
            }

            ResetClearTime();
            return pool.Get<T>();
        }

        internal void ResetClearTime()
        {
            m_IdleSeconds = 0;
        }

        public void Clear<T>() where T : PoolObject
        {
            if (m_Pools.TryGetValue(typeof(T), out var pool))
            {
                pool.Clear();
            }
        }

        public void ClearAll()
        {
            m_IdleSeconds = 0;

            foreach (var pool in m_Pools.Values)
            {
                pool.Clear();
            }
        }

        public void Dispose()
        {
            if (IsDisposed) return;

            IsDisposed = true;
            
            ClearAll();
            
            m_Pools.Clear();
        }
    }
}
