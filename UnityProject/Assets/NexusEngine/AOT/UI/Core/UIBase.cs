using System;
using System.Collections.Generic;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NexusEngine.Pooling;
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
        protected UIComponent UI { get; private set; }
        private EventGroup m_Events;

        /// <summary>在 OnOpen 中订阅，关闭后自动退订，隐藏时保留。</summary>
        protected EventGroup Events => m_Events ??= new EventGroup();

        public GameObject GameObject { get; protected set; }

        public Transform Transform { get; protected set; }

        public RectTransform RectTransform { get; protected set; }

        public UIBase Parent { get; private set; }

        public IReadOnlyList<UIBase> Children => m_Children;

        public bool IsCreated { get; private set; }

        public bool IsOpen { get; private set; }

        public bool IsDestroyed { get; private set; }

        public abstract bool Visible { get; set; }

        internal void Bind(UIComponent ui) => UI = ui;

        internal void Create(GameObject view)
        {
            BindView(view);
            IsCreated = true;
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

            var instanceId = InstanceId;
            OnOpen();
            if (InstanceId != instanceId) return;

            Refresh();

            if (InstanceId == instanceId) Visible = true;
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

        internal void Close() => Recycle(UI != null && !UI.IsDisposed && Transform != null);

        internal void Discard() => Recycle(false);

        protected sealed override void OnRecycle()
        {
            bool wasOpen = IsOpen;
            IsOpen = false;
            m_Events?.Clear();
            if (wasOpen) OnClose();
            for (int i = m_Children.Count - 1; i >= 0; --i) m_Children[i].Close();
            Parent?.RemoveChild(this);
            if (IsCreated && Transform != null && UI != null)
            {
                Visible = false;
                Transform.SetParent(UI.PoolRoot, false);
            }
            UI = null;
        }

        protected internal sealed override void OnRelease()
        {
            IsDestroyed = true;
            if (IsCreated) OnDestroy();
            Assets.ReleaseAll();
            Object.Destroy(GameObject);
            IsCreated = false;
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

            ObjectRef<UIBase> owner = this;
            parent ??= Transform;
            var widget = await UI.CreateAsync<T>(settings.Location, settings.Source);

            if (owner.Value == null || parent == null)
            {
                widget.Close();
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
