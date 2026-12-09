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

        public UniTask<T> GetWindowAsync<T>(Transform parent) where T : UIWindow, new()
        {
            var settings = typeof(T).GetCustomAttribute<WindowAttribute>(false);
            if (settings == null)
            {
                throw new InvalidOperationException($"窗口 {typeof(T).Name} 需要通过 Window 特性声明资源地址。");
            }

            return GetAsync<T>(settings.Location, parent, null);
        }

        public UniTask<T> GetWidgetAsync<T>(UIBase parent) where T : UIWidget, new()
        {
            var settings = typeof(T).GetCustomAttribute<WidgetAttribute>(false);
            if (settings == null)
            {
                throw new InvalidOperationException($"Widget {typeof(T).Name} 需要通过 Widget 特性声明资源地址。");
            }

            return GetAsync<T>(settings.Location, parent.Transform, parent);
        }

        private async UniTask<T> GetAsync<T>(string location, Transform parent, UIBase owner) where T : UIBase, new()
        {
            var value = Get<T>();

            if (!value.IsCreated)
            {
                var view = await m_Resources.LoadGameObjectAsync(location, parent);
                if (view == null)
                {
                    throw new InvalidOperationException($"UI 资源加载失败：{location}");
                }

                value.Create(view);
            }

            value.Open(m_PoolRoot, parent, owner);
            
            return value;
        }
    }
}
