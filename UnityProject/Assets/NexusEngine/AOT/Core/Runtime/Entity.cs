using System;
using System.Collections.Generic;
using NexusEngine.Pooling;

namespace NexusEngine.Core
{
    public abstract class Entity : PoolObject, IDisposable
    {
        private Dictionary<long, Entity> m_Children;
        private Dictionary<Type, Entity> m_Components;
        private EventGroup m_Events;
        private bool m_IsComponent;

        protected EventGroup Events => m_Events ??= new EventGroup();
        public Entity Parent { get; private set; }
        public Scene Scene { get; private set; }
        public Scene Root { get; private set; }

        public IReadOnlyCollection<Entity> Children => m_Children == null ? Array.Empty<Entity>() : m_Children.Values;
        public IReadOnlyCollection<Entity> Components => m_Components == null ? Array.Empty<Entity>() : m_Components.Values;
        public int ChildrenCount() => m_Children?.Count ?? 0;
        public int ComponentsCount() => m_Components?.Count ?? 0;
        public T GetParent<T>() where T : Entity => Parent as T;

#if UNITY_EDITOR
        public UnityEngine.GameObject ViewGO { get; private set; }
        protected virtual string ViewName => GetType().FullName;
#endif

        internal void AttachRoot()
        {
            Root = Scene = (Scene)this;
            Register();
        }

        private void Register()
        {
            if (this is IUpdate) World.Instance.RegisterUpdate(this);
#if UNITY_EDITOR
            ViewGO = new UnityEngine.GameObject(ViewName);
            ViewGO.AddComponent<ComponentView>().Component = this;
            
            if (Parent == null)
            {
                UnityEngine.Object.DontDestroyOnLoad(ViewGO);
            }
            else
            {
                ViewGO.transform.SetParent(Parent.ViewGO.transform, false);
            }
#endif
        }

        public T GetChild<T>(long instanceId) where T : Entity
        {
            return m_Children != null && m_Children.TryGetValue(instanceId, out var child) ? child as T : null;
        }

        public void RemoveChild(long instanceId) => GetChild<Entity>(instanceId)?.Dispose();

        public void RemoveChild(Entity child)
        {
            if (child != null && child.Parent == this && !child.m_IsComponent) child.Dispose();
        }

        public T GetComponent<T>() where T : Entity => (T)GetComponent(typeof(T));

        public Entity GetComponent(Type type)
        {
            return m_Components != null && m_Components.TryGetValue(type, out var component) ? component : null;
        }

        public void RemoveComponent<T>() where T : Entity => RemoveComponent(typeof(T));
        public void RemoveComponent(Type type) => GetComponent(type)?.Dispose();

        private void CheckAttach(Type type, bool component)
        {
            if (IsDisposed) throw new ObjectDisposedException(GetType().Name);
            if (!component) return;
            if (type == typeof(Scene)) throw new InvalidOperationException("Scene must be a child or root.");
            if (GetComponent(type) != null) throw new InvalidOperationException($"Duplicate component: {type.FullName}");
        }

        private void Attach(Entity value, bool component)
        {
            value.Parent = this;
            value.Root = Root;
            value.Scene = value as Scene ?? Scene;
            value.m_IsComponent = component;
            if (component) (m_Components ??= new()).Add(value.GetType(), value);
            else (m_Children ??= new()).Add(value.InstanceId, value);
            value.Register();
        }

        private T Create<T>(bool component) where T : Entity, new()
        {
            CheckAttach(typeof(T), component);
            var value = ObjectPool.Instance.Fetch<T>();
            Attach(value, component);
            return value;
        }

        public Entity AddComponent(Type type)
        {
            if (!typeof(Entity).IsAssignableFrom(type) || !typeof(IAwake).IsAssignableFrom(type))
                throw new ArgumentException("Expected an Entity implementing IAwake.", nameof(type));
            CheckAttach(type, true);
            var value = (Entity)ObjectPool.Instance.Fetch(type);
            Attach(value, true);
            ((IAwake)value).Awake();
            return value;
        }

        public T AddComponent<T>() where T : Entity, IAwake, new()
        {
            var value = Create<T>(true);
            value.Awake();
            return value;
        }

        public T AddComponent<T, A>(A a) where T : Entity, IAwake<A>, new()
        {
            var value = Create<T>(true);
            value.Awake(a);
            return value;
        }

        public T AddComponent<T, A, B>(A a, B b) where T : Entity, IAwake<A, B>, new()
        {
            var value = Create<T>(true);
            value.Awake(a, b);
            return value;
        }

        public T AddComponent<T, A, B, C>(A a, B b, C c) where T : Entity, IAwake<A, B, C>, new()
        {
            var value = Create<T>(true);
            value.Awake(a, b, c);
            return value;
        }

        public T AddComponent<T, A, B, C, D>(A a, B b, C c, D d) where T : Entity, IAwake<A, B, C, D>, new()
        {
            var value = Create<T>(true);
            value.Awake(a, b, c, d);
            return value;
        }

        public T AddChild<T>() where T : Entity, IAwake, new()
        {
            var value = Create<T>(false);
            value.Awake();
            return value;
        }

        public T AddChild<T, A>(A a) where T : Entity, IAwake<A>, new()
        {
            var value = Create<T>(false);
            value.Awake(a);
            return value;
        }

        public T AddChild<T, A, B>(A a, B b) where T : Entity, IAwake<A, B>, new()
        {
            var value = Create<T>(false);
            value.Awake(a, b);
            return value;
        }

        public T AddChild<T, A, B, C>(A a, B b, C c) where T : Entity, IAwake<A, B, C>, new()
        {
            var value = Create<T>(false);
            value.Awake(a, b, c);
            return value;
        }

        public T AddChild<T, A, B, C, D>(A a, B b, C c, D d) where T : Entity, IAwake<A, B, C, D>, new()
        {
            var value = Create<T>(false);
            value.Awake(a, b, c, d);
            return value;
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            if (Parent == null) World.Instance.RemoveScene((Scene)this);
            else if (!Parent.IsDisposed)
            {
                if (m_IsComponent) Parent.m_Components.Remove(GetType());
                else Parent.m_Children.Remove(InstanceId);
            }
            Recycle();
        }

        protected sealed override void OnRecycle()
        {
            m_Events?.Clear();
            
            if (m_Children != null)
            {
                foreach (var child in m_Children.Values)
                {
                    if (child.Parent == this) child.Dispose();
                }
                m_Children.Clear();
            }
            
            if (m_Components != null)
            {
                foreach (var component in m_Components.Values)
                {
                    if (component.Parent == this) component.Dispose();
                }
                m_Components.Clear();
            }
            
            if (this is IDestroy destroy) destroy.OnDestroy();
            
#if UNITY_EDITOR
            if (ViewGO != null)
            {
                ViewGO.GetComponent<ComponentView>().Component = null;
                UnityEngine.Object.Destroy(ViewGO);
            }
            ViewGO = null;
#endif
            Parent = null;
            Root = null;
            Scene = null;
            m_IsComponent = false;
        }
    }
}
