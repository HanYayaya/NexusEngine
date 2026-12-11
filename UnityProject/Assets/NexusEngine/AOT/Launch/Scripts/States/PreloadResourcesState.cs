using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using UnityEngine;

namespace NexusEngine.Launch
{
    /// <summary>
    /// 预加载进入游戏前需要的资源。
    /// </summary>
    public sealed class PreloadResourcesState : FsmState<LaunchComponent>
    {
        private bool m_Completed;

        protected internal override void OnEnter(Fsm<LaunchComponent> fsm)
        {
            m_Completed = false;
            PreloadAsync(fsm).Forget(Debug.LogException);
        }

        protected internal override void OnUpdate(Fsm<LaunchComponent> fsm, float elapseSeconds, float realElapseSeconds)
        {
            if (m_Completed)
            {
                fsm.ChangeState<LoadAssemblyState>();
            }
        }

        private async UniTask PreloadAsync(Fsm<LaunchComponent> fsm)
        {
            var launch = fsm.Owner;
            var window = launch.Window;
            window.SetProgress(0f);
            window.SetStatus("正在预加载资源...");

#if UNITY_EDITOR
            if (launch.Settings.SimulateInEditor)
            {
                window.SetProgress(1f);
                window.SetStatus("模拟模式跳过资源预加载");
                m_Completed = true;
                return;
            }
#endif

#if UNITY_WEBGL
            var tags = new[] { "PRELOAD", "WEBGL_PRELOAD" };
#else
            var tags = new[] { "PRELOAD" };
#endif
            var resource = launch.Root.GetComponent<ResourceComponent>();
            await resource.PreloadResourcesAsync(tags, (completed, total) =>
            {
                var progress = total == 0 ? 1f : (float)completed / total;
                window.SetProgress(progress);
                window.SetStatus($"正在预加载资源 {completed}/{total} ({progress * 100f:F1}%)");
            });

            window.SetProgress(1f);
            window.SetStatus("资源预加载完成");
            m_Completed = true;
        }
    }
}
