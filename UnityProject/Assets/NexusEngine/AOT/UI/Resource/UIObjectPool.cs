using Cysharp.Threading.Tasks;
using NexusEngine.ObjectPool;
using NexusEngine.Resource;
using UnityEngine;

namespace NexusEngine.UI
{
    public sealed class UIObjectPool : BaseObjectPool
    {
        private readonly IUIResourceLoader m_Resources;

        internal Transform PoolRoot { get; }

        protected override bool AutoClearEnabled => true;

        public UIObjectPool(Transform poolRoot, IUIResourceLoader resources)
        {
            PoolRoot = poolRoot;
            m_Resources = resources;
        }

        internal AssetObject LoadAsset<T>(string location, UIResources source = UIResources.Packages) where T : UnityEngine.Object
        {
            return m_Resources.LoadAsset<T>(location, source);
        }

        internal UniTask<AssetObject> LoadAssetAsync<T>(string location, UIResources source = UIResources.Packages) where T : UnityEngine.Object
        {
            return m_Resources.LoadAssetAsync<T>(location, source);
        }
    }
}
