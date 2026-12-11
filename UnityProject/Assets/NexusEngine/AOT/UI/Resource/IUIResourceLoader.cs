using Cysharp.Threading.Tasks;
using UnityEngine;

namespace NexusEngine.UI
{
    public interface IUIResourceLoader
    {
        UniTask<GameObject> LoadGameObjectAsync(string location, Transform parent);
        
        GameObject LoadGameObjectFromResources(string location, Transform parent);
    }
}