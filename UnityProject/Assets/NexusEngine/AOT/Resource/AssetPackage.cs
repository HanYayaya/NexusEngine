using System;
using Cysharp.Threading.Tasks;
using YooAsset;

namespace NexusEngine.Resource
{
    /// <summary>一个资源包对应一份共享缓存，资源引用由各自的使用者持有。</summary>
    internal sealed partial class AssetPackage
    {
        private readonly ResourcePackage m_Package;

        internal AssetPackage(string packageName)
        {
            m_Package = YooAssets.CreatePackage(packageName);
        }

        internal async UniTask DestroyAsync(string packageName)
        {
            if (m_Assets.Count != 0)
                throw new InvalidOperationException($"资源包 {packageName} 仍有共享资源被引用。");

            var operation = m_Package.DestroyPackageAsync();
            await operation;
            if (operation.Status != EOperationStatus.Succeeded)
            {
                throw new InvalidOperationException($"资源包销毁失败：{packageName}，{operation.Error}");
            }
        }
    }
}
