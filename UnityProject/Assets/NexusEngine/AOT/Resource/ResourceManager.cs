using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using YooAsset;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace NexusEngine.Resource
{
    public sealed class ResourceManager : IResourceManager
    {
        private readonly ResourcePackage m_Package;
        private readonly ResourceCache m_Cache;

        public ResourceManager(ResourcePackage package)
        {
            m_Package = package;
            m_Cache = new ResourceCache(package);
        }

        public AssetObject LoadAsset<T>(string location) where T : Object
        {
            var assetInfo = m_Package.GetAssetInfo(location, typeof(T));
            return m_Cache.Load(assetInfo);
        }

        public UniTask<AssetObject> LoadAssetAsync<T>(string location, uint priority = 0) where T : Object
        {
            var assetInfo = m_Package.GetAssetInfo(location, typeof(T));
            return m_Cache.LoadAsync(assetInfo, priority);
        }

        public async UniTask<AssetHandle> LoadAssetHandleAsync<T>(string location, uint priority = 0) where T : Object
        {
            var handle = m_Package.LoadAssetAsync<T>(location, priority);
            await handle;
            if (handle.Status == EOperationStatus.Succeeded) return handle;

            var error = handle.Error;
            handle.Release();
            throw new InvalidOperationException($"资源加载失败：{location}，{error}");
        }

        public async UniTask<BundleFileHandle[]> LoadBundlesByTagsAsync(string[] tags, Action<int, int> onProgress = null)
        {
            var infos = m_Package.GetAssetInfos(tags);
            onProgress?.Invoke(0, infos.Length);
            if (infos.Length == 0) return Array.Empty<BundleFileHandle>();

            var handles = new List<BundleFileHandle>(infos.Length);
            var completed = 0;
            var tasks = new UniTask[infos.Length];
            for (var i = 0; i < infos.Length; i++)
            {
                tasks[i] = LoadBundleAsync(infos[i]);
            }

            await UniTask.WhenAll(tasks);
            return handles.ToArray();

            async UniTask LoadBundleAsync(AssetInfo info)
            {
                var handle = m_Package.LoadBundleFileAsync(info, 100);
                await handle;
                if (handle.Status == EOperationStatus.Succeeded)
                {
                    handles.Add(handle);
                }
                else
                {
                    Debug.LogWarning($"资源包预加载失败：{info.AssetPath}，{handle.Error}");
                    handle.Release();
                }

                completed++;
                onProgress?.Invoke(completed, infos.Length);
            }
        }
    }
}
