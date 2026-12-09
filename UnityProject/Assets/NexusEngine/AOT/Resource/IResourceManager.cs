using Cysharp.Threading.Tasks;
using UnityEngine;

namespace NexusEngine.Resource
{
    public interface IResourceManager
    {
        UniTask<GameObject> InstantiateAsync(string location, Transform parent);
    }
}
