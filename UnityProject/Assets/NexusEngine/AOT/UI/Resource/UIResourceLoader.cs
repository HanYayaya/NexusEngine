using System;
using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NexusEngine.UI
{
    public sealed class UIResourceLoader : IUIResourceLoader
    {
        private readonly AssetPackage m_Package;

        public UIResourceLoader()
        {
            m_Package = AssetPackage.Default;
        }

        public UIResourceLoader(string packageName)
        {
            m_Package = AssetPackage.GetPackage(packageName);
        }

        public AssetObject LoadAsset<T>(string location, UIResources source = UIResources.Packages) where T : Object
        {
            switch (source)
            {
                case UIResources.Resources:
                    var asset = Resources.Load<T>(location);
                    if (asset == null)
                    {
                        throw new InvalidOperationException($"UI 资源加载失败：{location}");
                    }

                    return new AssetObject(asset);

                case UIResources.Packages:
                    return m_Package.LoadAsset<T>(location);

                default:
                    throw new ArgumentOutOfRangeException(nameof(source), source, "不支持的 UI 资源来源。");
            }
        }

        public UniTask<AssetObject> LoadAssetAsync<T>(string location, UIResources source = UIResources.Packages) where T : Object
        {
            return source == UIResources.Packages ? m_Package.LoadAssetAsync<T>(location) : UniTask.FromResult(LoadAsset<T>(location, source));
        }
    }
}
