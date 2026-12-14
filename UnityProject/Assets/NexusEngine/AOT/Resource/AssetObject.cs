using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;
using Object = UnityEngine.Object;

namespace NexusEngine.Resource
{
    public sealed class AssetObject
    {
        private readonly ResourceCache m_Cache;
        
        private readonly Object m_Asset;

        internal (string Path, Type Type) Key { get; }

        internal AssetObject(ResourceCache cache, (string Path, Type Type) key, AssetHandle handle)
        {
            m_Cache = cache;
            Key = key;
            Handle = handle;
        }

        internal AssetObject(Object asset)
        {
            m_Asset = asset;
        }

        public Object Asset => Handle != null ? Handle.AssetObject : m_Asset;

        internal AssetHandle Handle { get; }

        internal int ReferenceCount { get; set; }

        public T GetAsset<T>() where T : Object => (T)Asset;

        public async UniTask<GameObject> InstantiateAsync(Transform parent = null)
        {
            var prefab = GetAsset<GameObject>();
            if (m_Cache == null) return Object.Instantiate(prefab, parent);

            var operation = Object.InstantiateAsync(prefab, parent);
            await operation;
            return operation.Result[0];
        }

        public void Release() => m_Cache?.Release(this);
    }
}
