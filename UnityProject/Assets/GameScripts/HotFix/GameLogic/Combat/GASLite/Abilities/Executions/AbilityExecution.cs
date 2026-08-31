using System;
using System.Collections.Generic;
using TEngine;

namespace GameLogic.Combat.GAS
{
    internal abstract class AbilityExecution
    {
        private readonly List<AbilityTask> m_ActiveTasks;
        private AbilitySystemComponent m_Owner;
        private ulong m_NextAbilityTaskLocalValue;
        private bool m_IsTickingTasks;
        private bool m_IsCommitting;
        private bool m_HadTaskCleanupError;

        protected AbilityExecution(
            in AbilityExecutionCreationContext context)
        {
            Id = context.ExecutionId;
            SpecHandle = context.SpecHandle;
            Definition = context.Definition;
            AbilityLevel = context.AbilityLevel;
            State = AbilityExecutionState.Created;
            EndReason = AbilityEndReason.None;
            m_ActiveTasks = new List<AbilityTask>();
            m_NextAbilityTaskLocalValue = 1;
        }

        internal AbilityExecutionId Id { get; }

        internal AbilitySpecHandle SpecHandle { get; }

        internal AbilityDefinition Definition { get; }

        internal int AbilityLevel { get; }

        internal AbilityExecutionState State { get; private set; }

        internal AbilityEndReason EndReason { get; private set; }

        internal bool HasCommitted { get; private set; }

        internal ActiveGameplayEffectId CooldownEffectId
        {
            get;
            private set;
        }

        internal bool IsCommitInProgress => m_IsCommitting;

        internal bool HasOwner => m_Owner != null;

        internal AbilityExecutionSnapshot CreateSnapshot()
        {
            return new AbilityExecutionSnapshot(
                Id,
                SpecHandle,
                Definition,
                AbilityLevel,
                State,
                EndReason,
                HasCommitted,
                CooldownEffectId);
        }

        internal bool MatchesCreationContext(
            in AbilityExecutionCreationContext context)
        {
            return Id == context.ExecutionId &&
                   SpecHandle == context.SpecHandle &&
                   ReferenceEquals(Definition, context.Definition) &&
                   AbilityLevel == context.AbilityLevel &&
                   State == AbilityExecutionState.Created &&
                   EndReason == AbilityEndReason.None &&
                   !HasOwner;
        }

        internal bool AttachOwner(AbilitySystemComponent owner)
        {
            if (owner == null ||
                HasOwner ||
                State != AbilityExecutionState.Created ||
                owner.AbilitySystemId != Id.OwnerId ||
                owner.AbilitySystemId != SpecHandle.OwnerId)
            {
                return false;
            }

            m_Owner = owner;
            return true;
        }

        internal void DetachOwner()
        {
            m_Owner = null;
        }

        internal bool Start()
        {
            if (!HasOwner || State != AbilityExecutionState.Created)
            {
                return false;
            }

            State = AbilityExecutionState.Running;
            OnStart();
            return true;
        }

        internal void Tick(float deltaTime)
        {
            if (State != AbilityExecutionState.Running)
            {
                return;
            }

            if (m_IsTickingTasks)
            {
                Log.Warning(
                    $"AbilityExecution {Id} Task Tick cannot be re-entered.");
                return;
            }

            m_IsTickingTasks = true;
            try
            {
                int taskCountAtTickStart = m_ActiveTasks.Count;
                for (int i = 0; i < taskCountAtTickStart; i++)
                {
                    if (State != AbilityExecutionState.Running)
                    {
                        break;
                    }

                    AbilityTask task = m_ActiveTasks[i];
                    if (task.State != AbilityTaskState.Running)
                    {
                        continue;
                    }

                    try
                    {
                        task.Tick(deltaTime);
                    }
                    catch (Exception exception)
                    {
                        Log.Error(
                            $"AbilityTask {task.Id} tick failed: {exception}");
                        HandleTaskExecutionFailure(task);
                        break;
                    }
                }
            }
            finally
            {
                m_IsTickingTasks = false;
                if (State == AbilityExecutionState.Running)
                {
                    RemoveEndedTasks();
                }
            }

            if (State == AbilityExecutionState.Running)
            {
                OnTick(deltaTime);
            }
        }

        internal AbilityExecutionSnapshot End(AbilityEndReason reason)
        {
            if (State != AbilityExecutionState.Running ||
                reason == AbilityEndReason.None)
            {
                throw new InvalidOperationException(
                    "Ability execution cannot be ended in its current state.");
            }

            EndReason = reason;
            State = AbilityExecutionState.Ending;
            bool hadCleanupError = m_HadTaskCleanupError;
            try
            {
                hadCleanupError |= EndAllTasks(reason);
                OnEnd(reason);
            }
            catch (Exception exception)
            {
                hadCleanupError = true;
                Log.Error(
                    $"AbilityExecution {Id} cleanup failed: {exception}");
            }
            finally
            {
                State = AbilityExecutionState.Ended;
            }

            if (hadCleanupError)
            {
                Log.Error($"AbilityExecution {Id} cleanup completed with errors.");
            }

            return CreateSnapshot();
        }

        protected bool TryEndAbility(AbilityEndReason reason)
        {
            return State == AbilityExecutionState.Running &&
                   m_Owner != null &&
                   m_Owner.TryEndAbilityFromExecution(this, reason);
        }

        protected AbilityCommitError TryCommitAbility()
        {
            if (State != AbilityExecutionState.Running || m_Owner == null)
            {
                return AbilityCommitError.ExecutionNotRunning;
            }

            return m_Owner.TryCommitAbilityFromExecution(this);
        }

        protected ActiveGameplayEffectId ApplyGameplayEffectToTarget(
            AbilitySystemComponent target,
            GameplayEffectDefinition definition)
        {
            if (State != AbilityExecutionState.Running || m_Owner == null)
            {
                throw new InvalidOperationException(
                    "Ability execution is not running.");
            }

            return m_Owner.ApplyGameplayEffectFromExecution(
                this,
                target,
                definition);
        }

        internal bool BeginCommit()
        {
            if (State != AbilityExecutionState.Running ||
                HasCommitted ||
                m_IsCommitting)
            {
                return false;
            }

            m_IsCommitting = true;
            return true;
        }

        internal void CompleteCommit(
            ActiveGameplayEffectId cooldownEffectId)
        {
            if (!m_IsCommitting || HasCommitted)
            {
                throw new InvalidOperationException(
                    "AbilityExecution has no active Commit transaction.");
            }

            if (cooldownEffectId.IsValid &&
                cooldownEffectId.OwnerId != Id.OwnerId)
            {
                throw new InvalidOperationException(
                    "Cooldown Effect must belong to the Ability owner.");
            }

            HasCommitted = true;
            CooldownEffectId = cooldownEffectId;
        }

        internal void FinishCommit()
        {
            m_IsCommitting = false;
        }

        internal bool TryEndTaskFromTask(
            AbilityTask task,
            AbilityTaskEndReason reason)
        {
            if (State != AbilityExecutionState.Running ||
                task == null ||
                !IsTaskRequestEndReason(reason))
            {
                return false;
            }

            int taskIndex = FindTaskIndex(task);
            if (taskIndex < 0 || task.State != AbilityTaskState.Running)
            {
                return false;
            }

            return EndTaskAndNotify(task, reason, out _);
        }

        protected AbilityTaskId StartTask(AbilityTask task)
        {
            if (State != AbilityExecutionState.Running)
            {
                throw new InvalidOperationException(
                    "Ability execution is not running.");
            }

            if (task == null)
            {
                throw new ArgumentNullException(nameof(task));
            }

            if (task.HasOwner)
            {
                throw new InvalidOperationException(
                    "Ability task already belongs to an execution.");
            }

            if (!task.IsReadyToAttach)
            {
                throw new InvalidOperationException(
                    "Ability task is not ready to start.");
            }

            if (m_NextAbilityTaskLocalValue == 0)
            {
                throw new OverflowException("Ability task id overflowed.");
            }

            var taskId = new AbilityTaskId(
                Id,
                m_NextAbilityTaskLocalValue);
            if (!task.AttachOwner(this, taskId))
            {
                throw new InvalidOperationException(
                    "Ability task could not be attached to the execution.");
            }

            m_ActiveTasks.Add(task);
            AdvanceCounter(ref m_NextAbilityTaskLocalValue);
            try
            {
                if (!task.Start())
                {
                    HandleTaskExecutionFailure(task);
                    throw new InvalidOperationException(
                        "Ability task failed to start.");
                }
            }
            catch (Exception exception)
            {
                Log.Error(
                    $"AbilityTask {taskId} failed to start: {exception}");
                HandleTaskExecutionFailure(task);
                throw new InvalidOperationException(
                    "Ability task failed to start.",
                    exception);
            }

            return taskId;
        }

        protected bool TryCancelTask(
            AbilityTaskId taskId,
            out AbilityTaskEndedContext endedTask)
        {
            if (State != AbilityExecutionState.Running)
            {
                endedTask = default;
                return false;
            }

            if (!taskId.IsValid)
            {
                endedTask = default;
                return false;
            }

            if (taskId.ExecutionId != Id)
            {
                endedTask = default;
                return false;
            }

            AbilityTask task = FindTask(taskId);
            if (task == null)
            {
                endedTask = default;
                return false;
            }

            if (task.State != AbilityTaskState.Running)
            {
                endedTask = default;
                return false;
            }

            if (!EndTaskAndNotify(
                    task,
                    AbilityTaskEndReason.Cancelled,
                    out endedTask))
            {
                return false;
            }

            return true;
        }

        protected abstract void OnStart();

        protected virtual void OnTick(float deltaTime)
        {
        }

        protected virtual void OnEnd(AbilityEndReason reason)
        {
        }

        protected virtual void OnTaskEnded(
            in AbilityTaskEndedContext context)
        {
        }

        private bool EndTaskAndNotify(
            AbilityTask task,
            AbilityTaskEndReason reason,
            out AbilityTaskEndedContext endedTask)
        {
            var endContext = new AbilityTaskEndContext(reason);
            endedTask = task.End(endContext);
            m_HadTaskCleanupError |= endedTask.HadCleanupError;
            task.DetachOwner();
            if (!m_IsTickingTasks)
            {
                m_ActiveTasks.Remove(task);
            }

            if (State == AbilityExecutionState.Running)
            {
                try
                {
                    OnTaskEnded(endedTask);
                }
                catch (Exception exception)
                {
                    Log.Error(
                        $"AbilityExecution {Id} Task notification failed: " +
                        exception);
                    if (State == AbilityExecutionState.Running)
                    {
                        TryEndAbility(AbilityEndReason.InternalError);
                    }
                }
            }

            return true;
        }

        private void HandleTaskExecutionFailure(AbilityTask task)
        {
            if (task != null &&
                task.State == AbilityTaskState.Running &&
                FindTaskIndex(task) >= 0)
            {
                var endContext = new AbilityTaskEndContext(
                    AbilityTaskEndReason.Failed);
                AbilityTaskEndedContext endedTask = task.End(endContext);
                m_HadTaskCleanupError |= endedTask.HadCleanupError;

                task.DetachOwner();
                if (!m_IsTickingTasks)
                {
                    m_ActiveTasks.Remove(task);
                }
            }

            if (State == AbilityExecutionState.Running)
            {
                TryEndAbility(AbilityEndReason.InternalError);
            }
        }

        private bool EndAllTasks(AbilityEndReason ownerEndReason)
        {
            bool hadCleanupError = false;
            for (int i = m_ActiveTasks.Count - 1; i >= 0; i--)
            {
                AbilityTask task = m_ActiveTasks[i];
                if (task.State == AbilityTaskState.Running)
                {
                    var endContext = new AbilityTaskEndContext(
                        AbilityTaskEndReason.OwnerEnded,
                        ownerEndReason);
                    AbilityTaskEndedContext endedTask = task.End(endContext);
                    if (endedTask.HadCleanupError)
                    {
                        hadCleanupError = true;
                    }
                }
                else if (task.State != AbilityTaskState.Ended)
                {
                    hadCleanupError = true;
                    Log.Error(
                        $"AbilityTask {task.Id} had an invalid state during cleanup.");
                }

                task.DetachOwner();
            }

            m_ActiveTasks.Clear();
            return hadCleanupError;
        }

        private AbilityTask FindTask(AbilityTaskId taskId)
        {
            for (int i = 0; i < m_ActiveTasks.Count; i++)
            {
                AbilityTask task = m_ActiveTasks[i];
                if (task.Id == taskId)
                {
                    return task;
                }
            }

            return null;
        }

        private int FindTaskIndex(AbilityTask task)
        {
            for (int i = 0; i < m_ActiveTasks.Count; i++)
            {
                if (ReferenceEquals(m_ActiveTasks[i], task) &&
                    m_ActiveTasks[i].Id == task.Id)
                {
                    return i;
                }
            }

            return -1;
        }

        private void RemoveEndedTasks()
        {
            for (int i = m_ActiveTasks.Count - 1; i >= 0; i--)
            {
                if (m_ActiveTasks[i].State == AbilityTaskState.Ended)
                {
                    m_ActiveTasks.RemoveAt(i);
                }
            }
        }

        private static bool IsTaskRequestEndReason(AbilityTaskEndReason reason)
        {
            return reason == AbilityTaskEndReason.Completed ||
                   reason == AbilityTaskEndReason.Cancelled ||
                   reason == AbilityTaskEndReason.Failed;
        }

        private static void AdvanceCounter(ref ulong counter)
        {
            counter = counter == ulong.MaxValue ? 0 : counter + 1;
        }
    }
}
