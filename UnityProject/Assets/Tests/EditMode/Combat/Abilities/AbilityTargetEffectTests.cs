using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class AbilityTargetEffectTests
    {
        private const long Health = 1;

        private const long Mana = 2;

        private const long Invulnerable = 1;

        [Test]
        public void FixedTargetProvider_InvalidSourceReturnsFalse()
        {
            var provider = new FixedAbilityTargetProvider(
                2L);

            bool succeeded = provider.TryAcquireTarget(default, out var targetId);

            Assert.That(succeeded, Is.False);
            Assert.That(targetId, Is.EqualTo(0));
        }

        [Test]
        public void FixedTargetProvider_InvalidTargetReturnsFalse()
        {
            var provider = new FixedAbilityTargetProvider(default);

            bool succeeded = provider.TryAcquireTarget(
                1L,
                out var targetId);

            Assert.That(succeeded, Is.False);
            Assert.That(targetId, Is.EqualTo(0));
        }

        [Test]
        public void FixedTargetProvider_ValidAndSelfTargetsAreStable()
        {
            long sourceId = 1;
            long targetId = 2;
            var provider = new FixedAbilityTargetProvider(targetId);
            var selfProvider = new FixedAbilityTargetProvider(sourceId);

            Assert.That(provider.TryAcquireTarget(sourceId, out var first), Is.True);
            Assert.That(provider.TryAcquireTarget(sourceId, out var second), Is.True);
            Assert.That(selfProvider.TryAcquireTarget(sourceId, out var self), Is.True);
            Assert.That(first, Is.EqualTo(targetId));
            Assert.That(second, Is.EqualTo(targetId));
            Assert.That(self, Is.EqualTo(sourceId));
        }

        [Test]
        public void OnStart_TargetAcquisitionFailureEndsWithInvalidTarget()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source = CreateSource(registry, 100f);
            var resolver = new MutableResolver();
            var factory = new TargetDamageExecutionFactory(
                new FixedAbilityTargetProvider(default),
                resolver,
                CreateDamage(1, 25f));
            AbilitySpecHandle grant = source.GrantAbility(CreateAbility(factory));

            ExecuteAbilityError result = source.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That((result==ExecuteAbilityError.None), Is.True, result.ToString());
            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(factory.LastExecution.EndReason,
                Is.EqualTo(AbilityEndReason.InvalidTarget));
            Assert.That(source.HasActiveAbility, Is.False);
            Assert.That(source.TryGetBaseValue(Mana, out float mana), Is.True);
            Assert.That(mana, Is.EqualTo(100f));
        }

        [Test]
        public void Execution_SnapshotsTargetIdOnlyOnce()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source = CreateSource(registry, 100f);
            AbilitySystemComponent firstTarget = CreateTarget(registry, 100f);
            AbilitySystemComponent secondTarget = CreateTarget(registry, 100f);
            var resolver = new MutableResolver(firstTarget, secondTarget);
            var provider = new MutableTargetProvider(firstTarget.AbilitySystemId);
            var factory = new TargetDamageExecutionFactory(
                provider,
                resolver,
                CreateDamage(1, 25f));
            AbilitySpecHandle grant = source.GrantAbility(CreateAbility(factory));
            source.TryExecuteAbility(grant);
            provider.TargetId = secondTarget.AbilitySystemId;

            Assert.That(factory.LastExecution.CommitAfterTargetValidation() == AbilityCommitError.None,
                Is.True);
            Assert.That(factory.LastExecution.TryConsumeDamageHit(out var apply),
                Is.True);

            Assert.That(apply, Is.Null);
            Assert.That(provider.CallCount, Is.EqualTo(1));
            AssertHealth(firstTarget, 75f);
            AssertHealth(secondTarget, 100f);
        }

        [Test]
        public void TargetLostBeforeCommit_EndsWithoutCost()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source = CreateSource(registry, 100f);
            AbilitySystemComponent target = CreateTarget(registry, 100f);
            var resolver = new MutableResolver(target);
            var factory = new TargetDamageExecutionFactory(
                new FixedAbilityTargetProvider(target.AbilitySystemId),
                resolver,
                CreateDamage(2, 25f));
            AbilitySpecHandle grant = source.GrantAbility(
                CreateAbility(factory, CreateManaCost(1, -25f)));
            source.TryExecuteAbility(grant);
            resolver.Remove(target.AbilitySystemId);

            AbilityCommitError commit =
                factory.LastExecution.CommitAfterTargetValidation();

            Assert.That(commit == AbilityCommitError.None, Is.False);
            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(factory.LastExecution.EndReason,
                Is.EqualTo(AbilityEndReason.InvalidTarget));
            AssertMana(source, 100f);
            AssertHealth(target, 100f);
        }

        [Test]
        public void TargetLostAfterCommit_ConsumesHitWithoutRefundOrRetry()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source = CreateSource(registry, 100f);
            AbilitySystemComponent target = CreateTarget(registry, 100f);
            var resolver = new MutableResolver(target);
            var factory = new TargetDamageExecutionFactory(
                new FixedAbilityTargetProvider(target.AbilitySystemId),
                resolver,
                CreateDamage(2, 25f));
            AbilitySpecHandle grant = source.GrantAbility(
                CreateAbility(factory, CreateManaCost(1, -25f)));
            source.TryExecuteAbility(grant);
            Assert.That(factory.LastExecution.CommitAfterTargetValidation() == AbilityCommitError.None,
                Is.True);
            resolver.Remove(target.AbilitySystemId);

            bool first = factory.LastExecution.TryConsumeDamageHit(out var apply);
            resolver.Add(target);
            bool repeated = factory.LastExecution.TryConsumeDamageHit(out _);

            Assert.That(first, Is.True);
            Assert.That(apply, Is.InstanceOf<KeyNotFoundException>());
            Assert.That(repeated, Is.False);
            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Running));
            AssertMana(source, 75f);
            AssertHealth(target, 100f);
        }

        [Test]
        public void HitBeforeCommit_IsRejectedWithoutConsumption()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source = CreateSource(registry, 100f);
            AbilitySystemComponent target = CreateTarget(registry, 100f);
            var resolver = new MutableResolver(target);
            var factory = new TargetDamageExecutionFactory(
                new FixedAbilityTargetProvider(target.AbilitySystemId),
                resolver,
                CreateDamage(1, 25f));
            AbilitySpecHandle grant = source.GrantAbility(CreateAbility(factory));
            source.TryExecuteAbility(grant);

            bool beforeCommit =
                factory.LastExecution.TryConsumeDamageHit(out _);
            Assert.That(factory.LastExecution.CommitAfterTargetValidation() == AbilityCommitError.None,
                Is.True);
            bool afterCommit =
                factory.LastExecution.TryConsumeDamageHit(out var apply);

            Assert.That(beforeCommit, Is.False);
            Assert.That(afterCommit, Is.True);
            Assert.That(apply, Is.Null);
            AssertHealth(target, 75f);
        }

        [Test]
        public void AbilityDamage_UsesOwnerAndExecutionSnapshotMetadata()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source = CreateSource(registry, 100f);
            AbilitySystemComponent target = CreateTarget(registry, 100f);
            var resolver = new MutableResolver(target);
            var factory = new TargetDamageExecutionFactory(
                new FixedAbilityTargetProvider(target.AbilitySystemId),
                resolver,
                CreateDamage(1, 25f));
            AbilitySpecHandle grant = source.GrantAbility(CreateAbility(factory), 2);
            ExecuteAbilityError activate = source.TryExecuteAbility(grant, out AbilityExecutionId activateId);
            source.SetAbilityLevel(grant, 4);
            Assert.That(factory.LastExecution.CommitAfterTargetValidation() == AbilityCommitError.None,
                Is.True);

            Assert.That(factory.LastExecution.TryConsumeDamageHit(out var apply),
                Is.True);
            var changes = new List<GameplayEffectAttributeChange>();
            target.DrainGameplayEffectAttributeChanges(changes);

            Assert.That(apply, Is.Null);
            Assert.That(changes, Has.Count.EqualTo(1));
            Assert.That(changes[0].ActiveGameplayEffectId.IsValid, Is.False);
            Assert.That(
                changes[0].SourceId,
                Is.EqualTo(source.AbilitySystemId));
            Assert.That(changes[0].EffectLevel, Is.EqualTo(2));
            Assert.That(changes[0].AbilitySpecHandle, Is.EqualTo(grant));
            Assert.That(changes[0].AbilityExecutionId,
                Is.EqualTo(activateId));
        }

        [Test]
        public void RunningExecution_CanApplyEffectToSelf()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source = CreateSource(registry, 100f, 100f);
            var resolver = new MutableResolver(source);
            var factory = new TargetDamageExecutionFactory(
                new FixedAbilityTargetProvider(source.AbilitySystemId),
                resolver,
                CreateDamage(1, 25f));
            AbilitySpecHandle grant = source.GrantAbility(CreateAbility(factory));
            source.TryExecuteAbility(grant);

            ActiveGameplayEffectId executionId =
                factory.LastExecution.ApplyForTest(source, CreateDamage(2, 25f));

            Assert.That(executionId.IsValid, Is.False);
            AssertHealth(source, 75f);
        }

        [Test]
        public void EndedExecution_CannotApplyEffect()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source = CreateSource(registry, 100f);
            AbilitySystemComponent target = CreateTarget(registry, 100f);
            var factory = CreateFactory(target, CreateDamage(1, 25f));
            AbilitySpecHandle grant = source.GrantAbility(CreateAbility(factory));
            ExecuteAbilityError activate = source.TryExecuteAbility(grant, out AbilityExecutionId activateId);
            source.EndAbility(activateId, AbilityEndReason.Completed);

            Assert.Throws<InvalidOperationException>(() =>
                factory.LastExecution.ApplyForTest(target, CreateDamage(2, 25f)));
            AssertHealth(target, 100f);
        }

        [Test]
        public void RestrictedApply_RejectsNullShutdownAndWrongOwnerTargets()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source = CreateSource(registry, 100f);
            AbilitySystemComponent target = CreateTarget(registry, 100f);
            var factory = CreateFactory(target, CreateDamage(1, 25f));
            AbilitySpecHandle grant = source.GrantAbility(CreateAbility(factory));
            source.TryExecuteAbility(grant);

            Assert.Throws<ArgumentNullException>(() =>
                factory.LastExecution.ApplyForTest(null, CreateDamage(2, 25f)));
            target.Shutdown();
            Assert.Throws<InvalidOperationException>(() =>
                factory.LastExecution.ApplyForTest(target, CreateDamage(3, 25f)));

            AbilitySystemComponent otherSource = CreateSource(registry, 100f);
            AbilitySystemComponent otherTarget = CreateTarget(registry, 100f);
            var otherFactory = CreateFactory(otherTarget, CreateDamage(4, 25f));
            AbilitySpecHandle otherGrant = otherSource.GrantAbility(
                CreateAbility(otherFactory, abilityId: 2));
            otherSource.TryExecuteAbility(otherGrant);
            Assert.Throws<InvalidOperationException>(() =>
                source.ApplyGameplayEffectFromExecution(
                    otherFactory.LastExecution,
                    otherTarget,
                    CreateDamage(5, 25f)));
            AssertHealth(otherTarget, 100f);
        }

        [Test]
        public void InvulnerableHit_IsConsumedAndCannotRetryAfterTagRemoval()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Invulnerable, "State.Invulnerable"));
            AbilitySystemComponent source = CreateSource(registry, 100f);
            AbilitySystemComponent target = CreateTarget(registry, 100f);
            ActiveGameplayEffectId invulnerable = ApplyInvulnerable(target);
            GameplayEffectDefinition damage = CreateDamage(
                2,
                25f,
                new GameplayTagRequirements(null, new[] { Invulnerable }));
            var factory = CreateFactory(target, damage);
            AbilitySpecHandle grant = source.GrantAbility(CreateAbility(factory));
            source.TryExecuteAbility(grant);
            Assert.That(factory.LastExecution.CommitAfterTargetValidation() == AbilityCommitError.None,
                Is.True);

            bool first = factory.LastExecution.TryConsumeDamageHit(out var apply);
            target.RemoveGameplayEffect(invulnerable);
            bool repeated = factory.LastExecution.TryConsumeDamageHit(out _);

            Assert.That(first, Is.True);
            Assert.That(apply, Is.InstanceOf<InvalidOperationException>());
            Assert.That(repeated, Is.False);
            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Running));
            AssertHealth(target, 100f);
        }

        [Test]
        public void InternalEffectFailure_EndsExecutionWithoutRetry()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source = CreateSource(registry, 100f);
            AbilitySystemComponent target = CreateTarget(registry, 100f);
            var factory = CreateFactory(target, null);
            AbilitySpecHandle grant = source.GrantAbility(CreateAbility(factory));
            source.TryExecuteAbility(grant);
            Assert.That(factory.LastExecution.CommitAfterTargetValidation() == AbilityCommitError.None,
                Is.True);

            bool consumed =
                factory.LastExecution.TryConsumeDamageHit(out var apply);
            bool repeated = factory.LastExecution.TryConsumeDamageHit(out _);

            Assert.That(consumed, Is.True);
            Assert.That(apply, Is.InstanceOf<ArgumentNullException>());
            Assert.That(repeated, Is.False);
            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(factory.LastExecution.EndReason,
                Is.EqualTo(AbilityEndReason.InternalError));
            AssertHealth(target, 100f);
        }

        private static TargetDamageExecutionFactory CreateFactory(
            AbilitySystemComponent target,
            GameplayEffectDefinition damage)
        {
            return new TargetDamageExecutionFactory(
                new FixedAbilityTargetProvider(target.AbilitySystemId),
                new MutableResolver(target),
                damage);
        }

        private static AbilityDefinition CreateAbility(
            TargetDamageExecutionFactory factory,
            GameplayEffectDefinition cost = null,
            long? abilityId = null)
        {
            return new TestAbilityDefinition(
                abilityId ?? 1,
                "TargetDamageAbility",
                5,
                factory,
                cost);
        }

        private static GameplayEffectDefinition CreateDamage(
            int id,
            float amount,
            GameplayTagRequirements targetRequirements = default)
        {
            return new TestGameplayEffectDefinition(
                id,
                $"Damage.{id}",
                GameplayEffectDurationPolicy.Instant,
                new TestGameplayEffectDefinitionData
                {
                    Modifiers = new[]
                    {
                        new GameplayEffectModifier(
                            Health,
                            ModifierOperation.Add,
                            -amount),
                    },
                },
                targetRequirements: targetRequirements);
        }

        private static GameplayEffectDefinition CreateManaCost(
            int id,
            float magnitude)
        {
            var factory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        Mana,
                        ModifierOperation.Add,
                        magnitude),
                },
            };
            return GameplayEffectTestUtility.CreateDefinition(
                id,
                GameplayEffectDurationPolicy.Instant,
                factory);
        }

        private static ActiveGameplayEffectId ApplyInvulnerable(
            AbilitySystemComponent target)
        {
            var factory = new TestGameplayEffectDefinitionData
            {
                GrantedTags = new[] { Invulnerable },
            };
            GameplayEffectDefinition definition =
                GameplayEffectTestUtility.CreateDefinition(
                    90,
                    GameplayEffectDurationPolicy.Infinite,
                    factory);
            return GameplayEffectTestUtility.Apply(target, definition);
        }

        private static AbilitySystemComponent CreateSource(
            GameplayTagRegistry registry,
            float mana,
            float? health = null)
        {
            if (health.HasValue)
            {
                return GameplayEffectTestUtility.CreateComponent(
                    registry,
                    new TestAttributeDefinition(Mana, "Mana", mana, 0f, 100f),
                    new TestAttributeDefinition(
                        Health,
                        "Health",
                        health.Value,
                        0f,
                        100f));
            }

            return GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Mana, "Mana", mana, 0f, 100f));
        }

        private static AbilitySystemComponent CreateTarget(
            GameplayTagRegistry registry,
            float health)
        {
            return GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Health, "Health", health, 0f, 100f));
        }

        private static void AssertHealth(
            AbilitySystemComponent component,
            float expected)
        {
            Assert.That(component.TryGetBaseValue(Health, out float value), Is.True);
            Assert.That(value, Is.EqualTo(expected));
        }

        private static void AssertMana(
            AbilitySystemComponent component,
            float expected)
        {
            Assert.That(component.TryGetBaseValue(Mana, out float value), Is.True);
            Assert.That(value, Is.EqualTo(expected));
        }

        private sealed class MutableResolver
        {
            private readonly Dictionary<long, AbilitySystemComponent> _components =
                new Dictionary<long, AbilitySystemComponent>();

            internal MutableResolver(params AbilitySystemComponent[] components)
            {
                for (int i = 0; i < components.Length; i++)
                {
                    Add(components[i]);
                }
            }

            internal void Add(AbilitySystemComponent component)
            {
                if (component != null)
                {
                    _components[component.AbilitySystemId] = component;
                }
            }

            internal void Remove(long componentId)
            {
                _components.Remove(componentId);
            }

            internal bool TryResolve(
                long componentId,
                out AbilitySystemComponent component)
            {
                if (componentId > 0 &&
                    _components.TryGetValue(componentId, out component) &&
                    component.IsActive)
                {
                    return true;
                }

                component = null;
                return false;
            }
        }

        private sealed class MutableTargetProvider : IAbilityTargetProvider
        {
            internal MutableTargetProvider(long targetId)
            {
                TargetId = targetId;
            }

            internal long TargetId { get; set; }

            internal int CallCount { get; private set; }

            public bool TryAcquireTarget(
                long sourceId,
                out long targetId)
            {
                CallCount++;
                if (sourceId <= 0 || TargetId <= 0)
                {
                    targetId = default;
                    return false;
                }

                targetId = TargetId;
                return true;
            }
        }

        private sealed class TargetDamageExecutionFactory
            : IAbilityExecutionFactory
        {
            private readonly IAbilityTargetProvider _targetProvider;
            private readonly MutableResolver _resolver;
            private readonly GameplayEffectDefinition _damageDefinition;

            internal TargetDamageExecutionFactory(
                IAbilityTargetProvider targetProvider,
                MutableResolver resolver,
                GameplayEffectDefinition damageDefinition)
            {
                _targetProvider = targetProvider;
                _resolver = resolver;
                _damageDefinition = damageDefinition;
            }

            internal TargetDamageExecution LastExecution { get; private set; }

            public bool TryCreate(
                in AbilityExecutionCreationContext context,
                out AbilityExecution execution)
            {
                LastExecution = new TargetDamageExecution(
                    context,
                    _targetProvider,
                    _resolver,
                    _damageDefinition);
                execution = LastExecution;
                return true;
            }
        }

        private sealed class TargetDamageExecution : AbilityExecution
        {
            private readonly IAbilityTargetProvider _targetProvider;
            private readonly MutableResolver _resolver;
            private readonly GameplayEffectDefinition _damageDefinition;
            private long _targetId;
            private bool _hasConsumedDamageHit;

            internal TargetDamageExecution(
                in AbilityExecutionCreationContext context,
                IAbilityTargetProvider targetProvider,
                MutableResolver resolver,
                GameplayEffectDefinition damageDefinition)
                : base(context)
            {
                _targetProvider = targetProvider;
                _resolver = resolver;
                _damageDefinition = damageDefinition;
            }

            internal AbilityCommitError Commit()
            {
                return TryCommitAbility();
            }

            internal AbilityCommitError CommitAfterTargetValidation()
            {
                if (State != AbilityExecutionState.Running ||
                    _resolver == null ||
                    !_resolver.TryResolve(_targetId, out _))
                {
                    TryEndAbility(AbilityEndReason.InvalidTarget);
                    return AbilityCommitError.ExecutionNotRunning;
                }

                return TryCommitAbility();
            }

            internal ActiveGameplayEffectId ApplyForTest(
                AbilitySystemComponent target,
                GameplayEffectDefinition definition)
            {
                return ApplyGameplayEffectToTarget(target, definition);
            }

            internal bool TryConsumeDamageHit(
                out Exception error)
            {
                if (State != AbilityExecutionState.Running ||
                    !HasCommitted ||
                    _hasConsumedDamageHit)
                {
                    error = null;
                    return false;
                }

                _hasConsumedDamageHit = true;
                if (_resolver == null ||
                    !_resolver.TryResolve(_targetId, out var target))
                {
                    error = new KeyNotFoundException(
                        "Ability target was not found.");
                    return true;
                }

                try
                {
                    ApplyGameplayEffectToTarget(target, _damageDefinition);
                    error = null;
                }
                catch (InvalidOperationException exception)
                {
                    error = exception;
                }
                catch (Exception exception)
                {
                    error = exception;
                    TryEndAbility(AbilityEndReason.InternalError);
                }

                return true;
            }

            protected override void OnStart()
            {
                if (_targetProvider == null ||
                    !_targetProvider.TryAcquireTarget(Id.OwnerId, out _targetId) ||
                    _targetId <= 0)
                {
                    TryEndAbility(AbilityEndReason.InvalidTarget);
                }
            }
        }
    }
}
