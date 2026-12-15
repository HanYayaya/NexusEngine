using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using YooAsset;

namespace NexusEngine.Resource
{
    /// <summary>一个资源包对应一份共享缓存，资源引用由各自的使用者持有。</summary>
    public sealed partial class AssetPackage
    {
        private static readonly Dictionary<string, AssetPackage> s_Packages = new();
        private readonly ResourcePackage m_Package;

        public static AssetPackage Default { get; private set; }

        private AssetPackage(string packageName)
        {
            m_Package = YooAssets.CreatePackage(packageName);
        }

        public static void Initialize()
        {
            YooAssets.Initialize(new YooAssetLogger());
        }

        public static AssetPackage CreatePackage(string packageName, bool isDefault = false)
        {
            var package = new AssetPackage(packageName);
            s_Packages.Add(packageName, package);
            if (isDefault) Default = package;
            return package;
        }

        public static AssetPackage GetPackage(string packageName) => s_Packages[packageName];

        /// <summary>先释放使用者持有的资源，再卸载并注销指定包。</summary>
        public static async UniTask DestroyPackageAsync(string packageName)
        {
            var package = GetPackage(packageName);
            if (package.m_Assets.Count != 0)
                throw new InvalidOperationException($"资源包 {packageName} 仍有共享资源被引用。");

            var operation = package.m_Package.DestroyPackageAsync();
            await operation;
            if (operation.Status != EOperationStatus.Succeeded)
            {
                throw new InvalidOperationException($"资源包销毁失败：{packageName}，{operation.Error}");
            }

            YooAssets.RemovePackage(packageName);
            s_Packages.Remove(packageName);
            if (Default == package) Default = null;
        }

        public static void Shutdown()
        {
            foreach (var package in s_Packages.Values)
            {
                package.ClearCache();
            }

            Default = null;
            s_Packages.Clear();
            YooAssets.Destroy();
        }
    }
}
