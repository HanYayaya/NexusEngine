using YooAsset;

namespace NexusEngine.Resource
{
    internal sealed partial class AssetPackage
    {
        public InitializePackageOperation InitializePackageAsync(InitializePackageOptions options)
        {
            return m_Package.InitializePackageAsync(options);
        }

        public RequestPackageVersionOperation RequestPackageVersionAsync()
        {
            return m_Package.RequestPackageVersionAsync();
        }

        public LoadPackageManifestOperation LoadPackageManifestAsync(string version, int timeout = 60)
        {
            return m_Package.LoadPackageManifestAsync(new LoadPackageManifestOptions(version, timeout));
        }

        public string GetPackageVersion() => m_Package.GetPackageVersion();

        public ResourceDownloaderOperation CreateResourceDownloader(int concurrency, int retries)
        {
            return m_Package.CreateResourceDownloader(new ResourceDownloaderOptions(concurrency, retries));
        }

        public ClearCacheOperation ClearUnusedBundleFilesAsync()
        {
            return m_Package.ClearCacheAsync(new ClearCacheOptions(ClearCacheMethods.ClearUnusedBundleFiles));
        }
    }
}
