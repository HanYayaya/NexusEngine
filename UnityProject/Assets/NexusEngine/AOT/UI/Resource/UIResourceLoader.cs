using System;
using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NexusEngine.UI
{
    public sealed class UIResourceLoader : IUIResourceLoader
    {
        private readonly IResourceManager m_ResourceManager;

        public UIResourceLoader(IResourceManager resourceManager)
        {
            m_ResourceManager = resourceManager;
        }

        public UniTask<GameObject> LoadGameObjectAsync(string location, Transform parent)
        {
            return m_ResourceManager.InstantiateAsync(location, parent);
        }
        
        public GameObject LoadGameObjectFromResources(string location, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(location);
            if (prefab == null)
            {
                throw new InvalidOperationException($"UI 资源加载失败：{location}");
            }

            return Object.Instantiate(prefab, parent);
        }
    }
}
