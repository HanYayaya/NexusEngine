using System;
using System.Collections.Generic;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NexusEngine.ObjectPool;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NexusEngine.UI
{
    public abstract partial class UIBase : PoolObject
    {
        private static class WidgetSettings<T> where T : UIWidget
        {
            internal static readonly WidgetAttribute Value = typeof(T).GetCustomAttribute<WidgetAttribute>(false);
        }

        private readonly List<UIBase> m_Children = new List<UIBase>();
        private UIObjectPool m_Pool;

        public GameObject GameObject { get; protected set; }

        public Transform Transform { get; protected set; }

        public RectTransform RectTransform { get; protected set; }

        public UIBase Parent { get; private set; }

        public IReadOnlyList<UIBase> Children => m_Children;

        public bool IsCreated { get; private set; }

        public bool IsOpen { get; private set; }

        public bool IsDestroyed { get; private set; }

        public abstract bool Visible { get; set; }

        internal async UniTask CreateAsync(UIObjectPool pool, string location, UIResources source)
        {
            if (IsCreated || IsDestroyed) return;

            try
            {
                GameObject = await InstantiateViewAsync(pool, location, source);
                m_Pool = pool;
                BindView(GameObject);
                IsCreated = true;
            }
            catch
            {
                InternalPoolDestroy();
                throw;
            }

            OnCreate();
        }
        
        protected virtual void BindView(GameObject gameObject)
        {
            GameObject = gameObject;
            Transform = gameObject.transform;
            RectTransform = Transform as RectTransform;
        }
        
        internal void Open(Transform parent, UIBase owner)
        {
            if (!IsCreated || IsOpen) return;

            owner?.AddChild(this);
            Transform.SetParent(parent, false);
            IsOpen = true;
            
            OnOpen();

            Refresh();
            
            Visible = true;
        }
        
        public void Refresh()
        {
            if (!IsOpen) return;

            for (int i = 0; i < m_Children.Count; i++)
            {
                m_Children[i].Refresh();
            }

            OnRefresh();
        }

        internal void Update(float deltaSeconds, float unscaledDeltaSeconds)
        {
            if (!IsOpen || !Visible) return;

            OnUpdate(deltaSeconds, unscaledDeltaSeconds);
            
            int index = 0;
            while (index < m_Children.Count)
            {
                var child = m_Children[index];
                child.Update(deltaSeconds, unscaledDeltaSeconds);
                if (index < m_Children.Count && m_Children[index] == child)
                {
                    index++;
                }
            }
        }

        internal void Close()
        {
            if (!IsOpen) return;

            IsOpen = false;
            
            OnClose();

            for (int i = m_Children.Count - 1; i >= 0; i--)
            {
                m_Children[i].Close();
            }

            Visible = false;
            Parent?.RemoveChild(this);
            Transform.SetParent(m_Pool.PoolRoot, false);

            Dispose();
        }

        internal virtual void Destroy()
        {
            if (IsDestroyed) return;

            IsDestroyed = true;
            
            if (IsCreated) OnDestroy();

            m_Assets.ReleaseAll();
            Object.Destroy(GameObject);
            IsCreated = false;
            m_Pool = null;

            GameObject = null;
            Transform = null;
            RectTransform = null;
        }

        protected async UniTask<T> AddWidgetAsync<T>(Transform parent = null) where T : UIWidget, new()
        {
            if (!IsOpen) return null;

            var settings = WidgetSettings<T>.Value;
            if (settings == null)
            {
                throw new InvalidOperationException($"Widget {typeof(T).Name} 需要通过 Widget 特性声明资源地址。");
            }

            var ownerId = InstanceId;
            parent ??= Transform;
            var widget = m_Pool.Get<T>();
            await widget.CreateAsync(m_Pool, settings.Location, settings.Source);

            if (ownerId == 0 || InstanceId != ownerId || parent == null)
            {
                widget.Visible = false;
                widget.Dispose();
                return null;
            }

            widget.Open(parent, this);
            return widget;
        }

        protected void AddChild(UIBase child)
        {
            child.Parent?.RemoveChild(child);
            child.Parent = this;
            m_Children.Add(child);
        }

        protected void RemoveChild(UIBase child)
        {
            if (m_Children.Remove(child))
            {
                child.Parent = null;
            }
        }

        protected sealed override void OnPoolDestroy()
        {
            Destroy();
        }

        protected virtual void OnCreate()
        {
            
        }
        
        protected virtual void OnOpen()
        {
            
        }
        
        protected virtual void OnRefresh()
        {
            
        }

        protected virtual void OnUpdate(float deltaSeconds, float unscaledDeltaSeconds)
        {
        }

        protected virtual void OnSetVisible(bool visible)
        {
        }

        protected virtual void OnClose()
        {
        }

        protected virtual void OnDestroy()
        {
        }
    }
}
