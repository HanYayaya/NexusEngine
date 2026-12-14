using System;
using Cysharp.Threading.Tasks;
using YooAsset;

namespace NexusEngine.Resource
{
    public interface IResourceManager
    {
        /// <summary>同步取得一份资源引用。未完成的加载会阻塞主线程，仅用于支持同步加载的资源。</summary>
        AssetObject LoadAsset<T>(string location) where T : UnityEngine.Object;

        /// <summary>每次成功加载取得一份引用，由调用方移交给绑定或归还。</summary>
        UniTask<AssetObject> LoadAssetAsync<T>(string location, uint priority = 0) where T : UnityEngine.Object;

        /// <summary>绕过共享缓存，返回加载成功的句柄，由调用方释放。</summary>
        UniTask<AssetHandle> LoadAssetHandleAsync<T>(string location, uint priority = 0) where T : UnityEngine.Object;

        /// <summary>按标签加载资源包及依赖。进度按匹配的资源条目统计，成功的句柄由调用方逐一释放。</summary>
        UniTask<BundleFileHandle[]> LoadBundlesByTagsAsync(string[] tags, Action<int, int> onProgress = null);
    }
}
