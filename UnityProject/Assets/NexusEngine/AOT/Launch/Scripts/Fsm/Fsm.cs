using System;
using System.Collections.Generic;

namespace NexusEngine.Launch
{
    public sealed class Fsm<T> : IDisposable where T : class
    {
        private readonly Dictionary<Type, FsmState<T>> m_States = new Dictionary<Type, FsmState<T>>();

        public T Owner { get; private set; }

        public FsmState<T> CurrentState { get; private set; }

        public Fsm(T owner)
        {
            Owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        public void AddState(FsmState<T> state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));

            m_States.Add(state.GetType(), state);
        }

        public void Start<TState>() where TState : FsmState<T>
        {
            if (CurrentState != null)
                throw new InvalidOperationException("状态机已经启动。");

            CurrentState = m_States[typeof(TState)];
            CurrentState.OnEnter(this);
        }

        public void ChangeState<TState>() where TState : FsmState<T>
        {
            if (CurrentState == null)
                throw new InvalidOperationException("状态机尚未启动。");

            var nextState = m_States[typeof(TState)];
            CurrentState.OnExit(this);
            CurrentState = nextState;
            CurrentState.OnEnter(this);
        }

        public void Update(float elapseSeconds, float realElapseSeconds)
        {
            CurrentState?.OnUpdate(this, elapseSeconds, realElapseSeconds);
        }

        public void Dispose()
        {
            var state = CurrentState;
            CurrentState = null;
            state?.OnExit(this);

            m_States.Clear();
            Owner = null;
        }
    }
}
