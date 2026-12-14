using UnityEngine;

namespace NexusEngine.Launch
{
    /// <summary>
    /// 完成下载收尾，记录资源版本，随后进入缓存清理。
    /// </summary>
    public sealed class DownloadCompleteState : FsmState<LaunchComponent>
    {
        private bool m_Completed;

        protected internal override void OnEnter(Fsm<LaunchComponent> fsm)
        {
            m_Completed = false;
            Complete(fsm);
        }

        protected internal override void OnUpdate(Fsm<LaunchComponent> fsm, float elapseSeconds, float realElapseSeconds)
        {
            if (m_Completed)
            {
                fsm.ChangeState<ClearCacheState>();
            }
        }

        private void Complete(Fsm<LaunchComponent> fsm)
        {
            var launch = fsm.Owner;
            var window = launch.Window;
            window.SetProgress(1f);
            window.SetStatus("资源下载完成");

            var version = launch.Package.GetPackageVersion();
            PlayerPrefs.SetString("GAME_VERSION", version);
            PlayerPrefs.Save();
            Log.Info("资源下载完成，版本：{0}", version);

            launch.Downloader = null;
            m_Completed = true;
        }
    }
}
