using Cysharp.Threading.Tasks;
using NexusEngine.UI;
using UnityEngine;
using YooAsset;

namespace NexusEngine.Launch
{
    /// <summary>
    /// 创建资源下载器，检查待下载资源数量和大小，并等待下载确认。
    /// </summary>
    public sealed class CreateDownloaderState : FsmState<LaunchComponent>
    {
        private bool m_Ready;

        protected internal override void OnEnter(Fsm<LaunchComponent> fsm)
        {
            m_Ready = false;
            CreateDownloaderAsync(fsm).Forget(Debug.LogException);
        }

        protected internal override void OnUpdate(Fsm<LaunchComponent> fsm, float elapseSeconds, float realElapseSeconds)
        {
            if (!m_Ready) return;

            if (fsm.Owner.Downloader.TotalDownloadCount == 0)
            {
                fsm.ChangeState<DownloadCompleteState>();
            }
            else
            {
                fsm.ChangeState<DownloadResourcesState>();
            }
        }

        private async UniTask CreateDownloaderAsync(Fsm<LaunchComponent> fsm)
        {
            var launch = fsm.Owner;
            var ui = launch.UI;
            var window = launch.Window;
            
            window.SetStatus("正在创建资源下载器...");

            var settings = launch.Settings;
            var options = new ResourceDownloaderOptions(settings.DownloadConcurrency, settings.DownloadRetries);
            var downloader = launch.Package.CreateResourceDownloader(options);
            launch.Downloader = downloader;

            if (downloader.TotalDownloadCount == 0)
            {
                window.SetStatus("没有需要下载的资源");
                m_Ready = true;
                return;
            }

            var sizeMb = Mathf.Max(downloader.TotalDownloadBytes / 1048576f, 0.1f);
            window.SetStatus("等待确认资源下载");

            var tips = await ui.OpenWindowAsync<LaunchTips>();
            tips.Show($"发现 {downloader.TotalDownloadCount} 个资源文件需要更新，总大小 {sizeMb:F1} MB。\n是否开始下载？",
                "下载", () =>
                {
                    ui.Close<LaunchTips>();
                    m_Ready = true;
                },
                "退出", () =>
                {
                    ui.Close<LaunchTips>();
                    Quit();
                });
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
