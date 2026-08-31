using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class AbilityTaskTests
    {
        private static readonly long TestAbilityId = 501;

        [Test]
        public void TaskId_UsesExecutionAndLocalValueIdentity()
        {
            long ownerId = 11L;
            var executionId = new AbilityExecutionId(ownerId, 12);
            var first = new AbilityTaskId(executionId, 13);
            var equal = new AbilityTaskId(executionId, 13);
            var otherLocal = new AbilityTaskId(executionId, 14);
            var otherExecution = new AbilityTaskId(
                new AbilityExecutionId(ownerId, 15),
                13);

            Assert.That(default(AbilityTaskId).IsValid, Is.False);
            Assert.That(first.IsValid, Is.True);
            Assert.That(first, Is.EqualTo(equal));
            Assert.That(first.GetHashCode(), Is.EqualTo(equal.GetHashCode()));
            Assert.That(first, Is.Not.EqualTo(otherLocal));
            Assert.That(first, Is.Not.EqualTo(otherExecution));
            Assert.That(first.ToString(), Does.Contain("11:12:13"));
            Assert.That(default(AbilityTaskId).ToString(), Does.Contain("Invalid"));
        }

        [Test]
        public void EndContexts_ValidateOwnerReasonPairing()
        {
            Assert.That(default(AbilityTaskEndContext).IsValid, Is.False);
            Assert.That(new AbilityTaskEndContext(
                AbilityTaskEndReason.Completed).IsValid, Is.True);
            Assert.That(new AbilityTaskEndContext(
                AbilityTaskEndReason.OwnerEnded).IsValid, Is.False);
            Assert.That(new AbilityTaskEndContext(
                AbilityTaskEndReason.Completed,
                AbilityEndReason.Interrupted).IsValid, Is.False);
            Assert.That(new AbilityTaskEndContext(
                AbilityTaskEndReason.OwnerEnded,
                AbilityEndReason.Interrupted).IsValid, Is.True);
            Assert.That(new AbilityTaskEndContext(
                (AbilityTaskEndReason)999).IsValid, Is.False);
            Assert.That(new AbilityTaskEndContext(
                AbilityTaskEndReason.OwnerEnded,
                (AbilityEndReason)999).IsValid, Is.False);
        }

        [Test]
        public void StartTask_RegistersBeforeStartAndAllocatesSequentialIds()
        {
            TestHarness harness = CreateHarness();
            var first = new RecordingTask("First");
            var second = new RecordingTask("Second");

            AbilityTaskId firstResult =
                harness.Execution.StartTaskForTest(first);
            AbilityTaskId secondResult =
                harness.Execution.StartTaskForTest(second);

            Assert.That(firstResult.IsValid, Is.True);
            Assert.That(firstResult.IsValid, Is.True);
            Assert.That(firstResult.ExecutionId,
                Is.EqualTo(harness.ExecutionId));
            Assert.That(firstResult.LocalValue, Is.EqualTo(1));
            Assert.That(secondResult.LocalValue, Is.EqualTo(2));
            Assert.That(first.StateObservedInOnStart,
                Is.EqualTo(AbilityTaskState.Running));
            Assert.That(first.HadOwnerInOnStart, Is.True);
            Assert.That(first.StartCount, Is.EqualTo(1));
        }

        [Test]
        public void StartTask_PreRegistrationFailureDoesNotConsumeId()
        {
            TestHarness harness = CreateHarness();

            Assert.Throws<ArgumentNullException>(() =>
                harness.Execution.StartTaskForTest(null));
            AbilityTaskId success =
                harness.Execution.StartTaskForTest(
                    new RecordingTask("Valid"));

            Assert.That(success.LocalValue, Is.EqualTo(1));
        }

        [Test]
        public void StartTask_RejectsOwnedAndEndedInstances()
        {
            TestHarness firstHarness = CreateHarness();
            TestHarness secondHarness = CreateHarness();
            var task = new RecordingTask("Shared");
            firstHarness.Execution.StartTaskForTest(task);

            Assert.Throws<InvalidOperationException>(() =>
                secondHarness.Execution.StartTaskForTest(task));

            Assert.That(task.RequestComplete(), Is.True);
            Assert.Throws<InvalidOperationException>(() =>
                firstHarness.Execution.StartTaskForTest(task));
        }

        [Test]
        public void StartTask_OverflowDoesNotAttachTask()
        {
            TestHarness harness = CreateHarness();
            SetPrivateField(
                harness.Execution,
                "m_NextAbilityTaskLocalValue",
                0UL);
            var task = new RecordingTask("Overflow");

            Assert.Throws<OverflowException>(() =>
                harness.Execution.StartTaskForTest(task));

            Assert.That(task.Id.IsValid, Is.False);
            Assert.That(task.HasOwner, Is.False);
        }

        [TestCase(TaskStartBehavior.Complete, AbilityTaskEndReason.Completed)]
        [TestCase(TaskStartBehavior.Cancel, AbilityTaskEndReason.Cancelled)]
        [TestCase(TaskStartBehavior.Fail, AbilityTaskEndReason.Failed)]
        public void OnStart_CanEndSynchronously(
            TaskStartBehavior behavior,
            AbilityTaskEndReason expectedReason)
        {
            TestHarness harness = CreateHarness();
            var task = new RecordingTask("Instant", startBehavior: behavior);

            AbilityTaskId result =
                harness.Execution.StartTaskForTest(task);

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.IsValid, Is.True);
            Assert.That(task.State, Is.EqualTo(AbilityTaskState.Ended));
            Assert.That(task.EndReason, Is.EqualTo(expectedReason));
            Assert.That(task.HasOwner, Is.False);
            Assert.That(harness.Execution.Notifications.Count, Is.EqualTo(1));
            Assert.That(harness.Execution.Notifications[0].EndReason,
                Is.EqualTo(expectedReason));
        }

        [Test]
        public void OnStart_ExceptionFailsTaskAndEndsExecution()
        {
            TestHarness harness = CreateHarness();
            var task = new RecordingTask(
                "ThrowingStart",
                startBehavior: TaskStartBehavior.Throw);

            Assert.Throws<InvalidOperationException>(() =>
                harness.Execution.StartTaskForTest(task));

            Assert.That(task.Id.LocalValue, Is.EqualTo(1));
            Assert.That(task.State, Is.EqualTo(AbilityTaskState.Ended));
            Assert.That(task.EndReason, Is.EqualTo(AbilityTaskEndReason.Failed));
            Assert.That(task.HasOwner, Is.False);
            Assert.That(harness.Execution.Notifications, Is.Empty);
            Assert.That(harness.Execution.EndReason,
                Is.EqualTo(AbilityEndReason.InternalError));
            Assert.That(harness.Component.HasActiveAbility, Is.False);
        }

        [Test]
        public void OnStart_CompleteThenThrowPreservesTaskReasonButEndsExecution()
        {
            TestHarness harness = CreateHarness();
            var task = new RecordingTask(
                "CompleteThenThrow",
                startBehavior: TaskStartBehavior.CompleteThenThrow);

            Assert.Throws<InvalidOperationException>(() =>
                harness.Execution.StartTaskForTest(task));

            Assert.That(task.EndReason,
                Is.EqualTo(AbilityTaskEndReason.Completed));
            Assert.That(harness.Execution.Notifications.Count, Is.EqualTo(1));
            Assert.That(harness.Execution.EndReason,
                Is.EqualTo(AbilityEndReason.InternalError));
        }

        [Test]
        public void Tick_DrivesTasksInStartOrderBeforeExecution()
        {
            var order = new List<string>();
            TestHarness harness = CreateHarness();
            harness.Execution.TickCallback = (_, __) => order.Add("Execution");
            harness.Execution.StartTaskForTest(
                new RecordingTask("First", tickOrder: order));
            harness.Execution.StartTaskForTest(
                new RecordingTask("Second", tickOrder: order));

            harness.Component.Tick(0.25f);

            Assert.That(order,
                Is.EqualTo(new[] { "First", "Second", "Execution" }));
        }

        [Test]
        public void Tick_ForwardsZeroToEveryRunningTask()
        {
            TestHarness harness = CreateHarness();
            var first = new RecordingTask("First");
            var second = new RecordingTask("Second");
            harness.Execution.StartTaskForTest(first);
            harness.Execution.StartTaskForTest(second);

            harness.Component.Tick(0f);

            Assert.That(first.TickValues, Is.EqualTo(new[] { 0f }));
            Assert.That(second.TickValues, Is.EqualTo(new[] { 0f }));
        }

        [Test]
        public void Tick_TaskCompletionDoesNotSkipFollowingTask()
        {
            TestHarness harness = CreateHarness();
            var completing = new RecordingTask(
                "Completing",
                tickBehavior: TaskTickBehavior.Complete);
            var following = new RecordingTask("Following");
            harness.Execution.StartTaskForTest(completing);
            harness.Execution.StartTaskForTest(following);

            harness.Component.Tick(0.1f);

            Assert.That(completing.TickCount, Is.EqualTo(1));
            Assert.That(following.TickCount, Is.EqualTo(1));
            Assert.That(completing.State, Is.EqualTo(AbilityTaskState.Ended));
            Assert.That(following.State, Is.EqualTo(AbilityTaskState.Running));
        }

        [Test]
        public void Tick_TaskAddedFromNotificationStartsTickingNextFrame()
        {
            var order = new List<string>();
            TestHarness harness = CreateHarness();
            var first = new RecordingTask(
                "First",
                tickBehavior: TaskTickBehavior.Complete,
                tickOrder: order);
            var second = new RecordingTask("Second", tickOrder: order);
            harness.Execution.TaskEndedCallback = (execution, context) =>
            {
                if (context.TaskId == first.Id)
                {
                    execution.StartTaskForTest(second);
                }
            };
            harness.Execution.StartTaskForTest(first);

            harness.Component.Tick(0.1f);
            Assert.That(order, Is.EqualTo(new[] { "First" }));
            Assert.That(second.TickCount, Is.EqualTo(0));

            harness.Component.Tick(0.1f);
            Assert.That(order, Is.EqualTo(new[] { "First", "Second" }));
        }

        [Test]
        public void Tick_NotificationCanCancelTaskBeforeItsTurn()
        {
            TestHarness harness = CreateHarness();
            var first = new RecordingTask(
                "First",
                tickBehavior: TaskTickBehavior.Complete);
            var second = new RecordingTask("Second");
            harness.Execution.TaskEndedCallback = (execution, context) =>
            {
                if (context.TaskId == first.Id)
                {
                    execution.TryCancelTaskForTest(second.Id, out _);
                }
            };
            harness.Execution.StartTaskForTest(first);
            harness.Execution.StartTaskForTest(second);

            harness.Component.Tick(0.1f);

            Assert.That(first.TickCount, Is.EqualTo(1));
            Assert.That(second.TickCount, Is.EqualTo(0));
            Assert.That(second.EndReason,
                Is.EqualTo(AbilityTaskEndReason.Cancelled));
        }

        [Test]
        public void Tick_NotificationCanEndExecutionAndStopRemainingWork()
        {
            TestHarness harness = CreateHarness();
            var first = new RecordingTask(
                "First",
                tickBehavior: TaskTickBehavior.Complete);
            var second = new RecordingTask("Second");
            harness.Execution.TaskEndedCallback = (execution, context) =>
            {
                if (context.TaskId == first.Id)
                {
                    execution.EndForTest(AbilityEndReason.Completed);
                }
            };
            harness.Execution.StartTaskForTest(first);
            harness.Execution.StartTaskForTest(second);

            harness.Component.Tick(0.1f);

            Assert.That(second.TickCount, Is.EqualTo(0));
            Assert.That(second.EndReason,
                Is.EqualTo(AbilityTaskEndReason.OwnerEnded));
            Assert.That(harness.Execution.TickCount, Is.EqualTo(0));
            Assert.That(harness.Component.HasActiveAbility, Is.False);
        }

        [Test]
        public void Tick_ExceptionFailsTaskAndEndsExecutionWithoutNotification()
        {
            TestHarness harness = CreateHarness();
            var throwing = new RecordingTask(
                "Throwing",
                tickBehavior: TaskTickBehavior.Throw);
            var remaining = new RecordingTask("Remaining");
            harness.Execution.StartTaskForTest(throwing);
            harness.Execution.StartTaskForTest(remaining);

            Assert.DoesNotThrow(() => harness.Component.Tick(0.1f));

            Assert.That(throwing.EndReason,
                Is.EqualTo(AbilityTaskEndReason.Failed));
            Assert.That(remaining.EndReason,
                Is.EqualTo(AbilityTaskEndReason.OwnerEnded));
            Assert.That(harness.Execution.Notifications, Is.Empty);
            Assert.That(harness.Execution.EndReason,
                Is.EqualTo(AbilityEndReason.InternalError));
        }

        [Test]
        public void Tick_ReentryDoesNotTickTaskTwice()
        {
            TestHarness harness = CreateHarness();
            var task = new RecordingTask(
                "Reentrant",
                tickBehavior: TaskTickBehavior.Reenter);
            harness.Execution.StartTaskForTest(task);

            harness.Component.Tick(0.1f);

            Assert.That(task.TickCount, Is.EqualTo(1));
            Assert.That(task.State, Is.EqualTo(AbilityTaskState.Running));
        }

        [Test]
        public void ExplicitFailureNotifiesButDoesNotEndExecution()
        {
            TestHarness harness = CreateHarness();
            var task = new RecordingTask("Failing");
            harness.Execution.StartTaskForTest(task);

            bool failed = task.RequestFail();

            Assert.That(failed, Is.True);
            Assert.That(task.EndReason, Is.EqualTo(AbilityTaskEndReason.Failed));
            Assert.That(harness.Execution.Notifications.Count, Is.EqualTo(1));
            Assert.That(harness.Execution.State,
                Is.EqualTo(AbilityExecutionState.Running));
            Assert.That(harness.Component.HasActiveAbility, Is.True);
        }

        [Test]
        public void CancelTask_ReturnsStructuredValidationErrors()
        {
            TestHarness harness = CreateHarness();
            var task = new RecordingTask("Current");
            harness.Execution.StartTaskForTest(task);
            var otherExecutionId = new AbilityExecutionId(
                harness.ExecutionId.OwnerId,
                harness.ExecutionId.LocalValue + 1);

            Assert.That(harness.Execution.TryCancelTaskForTest(
                default, out _), Is.False);
            Assert.That(harness.Execution.TryCancelTaskForTest(
                new AbilityTaskId(otherExecutionId, 1), out _), Is.False);
            Assert.That(harness.Execution.TryCancelTaskForTest(
                new AbilityTaskId(harness.ExecutionId, 999), out _), Is.False);
            Assert.That(task.State, Is.EqualTo(AbilityTaskState.Running));
        }

        [Test]
        public void CancelTask_SucceedsAndReturnsEndedContext()
        {
            TestHarness harness = CreateHarness();
            var task = new RecordingTask("CancelMe");
            AbilityTaskId start =
                harness.Execution.StartTaskForTest(task);

            bool result = harness.Execution.TryCancelTaskForTest(
                start,
                out AbilityTaskEndedContext endedTask);

            Assert.That(result, Is.True);
            Assert.That(endedTask.TaskId, Is.EqualTo(start));
            Assert.That(endedTask.EndReason,
                Is.EqualTo(AbilityTaskEndReason.Cancelled));
            Assert.That(task.State, Is.EqualTo(AbilityTaskState.Ended));
            Assert.That(task.HasOwner, Is.False);
            Assert.That(task.StateObservedInOnEnd,
                Is.EqualTo(AbilityTaskState.Ending));
            Assert.That(task.HadOwnerInOnEnd, Is.True);
        }

        [Test]
        public void CancelTask_DuringTickSeesEndedPlaceholderAsNotRunning()
        {
            TestHarness harness = CreateHarness();
            var task = new RecordingTask(
                "Complete",
                tickBehavior: TaskTickBehavior.Complete);
            Boolean observed = default;
            harness.Execution.TaskEndedCallback = (execution, context) =>
            {
                observed = execution.TryCancelTaskForTest(
                    context.TaskId,
                    out _);
            };
            harness.Execution.StartTaskForTest(task);

            harness.Component.Tick(0.1f);

            Assert.That(observed, Is.False);
        }

        [Test]
        public void EndedTaskCannotIssueAnotherEndRequest()
        {
            TestHarness harness = CreateHarness();
            var task = new RecordingTask("Ended");
            harness.Execution.StartTaskForTest(task);
            Assert.That(task.RequestComplete(), Is.True);

            Assert.That(task.RequestComplete(), Is.False);
            Assert.That(task.RequestCancel(), Is.False);
            Assert.That(task.RequestFail(), Is.False);
            Assert.That(harness.Execution.Notifications.Count, Is.EqualTo(1));
        }

        [Test]
        public void EndAbility_CleansTasksInReverseStartOrder()
        {
            var endOrder = new List<string>();
            TestHarness harness = CreateHarness();
            var first = new RecordingTask("First", endOrder: endOrder);
            var second = new RecordingTask("Second", endOrder: endOrder);
            var third = new RecordingTask("Third", endOrder: endOrder);
            harness.Execution.StartTaskForTest(first);
            harness.Execution.StartTaskForTest(second);
            harness.Execution.StartTaskForTest(third);

            AbilityExecutionSnapshot result = harness.Component.EndAbility(
                harness.ExecutionId,
                AbilityEndReason.Interrupted);

            Assert.That(result.IsValid, Is.True);
            Assert.That(endOrder,
                Is.EqualTo(new[] { "Third", "Second", "First" }));
            AssertOwnerEnded(first, AbilityEndReason.Interrupted);
            AssertOwnerEnded(second, AbilityEndReason.Interrupted);
            AssertOwnerEnded(third, AbilityEndReason.Interrupted);
            Assert.That(harness.Execution.Notifications, Is.Empty);
        }

        [Test]
        public void EndAbility_TaskCleanupExceptionDoesNotBlockRemainingCleanup()
        {
            var endOrder = new List<string>();
            TestHarness harness = CreateHarness();
            var first = new RecordingTask("First", endOrder: endOrder);
            var throwing = new RecordingTask(
                "Throwing",
                throwOnEnd: true,
                endOrder: endOrder);
            var third = new RecordingTask("Third", endOrder: endOrder);
            harness.Execution.StartTaskForTest(first);
            harness.Execution.StartTaskForTest(throwing);
            harness.Execution.StartTaskForTest(third);

            AbilityExecutionSnapshot result = harness.Component.EndAbility(
                harness.ExecutionId,
                AbilityEndReason.Completed);

            Assert.That(result.IsValid, Is.True);
            Assert.That(endOrder,
                Is.EqualTo(new[] { "Third", "Throwing", "First" }));
            Assert.That(throwing.State, Is.EqualTo(AbilityTaskState.Ended));
            Assert.That(first.HasOwner, Is.False);
            Assert.That(throwing.HasOwner, Is.False);
            Assert.That(third.HasOwner, Is.False);
        }

        [TestCase(false, AbilityEndReason.AbilityRemoved)]
        [TestCase(true, AbilityEndReason.OwnerShutdown)]
        public void RemoveAndShutdown_ForwardOwnerReasonToTasks(
            bool shutdown,
            AbilityEndReason expectedReason)
        {
            TestHarness harness = CreateHarness();
            var task = new RecordingTask("Owned");
            harness.Execution.StartTaskForTest(task);

            if (shutdown)
            {
                harness.Component.Shutdown();
            }
            else
            {
                harness.Component.RemoveAbility(harness.GrantHandle);
            }

            AssertOwnerEnded(task, expectedReason);
            Assert.That(harness.Execution.Notifications, Is.Empty);
        }

        [Test]
        public void ExecutionOnEndRunsAfterEveryTaskIsEndedAndDetached()
        {
            TestHarness harness = CreateHarness();
            var first = new RecordingTask("First");
            var second = new RecordingTask("Second");
            harness.Execution.StartTaskForTest(first);
            harness.Execution.StartTaskForTest(second);
            bool observedClean = false;
            harness.Execution.EndCallback = (_, __) =>
            {
                observedClean =
                    first.State == AbilityTaskState.Ended &&
                    second.State == AbilityTaskState.Ended &&
                    !first.HasOwner &&
                    !second.HasOwner;
            };

            harness.Component.EndAbility(
                harness.ExecutionId,
                AbilityEndReason.Completed);

            Assert.That(observedClean, Is.True);
        }

        [Test]
        public void TaskCleanupErrorIsReportedToNotificationWithoutEndingAbility()
        {
            TestHarness harness = CreateHarness();
            var task = new RecordingTask("CleanupError", throwOnEnd: true);
            harness.Execution.StartTaskForTest(task);

            bool completed = task.RequestComplete();

            Assert.That(completed, Is.True);
            Assert.That(harness.Execution.Notifications.Count, Is.EqualTo(1));
            Assert.That(
                harness.Execution.Notifications[0].HadCleanupError,
                Is.True);
            Assert.That(harness.Execution.State,
                Is.EqualTo(AbilityExecutionState.Running));
        }

        [Test]
        public void OnTaskEndedCanStartAndCancelOtherTasks()
        {
            TestHarness harness = CreateHarness();
            var first = new RecordingTask("First");
            var cancelled = new RecordingTask("Cancelled");
            var next = new RecordingTask("Next");
            harness.Execution.StartTaskForTest(first);
            harness.Execution.StartTaskForTest(cancelled);
            harness.Execution.TaskEndedCallback = (execution, context) =>
            {
                if (context.TaskId == first.Id)
                {
                    execution.TryCancelTaskForTest(cancelled.Id, out _);
                    execution.StartTaskForTest(next);
                }
            };

            Assert.That(first.RequestComplete(), Is.True);

            Assert.That(cancelled.EndReason,
                Is.EqualTo(AbilityTaskEndReason.Cancelled));
            Assert.That(next.State, Is.EqualTo(AbilityTaskState.Running));
            Assert.That(next.Id.LocalValue, Is.EqualTo(3));
        }

        [Test]
        public void OnTaskEndedExceptionEndsExecutionWithInternalError()
        {
            TestHarness harness = CreateHarness();
            var completed = new RecordingTask("Completed");
            var remaining = new RecordingTask("Remaining");
            harness.Execution.StartTaskForTest(completed);
            harness.Execution.StartTaskForTest(remaining);
            harness.Execution.ThrowOnTaskEnded = true;

            Assert.DoesNotThrow(() => completed.RequestComplete());

            Assert.That(completed.EndReason,
                Is.EqualTo(AbilityTaskEndReason.Completed));
            AssertOwnerEnded(remaining, AbilityEndReason.InternalError);
            Assert.That(harness.Execution.EndReason,
                Is.EqualTo(AbilityEndReason.InternalError));
            Assert.That(harness.Component.HasActiveAbility, Is.False);
        }

        [Test]
        public void StartTaskDuringExecutionOnEndIsRejected()
        {
            TestHarness harness = CreateHarness();
            bool rejected = false;
            var lateTask = new RecordingTask("Late");
            harness.Execution.EndCallback = (execution, _) =>
            {
                try
                {
                    execution.StartTaskForTest(lateTask);
                }
                catch (InvalidOperationException)
                {
                    rejected = true;
                }
            };

            harness.Component.EndAbility(
                harness.ExecutionId,
                AbilityEndReason.Completed);

            Assert.That(rejected, Is.True);
            Assert.That(lateTask.Id.IsValid, Is.False);
        }

        [Test]
        public void ExecutionStartExceptionCleansTaskCreatedInOnStart()
        {
            var task = new RecordingTask("StartedBeforeFailure");
            var factory = new HarnessFactory(
                execution => execution.StartTaskForTest(task),
                throwAfterOnStart: true);
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(
                CreateDefinition(factory));

            ExecuteAbilityError result = component.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That(result,
                Is.EqualTo(ExecuteAbilityError.ExecutionStartFailed));
            AssertOwnerEnded(task, AbilityEndReason.InternalError);
            Assert.That(task.HasOwner, Is.False);
            Assert.That(component.HasActiveAbility, Is.False);
        }

        [Test]
        public void DefaultTaskResultsAreFailuresWithoutIdentity()
        {
            AbilityTaskId start = default;
            Boolean cancel = default;
            AbilityTaskEndedContext end = default;

            Assert.That(start.IsValid, Is.False);
            Assert.That(start.IsValid, Is.False);
            Assert.That(cancel, Is.False);
            Assert.That(end.IsValid, Is.False);
        }

        private static TestHarness CreateHarness()
        {
            var factory = new HarnessFactory();
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(
                CreateDefinition(factory));
            Assert.That(grant.IsValid, Is.True);
            ExecuteAbilityError activate =
                component.TryExecuteAbility(grant, out AbilityExecutionId activateId);
            Assert.That((activate==ExecuteAbilityError.None), Is.True, activate.ToString());
            return new TestHarness(
                component,
                grant,
                activateId,
                factory.LastExecution);
        }

        private static AbilityDefinition CreateDefinition(
            IAbilityExecutionFactory factory)
        {
            return new TestAbilityDefinition(
                TestAbilityId,
                "AbilityTaskTest",
                1,
                factory);
        }

        private static AbilitySystemComponent CreateComponent()
        {
            GameplayTagRegistry registry = GameplayTagRegistry.Create(
                Array.Empty<IGameplayTagDefinition>());
            AbilitySystemComponent component = AbilitySystemComponent.Create(
                registry,
                Array.Empty<IAttributeDefinition>());
            Assert.That(component, Is.Not.Null);
            return component;
        }

        private static void AssertOwnerEnded(
            RecordingTask task,
            AbilityEndReason ownerReason)
        {
            Assert.That(task.State, Is.EqualTo(AbilityTaskState.Ended));
            Assert.That(task.EndReason,
                Is.EqualTo(AbilityTaskEndReason.OwnerEnded));
            Assert.That(task.LastEndContext.OwnerEndReason,
                Is.EqualTo(ownerReason));
            Assert.That(task.StateObservedInOnEnd,
                Is.EqualTo(AbilityTaskState.Ending));
            Assert.That(task.HadOwnerInOnEnd, Is.True);
            Assert.That(task.HasOwner, Is.False);
        }

        private static void SetPrivateField(
            object owner,
            string fieldName,
            object value)
        {
            FieldInfo field = typeof(AbilityExecution).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(owner, value);
        }

        private readonly struct TestHarness
        {
            internal TestHarness(
                AbilitySystemComponent component,
                AbilitySpecHandle grantHandle,
                AbilityExecutionId executionId,
                HarnessExecution execution)
            {
                Component = component;
                GrantHandle = grantHandle;
                ExecutionId = executionId;
                Execution = execution;
            }

            internal AbilitySystemComponent Component { get; }

            internal AbilitySpecHandle GrantHandle { get; }

            internal AbilityExecutionId ExecutionId { get; }

            internal HarnessExecution Execution { get; }
        }

        private sealed class HarnessFactory : IAbilityExecutionFactory
        {
            private readonly Action<HarnessExecution> _onStart;
            private readonly bool _throwAfterOnStart;

            internal HarnessFactory(
                Action<HarnessExecution> onStart = null,
                bool throwAfterOnStart = false)
            {
                _onStart = onStart;
                _throwAfterOnStart = throwAfterOnStart;
            }

            internal HarnessExecution LastExecution { get; private set; }

            public bool TryCreate(
                in AbilityExecutionCreationContext context,
                out AbilityExecution execution)
            {
                LastExecution = new HarnessExecution(
                    context,
                    _onStart,
                    _throwAfterOnStart);
                execution = LastExecution;
                return true;
            }
        }

        private sealed class HarnessExecution : AbilityExecution
        {
            private readonly Action<HarnessExecution> _onStart;
            private readonly bool _throwAfterOnStart;

            internal HarnessExecution(
                in AbilityExecutionCreationContext context,
                Action<HarnessExecution> onStart,
                bool throwAfterOnStart)
                : base(context)
            {
                _onStart = onStart;
                _throwAfterOnStart = throwAfterOnStart;
                Notifications = new List<AbilityTaskEndedContext>();
            }

            internal List<AbilityTaskEndedContext> Notifications { get; }

            internal Action<HarnessExecution, float> TickCallback { get; set; }

            internal Action<HarnessExecution, AbilityTaskEndedContext>
                TaskEndedCallback { get; set; }

            internal Action<HarnessExecution, AbilityEndReason> EndCallback
            {
                get;
                set;
            }

            internal bool ThrowOnTaskEnded { get; set; }

            internal int TickCount { get; private set; }

            internal AbilityTaskId StartTaskForTest(AbilityTask task)
            {
                return StartTask(task);
            }

            internal bool TryCancelTaskForTest(
                AbilityTaskId taskId,
                out AbilityTaskEndedContext endedTask)
            {
                return TryCancelTask(taskId, out endedTask);
            }

            internal bool EndForTest(AbilityEndReason reason)
            {
                return TryEndAbility(reason);
            }

            protected override void OnStart()
            {
                _onStart?.Invoke(this);
                if (_throwAfterOnStart)
                {
                    throw new InvalidOperationException(
                        "Execution start failed after creating a Task.");
                }
            }

            protected override void OnTick(float deltaTime)
            {
                TickCount++;
                TickCallback?.Invoke(this, deltaTime);
            }

            protected override void OnTaskEnded(
                in AbilityTaskEndedContext context)
            {
                Notifications.Add(context);
                TaskEndedCallback?.Invoke(this, context);
                if (ThrowOnTaskEnded)
                {
                    throw new InvalidOperationException(
                        "Task notification failed.");
                }
            }

            protected override void OnEnd(AbilityEndReason reason)
            {
                EndCallback?.Invoke(this, reason);
            }
        }

        internal enum TaskStartBehavior
        {
            None,
            Complete,
            Cancel,
            Fail,
            Throw,
            CompleteThenThrow,
        }

        private enum TaskTickBehavior
        {
            None,
            Complete,
            Throw,
            Reenter,
        }

        private sealed class RecordingTask : AbilityTask
        {
            private readonly string _name;
            private readonly TaskStartBehavior _startBehavior;
            private readonly TaskTickBehavior _tickBehavior;
            private readonly bool _throwOnEnd;
            private readonly List<string> _tickOrder;
            private readonly List<string> _endOrder;

            internal RecordingTask(
                string name,
                TaskStartBehavior startBehavior = TaskStartBehavior.None,
                TaskTickBehavior tickBehavior = TaskTickBehavior.None,
                bool throwOnEnd = false,
                List<string> tickOrder = null,
                List<string> endOrder = null)
            {
                _name = name;
                _startBehavior = startBehavior;
                _tickBehavior = tickBehavior;
                _throwOnEnd = throwOnEnd;
                _tickOrder = tickOrder;
                _endOrder = endOrder;
                TickValues = new List<float>();
            }

            internal int StartCount { get; private set; }

            internal AbilityTaskState StateObservedInOnStart { get; private set; }

            internal bool HadOwnerInOnStart { get; private set; }

            internal int TickCount { get; private set; }

            internal List<float> TickValues { get; }

            internal int EndCount { get; private set; }

            internal AbilityTaskEndContext LastEndContext { get; private set; }

            internal AbilityTaskState StateObservedInOnEnd { get; private set; }

            internal bool HadOwnerInOnEnd { get; private set; }

            internal bool RequestComplete()
            {
                return TryCompleteTask();
            }

            internal bool RequestCancel()
            {
                return TryCancelTask();
            }

            internal bool RequestFail()
            {
                return TryFailTask();
            }

            protected override void OnStart()
            {
                StartCount++;
                StateObservedInOnStart = State;
                HadOwnerInOnStart = HasOwner;
                switch (_startBehavior)
                {
                    case TaskStartBehavior.Complete:
                        TryCompleteTask();
                        return;
                    case TaskStartBehavior.Cancel:
                        TryCancelTask();
                        return;
                    case TaskStartBehavior.Fail:
                        TryFailTask();
                        return;
                    case TaskStartBehavior.Throw:
                        throw new InvalidOperationException("Task start failed.");
                    case TaskStartBehavior.CompleteThenThrow:
                        TryCompleteTask();
                        throw new InvalidOperationException(
                            "Task failed after completion.");
                }
            }

            protected override void OnTick(float deltaTime)
            {
                TickCount++;
                TickValues.Add(deltaTime);
                _tickOrder?.Add(_name);
                switch (_tickBehavior)
                {
                    case TaskTickBehavior.Complete:
                        TryCompleteTask();
                        return;
                    case TaskTickBehavior.Throw:
                        throw new InvalidOperationException("Task tick failed.");
                    case TaskTickBehavior.Reenter:
                        Tick(deltaTime);
                        return;
                }
            }

            protected override void OnEnd(
                in AbilityTaskEndContext context)
            {
                EndCount++;
                LastEndContext = context;
                StateObservedInOnEnd = State;
                HadOwnerInOnEnd = HasOwner;
                _endOrder?.Add(_name);
                if (_throwOnEnd)
                {
                    throw new InvalidOperationException("Task cleanup failed.");
                }
            }
        }
    }
}
