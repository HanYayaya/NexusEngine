using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class GameplayEffectLifecycleTests
    {
        private const long Attack = 1;

        private const long Cooldown = 1;

        [Test]
        public void Duration_TickZeroDoesNotAdvance_ThenExpiresAtBoundary()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Cooldown, "Cooldown"));
            AbilitySystemComponent target =
                GameplayEffectTestUtility.CreateComponent(registry);
            GameplayEffectDefinition definition = CreateDurationTag(1f);
            ActiveGameplayEffectId executionId =
                GameplayEffectTestUtility.Apply(target, definition);

            target.Tick(0f);
            ActiveGameplayEffectSnapshot running =
                target.GetActiveGameplayEffect(executionId);
            Assert.That(running.ElapsedTime, Is.EqualTo(0f));
            Assert.That(target.HasTag(Cooldown), Is.True);

            target.Tick(0.4f);
            running = target.GetActiveGameplayEffect(executionId);
            Assert.That(running.ElapsedTime, Is.EqualTo(0.4f).Within(0.001f));

            target.Tick(0.6f);
            Assert.Throws<KeyNotFoundException>(
                () => target.GetActiveGameplayEffect(executionId));
            Assert.That(target.HasTag(Cooldown), Is.False);
        }

        [Test]
        public void Duration_LargeDeltaExpiresWithoutAffectingOtherEffect()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Cooldown, "Cooldown"));
            AbilitySystemComponent target =
                GameplayEffectTestUtility.CreateComponent(registry);
            ActiveGameplayEffectId shortEffect =
                GameplayEffectTestUtility.Apply(target, CreateDurationTag(1f));
            ActiveGameplayEffectId longEffect =
                GameplayEffectTestUtility.Apply(target, CreateDurationTag(5f, 2));

            target.Tick(2f);

            Assert.Throws<KeyNotFoundException>(
                () => target.GetActiveGameplayEffect(shortEffect));
            ActiveGameplayEffectSnapshot running =
                target.GetActiveGameplayEffect(longEffect);
            Assert.That(running.ElapsedTime, Is.EqualTo(2f));
        }

        [Test]
        public void Infinite_TickDoesNotAccumulateElapsedTime()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 1000f));
            GameplayEffectDefinition definition = CreateInfiniteModifier();
            ActiveGameplayEffectId executionId =
                GameplayEffectTestUtility.Apply(target, definition);

            target.Tick(100f);
            ActiveGameplayEffectSnapshot query =
                target.GetActiveGameplayEffect(executionId);

            Assert.That(query.ElapsedTime, Is.EqualTo(0f));
        }

        [TestCase(-0.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidDeltaTime_DoesNotAdvanceDuration(float deltaTime)
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Cooldown, "Cooldown"));
            AbilitySystemComponent target =
                GameplayEffectTestUtility.CreateComponent(registry);
            ActiveGameplayEffectId executionId =
                GameplayEffectTestUtility.Apply(target, CreateDurationTag(1f));

            target.Tick(deltaTime);
            ActiveGameplayEffectSnapshot query =
                target.GetActiveGameplayEffect(executionId);

            Assert.That(query.ElapsedTime, Is.EqualTo(0f));
        }

        [Test]
        public void QueryAndRemove_ValidateOwnerAndExistence()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent first = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 1000f));
            AbilitySystemComponent second = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 1000f));
            ActiveGameplayEffectId executionId =
                GameplayEffectTestUtility.Apply(first, CreateInfiniteModifier());

            Assert.Throws<ArgumentException>(
                () => second.GetActiveGameplayEffect(executionId));
            Assert.Throws<ArgumentException>(
                () => second.RemoveGameplayEffect(executionId));
            Assert.Throws<ArgumentException>(
                () => first.RemoveGameplayEffect(default));

            ActiveGameplayEffectSnapshot removed =
                first.RemoveGameplayEffect(executionId);
            Assert.That(removed.EndReason,
                Is.EqualTo(GameplayEffectEndReason.Removed));
            Assert.Throws<KeyNotFoundException>(
                () => first.RemoveGameplayEffect(executionId));
        }

        [Test]
        public void ApplyAndRemove_QueueTypedLifecycleAndAttributeChanges()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 1000f));
            ActiveGameplayEffectId executionId =
                GameplayEffectTestUtility.Apply(target, CreateInfiniteModifier());
            var lifecycle = new List<GameplayEffectLifecycleChange>();
            var attributes = new List<GameplayEffectAttributeChange>();

            Assert.That(target.DrainGameplayEffectLifecycleChanges(lifecycle),
                Is.EqualTo(1));
            Assert.That(lifecycle[0].ChangeType,
                Is.EqualTo(GameplayEffectLifecycleChangeType.Applied));
            Assert.That(lifecycle[0].Effect.Id,
                Is.EqualTo(executionId));
            Assert.That(target.DrainGameplayEffectAttributeChanges(attributes),
                Is.EqualTo(1));
            Assert.That(attributes[0].Reason,
                Is.EqualTo(GameplayEffectAttributeChangeReason.PersistentApplied));

            target.RemoveGameplayEffect(executionId);
            lifecycle.Clear();
            attributes.Clear();
            Assert.That(target.DrainGameplayEffectLifecycleChanges(lifecycle),
                Is.EqualTo(1));
            Assert.That(lifecycle[0].ChangeType,
                Is.EqualTo(GameplayEffectLifecycleChangeType.Ended));
            Assert.That(lifecycle[0].Effect.EndReason,
                Is.EqualTo(GameplayEffectEndReason.Removed));
            Assert.That(target.DrainGameplayEffectAttributeChanges(attributes),
                Is.EqualTo(1));
            Assert.That(attributes[0].Reason,
                Is.EqualTo(GameplayEffectAttributeChangeReason.Removed));
        }

        [Test]
        public void Expiration_QueuesEndedOnceAndNoProgressNotifications()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Cooldown, "Cooldown"));
            AbilitySystemComponent target =
                GameplayEffectTestUtility.CreateComponent(registry);
            ActiveGameplayEffectId executionId =
                GameplayEffectTestUtility.Apply(target, CreateDurationTag(1f));
            var lifecycle = new List<GameplayEffectLifecycleChange>();
            Assert.That(target.DrainGameplayEffectLifecycleChanges(lifecycle),
                Is.EqualTo(1));

            target.Tick(0.5f);
            lifecycle.Clear();
            Assert.That(target.DrainGameplayEffectLifecycleChanges(lifecycle),
                Is.EqualTo(0));

            target.Tick(0.5f);
            Assert.That(target.DrainGameplayEffectLifecycleChanges(lifecycle),
                Is.EqualTo(1));
            Assert.That(lifecycle[0].Effect.Id,
                Is.EqualTo(executionId));
            Assert.That(lifecycle[0].Effect.EndReason,
                Is.EqualTo(GameplayEffectEndReason.Expired));

            target.Tick(1f);
            lifecycle.Clear();
            Assert.That(target.DrainGameplayEffectLifecycleChanges(lifecycle),
                Is.EqualTo(0));
        }

        [Test]
        public void SourceShutdown_DoesNotRemoveTargetEffect()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source = GameplayEffectTestUtility.CreateComponent(registry);
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 1000f));
            ActiveGameplayEffectId executionId = GameplayEffectTestUtility.Apply(
                target,
                CreateInfiniteModifier(),
                source);

            source.Shutdown();

            Assert.That(target.GetActiveGameplayEffect(executionId).IsValid,
                Is.True);
            Assert.That(target.TryGetCurrentValue(Attack, out float attack), Is.True);
            Assert.That(attack, Is.EqualTo(110f));
        }

        [Test]
        public void Shutdown_CleansEffectsAndDiscardsQueuedNotifications()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 1000f));
            GameplayEffectTestUtility.Apply(target, CreateInfiniteModifier());

            target.Shutdown();

            Assert.That(target.IsActive, Is.False);
            Assert.That(target.DrainGameplayEffectLifecycleChanges(
                new List<GameplayEffectLifecycleChange>()), Is.EqualTo(0));
            Assert.That(target.DrainGameplayEffectAttributeChanges(
                new List<GameplayEffectAttributeChange>()), Is.EqualTo(0));
        }

        [Test]
        public void CleanupMissingModifier_Throws()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 1000f));
            ActiveGameplayEffectId executionId =
                GameplayEffectTestUtility.Apply(target, CreateInfiniteModifier());
            Dictionary<ActiveGameplayEffectId, ActiveGameplayEffect> effects =
                GetPrivateField<Dictionary<ActiveGameplayEffectId, ActiveGameplayEffect>>(
                    target,
                    "m_ActiveGameplayEffects");
            AttributeSet attributeSet = GetPrivateField<AttributeSet>(
                target,
                "m_AttributeSet");
            ActiveGameplayEffect execution = effects[executionId];
            attributeSet.RemoveModifier(execution.GetModifier(0));

            Assert.Throws<KeyNotFoundException>(
                () => target.RemoveGameplayEffect(executionId));
        }

        [Test]
        public void FailedApplication_DoesNotConsumeExecutionId()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 1000f));
            var failedFactory = new TestGameplayEffectDefinitionData
            {
                ShouldSucceed = false,
            };
            GameplayEffectDefinition failedDefinition =
                GameplayEffectTestUtility.CreateDefinition(
                    1,
                    GameplayEffectDurationPolicy.Infinite,
                    failedFactory);

            Assert.Throws<InvalidOperationException>(() =>
                GameplayEffectTestUtility.Apply(target, failedDefinition));
            ActiveGameplayEffectId success =
                GameplayEffectTestUtility.Apply(target, CreateInfiniteModifier(2));

            Assert.That(success.LocalValue, Is.EqualTo(1));
        }

        [Test]
        public void AbilityTick_AppliedEffectStartsAdvancingOnNextAscTick()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Cooldown, "Cooldown"));
            AbilitySystemComponent target =
                GameplayEffectTestUtility.CreateComponent(registry);
            GameplayEffectDefinition cooldown = CreateDurationTag(1f);
            var factory = new EffectOrderAbilityFactory(target, cooldown);
            var abilityDefinition = new TestAbilityDefinition(
                1,
                "ApplyEffect",
                1,
                factory);
            AbilitySpecHandle grant = target.GrantAbility(abilityDefinition);
            Assert.That(grant.IsValid, Is.True);
            Assert.That(target.TryExecuteAbility(grant),
                Is.EqualTo(ExecuteAbilityError.None));

            target.Tick(0.5f);

            Assert.That(factory.AppliedEffectId.IsValid, Is.True);
            ActiveGameplayEffectSnapshot firstQuery =
                target.GetActiveGameplayEffect(factory.AppliedEffectId);
            Assert.That(firstQuery.ElapsedTime, Is.EqualTo(0f));

            target.Tick(0.5f);
            ActiveGameplayEffectSnapshot secondQuery =
                target.GetActiveGameplayEffect(factory.AppliedEffectId);
            Assert.That(secondQuery.ElapsedTime,
                Is.EqualTo(0.5f).Within(0.001f));
        }

        [Test]
        public void ExpiredEffect_IsCleanedBeforeAbilityTickReadsTags()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Cooldown, "Cooldown"));
            AbilitySystemComponent target =
                GameplayEffectTestUtility.CreateComponent(registry);
            GameplayEffectTestUtility.Apply(target, CreateDurationTag(1f));
            var factory = new EffectOrderAbilityFactory(target, null);
            var abilityDefinition = new TestAbilityDefinition(
                1,
                "ObserveEffect",
                1,
                factory);
            AbilitySpecHandle grant = target.GrantAbility(abilityDefinition);
            Assert.That(grant.IsValid, Is.True);
            Assert.That(target.TryExecuteAbility(grant),
                Is.EqualTo(ExecuteAbilityError.None));

            target.Tick(1f);

            Assert.That(factory.ObservedCooldownDuringTick, Is.False);
        }

        private static GameplayEffectDefinition CreateDurationTag(
            float duration,
            int id = 1)
        {
            var factory = new TestGameplayEffectDefinitionData
            {
                Duration = duration,
                GrantedTags = new[] { Cooldown },
            };
            return GameplayEffectTestUtility.CreateDefinition(
                id,
                GameplayEffectDurationPolicy.Duration,
                factory);
        }

        private static GameplayEffectDefinition CreateInfiniteModifier(int id = 1)
        {
            var factory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        Attack,
                        ModifierOperation.Add,
                        10f),
                },
            };
            return GameplayEffectTestUtility.CreateDefinition(
                id,
                GameplayEffectDurationPolicy.Infinite,
                factory);
        }

        private static T GetPrivateField<T>(object owner, string fieldName)
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(owner);
        }

        private sealed class EffectOrderAbilityFactory : IAbilityExecutionFactory
        {
            private readonly AbilitySystemComponent _target;
            private readonly GameplayEffectDefinition _effectToApply;

            internal EffectOrderAbilityFactory(
                AbilitySystemComponent target,
                GameplayEffectDefinition effectToApply)
            {
                _target = target;
                _effectToApply = effectToApply;
            }

            internal ActiveGameplayEffectId AppliedEffectId { get; private set; }

            internal bool ObservedCooldownDuringTick { get; private set; }

            public bool TryCreate(
                in AbilityExecutionCreationContext context,
                out AbilityExecution execution)
            {
                execution = new EffectOrderAbilityExecution(context, this);
                return true;
            }

            private sealed class EffectOrderAbilityExecution : AbilityExecution
            {
                private readonly EffectOrderAbilityFactory _factory;

                internal EffectOrderAbilityExecution(
                    in AbilityExecutionCreationContext context,
                    EffectOrderAbilityFactory factory)
                    : base(context)
                {
                    _factory = factory;
                }

                protected override void OnStart()
                {
                }

                protected override void OnTick(float deltaTime)
                {
                    if (_factory._effectToApply != null &&
                        !_factory.AppliedEffectId.IsValid)
                    {
                        _factory.AppliedEffectId = GameplayEffectTestUtility.Apply(
                            _factory._target,
                            _factory._effectToApply);
                    }

                    _factory.ObservedCooldownDuringTick =
                        _factory._target.HasTag(Cooldown);
                }
            }
        }
    }
}
