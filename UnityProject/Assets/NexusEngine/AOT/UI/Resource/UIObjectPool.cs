using System;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NexusEngine.ObjectPool;
using UnityEngine;

namespace NexusEngine.UI
{
    public sealed class UIObjectPool : BaseObjectPool
    {
        private readonly Transform m_PoolRoot;
        private readonly IUIResourceLoader m_Resources;

        protected override double ClearSeconds => 60d;

        protected override bool AutoClearEnabled => true;

        public UIObjectPool(Transform poolRoot, IUIResourceLoader resources)
        {
            m_PoolRoot = poolRoot;
            m_Resources = resources;
        }

        public UniTask<T> GetWindowAsync<T>(Transform parent, WindowAttribute settings) where T : UIWindow, new()
        {
            return GetAsync<T>(settings.Location, settings.Source, parent, null);
        }

        public async UniTask<T> GetWidgetAsync<T>(UIBase parent) where T : UIWidget, new()
        {
            var settings = typeof(T).GetCustomAttribute<WidgetAttribute>(false);
            if (settings == null)
            {
                throw new InvalidOperationException($"Widget {typeof(T).Name} 需要通过 Widget 特性声明资源地址。");
            }

            var widget = await GetAsync<T>(settings.Location, settings.Source, parent.Transform, parent);
            if (widget != null)
            {
                widget.Open(parent.Transform, parent);
            }

            return widget;
        }

        private async UniTask<T> GetAsync<T>(string location, UIResources source, Transform parent, UIBase owner) where T : UIBase, new()
        {
            var ownerId = owner?.InstanceId ?? 0;
            
            var value = Get<T>();

            if (!value.IsCreated)
            {
                GameObject view = null;
                if (source == UIResources.Packages)
                {
                    view = await m_Resources.LoadGameObjectAsync(location, m_PoolRoot);
                }
                else
                {
                    view = m_Resources.LoadGameObjectFromResources(location, m_PoolRoot);
                }

                if (view == null)
                {
                    throw new InvalidOperationException($"UI 资源加载失败：{location}");
                }

                value.Create(m_PoolRoot, view);
            }

            if (owner != null && (owner.InstanceId == 0 || owner.InstanceId != ownerId))
            {
                value.Visible = false;
                value.Dispose();
                return null;
            }
            
            return value;
        }
    }
}
