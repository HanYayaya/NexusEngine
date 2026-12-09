using System.Threading;
using Cysharp.Threading.Tasks;
using NexusEngine.Launch;
using NexusEngine.World;
using UnityEngine;
using UnityEngine.Scripting;

namespace GameLogic
{
    [Preserve]
    public sealed class GameEntry : IGameEntry
    {
        public UniTask InitializeAsync(Scene root, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // 业务生命周期归 Root 所有；后续配置、登录等初始化在此接入并等待完成。
            Scene.CreateScene(root, "Game");
            Debug.Log("GameLogic 已接管 Root，业务场景已创建。");
            return UniTask.CompletedTask;
        }
    }
}
