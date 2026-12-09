using System;
using System.Collections.Generic;
using YooAsset;

namespace NexusEngine.Launch
{
    internal static class PackageInitialization
    {
        internal static InitializePackageOptions CreateOptions(LaunchSettings settings)
        {
            switch (settings.GetPlayMode())
            {
#if UNITY_EDITOR
                case EPlayMode.EditorSimulateMode:
                    var build = EditorSimulateBuildInvoker.Build(settings.PackageName, (int)EBundleType.VirtualAssetBundle);
                    return new EditorSimulateModeOptions
                    {
                        EditorFileSystemParameters = FileSystemParameters.CreateDefaultEditorFileSystemParameters(
                            build.PackageRootDirectory)
                    };
#endif
                case EPlayMode.OfflinePlayMode:
                    return new OfflinePlayModeOptions
                    {
                        BuiltinFileSystemParameters = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters()
                    };
                case EPlayMode.HostPlayMode:
                    return new HostPlayModeOptions
                    {
                        BuiltinFileSystemParameters = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters(),
                        CacheFileSystemParameters = FileSystemParameters.CreateDefaultSandboxFileSystemParameters(
                            new RemoteService(settings.HostServer, settings.FallbackHostServer))
                    };
                case EPlayMode.WebPlayMode:
                    return new WebPlayModeOptions
                    {
                        WebServerFileSystemParameters = FileSystemParameters.CreateDefaultWebServerFileSystemParameters()
                    };
                default:
                    throw new NotSupportedException($"未支持的启动资源模式：{settings.GetPlayMode()}");
            }
        }

        private sealed class RemoteService : IRemoteService
        {
            private readonly string m_Primary;
            private readonly string m_Fallback;

            internal RemoteService(string primary, string fallback)
            {
                m_Primary = primary.TrimEnd('/');
                m_Fallback = string.IsNullOrWhiteSpace(fallback) ? m_Primary : fallback.TrimEnd('/');
            }

            public IReadOnlyList<string> GetRemoteUrls(string fileName)
            {
                return new[] { $"{m_Primary}/{fileName}", $"{m_Fallback}/{fileName}" };
            }
        }
    }
}
