using Cysharp.Threading.Tasks;
using NexusEngine.World;
using UnityEngine.Scripting;

namespace GameLogic
{
    [Preserve]
    public static class GameEntry
    {
        public static UniTask OnEnterGame(Scene root)
        {
            // 在此接入必要的业务初始化，返回的任务完成后才会关闭启动界面。
            return UniTask.CompletedTask;
        }
    }
}
