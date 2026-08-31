using System;
using TEngine;

namespace GameLogic.Combat.GAS
{
    internal abstract class AbilityTask
    {
        private AbilityExecution m_Owner;
        private bool m_IsTicking;

        protected AbilityTask()
        {
            State = AbilityTaskState.Created;
            EndReason = AbilityTaskEndReason.None;
        }

        internal AbilityTaskId Id { get; private set; }

        internal AbilityTaskState State { get; private set; }

        internal AbilityTaskEndReason EndReason { get; private set; }

        internal bool HasOwner => m_Owner != null;

        internal bool IsReadyToAttach =>
            State == AbilityTaskState.Created &&
            EndReason == AbilityTaskEndReason.None &&
            !Id.IsValid &&
            !HasOwner;

        internal bool AttachOwner(
            AbilityExecution owner,
            AbilityTaskId taskId)
        {
            if (owner == null ||
                !IsReadyToAttach ||
                !taskId.IsValid ||
                taskId.ExecutionId != owner.Id)
            {
                return false;
            }

            m_Owner = owner;
            Id = taskId;
            return true;
        }

        internal void DetachOwner()
        {
            m_Owner = null;
        }

        internal bool Start()
        {
            if (!HasOwner ||
                !Id.IsValid ||
                State != AbilityTaskState.Created)
            {
                return false;
            }

            State = AbilityTaskState.Running;
            OnStart();
            return true;
        }

        internal void Tick(float deltaTime)
        {
            if (State != AbilityTaskState.Running)
            {
                return;
            }

            if (m_IsTicking)
            {
                Log.Warning($"AbilityTask {Id} Tick cannot be re-entered.");
                return;
            }

            m_IsTicking = true;
            try
            {
                OnTick(deltaTime);
            }
            finally
            {
                m_IsTicking = false;
            }
        }

        internal AbilityTaskEndedContext End(
            in AbilityTaskEndContext context)
        {
            if (State != AbilityTaskState.Running || !context.IsValid)
            {
                throw new InvalidOperationException(
                    "Ability task cannot be ended in its current state.");
            }

            EndReason = context.EndReason;
            State = AbilityTaskState.Ending;
            bool hadCleanupError = false;
            try
            {
                OnEnd(context);
            }
            catch (Exception exception)
            {
                hadCleanupError = true;
                Log.Error($"AbilityTask {Id} cleanup failed: {exception}");
            }
            finally
            {
                State = AbilityTaskState.Ended;
            }

            var endedContext = new AbilityTaskEndedContext(
                Id,
                context,
                hadCleanupError);
            return endedContext;
        }

        protected bool TryCompleteTask()
        {
            return TryEndTask(AbilityTaskEndReason.Completed);
        }

        protected bool TryCancelTask()
        {
            return TryEndTask(AbilityTaskEndReason.Cancelled);
        }

        protected bool TryFailTask()
        {
            return TryEndTask(AbilityTaskEndReason.Failed);
        }

        protected abstract void OnStart();

        protected virtual void OnTick(float deltaTime)
        {
        }

        protected virtual void OnEnd(
            in AbilityTaskEndContext context)
        {
        }

        private bool TryEndTask(AbilityTaskEndReason reason)
        {
            return State == AbilityTaskState.Running &&
                   m_Owner != null &&
                   m_Owner.TryEndTaskFromTask(this, reason);
        }
    }
}
