using System;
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
        [Tooltip("Host 模式下跳过启动时的批量下载，在资源加载时按需下载。")]
        public bool UpdatableWhilePlaying;
        [Min(1)] public int DownloadConcurrency = 5;
        [Min(0)] public int DownloadRetries = 3;
        [Tooltip("按依赖顺序配置，不带 .dll；文件为名称.dll.bytes，YooAsset 地址为名称.dll。")]
        public string[] HotUpdateAssemblies = { "GameLogic" };
        [Tooltip("来自本次主包构建的裁剪后 AOT DLL，填写含 .dll 的名称，文件额外追加 .bytes。")]
        public string[] AotMetadataAssemblies = Array.Empty<string>();
        public string EntryAssembly = "GameLogic";
        public string EntryType = "GameLogic.GameEntry";
    }
}
