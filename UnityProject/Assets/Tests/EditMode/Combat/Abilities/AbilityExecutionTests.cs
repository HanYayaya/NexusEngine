using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class AbilityExecutionTests
    {
        private static readonly long TestAbilityId = 301;
        private static readonly long OtherAbilityId = 302;

        [Test]
        public void TryExecuteAbility_CreatesRunningOwnedExecution()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilityDefinition definition = CreateDefinition();
            AbilitySpecHandle grant = component.GrantAbility(definition, 3);

            ExecuteAbilityError execution =
                component.TryExecuteAbility(grant, out AbilityExecutionId executionId);
            AbilityExecutionSnapshot query =
                component.GetAbilityExecution(executionId);

            Assert.That(execution, Is.EqualTo(ExecuteAbilityError.None));
            Assert.That(
executionId.OwnerId,
                Is.EqualTo(component.AbilitySystemId));
            Assert.That(executionId.LocalValue, Is.EqualTo(1));
            Assert.That(query.IsValid, Is.True);
            Assert.That(query.ExecutionId, Is.EqualTo(executionId));
            Assert.That(query.SpecHandle, Is.EqualTo(grant));
            Assert.That(query.Definition, Is.SameAs(definition));
            Assert.That(query.AbilityId, Is.EqualTo(TestAbilityId));
            Assert.That(query.AbilityLevel, Is.EqualTo(3));
            Assert.That(query.State, Is.EqualTo(AbilityExecutionState.Running));
            Assert.That(query.EndReason, Is.EqualTo(AbilityEndReason.None));
            Assert.That(component.HasActiveAbility, Is.True);
        }

        [Test]
        public void TryExecuteAbility_SnapshotsLevelAtCreation()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(), 2);
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);
            AbilityExecutionSnapshot before =
                component.GetAbilityExecution(executionId);

            component.SetAbilityLevel(grant, 4);
            AbilityExecutionSnapshot after =
                component.GetAbilityExecution(executionId);

            Assert.That(before.AbilityLevel, Is.EqualTo(2));
            Assert.That(after.AbilityLevel, Is.EqualTo(2));
            Assert.That(component.GetAbilitySpec(grant).Level, Is.EqualTo(4));
        }

        [Test]
        public void TryExecuteAbility_InvalidSpecInputsDoNotConsumeId()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySystemComponent other = CreateComponent();
            AbilitySpecHandle foreignGrant = other.GrantAbility(CreateDefinition());
            var missing = new AbilitySpecHandle(component.AbilitySystemId, 999);
            AbilitySpecHandle disabled = component.GrantAbility(CreateDefinition());
            component.SetAbilityEnabled(disabled, false);

            ExecuteAbilityError invalidResult = component.TryExecuteAbility(default, out AbilityExecutionId invalidResultId);
            ExecuteAbilityError wrongOwnerResult =
                component.TryExecuteAbility(foreignGrant, out AbilityExecutionId wrongOwnerResultId);
            ExecuteAbilityError missingResult = component.TryExecuteAbility(missing, out AbilityExecutionId missingResultId);
            ExecuteAbilityError disabledResult =
                component.TryExecuteAbility(disabled, out AbilityExecutionId disabledResultId);
            component.SetAbilityEnabled(disabled, true);
            ExecuteAbilityError success = component.TryExecuteAbility(disabled, out AbilityExecutionId successId);

            Assert.That(invalidResult,
                Is.EqualTo(ExecuteAbilityError.InvalidSpecHandle));
            Assert.That(wrongOwnerResult,
                Is.EqualTo(ExecuteAbilityError.WrongOwner));
            Assert.That(missingResult,
                Is.EqualTo(ExecuteAbilityError.SpecNotFound));
            Assert.That(disabledResult,
                Is.EqualTo(ExecuteAbilityError.AbilityDisabled));
            Assert.That(successId.LocalValue, Is.EqualTo(1));
        }

        [Test]
        public void TryExecuteAbility_RemovedSpecFailsWithoutConsumingId()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle removed = component.GrantAbility(CreateDefinition());
            component.RemoveAbility(removed);

            ExecuteAbilityError failure = component.TryExecuteAbility(removed, out AbilityExecutionId failureId);
            AbilitySpecHandle replacement = component.GrantAbility(CreateDefinition());
            ExecuteAbilityError success = component.TryExecuteAbility(replacement, out AbilityExecutionId successId);

            Assert.That(failure, Is.EqualTo(ExecuteAbilityError.SpecNotFound));
            Assert.That(successId.LocalValue, Is.EqualTo(1));
        }

        [Test]
        public void TryExecuteAbility_RejectsSecondExecutionWithoutConsumingId()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle firstSpec = component.GrantAbility(CreateDefinition());
            AbilitySpecHandle secondSpec = component.GrantAbility(
                CreateDefinition(OtherAbilityId));
            ExecuteAbilityError first = component.TryExecuteAbility(firstSpec, out AbilityExecutionId firstId);

            ExecuteAbilityError blocked =
                component.TryExecuteAbility(secondSpec, out AbilityExecutionId blockedId);
            component.EndAbility(firstId, AbilityEndReason.Completed);
            ExecuteAbilityError second =
                component.TryExecuteAbility(secondSpec, out AbilityExecutionId secondId);

            Assert.That(blocked,
                Is.EqualTo(ExecuteAbilityError.AnotherAbilityActive));
            Assert.That((second==ExecuteAbilityError.None), Is.True);
            Assert.That(secondId.LocalValue, Is.EqualTo(2));
        }

        [Test]
        public void TryExecuteAbility_OverflowDoesNotCreateExecution()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            SetPrivateField(component, "m_NextAbilityExecutionLocalValue", 0UL);

            ExecuteAbilityError result = component.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That(result,
                Is.EqualTo(ExecuteAbilityError.ExecutionIdOverflow));
            Assert.That(resultId.IsValid, Is.False);
            Assert.That(component.HasActiveAbility, Is.False);
            Assert.That(GetPrivateField<AbilityExecution>(
                component,
                "m_CurrentExecution"), Is.Null);
        }

        [Test]
        public void GetCurrentAbilityExecution_ReturnsCurrentOrNotFound()
        {
            AbilitySystemComponent component = CreateComponent();
            Assert.That(component.TryGetCurrentAbilityExecution(out _), Is.False);

            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);
            Assert.That(component.TryGetCurrentAbilityExecution(
                out AbilityExecutionSnapshot current), Is.True);

            Assert.That(current.IsValid, Is.True);
            Assert.That(current.ExecutionId,
                Is.EqualTo(executionId));
        }

        [Test]
        public void GetAbilityExecution_DistinguishesHandleErrors()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySystemComponent other = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            AbilitySpecHandle otherGrant = other.GrantAbility(CreateDefinition());
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);
            ExecuteAbilityError otherExecution =
                other.TryExecuteAbility(otherGrant, out AbilityExecutionId otherExecutionId);
            var missing = new AbilityExecutionId(component.AbilitySystemId, 999);

            Assert.Throws<ArgumentException>(() =>
                component.GetAbilityExecution(default));
            Assert.Throws<ArgumentException>(() =>
                component.GetAbilityExecution(otherExecutionId));
            Assert.Throws<KeyNotFoundException>(() =>
                component.GetAbilityExecution(missing));
            Assert.That(component.GetAbilityExecution(executionId).IsValid,
                Is.True);
        }

        [Test]
        public void EndAbility_CompletedReturnsFinalSnapshotAndKeepsSpec()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(), 3);
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);
            AbilityExecutionSnapshot running =
                component.GetAbilityExecution(executionId);

            AbilityExecutionSnapshot result = component.EndAbility(
executionId,
                AbilityEndReason.Completed);

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.EndReason, Is.EqualTo(AbilityEndReason.Completed));
            Assert.That(result.State,
                Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(result.EndReason,
                Is.EqualTo(AbilityEndReason.Completed));
            Assert.That(running.State, Is.EqualTo(AbilityExecutionState.Running));
            Assert.That(running.EndReason, Is.EqualTo(AbilityEndReason.None));
            Assert.That(component.HasActiveAbility, Is.False);
            Assert.Throws<KeyNotFoundException>(() =>
                component.GetAbilityExecution(executionId));
            Assert.That(component.GetAbilitySpec(grant).IsValid, Is.True);
        }

        [TestCase(AbilityEndReason.Completed)]
        [TestCase(AbilityEndReason.Cancelled)]
        [TestCase(AbilityEndReason.Interrupted)]
        [TestCase(AbilityEndReason.AbilityRemoved)]
        [TestCase(AbilityEndReason.OwnerShutdown)]
        [TestCase(AbilityEndReason.InternalError)]
        public void EndAbility_AcceptsEveryNonNoneReason(AbilityEndReason reason)
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);

            AbilityExecutionSnapshot result = component.EndAbility(
executionId,
                reason);

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.EndReason, Is.EqualTo(reason));
            Assert.That(result.EndReason, Is.EqualTo(reason));
        }

        [TestCase(AbilityEndReason.None)]
        [TestCase((AbilityEndReason)999)]
        public void EndAbility_InvalidReasonFailsAndPreservesExecution(
            AbilityEndReason reason)
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                component.EndAbility(executionId, reason));
            Assert.That(component.HasActiveAbility, Is.True);
            Assert.That(component.GetAbilityExecution(executionId).IsValid,
                Is.True);
        }

        [Test]
        public void EndAbility_InvalidTargetsDoNotAffectCurrentExecution()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySystemComponent other = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            AbilitySpecHandle otherGrant = other.GrantAbility(CreateDefinition());
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);
            ExecuteAbilityError otherExecution =
                other.TryExecuteAbility(otherGrant, out AbilityExecutionId otherExecutionId);
            var missing = new AbilityExecutionId(component.AbilitySystemId, 999);

            Assert.Throws<ArgumentException>(() =>
                component.EndAbility(default, AbilityEndReason.Completed));
            Assert.Throws<ArgumentException>(() =>
                component.EndAbility(otherExecutionId, AbilityEndReason.Completed));
            Assert.Throws<KeyNotFoundException>(() =>
                component.EndAbility(missing, AbilityEndReason.Completed));
            Assert.That(component.TryGetCurrentAbilityExecution(
                out AbilityExecutionSnapshot current), Is.True);
            Assert.That(current.ExecutionId, Is.EqualTo(executionId));
        }

        [Test]
        public void EndAbility_RepeatedEndIsNotFoundAndIdIsNotReused()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            ExecuteAbilityError first = component.TryExecuteAbility(grant, out AbilityExecutionId firstId);
            component.EndAbility(firstId, AbilityEndReason.Completed);

            Assert.Throws<KeyNotFoundException>(() =>
                component.EndAbility(firstId, AbilityEndReason.Completed));
            ExecuteAbilityError second = component.TryExecuteAbility(grant, out AbilityExecutionId secondId);

            Assert.That(secondId.LocalValue,
                Is.GreaterThan(firstId.LocalValue));
            Assert.That(secondId, Is.Not.EqualTo(firstId));
        }

        [Test]
        public void SetAbilityEnabled_DoesNotEndCurrentExecution()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);

            component.SetAbilityEnabled(grant, false);

            Assert.That(component.GetAbilityExecution(executionId).IsValid,
                Is.True);
            Assert.That(component.TryExecuteAbility(grant),
                Is.EqualTo(ExecuteAbilityError.AbilityDisabled));
        }

        [Test]
        public void RemoveAbility_EndsMatchingExecutionBeforeRemovingSpec()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);
            AbilityExecution record = GetPrivateField<AbilityExecution>(
                component,
                "m_CurrentExecution");

            AbilitySpecSnapshot removal = component.RemoveAbility(grant);

            Assert.That(removal.IsValid, Is.True);
            Assert.That(record.Id, Is.EqualTo(executionId));
            Assert.That(record.State, Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(record.EndReason, Is.EqualTo(AbilityEndReason.AbilityRemoved));
            Assert.That(component.HasActiveAbility, Is.False);
            Assert.Throws<KeyNotFoundException>(() =>
                component.GetAbilitySpec(grant));
        }

        [Test]
        public void RemoveAbility_OtherSpecDoesNotEndCurrentExecution()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle activeSpec = component.GrantAbility(CreateDefinition());
            AbilitySpecHandle otherSpec = component.GrantAbility(
                CreateDefinition(OtherAbilityId));
            ExecuteAbilityError execution =
                component.TryExecuteAbility(activeSpec, out AbilityExecutionId executionId);

            AbilitySpecSnapshot removal = component.RemoveAbility(otherSpec);

            Assert.That(removal.IsValid, Is.True);
            Assert.That(component.GetAbilityExecution(executionId).IsValid,
                Is.True);
            Assert.That(component.GetAbilitySpec(activeSpec).IsValid, Is.True);
        }

        [Test]
        public void Tick_DoesNotAdvanceOrEndExecution()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(), 3);
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);
            AbilityExecutionSnapshot before =
                component.GetAbilityExecution(executionId);

            component.Tick(0f);
            component.Tick(1.25f);
            AbilityExecutionSnapshot after =
                component.GetAbilityExecution(executionId);

            Assert.That(after.ExecutionId, Is.EqualTo(before.ExecutionId));
            Assert.That(after.SpecHandle, Is.EqualTo(before.SpecHandle));
            Assert.That(after.Definition, Is.SameAs(before.Definition));
            Assert.That(after.AbilityLevel, Is.EqualTo(before.AbilityLevel));
            Assert.That(after.State, Is.EqualTo(AbilityExecutionState.Running));
            Assert.That(after.EndReason, Is.EqualTo(AbilityEndReason.None));
        }

        [Test]
        public void Shutdown_EndsCurrentExecutionBeforeClearingSpecs()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);
            AbilityExecution record = GetPrivateField<AbilityExecution>(
                component,
                "m_CurrentExecution");
            ulong nextExecutionId = GetPrivateField<ulong>(
                component,
                "m_NextAbilityExecutionLocalValue");

            component.Shutdown();

            Assert.That(record.Id, Is.EqualTo(executionId));
            Assert.That(record.State, Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(record.EndReason, Is.EqualTo(AbilityEndReason.OwnerShutdown));
            Assert.That(GetPrivateField<AbilityExecution>(
                component,
                "m_CurrentExecution"), Is.Null);
            Assert.That(GetPrivateField<ulong>(
                component,
                "m_NextAbilityExecutionLocalValue"), Is.EqualTo(nextExecutionId));
            Assert.That(component.HasActiveAbility, Is.False);
        }

        [Test]
        public void Shutdown_RejectsAllExecutionCommands()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);
            component.Shutdown();

            Assert.That(component.TryExecuteAbility(grant),
                Is.EqualTo(ExecuteAbilityError.ComponentShutdown));
            Assert.Throws<InvalidOperationException>(() =>
                component.GetAbilityExecution(executionId));
            Assert.That(component.TryGetCurrentAbilityExecution(out _), Is.False);
            Assert.Throws<InvalidOperationException>(() =>
                component.EndAbility(executionId, AbilityEndReason.Completed));
        }

        [Test]
        public void DefaultExecutionResultsAreFailures()
        {
            ExecuteAbilityError activate = default;
            AbilityExecutionSnapshot query = default;
            AbilityExecutionSnapshot end = default;
            AbilityExecutionSnapshot snapshot = default;

            Assert.That(activate, Is.EqualTo(ExecuteAbilityError.None));
            Assert.That(query.IsValid, Is.False);
            Assert.That(query.IsValid, Is.False);
            Assert.That(end.IsValid, Is.False);
            Assert.That(end.IsValid, Is.False);
            Assert.That(end.EndReason, Is.EqualTo(AbilityEndReason.None));
            Assert.That(snapshot.IsValid, Is.False);
        }

        private static AbilityDefinition CreateDefinition(
            long? abilityId = null,
            int maxLevel = 5)
        {
            return new TestAbilityDefinition(
                abilityId ?? TestAbilityId,
                "TestExecutionAbility",
                maxLevel,
                TestAbilityExecutionFactory.Instance);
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

        private static T GetPrivateField<T>(object owner, string fieldName)
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(owner);
        }

        private static void SetPrivateField(object owner, string fieldName, object value)
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(owner, value);
        }
    }
}
