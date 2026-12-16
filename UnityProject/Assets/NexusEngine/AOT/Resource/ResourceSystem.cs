using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using YooAsset;
using NexusEngine.Core;

namespace NexusEngine.Resource
{
    public sealed class ResourceSystem : Singleton<ResourceSystem>, IAwake, IDestroy
    {
        private readonly Dictionary<string, AssetPackage> m_Packages = new();

        internal AssetPackage Default { get; private set; }

        public void Awake() => YooAssets.Initialize(new YooAssetLogger());

        internal AssetPackage CreatePackage(string packageName)
        {
            var package = new AssetPackage(packageName);
            m_Packages.Add(packageName, package);
            return package;
        }

        internal void SetDefaultPackage(AssetPackage package) => Default = package;
        internal AssetPackage GetPackage(string packageName) => m_Packages[packageName];

        internal async UniTask DestroyPackageAsync(string packageName)
        {
            var package = GetPackage(packageName);
            await package.DestroyAsync(packageName);
            YooAssets.RemovePackage(packageName);
            m_Packages.Remove(packageName);
            if (Default == package) Default = null;
        }

        public void OnDestroy()
        {
            foreach (var package in m_Packages.Values) package.ClearCache();
            Default = null;
            m_Packages.Clear();
            YooAssets.Destroy();
        }
    }
}
