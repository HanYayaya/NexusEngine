using System;
using System.Collections.Generic;
using UnityEngine;
using YooAsset;

namespace NexusEngine.Launch
{
    [CreateAssetMenu(menuName = "NexusEngine/Launch Settings")]
    public sealed class LaunchSettings : ScriptableObject
    {
        public const string ResourcePath = "NexusLaunchSettings";

        public string PackageName = "DefaultPackage";
        public bool SimulateInEditor = true;
        public EPlayMode PlayerMode = EPlayMode.OfflinePlayMode;
        [Tooltip("完整的平台及版本资源根地址，由项目配置，不自动拼接平台名。")]
        public string HostServer;
        public string FallbackHostServer;
        [Min(1)] public int DownloadConcurrency = 5;
        [Min(0)] public int DownloadRetries = 3;
        public string LoadingResourcePath = "NexusLoading";
        [Tooltip("按依赖顺序配置，不带 .dll；文件为名称.dll.bytes，YooAsset 地址为名称.dll。")]
        public string[] HotUpdateAssemblies = { "GameLogic" };
        [Tooltip("来自本次主包构建的裁剪后 AOT DLL，填写含 .dll 的名称，文件额外追加 .bytes。")]
        public string[] AotMetadataAssemblies = Array.Empty<string>();
        public string EntryAssembly = "GameLogic";
        public string EntryType = "GameLogic.GameEntry";

        public EPlayMode GetPlayMode()
        {
#if UNITY_EDITOR
            if (SimulateInEditor)
                return EPlayMode.EditorSimulateMode;
#endif
            return PlayerMode;
        }

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(PackageName) || string.IsNullOrWhiteSpace(LoadingResourcePath))
                throw new InvalidOperationException("启动配置缺少资源包名称或 Loading 地址。");
            if (DownloadConcurrency < 1 || DownloadRetries < 0)
                throw new InvalidOperationException("下载并发数必须大于零，重试次数不能为负。");
            if (HotUpdateAssemblies == null || Array.IndexOf(HotUpdateAssemblies, EntryAssembly) < 0)
                throw new InvalidOperationException("热更程序集列表必须包含业务入口程序集。");
            if (string.IsNullOrWhiteSpace(EntryType))
                throw new InvalidOperationException("未配置业务入口类型。");
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in HotUpdateAssemblies)
                if (string.IsNullOrWhiteSpace(name) || name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                    !names.Add(name))
                    throw new InvalidOperationException("热更程序集名称必须非空、不含 .dll 后缀且不可重复。");
            if (AotMetadataAssemblies == null)
                throw new InvalidOperationException("AOT 元数据清单不能为 null。");
            if (GetPlayMode() == EPlayMode.HostPlayMode &&
                (!Uri.TryCreate(HostServer, UriKind.Absolute, out var uri) ||
                 (uri.Scheme != "https" && uri.Scheme != "http")))
                throw new InvalidOperationException("联机模式必须配置完整的 HTTP(S) 资源服务器地址。");
        }
    }
}
