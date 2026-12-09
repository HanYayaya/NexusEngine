using System;
using System.Collections.Generic;
using System.Threading;

namespace NexusEngine.World
{
    [Flags]
    public enum EntityStatus : byte
    {
        None = 0,
        IsFromPool = 1,
        IsRegister = 1 << 1,
        IsComponent = 1 << 2,
    }

    public class Entity : IDisposable, IPool
    {
        private static long s_Id;
        private static long s_InstanceId;

#if UNITY_EDITOR
        [UnityEngine.HideInInspector]
        public UnityEngine.GameObject ViewGO;
#endif

        private EntityStatus m_Status = EntityStatus.None;
        private Entity m_Parent;
        private IScene m_IScene;
        private Scene m_Root;
        private SortedDictionary<long, Entity> m_Children;
        private SortedDictionary<long, Entity> m_Components;

        public long InstanceId { get; protected set; }

        public bool IsFromPool
        {
            get => (m_Status & EntityStatus.IsFromPool) == EntityStatus.IsFromPool;
            set
            {
                if (value)
                {
                    m_Status |= EntityStatus.IsFromPool;
                }
                else
                {
                    m_Status &= ~EntityStatus.IsFromPool;
                }
            }
        }

        protected bool IsRegister
        {
            get => (m_Status & EntityStatus.IsRegister) == EntityStatus.IsRegister;
            set
            {
                if (IsRegister == value)
                {
                    return;
                }

                if (value)
                {
                    m_Status |= EntityStatus.IsRegister;
                }
                else
                {
                    m_Status &= ~EntityStatus.IsRegister;
                }

                if (value)
                {
                    RegisterSystem();
                }

#if UNITY_EDITOR
                if (value)
                {
                    ViewGO = new UnityEngine.GameObject(ViewName);
                    ViewGO.AddComponent<ComponentView>().Component = this;
                    if (Parent == null)
                    {
                        UnityEngine.Object.DontDestroyOnLoad(ViewGO);
                    }
                    else
                    {
                        ViewGO.transform.SetParent(Parent.ViewGO.transform);
                    }
                }
                else
                {
                    UnityEngine.Object.Destroy(ViewGO);
                }
#endif
            }
        }

        protected bool IsComponent
        {
            get => (m_Status & EntityStatus.IsComponent) == EntityStatus.IsComponent;
            set
            {
                if (value)
                {
                    m_Status |= EntityStatus.IsComponent;
                }
                else
                {
                    m_Status &= ~EntityStatus.IsComponent;
                }
            }
        }

        public bool IsDisposed => InstanceId == 0;

        public Entity Parent
        {
            get => m_Parent;
            protected set
            {
                if (value == null)
                {
                    throw new Exception($"cant set parent null: {GetType().FullName}");
                }

                if (value == this)
                {
                    throw new Exception($"cant set parent self: {GetType().FullName}");
                }

                if (value.Scene == null)
                {
                    throw new Exception($"cant set parent because parent scene is null: {GetType().FullName} {value.GetType().FullName}");
                }

                if (m_Parent != null)
                {
                    if (m_Parent == value)
                    {
                        throw new Exception($"duplicate set Parent: {GetType().FullName} parent: {m_Parent.GetType().FullName}");
                        return;
                    }

                    m_Parent.RemoveFromChildren(this);
                }

                m_Parent = value;
                IsComponent = false;
                m_Parent.AddToChildren(this);

                if (this is Scene scene)
                {
                    IScene = scene;
                }
                else
                {
                    IScene = m_Parent.IScene;
                }

#if UNITY_EDITOR
                ViewGO.GetComponent<ComponentView>().Component = this;
                ViewGO.transform.SetParent(Parent == null ? null : Parent.ViewGO.transform);
                foreach (Entity child in Children.Values)
                {
                    child.ViewGO.transform.SetParent(ViewGO.transform);
                }

                foreach (Entity component in Components.Values)
                {
                    component.ViewGO.transform.SetParent(ViewGO.transform);
                }
#endif
            }
        }

        private Entity ComponentParent
        {
            set
            {
                if (value == null)
                {
                    throw new Exception($"cant set parent null: {GetType().FullName}");
                }

                if (value == this)
                {
                    throw new Exception($"cant set parent self: {GetType().FullName}");
                }

                if (value.Scene == null)
                {
                    throw new Exception($"cant set parent because parent scene is null: {GetType().FullName} {value.GetType().FullName}");
                }

                if (m_Parent != null)
                {
                    if (m_Parent == value)
                    {
                        throw new Exception($"duplicate set Parent: {GetType().FullName} parent: {m_Parent.GetType().FullName}");
                        return;
                    }

                    m_Parent.RemoveFromComponents(this);
                }

                m_Parent = value;
                IsComponent = true;
                m_Parent.AddToComponents(this);

                if (this is Scene scene)
                {
                    IScene = scene;
                }
                else
                {
                    IScene = m_Parent.IScene;
                }
            }
        }

        public T GetParent<T>() where T : Entity
        {
            return Parent as T;
        }

        public long Id { get; protected set; }

        public Scene Scene => (Scene)m_IScene;

        public IScene IScene
        {
            get => m_IScene;
            protected set
            {
                if (value == null)
                {
                    throw new Exception($"scene cant set null: {GetType().FullName}");
                }

                if (m_IScene == value)
                {
                    return;
                }

                IScene previousScene = m_IScene;
                m_IScene = value;
                m_Root = Parent == null ? (Scene)this : Parent.Root;

                if (previousScene == null)
                {
                    if (InstanceId == 0)
                    {
                        InstanceId = GenerateInstanceId();
                    }

                    IsRegister = true;
                }

                if (m_Children != null)
                {
                    foreach (Entity entity in m_Children.Values)
                    {
                        entity.IScene = m_IScene;
                    }
                }

                if (m_Components != null)
                {
                    foreach (Entity component in m_Components.Values)
                    {
                        component.IScene = m_IScene;
                    }
                }
            }
        }

        public Scene Root => m_Root;

#if UNITY_EDITOR
        protected virtual string ViewName => GetType().FullName;
#endif

        public SortedDictionary<long, Entity> Children
        {
            get
            {
                return m_Children ??= EntityPool.Instance.Fetch<SortedDictionary<long, Entity>>();
            }
        }

        public SortedDictionary<long, Entity> Components
        {
            get
            {
                return m_Components ??= EntityPool.Instance.Fetch<SortedDictionary<long, Entity>>();
            }
        }

        public int ComponentsCount()
        {
            if (m_Components == null)
            {
                return 0;
            }

            return m_Components.Count;
        }

        public int ChildrenCount()
        {
            if (m_Children == null)
            {
                return 0;
            }

            return m_Children.Count;
        }

        public virtual void Dispose()
        {
            if (IsDisposed)
            {
                return;
            }

            IsRegister = false;
            InstanceId = 0;

            EntityPool entityPool = EntityPool.Instance;
            if (m_Children != null)
            {
                foreach (Entity child in m_Children.Values)
                {
                    child.Dispose();
                }

                m_Children.Clear();
                entityPool.Recycle(m_Children);
                m_Children = null;
            }

            if (m_Components != null)
            {
                foreach (Entity component in m_Components.Values)
                {
                    component.Dispose();
                }

                m_Components.Clear();
                entityPool.Recycle(m_Components);
                m_Components = null;
            }

            if (this is IDestroy destroy)
            {
                destroy.OnDestroy();
            }

            m_IScene = null;
            m_Root = null;

            if (m_Parent != null && !m_Parent.IsDisposed)
            {
                if (IsComponent)
                {
                    m_Parent.RemoveComponent(this);
                }
                else
                {
                    m_Parent.RemoveFromChildren(this);
                }
            }

            m_Parent = null;

            bool isFromPool = IsFromPool;
            m_Status = EntityStatus.None;
            IsFromPool = isFromPool;

            entityPool.Recycle(this);
        }

        public T GetChild<T>(long id) where T : Entity
        {
            if (m_Children == null)
            {
                return null;
            }

            m_Children.TryGetValue(id, out Entity child);
            return child as T;
        }

        public void RemoveChild(long id)
        {
            if (m_Children == null)
            {
                return;
            }

            if (!m_Children.TryGetValue(id, out Entity child))
            {
                return;
            }

            m_Children.Remove(id);
            child.Dispose();
        }

        public void RemoveComponent<T>() where T : Entity
        {
            if (IsDisposed)
            {
                return;
            }

            if (m_Components == null)
            {
                return;
            }

            Type type = typeof(T);
            if (!m_Components.TryGetValue(GetLongHashCode(type), out Entity component))
            {
                return;
            }

            RemoveFromComponents(component);
            component.Dispose();
        }

        public void RemoveComponent(Type type)
        {
            if (IsDisposed)
            {
                return;
            }

            if (!m_Components.TryGetValue(GetLongHashCode(type), out Entity component))
            {
                return;
            }

            RemoveFromComponents(component);
            component.Dispose();
        }

        public T GetComponent<T>() where T : Entity
        {
            if (m_Components == null)
            {
                return null;
            }

            if (!m_Components.TryGetValue(GetLongHashCode(typeof(T)), out Entity component))
            {
                return default;
            }

            return (T)component;
        }

        public Entity GetComponent(Type type)
        {
            if (m_Components == null)
            {
                return null;
            }

            if (!m_Components.TryGetValue(GetLongHashCode(type), out Entity component))
            {
                return null;
            }

            return component;
        }

        public Entity AddComponent(Entity component)
        {
            Type type = component.GetType();
            if (m_Components != null && m_Components.ContainsKey(GetLongHashCode(type)))
            {
                throw new Exception($"entity already has component: {type.FullName}");
            }

            component.ComponentParent = this;
            return component;
        }

        public Entity AddComponent(Type type, bool isFromPool = false)
        {
            if (m_Components != null && m_Components.ContainsKey(GetLongHashCode(type)))
            {
                throw new Exception($"entity already has component: {type.FullName}");
            }

            Entity component = Create(type, isFromPool);
            component.Id = Id;
            component.ComponentParent = this;
            ((IAwake)component).Awake();
            return component;
        }

        public T AddComponentWithId<T>(long id, bool isFromPool = false) where T : Entity, IAwake, new()
        {
            Type type = typeof(T);
            if (m_Components != null && m_Components.ContainsKey(GetLongHashCode(type)))
            {
                throw new Exception($"entity already has component: {type.FullName}");
            }

            Entity component = Create(type, isFromPool);
            component.Id = id;
            component.ComponentParent = this;
            ((IAwake)component).Awake();
            return component as T;
        }

        public T AddComponentWithId<T, P1>(long id, P1 p1, bool isFromPool = false) where T : Entity, IAwake<P1>, new()
        {
            Type type = typeof(T);
            if (m_Components != null && m_Components.ContainsKey(GetLongHashCode(type)))
            {
                throw new Exception($"entity already has component: {type.FullName}");
            }

            Entity component = Create(type, isFromPool);
            component.Id = id;
            component.ComponentParent = this;
            ((IAwake<P1>)component).Awake(p1);
            return component as T;
        }

        public T AddComponentWithId<T, P1, P2>(long id, P1 p1, P2 p2, bool isFromPool = false) where T : Entity, IAwake<P1, P2>, new()
        {
            Type type = typeof(T);
            if (m_Components != null && m_Components.ContainsKey(GetLongHashCode(type)))
            {
                throw new Exception($"entity already has component: {type.FullName}");
            }

            Entity component = Create(type, isFromPool);
            component.Id = id;
            component.ComponentParent = this;
            ((IAwake<P1, P2>)component).Awake(p1, p2);
            return component as T;
        }

        public T AddComponentWithId<T, P1, P2, P3>(long id, P1 p1, P2 p2, P3 p3, bool isFromPool = false) where T : Entity, IAwake<P1, P2, P3>, new()
        {
            Type type = typeof(T);
            if (m_Components != null && m_Components.ContainsKey(GetLongHashCode(type)))
            {
                throw new Exception($"entity already has component: {type.FullName}");
            }

            Entity component = Create(type, isFromPool);
            component.Id = id;
            component.ComponentParent = this;
            ((IAwake<P1, P2, P3>)component).Awake(p1, p2, p3);
            return component as T;
        }

        public T AddComponent<T>(bool isFromPool = false) where T : Entity, IAwake, new()
        {
            return AddComponentWithId<T>(Id, isFromPool);
        }

        public T AddComponent<T, P1>(P1 p1, bool isFromPool = false) where T : Entity, IAwake<P1>, new()
        {
            return AddComponentWithId<T, P1>(Id, p1, isFromPool);
        }

        public T AddComponent<T, P1, P2>(P1 p1, P2 p2, bool isFromPool = false) where T : Entity, IAwake<P1, P2>, new()
        {
            return AddComponentWithId<T, P1, P2>(Id, p1, p2, isFromPool);
        }

        public T AddComponent<T, P1, P2, P3>(P1 p1, P2 p2, P3 p3, bool isFromPool = false) where T : Entity, IAwake<P1, P2, P3>, new()
        {
            return AddComponentWithId<T, P1, P2, P3>(Id, p1, p2, p3, isFromPool);
        }

        public Entity AddChild(Entity entity)
        {
            entity.Parent = this;
            return entity;
        }

        public T AddChild<T>(bool isFromPool = false) where T : Entity, IAwake
        {
            Type type = typeof(T);
            T entity = (T)Create(type, isFromPool);
            entity.Id = GenerateId();
            entity.Parent = this;
            entity.Awake();
            return entity;
        }

        public T AddChild<T, A>(A a, bool isFromPool = false) where T : Entity, IAwake<A>
        {
            Type type = typeof(T);
            T entity = (T)Create(type, isFromPool);
            entity.Id = GenerateId();
            entity.Parent = this;
            entity.Awake(a);
            return entity;
        }

        public T AddChild<T, A, B>(A a, B b, bool isFromPool = false) where T : Entity, IAwake<A, B>
        {
            Type type = typeof(T);
            T entity = (T)Create(type, isFromPool);
            entity.Id = GenerateId();
            entity.Parent = this;
            entity.Awake(a, b);
            return entity;
        }

        public T AddChild<T, A, B, C>(A a, B b, C c, bool isFromPool = false) where T : Entity, IAwake<A, B, C>
        {
            Type type = typeof(T);
            T entity = (T)Create(type, isFromPool);
            entity.Id = GenerateId();
            entity.Parent = this;
            entity.Awake(a, b, c);
            return entity;
        }

        public T AddChildWithId<T>(long id, bool isFromPool = false) where T : Entity, IAwake
        {
            Type type = typeof(T);
            T entity = (T)Create(type, isFromPool);
            entity.Id = id;
            entity.Parent = this;
            entity.Awake();
            return entity;
        }

        public T AddChildWithId<T, A>(long id, A a, bool isFromPool = false) where T : Entity, IAwake<A>
        {
            Type type = typeof(T);
            T entity = (T)Create(type, isFromPool);
            entity.Id = id;
            entity.Parent = this;
            entity.Awake(a);
            return entity;
        }

        public T AddChildWithId<T, A, B>(long id, A a, B b, bool isFromPool = false) where T : Entity, IAwake<A, B>
        {
            Type type = typeof(T);
            T entity = (T)Create(type, isFromPool);
            entity.Id = id;
            entity.Parent = this;
            entity.Awake(a, b);
            return entity;
        }

        public T AddChildWithId<T, A, B, C>(long id, A a, B b, C c, bool isFromPool = false) where T : Entity, IAwake<A, B, C>
        {
            Type type = typeof(T);
            T entity = (T)Create(type, isFromPool);
            entity.Id = id;
            entity.Parent = this;
            entity.Awake(a, b, c);
            return entity;
        }

        protected virtual long GetLongHashCode(Type type)
        {
            return type.TypeHandle.Value.ToInt64();
        }

        internal static T CreateEntity<T>(bool isFromPool = false) where T : Entity
        {
            T entity = (T)Create(typeof(T), isFromPool);
            entity.Id = GenerateId();
            entity.InstanceId = GenerateInstanceId();
            return entity;
        }

        private static long GenerateId()
        {
            return Interlocked.Increment(ref s_Id);
        }

        private static long GenerateInstanceId()
        {
            return Interlocked.Increment(ref s_InstanceId);
        }

        private static Entity Create(Type type, bool isFromPool)
        {
            Entity entity = (Entity)EntityPool.Instance.Fetch(type, isFromPool);
            entity.IsFromPool = isFromPool;
            entity.Id = 0;
            return entity;
        }

        private void RegisterSystem()
        {
            Root.RegisterSystem(this);
        }

        private void AddToChildren(Entity entity)
        {
            Children.Add(entity.Id, entity);
        }

        private void RemoveFromChildren(Entity entity)
        {
            if (m_Children == null)
            {
                return;
            }

            m_Children.Remove(entity.Id);
            if (m_Children.Count == 0)
            {
                EntityPool.Instance.Recycle(m_Children);
                m_Children = null;
            }
        }

        private void AddToComponents(Entity component)
        {
            Components.Add(GetLongHashCode(component.GetType()), component);
        }

        private void RemoveFromComponents(Entity component)
        {
            if (m_Components == null)
            {
                return;
            }

            m_Components.Remove(GetLongHashCode(component.GetType()));
            if (m_Components.Count == 0)
            {
                EntityPool.Instance.Recycle(m_Components);
                m_Components = null;
            }
        }

        private void RemoveComponent(Entity component)
        {
            if (IsDisposed)
            {
                return;
            }

            if (m_Components == null)
            {
                return;
            }

            if (!m_Components.TryGetValue(GetLongHashCode(component.GetType()), out Entity current))
            {
                return;
            }

            if (current.InstanceId != component.InstanceId)
            {
                return;
            }

            RemoveFromComponents(current);
            current.Dispose();
        }
    }
}
