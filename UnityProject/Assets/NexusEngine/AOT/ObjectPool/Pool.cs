using System;
using System.Reflection;

namespace NexusEngine.ObjectPool
{
    internal sealed class Pool
    {
        private readonly Type m_Type;
        private readonly BaseObjectPool m_Owner;
        private readonly PoolObject[] m_Items;
        private int m_Head;
        private int m_Count;

        public int Count => m_Count;

        private int Capacity { get; } = 32;

        private double RetainSeconds { get; } = 60d;

        public Pool(Type type, BaseObjectPool owner)
        {
            m_Type = type;
            m_Owner = owner;

            var settings = type.GetCustomAttribute<PoolSettingsAttribute>(false);
            if (settings != null)
            {
                Capacity = settings.Capacity;
                RetainSeconds = settings.RetainSeconds;
            }

            m_Items = new PoolObject[Capacity];
        }

        public PoolObject Get()
        {
            PoolObject value;
            if (m_Count > 0)
            {
                var index = (m_Head + m_Count - 1) % m_Items.Length;
                value = m_Items[index];
                m_Items[index] = null;
                m_Count--;
            }
            else
            {
                value = (PoolObject)Activator.CreateInstance(m_Type);
            }

            value.BindPool(this);
            return value;
        }

        public void Return(PoolObject value)
        {
            if (m_Owner.IsDisposed)
            {
                value.InternalPoolDestroy();
                return;
            }

            if (m_Count == m_Items.Length)
            {
                RemoveFirst().InternalPoolDestroy();
            }

            value.ReturnTimeSeconds = m_Owner.CurrentSeconds;
            var index = (m_Head + m_Count) % m_Items.Length;
            m_Items[index] = value;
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
