using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;

namespace NexusEngine.Launch
{
    /// <summary>
    /// 清理不再使用的资源缓存。
    /// </summary>
    public sealed class ClearCacheState : FsmState<LaunchComponent>
    {
        private bool m_Completed;

        protected internal override void OnEnter(Fsm<LaunchComponent> fsm)
        {
            m_Completed = false;
            ClearCacheAsync(fsm).Forget(Debug.LogException);
        }

        protected internal override void OnUpdate(Fsm<LaunchComponent> fsm, float elapseSeconds, float realElapseSeconds)
        {
            if (m_Completed)
            {
                fsm.ChangeState<PreloadResourcesState>();
            }
        }

        private async UniTask ClearCacheAsync(Fsm<LaunchComponent> fsm)
        {
            var launch = fsm.Owner;
            var window = launch.Window;
            window.SetStatus("正在清理未使用的资源缓存...");

            var options = new ClearCacheOptions(ClearCacheMethods.ClearUnusedBundleFiles);
            var operation = launch.Package.ClearCacheAsync(options);
            await operation;

            if (operation.Status == EOperationStatus.Succeeded)
            {
                Debug.Log("资源缓存清理完成");
                window.SetStatus("资源缓存清理完成");
            }
            else
            {
                Debug.LogWarning($"资源缓存清理失败，继续启动：{operation.Error}");
                window.SetStatus("资源缓存清理未完成，继续启动...");
            }

            m_Completed = true;
        }
    }
}
