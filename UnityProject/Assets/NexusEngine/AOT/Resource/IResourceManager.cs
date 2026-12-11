using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;

namespace NexusEngine.Resource
{
    public interface IResourceManager
    {
        AssetInfo[] GetAssetInfos(string[] tags);

        AssetHandle LoadAssetAsync(AssetInfo assetInfo, uint priority = 0);

        AssetHandle LoadAssetAsync<T>(string location, uint priority = 0) where T : UnityEngine.Object;

        UniTask<GameObject> InstantiateAsync(string location, Transform parent);
    }
}
