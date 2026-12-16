using System;
using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NexusEngine.UI
{
    public sealed partial class UIComponent
    {
        internal UniTask<AssetObject> LoadAssetAsync<T>(string location) where T : Object
        {
            return m_Resource.LoadAssetObjectAsync<T>(location);
        }

        private UniTask<AssetObject> LoadPrefabAsync(string location, UIResources source)
        {
            if (source == UIResources.Packages) return LoadAssetAsync<GameObject>(location);
            if (source != UIResources.Resources) throw new ArgumentOutOfRangeException(nameof(source));
            var prefab = Resources.Load<GameObject>(location);
            if (prefab == null) throw new InvalidOperationException($"UI prefab not found: {location}");
            return UniTask.FromResult(new AssetObject(prefab));
        }
    }
}
