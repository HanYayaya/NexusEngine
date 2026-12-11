namespace NexusEngine.Launch
{
    /// <summary>
    /// 状态通过 fsm.Owner 访问持有者，通过 fsm.ChangeState 切换状态。
    /// </summary>
    public abstract class FsmState<T> where T : class
    {
        protected internal virtual void OnEnter(Fsm<T> fsm)
        {
        }

        protected internal virtual void OnUpdate(Fsm<T> fsm, float elapseSeconds, float realElapseSeconds)
        {
        }

        protected internal virtual void OnExit(Fsm<T> fsm)
        {
        }
    }
}
