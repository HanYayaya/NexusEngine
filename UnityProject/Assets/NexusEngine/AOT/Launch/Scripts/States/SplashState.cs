namespace NexusEngine.Launch
{
    /// <summary>
    /// 预留启动闪屏阶段，当前在首次更新时进入资源包初始化。
    /// </summary>
    public sealed class SplashState : FsmState<LaunchComponent>
    {
        protected internal override void OnUpdate(Fsm<LaunchComponent> fsm, float elapseSeconds, float realElapseSeconds)
        {
            fsm.ChangeState<InitializePackageState>();
        }
    }
}
