using NexusEngine.World;
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;

namespace NexusEngine.Resource
{
    public class ResourceComponent : Entity, IAwake<ResourceManager>, IDestroy
    {
        private IResourceManager m_ResourceManager;
        private readonly List<AssetHandle> m_AssetHandles = new List<AssetHandle>();

        public void Awake(ResourceManager resourceManager)
        {
            m_ResourceManager = resourceManager;
        }

        /// <summary>
        /// 加载资源对象，由组件持有引用并在销毁时释放。
        /// </summary>
        public async UniTask<T> LoadAssetAsync<T>(string location) where T : UnityEngine.Object
        {
            var handle = await LoadAssetHandleAsync<T>(location);
            var asset = handle.GetAssetObject<T>();
            m_AssetHandles.Add(handle);
            return asset;
        }

        /// <summary>
        /// 等待资源加载成功后返回句柄，由调用方负责释放；加载失败时内部释放并抛出异常。
        /// </summary>
        public async UniTask<AssetHandle> LoadAssetHandleAsync<T>(string location) where T : UnityEngine.Object
        {
            var handle = m_ResourceManager.LoadAssetAsync<T>(location);
            try
            {
                await handle;
                if (handle.Status != EOperationStatus.Succeeded)
                {
                    throw new InvalidOperationException($"资源加载失败：{location}，{handle.Error}");
                }

                return handle;
            }
            catch
            {
                handle.Release();
                throw;
            }
        }

        public async UniTask PreloadResourcesAsync(string[] tags, Action<int, int> onProgress = null)
        {
            var assetInfos = m_ResourceManager.GetAssetInfos(tags);
            onProgress?.Invoke(0, assetInfos.Length);
            if (assetInfos.Length == 0) return;

            var completedCount = 0;
            var tasks = new UniTask[assetInfos.Length];
            for (var i = 0; i < assetInfos.Length; i++)
            {
                tasks[i] = PreloadAssetAsync(assetInfos[i], OnCompleted);
            }

            await UniTask.WhenAll(tasks);

            void OnCompleted()
            {
                completedCount++;
                onProgress?.Invoke(completedCount, assetInfos.Length);
            }
        }

        private async UniTask PreloadAssetAsync(AssetInfo assetInfo, Action onCompleted)
        {
            var handle = m_ResourceManager.LoadAssetAsync(assetInfo, 100);
            await handle;

            if (handle.Status == EOperationStatus.Succeeded)
            {
                m_AssetHandles.Add(handle);
            }
            else
            {
                Debug.LogWarning($"资源预加载失败：{assetInfo.AssetPath}，{handle.Error}");
                handle.Release();
            }

            onCompleted();
        }

        public void OnDestroy()
        {
            foreach (var handle in m_AssetHandles)
            {
                handle.Release();
            }

            m_AssetHandles.Clear();
            m_ResourceManager = null;
        }
    }
}
