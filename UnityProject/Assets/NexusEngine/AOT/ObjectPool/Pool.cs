using System;
using System.Reflection;

namespace NexusEngine.ObjectPool
{
    internal sealed class Pool
    {
        private readonly BaseObjectPool m_Owner;
        private readonly PoolObject[] m_Items;
        private int m_Head;
        private int m_Count;

        public int Count => m_Count;

        private double RetainSeconds { get; }

        public Pool(Type type, BaseObjectPool owner)
        {
            m_Owner = owner;

            var settings = type.GetCustomAttribute<PoolSettingsAttribute>(false) ?? new PoolSettingsAttribute();

            m_Items = new PoolObject[settings.Capacity];
            RetainSeconds = settings.RetainSeconds;
        }

        public T Get<T>() where T : PoolObject
        {
            T value;
            if (m_Count == 0)
            {
                value = Activator.CreateInstance<T>();
            }
            else
            {
                m_Count--;
                var index = (m_Head + m_Count) % m_Items.Length;
                value = (T)m_Items[index];
                m_Items[index] = null;
            }

            value.BindPool(this);
            return value;
        }

        public void Return(PoolObject value)
        {
            if (m_Owner.IsDisposed || m_Count == m_Items.Length)
            {
                value.InternalPoolDestroy();
                return;
            }

            value.ReturnTimeSeconds = m_Owner.CurrentSeconds;
            m_Items[(m_Head + m_Count) % m_Items.Length] = value;
            m_Count++;
            m_Owner.ResetClearTime();
        }

        public void Update(double currentSeconds)
        {
            while (m_Count > 0)
            {
                if (currentSeconds - m_Items[m_Head].ReturnTimeSeconds < RetainSeconds) break;

                RemoveFirst().InternalPoolDestroy();
            }
        }

        private PoolObject RemoveFirst()
        {
            var value = m_Items[m_Head];
            m_Items[m_Head] = null;
            m_Head = (m_Head + 1) % m_Items.Length;
            m_Count--;
            return value;
        }

        public void Clear()
        {
            while (m_Count > 0)
            {
                RemoveFirst().InternalPoolDestroy();
            }
        }
    }
}
