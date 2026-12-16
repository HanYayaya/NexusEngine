using System;
using System.Collections.Generic;
using System.Reflection;
using NexusEngine.Core;

namespace NexusEngine.Pooling
{
    public sealed class ObjectPool : Singleton<ObjectPool>, IUpdate, IDestroy
    {
        private static long s_NextId;
        private readonly Dictionary<Type, Pool> m_Pools = new();
        private readonly List<Pool> m_ExpirePools = new();
        private double m_RealTime;
        private double m_NextCheck = 1;

        private Pool GetPool(Type type)
        {
            if (m_Pools.TryGetValue(type, out var pool)) return pool;
            var setting = type.GetCustomAttribute<PoolSettingAttribute>(false);
            if (setting != null && setting.Capacity > 0)
            {
                pool = new Pool(setting);
                if (setting.ExpireTime > 0) m_ExpirePools.Add(pool);
            }
            m_Pools.Add(type, pool);
            return pool;
        }

        internal T Fetch<T>() where T : PoolObject, new()
        {
            var value = (T)GetPool(typeof(T))?.Fetch() ?? new T();
            value.InstanceId = ++s_NextId;
            return value;
        }

        internal PoolObject Fetch(Type type)
        {
            var value = GetPool(type)?.Fetch() ?? (PoolObject)Activator.CreateInstance(type);
            value.InstanceId = ++s_NextId;
            return value;
        }

        internal void Return(PoolObject value)
        {
            if (!m_Pools.TryGetValue(value.GetType(), out var pool) || pool == null || !pool.Return(value, m_RealTime))
            {
                value.OnRelease();
            }
        }

        void IUpdate.Update(float elapseSeconds, float realElapseSeconds)
        {
            m_RealTime += realElapseSeconds;
            if (m_RealTime < m_NextCheck) return;
            
            m_NextCheck = m_RealTime + 1;
            for (int i = 0; i < m_ExpirePools.Count; ++i)
            {
                m_ExpirePools[i].ReleaseExpired(m_RealTime);
            }
        }

        public void Clear()
        {
            foreach (var pool in m_Pools.Values)
            {
                pool?.Clear();
            }
        }

        void IDestroy.OnDestroy()
        {
            Clear();
            m_Pools.Clear();
            m_ExpirePools.Clear();
        }
    }
}
