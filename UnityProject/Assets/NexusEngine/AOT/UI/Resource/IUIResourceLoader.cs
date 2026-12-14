using Cysharp.Threading.Tasks;
using NexusEngine.Resource;

namespace NexusEngine.UI
{
    public interface IUIResourceLoader
    {
        AssetObject LoadAsset<T>(string location, UIResources source = UIResources.Packages) where T : UnityEngine.Object;

        UniTask<AssetObject> LoadAssetAsync<T>(string location, UIResources source = UIResources.Packages) where T : UnityEngine.Object;
    }
}
