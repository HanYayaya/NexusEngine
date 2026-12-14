using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using YooAsset;

namespace NexusEngine.Resource
{
    internal sealed class ResourceCache
    {
        private readonly ResourcePackage m_Package;
        private readonly Dictionary<(string Path, Type Type), AssetObject> m_Assets = new Dictionary<(string, Type), AssetObject>();

        public ResourceCache(ResourcePackage package)
        {
            m_Package = package;
        }

        public AssetObject Load(AssetInfo assetInfo)
        {
            var value = Acquire(assetInfo, 0);
            if (!value.Handle.IsDone)
            {
                value.Handle.WaitForAsyncComplete();
            }
            
            return GetResult(value);
        }

        public async UniTask<AssetObject> LoadAsync(AssetInfo assetInfo, uint priority = 0)
        {
            var value = Acquire(assetInfo, priority);
            await value.Handle;
            
            return GetResult(value);
        }

        private AssetObject Acquire(AssetInfo assetInfo, uint priority)
        {
            // 每个缓存只对应一个资源包，地址与路径共用同一条记录。
            var key = (assetInfo.AssetPath, assetInfo.AssetType);
            if (!m_Assets.TryGetValue(key, out var value))
            {
                var handle = m_Package.LoadAssetAsync(assetInfo, priority);
                value = new AssetObject(this, key, handle);
                m_Assets.Add(key, value);
            }

            // 同步等待也可能唤醒其他调用方，等待前先持有本次引用。
            value.ReferenceCount++;
            return value;
        }

        private AssetObject GetResult(AssetObject value)
        {
            if (value.Handle.Status == EOperationStatus.Succeeded) return value;

            var error = value.Handle.Error;
            Release(value);
            throw new InvalidOperationException($"资源加载失败：{value.Key.Path}，{error}");
        }

        internal void Release(AssetObject value)
        {
            if (value.ReferenceCount == 0) throw new InvalidOperationException($"资源引用已归还：{value.Key.Path}");
            value.ReferenceCount--;
            if (value.ReferenceCount > 0) return;

            m_Assets.Remove(value.Key);
            value.Handle.Release();
        }
    }
}
