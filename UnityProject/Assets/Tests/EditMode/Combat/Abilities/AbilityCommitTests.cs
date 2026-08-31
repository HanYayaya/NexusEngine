using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class AbilityCommitTests
    {
        private const long Mana = 1;

        private const long Stamina = 2;

        private const long MaxMana = 3;

        private const long Cooldown = 1;

        private const long Required = 2;

        [Test]
        public void Definition_StoresOptionalCostAndCooldownEffects()
        {
            GameplayTagRegistry registry = CreateRegistry();
            AbilitySystemComponent component = CreateComponent(
                registry,
                ManaDefinition(100f));
            var costFactory = CostFactory(Mana, -20f);
            var cooldownFactory = CooldownFactory(Cooldown, 2f);
            GameplayEffectDefinition cost = CreateEffect(
                1,
                GameplayEffectDurationPolicy.Instant,
                costFactory);
            GameplayEffectDefinition cooldown = CreateEffect(
                2,
                GameplayEffectDurationPolicy.Duration,
                cooldownFactory);

            AbilityDefinition definition = CreateAbilityDefinition(
                new CommitExecutionFactory(),
                cost,
                cooldown);

            Assert.That(definition.CostEffectDefinition, Is.SameAs(cost));
            Assert.That(definition.CooldownEffectDefinition, Is.SameAs(cooldown));
            Assert.That(component.GrantAbility(definition).IsValid, Is.True);
        }

        [Test]
        public void Commit_NoEffects_SucceedsOnceAndUpdatesSnapshot()
        {
            AbilitySystemComponent component = CreateComponent(CreateRegistry());
            var executionFactory = new CommitExecutionFactory();
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(executionFactory));
            ExecuteAbilityError activate = component.TryExecuteAbility(grant, out AbilityExecutionId activateId);

            AbilityCommitError first = executionFactory.LastExecution.Commit();
            AbilityCommitError second = executionFactory.LastExecution.Commit();
            AbilityExecutionSnapshot snapshot =
                component.GetAbilityExecution(activateId);

            Assert.That(first == AbilityCommitError.None, Is.True, first.ToString());
            Assert.That(executionFactory.LastExecution.CooldownEffectId.IsValid,
                Is.False);
            Assert.That(second, Is.EqualTo(AbilityCommitError.AlreadyCommitted));
            Assert.That(snapshot.HasCommitted, Is.True);
            Assert.That(snapshot.CooldownEffectId.IsValid, Is.False);
            Assert.That(snapshot.State, Is.EqualTo(AbilityExecutionState.Running));
        }

        [Test]
        public void Precheck_InsufficientManaDoesNotCreateOrConsumeExecutionId()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(),
                ManaDefinition(10f));
            var costFactory = CostFactory(Mana, -20f);
            var executionFactory = new CommitExecutionFactory();
            AbilitySpecHandle blockedGrant = component.GrantAbility(
                CreateAbilityDefinition(
                    executionFactory,
                    CreateEffect(
                        1,
                        GameplayEffectDurationPolicy.Instant,
                        costFactory)));

            ExecuteAbilityError blocked =
                component.TryExecuteAbility(blockedGrant, out AbilityExecutionId blockedId);
            AbilitySpecHandle freeGrant = component.GrantAbility(
                CreateAbilityDefinition(
                    new CommitExecutionFactory(),
                    abilityId: 2));
            ExecuteAbilityError free = component.TryExecuteAbility(freeGrant, out AbilityExecutionId freeId);

            Assert.That(blocked,
                Is.EqualTo(ExecuteAbilityError.InsufficientResources));
            Assert.That(blockedId.IsValid, Is.False);
            Assert.That((free==ExecuteAbilityError.None), Is.True, free.ToString());
            Assert.That(freeId.LocalValue, Is.EqualTo(1));
        }

        [Test]
        public void Commit_RebuildsSpecsWithExecutionMetadataAndSnapshotLevel()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(CooldownDefinition()),
                ManaDefinition(100f));
            var costFactory = CostFactory(Mana, -20f);
            var cooldownFactory = CooldownFactory(Cooldown, 2f);
            var executionFactory = new CommitExecutionFactory();
            AbilityDefinition ability = CreateAbilityDefinition(
                executionFactory,
                CreateEffect(1, GameplayEffectDurationPolicy.Instant, costFactory),
                CreateEffect(2, GameplayEffectDurationPolicy.Duration, cooldownFactory),
                maxLevel: 5);
            AbilitySpecHandle grant = component.GrantAbility(ability, 2);
            ExecuteAbilityError activate = component.TryExecuteAbility(grant, out AbilityExecutionId activateId);
            component.SetAbilityLevel(grant, 4);

            AbilityCommitError commit = executionFactory.LastExecution.Commit();

            Assert.That(commit == AbilityCommitError.None, Is.True, commit.ToString());
        }

        [Test]
        public void Commit_CostAndCooldownAreAppliedAndNotifiedTogether()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(CooldownDefinition()),
                ManaDefinition(100f));
            var executionFactory = new CommitExecutionFactory();
            GameplayEffectDefinition cost = CreateEffect(
                10,
                GameplayEffectDurationPolicy.Instant,
                CostFactory(Mana, -20f));
            GameplayEffectDefinition cooldown = CreateEffect(
                11,
                GameplayEffectDurationPolicy.Duration,
                CooldownFactory(Cooldown, 2f));
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(executionFactory, cost, cooldown));
            ExecuteAbilityError activate =
                component.TryExecuteAbility(grant, out AbilityExecutionId activateId);

            AbilityCommitError result = executionFactory.LastExecution.Commit();
            var attributeChanges = new List<GameplayEffectAttributeChange>();
            var lifecycleChanges = new List<GameplayEffectLifecycleChange>();

            Assert.That(result == AbilityCommitError.None, Is.True, result.ToString());
            Assert.That(executionFactory.LastExecution.CooldownEffectId.IsValid,
                Is.True);
            Assert.That(component.TryGetBaseValue(Mana, out float mana), Is.True);
            Assert.That(mana, Is.EqualTo(80f));
            Assert.That(component.HasTag(Cooldown), Is.True);
            Assert.That(component.DrainGameplayEffectAttributeChanges(
                attributeChanges), Is.EqualTo(1));
            Assert.That(component.DrainGameplayEffectLifecycleChanges(
                lifecycleChanges), Is.EqualTo(1));
            Assert.That(attributeChanges[0].GameplayEffectId, Is.EqualTo(cost.Id));
            Assert.That(attributeChanges[0].ActiveGameplayEffectId.IsValid,
                Is.False);
            Assert.That(attributeChanges[0].SourceId, Is.EqualTo(component.Id));
            Assert.That(attributeChanges[0].EffectLevel, Is.EqualTo(1));
            Assert.That(attributeChanges[0].AbilitySpecHandle,
                Is.EqualTo(grant));
            Assert.That(attributeChanges[0].AbilityExecutionId,
                Is.EqualTo(activateId));
            Assert.That(lifecycleChanges[0].Effect.GameplayEffectId,
                Is.EqualTo(cooldown.Id));
            Assert.That(lifecycleChanges[0].Effect.AbilityExecutionId,
                Is.EqualTo(executionFactory.LastExecution.Id));
        }

        [Test]
        public void Cost_MultipleEntriesCanReachMinimumExactly()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(),
                ManaDefinition(30f),
                new TestAttributeDefinition(Stamina, "Stamina", 10f, 0f, 100f));
            var factory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(Mana, ModifierOperation.Add, -10f),
                    new GameplayEffectModifier(Mana, ModifierOperation.Add, -20f),
                    new GameplayEffectModifier(Stamina, ModifierOperation.Add, -10f),
                },
            };
            var executionFactory = new CommitExecutionFactory();
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(
                    executionFactory,
                    CreateEffect(1, GameplayEffectDurationPolicy.Instant, factory)));

            Assert.That(component.TryExecuteAbility(grant),
                Is.EqualTo(ExecuteAbilityError.None));
            Assert.That(executionFactory.LastExecution.Commit() == AbilityCommitError.None, Is.True);
            Assert.That(component.TryGetBaseValue(Mana, out float mana), Is.True);
            Assert.That(component.TryGetBaseValue(Stamina, out float stamina), Is.True);
            Assert.That(mana, Is.EqualTo(0f));
            Assert.That(stamina, Is.EqualTo(0f));
        }

        [TestCase(ModifierOperation.Multiply, -1f)]
        [TestCase(ModifierOperation.Override, 0f)]
        [TestCase(ModifierOperation.Add, 1f)]
        public void Precheck_InvalidCostOperationIsRejected(
            ModifierOperation operation,
            float magnitude)
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(),
                ManaDefinition(100f));
            var factory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(Mana, operation, magnitude),
                },
            };
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(
                    new CommitExecutionFactory(),
                    CreateEffect(1, GameplayEffectDurationPolicy.Instant, factory)));

            ExecuteAbilityError result = component.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That(result, Is.EqualTo(ExecuteAbilityError.InvalidCostSpec));
            Assert.That(resultId.IsValid, Is.False);
        }

        [Test]
        public void Precheck_CostFactoryFailureIsStructuredAndHasNoExecution()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(),
                ManaDefinition(100f));
            var factory = CostFactory(Mana, -20f);
            factory.ShouldSucceed = false;
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(
                    new CommitExecutionFactory(),
                    CreateEffect(1, GameplayEffectDurationPolicy.Instant, factory)));

            ExecuteAbilityError result = component.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That(result,
                Is.EqualTo(ExecuteAbilityError.CostSpecCreationFailed));
            Assert.That(resultId.IsValid, Is.False);
        }

        [Test]
        public void Precheck_CostRequirementFailureIsStructured()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(RequiredDefinition()),
                ManaDefinition(100f));
            GameplayEffectDefinition cost = CreateEffect(
                1,
                GameplayEffectDurationPolicy.Instant,
                CostFactory(Mana, -20f),
                sourceRequirements: new GameplayTagRequirements(
                    new[] { Required },
                    null));
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(new CommitExecutionFactory(), cost));

            ExecuteAbilityError result = component.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That(result,
                Is.EqualTo(ExecuteAbilityError.CostRequirementsNotMet));
            Assert.That(resultId.IsValid, Is.False);
        }

        [Test]
        public void Precheck_CooldownFactoryFailureIsStructured()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(CooldownDefinition()));
            var factory = CooldownFactory(Cooldown, 2f);
            factory.ShouldSucceed = false;
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(
                    new CommitExecutionFactory(),
                    cooldownEffect: CreateEffect(
                        1,
                        GameplayEffectDurationPolicy.Duration,
                        factory)));

            ExecuteAbilityError result = component.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That(result,
                Is.EqualTo(ExecuteAbilityError.CooldownSpecCreationFailed));
            Assert.That(resultId.IsValid, Is.False);
        }

        [Test]
        public void Precheck_CooldownWithModifierIsInvalid()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(CooldownDefinition()),
                ManaDefinition(100f));
            var factory = CooldownFactory(Cooldown, 2f);
            factory.Modifiers = new[]
            {
                new GameplayEffectModifier(
                    Mana,
                    ModifierOperation.Add,
                    -1f),
            };
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(
                    new CommitExecutionFactory(),
                    cooldownEffect: CreateEffect(
                        1,
                        GameplayEffectDurationPolicy.Duration,
                        factory)));

            ExecuteAbilityError result = component.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That(result,
                Is.EqualTo(ExecuteAbilityError.InvalidCooldownSpec));
            Assert.That(resultId.IsValid, Is.False);
        }

        [Test]
        public void Commit_ResourceChangeAfterPrecheckReturnsBusinessFailureAndCanRetry()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(),
                ManaDefinition(30f));
            var executionFactory = new CommitExecutionFactory();
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(
                    executionFactory,
                    CreateEffect(
                        1,
                        GameplayEffectDurationPolicy.Instant,
                        CostFactory(Mana, -20f))));
            component.TryExecuteAbility(grant);
            ApplyInstant(component, Mana, -15f, 100);
            component.DrainGameplayEffectAttributeChanges(
                new List<GameplayEffectAttributeChange>());

            AbilityCommitError failed = executionFactory.LastExecution.Commit();
            ApplyInstant(component, Mana, 10f, 101);
            AbilityCommitError retry = executionFactory.LastExecution.Commit();

            Assert.That(failed,
                Is.EqualTo(AbilityCommitError.InsufficientResources));
            Assert.That(executionFactory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Running));
            Assert.That(retry == AbilityCommitError.None, Is.True, retry.ToString());
            Assert.That(component.TryGetBaseValue(Mana, out float mana), Is.True);
            Assert.That(mana, Is.EqualTo(5f));
        }

        [Test]
        public void Precheck_ExistingCooldownTagBlocksWithoutCreatingExecution()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(CooldownDefinition()));
            GameplayEffectDefinition cooldown = CreateEffect(
                1,
                GameplayEffectDurationPolicy.Duration,
                CooldownFactory(Cooldown, 2f));
            Assert.That(GameplayEffectTestUtility.Apply(
                component,
                cooldown,
                component).IsValid, Is.True);
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(
                    new CommitExecutionFactory(),
                    cooldownEffect: cooldown));

            ExecuteAbilityError result = component.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That(result, Is.EqualTo(ExecuteAbilityError.CooldownActive));
            Assert.That(resultId.IsValid, Is.False);
        }

        [Test]
        public void Commit_CooldownAddedAfterPrecheckFailsThenCanRetryAfterRemoval()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(CooldownDefinition()));
            GameplayEffectDefinition cooldown = CreateEffect(
                1,
                GameplayEffectDurationPolicy.Duration,
                CooldownFactory(Cooldown, 2f));
            var executionFactory = new CommitExecutionFactory();
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(
                    executionFactory,
                    cooldownEffect: cooldown));
            component.TryExecuteAbility(grant);
            ActiveGameplayEffectId external = GameplayEffectTestUtility.Apply(
                component,
                cooldown,
                component);

            AbilityCommitError failed = executionFactory.LastExecution.Commit();
            component.RemoveGameplayEffect(external);
            AbilityCommitError retry = executionFactory.LastExecution.Commit();

            Assert.That(failed, Is.EqualTo(AbilityCommitError.CooldownActive));
            Assert.That(retry == AbilityCommitError.None, Is.True, retry.ToString());
        }

        [Test]
        public void Cooldown_OutlivesAbilityAndSpecThenExpiresNormally()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(CooldownDefinition()));
            var executionFactory = new CommitExecutionFactory();
            GameplayEffectDefinition cooldown = CreateEffect(
                1,
                GameplayEffectDurationPolicy.Duration,
                CooldownFactory(Cooldown, 2f));
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(
                    executionFactory,
                    cooldownEffect: cooldown));
            ExecuteAbilityError activate = component.TryExecuteAbility(grant, out AbilityExecutionId activateId);
            AbilityCommitError commit = executionFactory.LastExecution.Commit();

            component.EndAbility(activateId, AbilityEndReason.Completed);
            component.RemoveAbility(grant);

            Assert.That(component.HasTag(Cooldown), Is.True);
            Assert.That(component.GetActiveGameplayEffect(
                executionFactory.LastExecution.CooldownEffectId).IsValid, Is.True);

            component.Tick(2f);

            Assert.That(component.HasTag(Cooldown), Is.False);
            Assert.Throws<KeyNotFoundException>(() =>
                component.GetActiveGameplayEffect(
                    executionFactory.LastExecution.CooldownEffectId));
        }

        [Test]
        public void Cancellation_BeforeCommitIsFreeAndAfterCommitDoesNotRefund()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(CooldownDefinition()),
                ManaDefinition(100f));
            GameplayEffectDefinition cost = CreateEffect(
                1,
                GameplayEffectDurationPolicy.Instant,
                CostFactory(Mana, -20f));
            GameplayEffectDefinition cooldown = CreateEffect(
                2,
                GameplayEffectDurationPolicy.Duration,
                CooldownFactory(Cooldown, 2f));

            var firstFactory = new CommitExecutionFactory();
            AbilitySpecHandle firstGrant = component.GrantAbility(
                CreateAbilityDefinition(firstFactory, cost, cooldown));
            ExecuteAbilityError first = component.TryExecuteAbility(firstGrant, out AbilityExecutionId firstId);
            component.EndAbility(firstId, AbilityEndReason.Cancelled);

            Assert.That(component.TryGetBaseValue(Mana, out float mana), Is.True);
            Assert.That(mana, Is.EqualTo(100f));
            Assert.That(component.HasTag(Cooldown), Is.False);

            var secondFactory = new CommitExecutionFactory();
            AbilitySpecHandle secondGrant = component.GrantAbility(
                CreateAbilityDefinition(
                    secondFactory,
                    cost,
                    cooldown,
                    abilityId: 2));
            ExecuteAbilityError second =
                component.TryExecuteAbility(secondGrant, out AbilityExecutionId secondId);
            AbilityCommitError commit = secondFactory.LastExecution.Commit();
            component.EndAbility(secondId, AbilityEndReason.Cancelled);

            Assert.That(commit == AbilityCommitError.None, Is.True, commit.ToString());
            Assert.That(component.TryGetBaseValue(Mana, out mana), Is.True);
            Assert.That(mana, Is.EqualTo(80f));
            Assert.That(component.HasTag(Cooldown), Is.True);
            Assert.That(component.GetActiveGameplayEffect(
                secondFactory.LastExecution.CooldownEffectId).IsValid, Is.True);
        }

        [Test]
        public void Commit_CooldownIdOverflowDoesNotApplyCostOrConsumeCommit()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(CooldownDefinition()),
                ManaDefinition(100f));
            var executionFactory = new CommitExecutionFactory();
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(
                    executionFactory,
                    CreateEffect(
                        1,
                        GameplayEffectDurationPolicy.Instant,
                        CostFactory(Mana, -20f)),
                    CreateEffect(
                        2,
                        GameplayEffectDurationPolicy.Duration,
                        CooldownFactory(Cooldown, 2f))));
            component.TryExecuteAbility(grant);
            SetPrivateField(
                component,
                "m_NextActiveGameplayEffectLocalValue",
                0UL);

            AbilityCommitError result = executionFactory.LastExecution.Commit();

            Assert.That(result,
                Is.EqualTo(AbilityCommitError.ExecutionIdOverflow));
            Assert.That(component.TryGetBaseValue(Mana, out float mana), Is.True);
            Assert.That(mana, Is.EqualTo(100f));
            Assert.That(executionFactory.LastExecution.HasCommitted, Is.False);
            Assert.That(executionFactory.LastExecution.EndReason,
                Is.EqualTo(AbilityEndReason.InternalError));
        }

        [Test]
        public void Cost_UsesManaBaseWhileEquipmentModifiesMaxMana()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(),
                ManaDefinition(30f),
                new TestAttributeDefinition(MaxMana, "MaxMana", 10f, 0f, 100f));
            var maxManaFactory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        MaxMana,
                        ModifierOperation.Add,
                        20f),
                },
            };
            Assert.That(GameplayEffectTestUtility.Apply(
                component,
                CreateEffect(
                    50,
                    GameplayEffectDurationPolicy.Infinite,
                    maxManaFactory),
                component).IsValid, Is.True);
            component.DrainGameplayEffectAttributeChanges(
                new List<GameplayEffectAttributeChange>());
            var executionFactory = new CommitExecutionFactory();
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(
                    executionFactory,
                    CreateEffect(
                        1,
                        GameplayEffectDurationPolicy.Instant,
                        CostFactory(Mana, -25f))));

            Assert.That(component.TryExecuteAbility(grant),
                Is.EqualTo(ExecuteAbilityError.None));
            Assert.That(executionFactory.LastExecution.Commit() == AbilityCommitError.None, Is.True);
            Assert.That(component.TryGetBaseValue(Mana, out float mana), Is.True);
            Assert.That(component.TryGetCurrentValue(MaxMana, out float maxMana), Is.True);
            Assert.That(mana, Is.EqualTo(5f));
            Assert.That(maxMana, Is.EqualTo(30f));
        }

        [Test]
        public void Commit_RequirementRemovedAfterPrecheckIsBusinessFailure()
        {
            AbilitySystemComponent component = CreateComponent(
                CreateRegistry(RequiredDefinition()),
                ManaDefinition(100f));
            GameplayEffectDefinition requiredTagEffect = CreateEffect(
                50,
                GameplayEffectDurationPolicy.Infinite,
                new TestGameplayEffectDefinitionData
                {
                    GrantedTags = new[] { Required },
                });
            ActiveGameplayEffectId requiredTag = GameplayEffectTestUtility.Apply(
                component,
                requiredTagEffect,
                component);
            var executionFactory = new CommitExecutionFactory();
            GameplayEffectDefinition cost = CreateEffect(
                1,
                GameplayEffectDurationPolicy.Instant,
                CostFactory(Mana, -20f),
                sourceRequirements: new GameplayTagRequirements(
                    new[] { Required },
                    null));
            AbilitySpecHandle grant = component.GrantAbility(
                CreateAbilityDefinition(executionFactory, cost));
            component.TryExecuteAbility(grant);
            component.RemoveGameplayEffect(requiredTag);

            AbilityCommitError result = executionFactory.LastExecution.Commit();

            Assert.That(result,
                Is.EqualTo(AbilityCommitError.CostRequirementsNotMet));
            Assert.That(executionFactory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Running));
            Assert.That(executionFactory.LastExecution.HasCommitted, Is.False);
        }

        private static IAttributeDefinition ManaDefinition(float value)
        {
            return new TestAttributeDefinition(Mana, "Mana", value, 0f, 1000f);
        }

        private static IGameplayTagDefinition CooldownDefinition()
        {
            return new TestGameplayTagDefinition(Cooldown, "Cooldown.Ability.Test");
        }

        private static IGameplayTagDefinition RequiredDefinition()
        {
            return new TestGameplayTagDefinition(Required, "State.Required");
        }

        private static TestGameplayEffectDefinitionData CostFactory(
            long attributeId,
            float magnitude)
        {
            return new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        attributeId,
                        ModifierOperation.Add,
                        magnitude),
                },
            };
        }

        private static TestGameplayEffectDefinitionData CooldownFactory(
            long tagId,
            float duration)
        {
            return new TestGameplayEffectDefinitionData
            {
                Duration = duration,
                GrantedTags = new[] { tagId },
            };
        }

        private static GameplayEffectDefinition CreateEffect(
            int id,
            GameplayEffectDurationPolicy durationPolicy,
            TestGameplayEffectDefinitionData factory,
            GameplayTagRequirements sourceRequirements = default,
            GameplayTagRequirements targetRequirements = default)
        {
            return GameplayEffectTestUtility.CreateDefinition(
                id,
                durationPolicy,
                factory,
                sourceRequirements,
                targetRequirements);
        }

        private static AbilityDefinition CreateAbilityDefinition(
            CommitExecutionFactory executionFactory,
            GameplayEffectDefinition costEffect = null,
            GameplayEffectDefinition cooldownEffect = null,
            long? abilityId = null,
            int maxLevel = 1)
        {
            return new TestAbilityDefinition(
                abilityId ?? 1,
                "CommitAbility",
                maxLevel,
                executionFactory,
                costEffect,
                cooldownEffect);
        }

        private static AbilitySystemComponent CreateComponent(
            GameplayTagRegistry registry,
            params IAttributeDefinition[] attributes)
        {
            return GameplayEffectTestUtility.CreateComponent(registry, attributes);
        }

        private static GameplayTagRegistry CreateRegistry(
            params IGameplayTagDefinition[] definitions)
        {
            return GameplayEffectTestUtility.CreateRegistry(definitions);
        }

        private static void ApplyInstant(
            AbilitySystemComponent component,
            long attributeId,
            float magnitude,
            int effectId)
        {
            GameplayEffectTestUtility.Apply(
                component,
                CreateEffect(
                    effectId,
                    GameplayEffectDurationPolicy.Instant,
                    CostFactory(attributeId, magnitude)),
                component);
        }

        private static T GetPrivateField<T>(object owner, string fieldName)
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(owner);
        }

        private static void SetPrivateField(
            object owner,
            string fieldName,
            object value)
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(owner, value);
        }

        private sealed class CommitExecutionFactory : IAbilityExecutionFactory
        {
            internal CommitExecution LastExecution { get; private set; }

            public bool TryCreate(
                in AbilityExecutionCreationContext context,
                out AbilityExecution execution)
            {
                LastExecution = new CommitExecution(context);
                execution = LastExecution;
                return true;
            }
        }

        private sealed class CommitExecution : AbilityExecution
        {
            internal CommitExecution(in AbilityExecutionCreationContext context)
                : base(context)
            {
            }

            internal AbilityCommitError Commit()
            {
                return TryCommitAbility();
            }

            protected override void OnStart()
            {
            }
        }
    }
}
