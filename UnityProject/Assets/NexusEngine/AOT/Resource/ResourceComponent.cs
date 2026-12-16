using NexusEngine.Core;
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;
using YooAsset;

namespace NexusEngine.Resource
{
    public class ResourceComponent : Entity, IAwake, IAwake<string>, IDestroy
    {
        private AssetPackage m_Package;
        private readonly HashSet<AssetObject> m_Assets = new HashSet<AssetObject>();
        private readonly List<BundleFileHandle> m_PreloadBundles = new List<BundleFileHandle>();

        public void Awake()
        {
            m_Package = ResourceSystem.Instance.Default;
        }

        public void Awake(string packageName)
        {
            m_Package = ResourceSystem.Instance.GetPackage(packageName);
        }

        /// <summary>同步加载资源，由组件持有引用并在销毁时释放。</summary>
        public T LoadAsset<T>(string location) where T : UnityEngine.Object
        {
            return RetainAsset<T>(m_Package.LoadAsset<T>(location));
        }

        /// <summary>异步加载资源，由组件持有引用并在销毁时释放。</summary>
        public async UniTask<T> LoadAssetAsync<T>(string location) where T : UnityEngine.Object
        {
            return RetainAsset<T>(await LoadAssetObjectAsync<T>(location));
        }

        /// <summary>返回一份共享引用，由调用方释放或转交给 AssetReference 管理。</summary>
        public async UniTask<AssetObject> LoadAssetObjectAsync<T>(string location) where T : UnityEngine.Object
        {
            var instanceId = InstanceId;
            var asset = await m_Package.LoadAssetAsync<T>(location);
            if (InstanceId != instanceId || instanceId == 0)
            {
                asset.Release();
                throw new OperationCanceledException("资源组件已销毁，取消登记异步加载结果。");
            }

            return asset;
        }

        private T RetainAsset<T>(AssetObject asset) where T : UnityEngine.Object
        {
            if (!m_Assets.Add(asset))
            {
                asset.Release();
            }

            return asset.GetAsset<T>();
        }

        /// <summary>
        /// 等待资源加载成功后返回句柄，由调用方负责释放；加载失败时内部释放并抛出异常。
        /// </summary>
        public UniTask<AssetHandle> LoadAssetHandleAsync<T>(string location) where T : UnityEngine.Object
        {
            return m_Package.LoadAssetHandleAsync<T>(location);
        }

        public UniTask LoadSceneAsync(string location, LoadSceneMode mode = LoadSceneMode.Single)
        {
            return m_Package.LoadSceneAsync(location, mode);
        }

        public async UniTask PreloadResourcesAsync(string[] tags, Action<int, int> onProgress = null)
        {
            var instanceId = InstanceId;
            var handles = await m_Package.LoadBundlesByTagsAsync(tags, onProgress);
            if (InstanceId != instanceId || instanceId == 0)
            {
                foreach (var handle in handles)
                {
                    handle.Release();
                }

                throw new OperationCanceledException("资源组件已销毁，取消登记预加载结果。");
            }

            m_PreloadBundles.AddRange(handles);
        }

        public void OnDestroy()
        {
            foreach (var asset in m_Assets)
            {
                asset.Release();
            }

            m_Assets.Clear();
            foreach (var handle in m_PreloadBundles)
            {
                handle.Release();
            }

            m_PreloadBundles.Clear();
            m_Package = null;
        }
    }
}
