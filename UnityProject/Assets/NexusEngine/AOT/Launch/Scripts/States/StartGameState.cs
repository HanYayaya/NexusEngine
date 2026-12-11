using NexusEngine.UI;
using UnityEngine;

namespace NexusEngine.Launch
{
    /// <summary>
    /// 关闭启动界面，完成游戏启动。
    /// </summary>
    public sealed class StartGameState : FsmState<LaunchComponent>
    {
        protected internal override void OnEnter(Fsm<LaunchComponent> fsm)
        {
            var launch = fsm.Owner;
            var ui = launch.UI;
            ui.Close<LaunchTips>();
            ui.Close<LaunchWindow>();
            launch.Window = null;

            Debug.Log("游戏启动完成");
            
            fsm.Owner.Dispose();
        }
    }
}
