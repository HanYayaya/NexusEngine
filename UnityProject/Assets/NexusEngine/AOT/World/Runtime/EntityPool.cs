using System;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading;

namespace NexusEngine.World
{
    public interface IPool
    {
        bool IsFromPool { get; set; }
    }

    internal sealed class EntityPool
    {
        private static readonly EntityPool s_Instance = new EntityPool();

        private readonly ConcurrentDictionary<Type, Pool> m_ObjectPools = new ConcurrentDictionary<Type, Pool>();
        private readonly Func<Type, Pool> m_AddPoolFunc = type => new Pool(type, 1024);

        private EntityPool()
        {
        }

        internal static EntityPool Instance => s_Instance;

        public T Fetch<T>() where T : class
        {
            return Fetch(typeof(T)) as T;
        }

        public object Fetch(Type type, bool isFromPool = true)
        {
            if (!isFromPool)
            {
                return Activator.CreateInstance(type);
            }

            Pool pool = GetPool(type);
            object obj = pool.Get();
            if (obj is IPool poolObject)
            {
                poolObject.IsFromPool = true;
            }

            return obj;
        }

        public void Recycle(object obj)
        {
            if (obj is IPool poolObject)
            {
                if (!poolObject.IsFromPool)
                {
                    return;
                }

                poolObject.IsFromPool = false;
            }

            Type type = obj.GetType();
            Pool pool = GetPool(type);
            pool.Return(obj);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Pool GetPool(Type type)
        {
            return m_ObjectPools.GetOrAdd(type, m_AddPoolFunc);
        }

        private sealed class Pool
        {
            private readonly Type m_ObjectType;
            private readonly int m_MaxCapacity;
            private int m_NumItems;
            private readonly ConcurrentQueue<object> m_Items = new ConcurrentQueue<object>();
            private object m_FastItem;

            public Pool(Type objectType, int maxCapacity)
            {
                m_ObjectType = objectType;
                m_MaxCapacity = maxCapacity;
            }

            public object Get()
            {
                object item = m_FastItem;
                if (item == null || Interlocked.CompareExchange(ref m_FastItem, null, item) != item)
                {
                    if (m_Items.TryDequeue(out item))
                    {
                        Interlocked.Decrement(ref m_NumItems);
                        return item;
                    }

                    return Activator.CreateInstance(m_ObjectType);
                }

                return item;
            }

            public void Return(object obj)
            {
                if (m_FastItem != null || Interlocked.CompareExchange(ref m_FastItem, obj, null) != null)
                {
                    if (Interlocked.Increment(ref m_NumItems) <= m_MaxCapacity)
                    {
                        m_Items.Enqueue(obj);
                        return;
                    }

                    Interlocked.Decrement(ref m_NumItems);
                }
            }
        }
    }
}
