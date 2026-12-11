using Cysharp.Threading.Tasks;
using NexusEngine.UI;
using UnityEngine;
using YooAsset;

namespace NexusEngine.Launch
{
    /// <summary>
    /// 获取资源版本并更新资源清单，根据运行模式决定是否进入批量下载流程。
    /// </summary>
    public sealed class UpdateManifestState : FsmState<LaunchComponent>
    {
        private bool m_Updated;

        protected internal override void OnEnter(Fsm<LaunchComponent> fsm)
        {
            m_Updated = false;
            UpdateManifestAsync(fsm).Forget(Debug.LogException);
        }

        protected internal override void OnUpdate(Fsm<LaunchComponent> fsm, float elapseSeconds, float realElapseSeconds)
        {
            if (!m_Updated) return;

            var settings = fsm.Owner.Settings;
#if UNITY_EDITOR
            if (settings.SimulateInEditor)
            {
                fsm.ChangeState<PreloadResourcesState>();
                return;
            }
#endif

            if (settings.PlayerMode == EPlayMode.HostPlayMode && !settings.UpdatableWhilePlaying)
            {
                fsm.ChangeState<CreateDownloaderState>();
            }
            else
            {
                fsm.ChangeState<PreloadResourcesState>();
            }
        }

        private async UniTask UpdateManifestAsync(Fsm<LaunchComponent> fsm)
        {
            var launch = fsm.Owner;
            var ui = launch.UI;
            var window = launch.Window;
            
            window.SetStatus("正在获取资源版本...");

            var versionOperation = launch.Package.RequestPackageVersionAsync();
            await versionOperation;
            if (versionOperation.Status != EOperationStatus.Succeeded)
            {
                await ShowFailureAsync(fsm, ui, window, $"获取资源版本失败：{versionOperation.Error}");
                return;
            }

            window.SetStatus("正在更新资源清单...");

            var options = new LoadPackageManifestOptions(versionOperation.PackageVersion, 60);
            var manifestOperation = launch.Package.LoadPackageManifestAsync(options);
            await manifestOperation;
            
            if (manifestOperation.Status != EOperationStatus.Succeeded)
            {
                await ShowFailureAsync(fsm, ui, window, $"加载资源清单失败：{manifestOperation.Error}");
                return;
            }

            Debug.Log($"资源清单更新完成，版本：{launch.Package.GetPackageVersion()}");
            
            window.SetStatus("资源清单更新完成");
            
            m_Updated = true;
        }

        private async UniTask ShowFailureAsync(Fsm<LaunchComponent> fsm, UIComponent ui, LaunchWindow window, string error)
        {
            Debug.LogError(error);
            
            window.SetStatus("资源清单更新失败");

            var tips = await ui.OpenWindowAsync<LaunchTips>();
            
            tips.Show($"资源更新失败，请重试。\n\n原因：{error}",
                "重试", () =>
                {
                    ui.Close<LaunchTips>();
                    UpdateManifestAsync(fsm).Forget(Debug.LogException);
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
