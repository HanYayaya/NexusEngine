using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class GameplayEffectApplicationTests
    {
        private const long Attack = 1;

        private const long Health = 2;

        private const long Cooldown = 1;

        private const long Immune = 2;

        [Test]
        public void Instant_AddMultiply_MultipliesBaseAndAddSum()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 1000f));
            var factory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        Attack,
                        ModifierOperation.Add,
                        10f),
                    new GameplayEffectModifier(
                        Attack,
                        ModifierOperation.Multiply,
                        1.2f),
                },
            };
            GameplayEffectDefinition definition =
                GameplayEffectTestUtility.CreateDefinition(
                    1,
                    GameplayEffectDurationPolicy.Instant,
                    factory);

            ActiveGameplayEffectId executionId =
                GameplayEffectTestUtility.Apply(target, definition);

            Assert.That(executionId.IsValid, Is.False);
            Assert.That(target.TryGetBaseValue(Attack, out float attack), Is.True);
            Assert.That(attack, Is.EqualTo(132f).Within(0.001f));
        }

        [Test]
        public void Instant_Override_UsesPriorityThenLaterEntry()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 1000f));
            var factory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        Attack,
                        ModifierOperation.Override,
                        400f,
                        2),
                    new GameplayEffectModifier(
                        Attack,
                        ModifierOperation.Override,
                        500f,
                        2),
                    new GameplayEffectModifier(
                        Attack,
                        ModifierOperation.Override,
                        900f,
                        1),
                    new GameplayEffectModifier(
                        Attack,
                        ModifierOperation.Add,
                        100f),
                },
            };
            GameplayEffectDefinition definition =
                GameplayEffectTestUtility.CreateDefinition(
                    1,
                    GameplayEffectDurationPolicy.Instant,
                    factory);

            GameplayEffectTestUtility.Apply(target, definition);
            Assert.That(target.TryGetBaseValue(Attack, out float attack), Is.True);
            Assert.That(attack, Is.EqualTo(500f));
        }

        [Test]
        public void Instant_MultipleAttributes_ClampsAndQueuesOneChangePerAttribute()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 200f),
                new TestAttributeDefinition(Health, "Health", 100f, 0f, 100f));
            var factory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        Attack,
                        ModifierOperation.Add,
                        150f),
                    new GameplayEffectModifier(
                        Attack,
                        ModifierOperation.Add,
                        10f),
                    new GameplayEffectModifier(
                        Health,
                        ModifierOperation.Add,
                        -25f),
                },
            };
            GameplayEffectDefinition definition =
                GameplayEffectTestUtility.CreateDefinition(
                    1,
                    GameplayEffectDurationPolicy.Instant,
                    factory);

            GameplayEffectTestUtility.Apply(target, definition);
            var changes = new List<GameplayEffectAttributeChange>();
            int count = target.DrainGameplayEffectAttributeChanges(changes);

            Assert.That(target.TryGetBaseValue(Attack, out float attack), Is.True);
            Assert.That(target.TryGetBaseValue(Health, out float health), Is.True);
            Assert.That(attack, Is.EqualTo(200f));
            Assert.That(health, Is.EqualTo(75f));
            Assert.That(count, Is.EqualTo(2));
            Assert.That(changes[0].AttributeId, Is.EqualTo(Attack));
            Assert.That(changes[0].Reason, Is.EqualTo(
                GameplayEffectAttributeChangeReason.InstantApplied));
            Assert.That(changes[1].AttributeId, Is.EqualTo(Health));
        }

        [Test]
        public void Instant_NoActualValueChange_DoesNotQueueAttributeChange()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Health, "Health", 100f, 0f, 100f));
            var factory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        Health,
                        ModifierOperation.Add,
                        50f),
                },
            };
            GameplayEffectDefinition definition =
                GameplayEffectTestUtility.CreateDefinition(
                    1,
                    GameplayEffectDurationPolicy.Instant,
                    factory);

            GameplayEffectTestUtility.Apply(target, definition);

            Assert.That(target.DrainGameplayEffectAttributeChanges(
                new List<GameplayEffectAttributeChange>()), Is.EqualTo(0));
        }

        [Test]
        public void Persistent_ModifiersAggregateAcrossIndependentExecutions()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Attack, "Attack", 100f, 0f, 1000f));
            GameplayEffectDefinition ring = CreateInfiniteModifier(
                1,
                Attack,
                ModifierOperation.Multiply,
                1.2f);
            GameplayEffectDefinition weapon = CreateInfiniteModifier(
                2,
                Attack,
                ModifierOperation.Add,
                10f);

            ActiveGameplayEffectId ringExecutionId =
                GameplayEffectTestUtility.Apply(target, ring);
            ActiveGameplayEffectId weaponExecutionId =
                GameplayEffectTestUtility.Apply(target, weapon);

            Assert.That(ringExecutionId.IsValid, Is.True);
            Assert.That(weaponExecutionId.IsValid, Is.True);
            Assert.That(ringExecutionId, Is.Not.EqualTo(weaponExecutionId));
            Assert.That(target.TryGetBaseValue(Attack, out float baseValue), Is.True);
            Assert.That(target.TryGetCurrentValue(Attack, out float currentValue), Is.True);
            Assert.That(baseValue, Is.EqualTo(100f));
            Assert.That(currentValue, Is.EqualTo(132f).Within(0.001f));

            target.RemoveGameplayEffect(ringExecutionId);
            Assert.That(target.TryGetCurrentValue(Attack, out currentValue), Is.True);
            Assert.That(currentValue, Is.EqualTo(110f).Within(0.001f));
        }

        [Test]
        public void Persistent_SameTagUsesIndependentReferenceCounts()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Cooldown, "Cooldown"));
            AbilitySystemComponent target =
                GameplayEffectTestUtility.CreateComponent(registry);
            GameplayEffectDefinition definition = CreateDurationTag(
                1,
                Cooldown,
                3f);

            ActiveGameplayEffectId first =
                GameplayEffectTestUtility.Apply(target, definition);
            ActiveGameplayEffectId second =
                GameplayEffectTestUtility.Apply(target, definition);

            Assert.That(first.IsValid, Is.True);
            Assert.That(second.IsValid, Is.True);
            Assert.That(target.HasTag(Cooldown), Is.True);

            target.RemoveGameplayEffect(first);
            Assert.That(target.HasTag(Cooldown), Is.True);
            target.RemoveGameplayEffect(second);
            Assert.That(target.HasTag(Cooldown), Is.False);
        }

        [Test]
        public void Persistent_DuplicateGrantedTag_IsInvalidSpec()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Cooldown, "Cooldown"));
            AbilitySystemComponent target =
                GameplayEffectTestUtility.CreateComponent(registry);
            var factory = new TestGameplayEffectDefinitionData
            {
                Duration = 2f,
                GrantedTags = new[] { Cooldown, Cooldown },
            };
            GameplayEffectDefinition definition =
                GameplayEffectTestUtility.CreateDefinition(
                    1,
                    GameplayEffectDurationPolicy.Duration,
                    factory);

            Assert.Throws<ArgumentException>(
                () => GameplayEffectTestUtility.Apply(target, definition));
            Assert.That(target.HasTag(Cooldown), Is.False);
        }

        [Test]
        public void TargetBlockedRequirement_UsesHierarchicalTagMatch()
        {
            const long immunePoison = 3;
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Immune, "State.Immune"),
                new TestGameplayTagDefinition(
                    immunePoison,
                    "State.Immune.Poison",
                    Immune));
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Health, "Health", 100f, 0f, 100f));
            GameplayEffectDefinition immunity = CreateInfiniteTag(
                1,
                immunePoison);
            Assert.That(GameplayEffectTestUtility.Apply(target, immunity).IsValid,
                Is.True);

            var damageFactory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        Health,
                        ModifierOperation.Add,
                        -10f),
                },
            };
            var requirements = new GameplayTagRequirements(
                null,
                new[] { Immune });
            GameplayEffectDefinition damage =
                GameplayEffectTestUtility.CreateDefinition(
                    2,
                    GameplayEffectDurationPolicy.Instant,
                    damageFactory,
                    targetRequirements: requirements);

            Assert.Throws<InvalidOperationException>(
                () => GameplayEffectTestUtility.Apply(target, damage));
            Assert.That(target.TryGetBaseValue(Health, out float health), Is.True);
            Assert.That(health, Is.EqualTo(100f));
        }

        [Test]
        public void MissingSourceRequiredTag_RejectsEnvironmentEffect()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Immune, "Required.Source"));
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Health, "Health", 100f, 0f, 100f));
            var factory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        Health,
                        ModifierOperation.Add,
                        -10f),
                },
            };
            GameplayEffectDefinition definition =
                GameplayEffectTestUtility.CreateDefinition(
                    1,
                    GameplayEffectDurationPolicy.Instant,
                    factory,
                    new GameplayTagRequirements(new[] { Immune }, null));

            Assert.Throws<InvalidOperationException>(
                () => GameplayEffectTestUtility.Apply(target, definition));
        }

        [Test]
        public void InvalidRequirementTag_ReturnsInvalidDefinition()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Health, "Health", 100f, 0f, 100f));
            var factory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        Health,
                        ModifierOperation.Add,
                        -10f),
                },
            };
            GameplayEffectDefinition definition =
                GameplayEffectTestUtility.CreateDefinition(
                    1,
                    GameplayEffectDurationPolicy.Instant,
                    factory,
                    targetRequirements: new GameplayTagRequirements(
                        new[] { 999L },
                        null));

            Assert.Throws<ArgumentException>(
                () => GameplayEffectTestUtility.Apply(target, definition));
        }

        private static GameplayEffectDefinition CreateInfiniteModifier(
            int id,
            long attributeId,
            ModifierOperation operation,
            float magnitude)
        {
            var factory = new TestGameplayEffectDefinitionData
            {
                Modifiers = new[]
                {
                    new GameplayEffectModifier(
                        attributeId,
                        operation,
                        magnitude),
                },
            };
            return GameplayEffectTestUtility.CreateDefinition(
                id,
                GameplayEffectDurationPolicy.Infinite,
                factory);
        }

        private static GameplayEffectDefinition CreateDurationTag(
            int id,
            long tagId,
            float duration)
        {
            var factory = new TestGameplayEffectDefinitionData
            {
                Duration = duration,
                GrantedTags = new[] { tagId },
            };
            return GameplayEffectTestUtility.CreateDefinition(
                id,
                GameplayEffectDurationPolicy.Duration,
                factory);
        }

        private static GameplayEffectDefinition CreateInfiniteTag(
            int id,
            long tagId)
        {
            var factory = new TestGameplayEffectDefinitionData
            {
                GrantedTags = new[] { tagId },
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
    }
}
