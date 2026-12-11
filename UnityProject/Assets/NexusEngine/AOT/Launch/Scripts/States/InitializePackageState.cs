using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NexusEngine.UI;
using UnityEngine;
using YooAsset;

namespace NexusEngine.Launch
{
    /// <summary>
    /// 初始化启动资源包。
    /// </summary>
    public sealed class InitializePackageState : FsmState<LaunchComponent>
    {
        private bool m_Initialized;

        protected internal override void OnEnter(Fsm<LaunchComponent> fsm)
        {
            m_Initialized = false;
            InitializeAsync(fsm).Forget(Debug.LogException);
        }

        protected internal override void OnUpdate(Fsm<LaunchComponent> fsm, float elapseSeconds, float realElapseSeconds)
        {
            if (m_Initialized)
            {
                fsm.ChangeState<UpdateManifestState>();
            }
        }

        private async UniTask InitializeAsync(Fsm<LaunchComponent> fsm)
        {
            var launch = fsm.Owner;
            var ui = launch.UI;
            var window = launch.Window;
            
            window.SetStatus("正在初始化资源...");

            var options = CreateInitializeOptions(launch.Settings);
            var operation = launch.Package.InitializePackageAsync(options);
            await operation;

            if (operation.Status == EOperationStatus.Succeeded)
            {
                m_Initialized = true;
                return;
            }

            Debug.LogError($"资源初始化失败：{operation.Error}");
            window.SetStatus("资源初始化失败");

            var tips = await ui.OpenWindowAsync<LaunchTips>();
            tips.Show($"资源初始化失败，请重试。\n\n原因：{operation.Error}",
                "重试", () =>
                {
                    ui.Close<LaunchTips>();
                    InitializeAsync(fsm).Forget(Debug.LogException);
                },
                "退出", () =>
                {
                    ui.Close<LaunchTips>();
                    Quit();
                });
        }

        private static InitializePackageOptions CreateInitializeOptions(LaunchSettings settings)
        {
            var playMode = settings.PlayerMode;
#if UNITY_EDITOR
            if (settings.SimulateInEditor)
            {
                playMode = EPlayMode.EditorSimulateMode;
            }
#endif

            switch (playMode)
            {
                case EPlayMode.EditorSimulateMode:
#if UNITY_EDITOR
                    var build = EditorSimulateBuildInvoker.Build(settings.PackageName, (int)EBundleType.VirtualAssetBundle);
                    return new EditorSimulateModeOptions
                    {
                        EditorFileSystemParameters = FileSystemParameters.CreateDefaultEditorFileSystemParameters(build.PackageRootDirectory)
                    };
#else
                    throw new NotSupportedException("编辑器模拟模式只能在 Unity Editor 中使用。");
#endif

                case EPlayMode.OfflinePlayMode:
                    return new OfflinePlayModeOptions
                    {
                        BuiltinFileSystemParameters = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters()
                    };

                case EPlayMode.HostPlayMode:
                    var remoteService = new RemoteService(settings.HostServer, settings.FallbackHostServer);
                    return new HostPlayModeOptions
                    {
                        BuiltinFileSystemParameters = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters(),
                        CacheFileSystemParameters = FileSystemParameters.CreateDefaultSandboxFileSystemParameters(remoteService)
                    };

                case EPlayMode.WebPlayMode:
                    return new WebPlayModeOptions
                    {
                        WebServerFileSystemParameters = FileSystemParameters.CreateDefaultWebServerFileSystemParameters()
                    };

                default:
                    throw new NotSupportedException($"启动流程不支持资源运行模式：{playMode}。");
            }
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private sealed class RemoteService : IRemoteService
        {
            private readonly string m_HostServer;
            private readonly string m_FallbackHostServer;

            public RemoteService(string hostServer, string fallbackHostServer)
            {
                if (string.IsNullOrWhiteSpace(hostServer))
                {
                    throw new ArgumentException("HostPlayMode 需要配置 HostServer 资源根地址。", nameof(hostServer));
                }

                m_HostServer = hostServer.TrimEnd('/');
                m_FallbackHostServer = string.IsNullOrWhiteSpace(fallbackHostServer)
                    ? m_HostServer
                    : fallbackHostServer.TrimEnd('/');
            }

            public IReadOnlyList<string> GetRemoteUrls(string fileName)
            {
                if (m_HostServer == m_FallbackHostServer)
                {
                    return new[] { $"{m_HostServer}/{fileName}" };
                }

                return new[] { $"{m_HostServer}/{fileName}", $"{m_FallbackHostServer}/{fileName}" };
            }
        }
    }
}
