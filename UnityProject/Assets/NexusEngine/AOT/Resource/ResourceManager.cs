using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;
using Object = UnityEngine.Object;

namespace NexusEngine.Resource
{
    public sealed class ResourceManager : IResourceManager
    {
        private readonly ResourcePackage m_Package;

        public ResourceManager(ResourcePackage package)
        {
            m_Package = package;
        }

        public AssetInfo[] GetAssetInfos(string[] tags)
        {
            return m_Package.GetAssetInfos(tags);
        }

        public AssetHandle LoadAssetAsync(AssetInfo assetInfo, uint priority = 0)
        {
            return m_Package.LoadAssetAsync(assetInfo, priority);
        }

        public AssetHandle LoadAssetAsync<T>(string location, uint priority = 0) where T : UnityEngine.Object
        {
            return m_Package.LoadAssetAsync<T>(location, priority);
        }

        public async UniTask<GameObject> InstantiateAsync(string location, Transform parent)
        {
            var handle = m_Package.LoadAssetAsync<GameObject>(location);
            GameObject instance = null;
            try
            {
                await handle;
                if (handle.Status != EOperationStatus.Succeeded)
                {
                    throw new InvalidOperationException($"资源加载失败：{location}，{handle.Error}");
                }

                var iHandle = Object.InstantiateAsync(handle.GetAssetObject<GameObject>(), parent);
                await iHandle;
                
                instance = iHandle.Result[0];
                var reference = instance.GetComponent<AssetReference>();
                if (reference == null)
                {
                    reference = instance.AddComponent<AssetReference>();
                }

                reference.Ref(handle);
                return instance;
            }
            catch
            {
                if (instance != null)
                {
                    Object.Destroy(instance);
                }

                handle.Release();
                throw;
            }
        }
    }
}
