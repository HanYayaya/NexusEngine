using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;
using YooAsset;
using Object = UnityEngine.Object;

namespace NexusEngine.Resource
{
    internal sealed partial class AssetPackage
    {
        /// <summary>获取一份共享引用，由调用者归还或交给资源绑定管理。</summary>
        public AssetObject LoadAsset<T>(string location) where T : Object
        {
            var asset = Acquire(m_Package.GetAssetInfo(location, typeof(T)), 0);
            if (!asset.Handle.IsDone) asset.Handle.WaitForAsyncComplete();
            return GetResult(asset);
        }

        /// <summary>并发加载共享同一个句柄，每次成功调用各持有一份引用。</summary>
        public async UniTask<AssetObject> LoadAssetAsync<T>(string location, uint priority = 0) where T : Object
        {
            var asset = Acquire(m_Package.GetAssetInfo(location, typeof(T)), priority);
            await asset.Handle;
            return GetResult(asset);
        }

        /// <summary>绕过共享缓存，成功后由调用者释放独立句柄。</summary>
        public async UniTask<AssetHandle> LoadAssetHandleAsync<T>(string location, uint priority = 0) where T : Object
        {
            var handle = m_Package.LoadAssetAsync<T>(location, priority);
            await handle;
            if (handle.Status == EOperationStatus.Succeeded) return handle;

            var error = handle.Error;
            handle.Release();
            throw new InvalidOperationException($"资源加载失败：{location}，{error}");
        }

        public async UniTask LoadSceneAsync(string location, LoadSceneMode mode = LoadSceneMode.Single)
        {
            var handle = m_Package.LoadSceneAsync(location, mode);
            await handle;
            // 成功时由 YooAsset 在 sceneUnloaded 中释放，不能在加载完成后立即释放。
            if (handle.Status == EOperationStatus.Succeeded) return;

            var error = handle.Error;
            handle.Release();
            throw new InvalidOperationException($"场景加载失败：{location}，{error}");
        }

        /// <summary>按标签预加载资源包及依赖，成功的句柄由调用者逐一释放。</summary>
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
                    Log.Warning("资源包预加载失败：{0}，{1}", info.AssetPath, handle.Error);
                    handle.Release();
                }

                completed++;
                onProgress?.Invoke(completed, infos.Length);
            }
        }
    }
}
