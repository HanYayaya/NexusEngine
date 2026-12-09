using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using UnityEngine;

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
    }
}
