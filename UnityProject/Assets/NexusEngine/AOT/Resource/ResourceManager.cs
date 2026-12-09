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

                instance = Object.Instantiate(handle.GetAssetObject<GameObject>(), parent, false);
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
