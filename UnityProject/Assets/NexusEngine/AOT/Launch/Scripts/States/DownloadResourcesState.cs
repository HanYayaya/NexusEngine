using System;
using Cysharp.Threading.Tasks;
using NexusEngine.UI;
using UnityEngine;
using YooAsset;

namespace NexusEngine.Launch
{
    /// <summary>
    /// 下载启动所需资源。
    /// </summary>
    public sealed class DownloadResourcesState : FsmState<LaunchComponent>
    {
        private ResourceDownloaderOperation m_Downloader;
        private LaunchWindow m_Window;
        private double m_DownloadStartTime;
        private bool m_Downloaded;

        protected internal override void OnEnter(Fsm<LaunchComponent> fsm)
        {
            m_Downloaded = false;
            m_Downloader = fsm.Owner.Downloader;
            DownloadAsync(fsm).Forget(Debug.LogException);
        }

        protected internal override void OnUpdate(Fsm<LaunchComponent> fsm, float elapseSeconds, float realElapseSeconds)
        {
            if (m_Downloaded)
            {
                fsm.ChangeState<DownloadCompleteState>();
            }
        }

        protected internal override void OnExit(Fsm<LaunchComponent> fsm)
        {
            var downloader = m_Downloader;
            m_Downloader = null;
            m_Window = null;

            downloader.DownloadProgressChanged -= OnDownloadProgress;
            downloader.CancelDownload();
        }

        private async UniTask DownloadAsync(Fsm<LaunchComponent> fsm)
        {
            var ui = fsm.Owner.UI;
            var downloader = m_Downloader;
            m_Window = fsm.Owner.Window;
            m_Window.SetProgress(0f);
            m_Window.SetStatus("正在下载资源...");

            m_DownloadStartTime = Time.realtimeSinceStartupAsDouble;
            downloader.DownloadProgressChanged += OnDownloadProgress;
            downloader.StartDownload();
            await downloader;

            if (downloader.Status == EOperationStatus.Succeeded)
            {
                m_Window.SetProgress(1f);
                m_Window.SetStatus("资源下载完成");
                m_Downloaded = true;
                return;
            }

            Debug.LogError($"资源下载失败：{downloader.Error}");
            m_Window.SetStatus("资源下载失败");

            var tips = await ui.OpenWindowAsync<LaunchTips>();
            tips.Show($"资源下载失败，请重试。\n\n原因：{downloader.Error}",
                "重试", () =>
                {
                    ui.Close<LaunchTips>();
                    fsm.ChangeState<CreateDownloaderState>();
                },
                "退出", () =>
                {
                    ui.Close<LaunchTips>();
                    Quit();
                });
        }

        private void OnDownloadProgress(DownloadProgressChangedEventArgs args)
        {
            var currentMb = args.CurrentDownloadBytes / 1048576d;
            var totalMb = args.TotalDownloadBytes / 1048576d;
            var elapsedSeconds = Time.realtimeSinceStartupAsDouble - m_DownloadStartTime;
            var speed = elapsedSeconds > 0d ? args.CurrentDownloadBytes / elapsedSeconds : 0d;
            var remainingTime = speed > 0d
                ? TimeSpan.FromSeconds(Math.Max(0d, (args.TotalDownloadBytes - args.CurrentDownloadBytes) / speed)).ToString(@"hh\:mm\:ss")
                : "--:--:--";

            m_Window.SetProgress(args.Progress);
            m_Window.SetStatus(
                $"正在更新 {args.CurrentDownloadCount}/{args.TotalDownloadCount} ({args.Progress * 100f:F1}%)\n" +
                $"已下载 {currentMb:F1}/{totalMb:F1} MB\n" +
                $"平均速度 {speed / 1024d:F1} KB/s，预计剩余 {remainingTime}");
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
