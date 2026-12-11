using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using NexusEngine.World;
using YooAsset;
using System;
using System.Reflection;
using System.Threading;
using UnityEngine;

namespace NexusEngine.Launch
{
    public enum LaunchStage
    {
        None, Loading, InitializePackage, UpdateManifest, Download, LoadCode, InitializeGame,
        Running, Failed, Cancelled
    }

    public class LaunchComponent : Entity, IAwake, IDestroy
    {
        private CancellationTokenSource m_Lifetime;
        private ResourceComponent m_Resources;
        private LoadingView m_Loading;
        private LaunchSettings m_Settings;
        private bool m_OwnsYooAsset;
        private ResourceDownloaderOperation m_Downloader;

        public LaunchStage Stage { get; private set; }
        public string Error { get; private set; }

        public void Awake()
        {
            Stage = LaunchStage.None;
            Error = null;
            m_Lifetime = new CancellationTokenSource();
            m_Resources = Root.AddComponent<ResourceComponent, ResourcePackage>(null);
        }

        // 启动流程
        // 初始化必要组件 这里主要是UI组件+资源组件
        // 资源和启动初始化
        // 初始化完成 创建CurrentSceneComponent => 创建场景和切换场景
        // 开始进入游戏
        
        public async UniTask LaunchAsync()
        {
            if (Stage != LaunchStage.None)
                throw new InvalidOperationException("启动流程只能执行一次。");

            var token = m_Lifetime.Token;
            try
            {
                m_Settings = UnityEngine.Resources.Load<LaunchSettings>(LaunchSettings.ResourcePath);
                if (m_Settings == null)
                    throw new InvalidOperationException("Resources/NexusLaunchSettings.asset 不存在。");

                ShowLoading();
                m_Settings.Validate();
                // 先给 Loading 一帧显示机会，再开始模拟构建等同步工作。
                await UniTask.NextFrame(PlayerLoopTiming.Update, token);

                SetStage(LaunchStage.InitializePackage, "初始化资源包", 0.05f);
                if (!YooAssets.IsInitialized)
                {
                    YooAssets.Initialize();
                    m_OwnsYooAsset = true;
                }

                if (YooAssets.TryGetPackage(m_Settings.PackageName, out _))
                    throw new InvalidOperationException("启动包已经存在，请避免重复初始化资源包。");
                var package = YooAssets.CreatePackage(m_Settings.PackageName);
                var initialization = package.InitializePackageAsync(PackageInitialization.CreateOptions(m_Settings));
                await WaitAsync(initialization, token);

                SetStage(LaunchStage.UpdateManifest, "获取资源版本", 0.15f);
                var version = package.RequestPackageVersionAsync();
                await WaitAsync(version, token);
                var manifest = package.LoadPackageManifestAsync(new LoadPackageManifestOptions(version.PackageVersion, 60));
                await WaitAsync(manifest, token);

                SetStage(LaunchStage.Download, "下载启动资源", 0.25f);
                m_Downloader = package.CreateResourceDownloader(new ResourceDownloaderOptions(
                    m_Settings.DownloadConcurrency, m_Settings.DownloadRetries));
                m_Downloader.StartDownload();
                await WaitAsync(m_Downloader, token, () =>
                {
                    float progress = m_Downloader.TotalDownloadBytes == 0 ? 1 :
                        (float)m_Downloader.CurrentDownloadBytes / m_Downloader.TotalDownloadBytes;
                    m_Loading.SetProgress("下载启动资源", 0.25f + progress * 0.4f);
                });
                m_Downloader = null;

                SetStage(LaunchStage.LoadCode, "加载游戏代码", 0.7f);
                Assembly assembly = await HotUpdateLoader.LoadAsync(package, m_Settings, token);
                token.ThrowIfCancellationRequested();

                SetStage(LaunchStage.InitializeGame, "初始化游戏", 0.9f);
                Type type = assembly.GetType(m_Settings.EntryType, true);
                if (!typeof(IGameEntry).IsAssignableFrom(type))
                    throw new InvalidOperationException($"{type.FullName} 必须实现 IGameEntry。");
                var entry = (IGameEntry)Activator.CreateInstance(type);
                await entry.InitializeAsync(Root, token);
                token.ThrowIfCancellationRequested();

                SetStage(LaunchStage.Running, "初始化完成", 1);
                CloseLoading();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                Stage = LaunchStage.Cancelled;
            }
            catch (Exception exception)
            {
                Stage = LaunchStage.Failed;
                Error = exception.Message;
                if (m_Loading != null)
                    m_Loading.ShowError(Error);
                throw;
            }
        }

        private void ShowLoading()
        {
            Stage = LaunchStage.Loading;
            var prefab = UnityEngine.Resources.Load<GameObject>(m_Settings.LoadingResourcePath);
            if (prefab == null || prefab.GetComponent<LoadingView>() == null)
                throw new InvalidOperationException("Loading Resources Prefab 不存在或缺少 LoadingView。");
            var instance = UnityEngine.Object.Instantiate(prefab);
            UnityEngine.Object.DontDestroyOnLoad(instance);
            m_Loading = instance.GetComponent<LoadingView>();
        }

        private void SetStage(LaunchStage stage, string message, float progress)
        {
            Stage = stage;
            m_Loading.SetProgress(message, progress);
        }

        private static async UniTask WaitAsync(AsyncOperationBase operation, CancellationToken token,
            Action update = null)
        {
            while (!operation.IsDone)
            {
                token.ThrowIfCancellationRequested();
                update?.Invoke();
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            token.ThrowIfCancellationRequested();
            if (operation.Status != EOperationStatus.Succeeded)
                throw new InvalidOperationException(operation.Error);
        }

        public void Cancel()
        {
            m_Lifetime?.Cancel();
            m_Downloader?.CancelDownload();
        }

        public void OnDestroy()
        {
            Cancel();
            CloseLoading();
            m_Lifetime?.Dispose();
            m_Lifetime = null;
        }

        private void CloseLoading()
        {
            if (m_Loading != null)
                UnityEngine.Object.Destroy(m_Loading.gameObject);
            m_Loading = null;
        }

        internal void ShutdownResources()
        {
            if (!m_OwnsYooAsset)
                return;
            YooAssets.Destroy();
            m_OwnsYooAsset = false;
        }
    }
}
