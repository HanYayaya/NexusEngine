using System.Collections.Generic;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class GameplayEffectDamageTests
    {
        private const long Health = 1;

        private const long Invulnerable = 1;

        [Test]
        public void FixedDamage_ChangesHealthAndQueuesActualDamage()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = CreateTarget(registry, 100f);

            ActiveGameplayEffectId executionId = GameplayEffectTestUtility.Apply(
                target,
                CreateDamage(1, 25f));
            var changes = new List<GameplayEffectAttributeChange>();

            Assert.That(executionId.IsValid, Is.False);
            Assert.That(target.TryGetBaseValue(Health, out float health), Is.True);
            Assert.That(health, Is.EqualTo(75f));
            Assert.That(target.DrainGameplayEffectAttributeChanges(changes),
                Is.EqualTo(1));
            Assert.That(changes[0].OldBaseValue - changes[0].NewBaseValue,
                Is.EqualTo(25f));
            Assert.That(changes[0].ActiveGameplayEffectId.IsValid, Is.False);
            Assert.That(changes[0].SourceId, Is.EqualTo(0));
            Assert.That(changes[0].EffectLevel, Is.EqualTo(1));
            Assert.That(changes[0].AbilitySpecHandle.IsValid, Is.False);
            Assert.That(changes[0].AbilityExecutionId.IsValid, Is.False);
        }

        [Test]
        public void Overkill_ClampsHealthAndReportsOnlyActualDamage()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = CreateTarget(registry, 10f);

            GameplayEffectTestUtility.Apply(target, CreateDamage(1, 25f));
            var changes = new List<GameplayEffectAttributeChange>();
            target.DrainGameplayEffectAttributeChanges(changes);

            Assert.That(target.TryGetBaseValue(Health, out float health), Is.True);
            Assert.That(health, Is.EqualTo(0f));
            Assert.That(changes, Has.Count.EqualTo(1));
            Assert.That(changes[0].OldBaseValue - changes[0].NewBaseValue,
                Is.EqualTo(10f));
        }

        [Test]
        public void DamageAtZeroHealth_SucceedsWithoutNotification()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = CreateTarget(registry, 0f);

            GameplayEffectTestUtility.Apply(target, CreateDamage(1, 25f));

            Assert.That(target.DrainGameplayEffectAttributeChanges(
                new List<GameplayEffectAttributeChange>()), Is.EqualTo(0));
        }

        [Test]
        public void InvulnerableTag_BlocksDamageWithoutHealthChange()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry(
                new TestGameplayTagDefinition(Invulnerable, "State.Invulnerable"));
            AbilitySystemComponent target = CreateTarget(registry, 100f);
            var invulnerableFactory = new TestGameplayEffectDefinitionData
            {
                GrantedTags = new[] { Invulnerable },
            };
            GameplayEffectDefinition invulnerable =
                GameplayEffectTestUtility.CreateDefinition(
                    1,
                    GameplayEffectDurationPolicy.Infinite,
                    invulnerableFactory);
            Assert.That(GameplayEffectTestUtility.Apply(target, invulnerable).IsValid,
                Is.True);
            target.DrainGameplayEffectAttributeChanges(
                new List<GameplayEffectAttributeChange>());

            GameplayEffectDefinition damage = CreateDamage(
                2,
                25f,
                new GameplayTagRequirements(null, new[] { Invulnerable }));
            Assert.Throws<System.InvalidOperationException>(
                () => GameplayEffectTestUtility.Apply(target, damage));
            Assert.That(target.TryGetBaseValue(Health, out float health), Is.True);
            Assert.That(health, Is.EqualTo(100f));
            Assert.That(target.DrainGameplayEffectAttributeChanges(
                new List<GameplayEffectAttributeChange>()), Is.EqualTo(0));
        }

        [Test]
        public void PersistentAttributeChange_UsesRenamedExecutionIdAndSourceMetadata()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent source =
                GameplayEffectTestUtility.CreateComponent(registry);
            AbilitySystemComponent target = CreateTarget(registry, 100f);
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
                    GameplayEffectDurationPolicy.Infinite,
                    factory);
            var specHandle = new AbilitySpecHandle(source.AbilitySystemId, 3);
            var abilityExecutionId = new AbilityExecutionId(
                source.AbilitySystemId,
                7);

            ActiveGameplayEffectId executionId = GameplayEffectTestUtility.Apply(
                target,
                definition,
                source,
                4,
                specHandle,
                abilityExecutionId);
            var applied = new List<GameplayEffectAttributeChange>();
            target.DrainGameplayEffectAttributeChanges(applied);
            target.RemoveGameplayEffect(executionId);
            var removed = new List<GameplayEffectAttributeChange>();
            target.DrainGameplayEffectAttributeChanges(removed);

            AssertMetadata(
                applied[0],
                executionId,
                source.AbilitySystemId,
                specHandle,
                abilityExecutionId);
            AssertMetadata(
                removed[0],
                executionId,
                source.AbilitySystemId,
                specHandle,
                abilityExecutionId);
        }

        private static void AssertMetadata(
            GameplayEffectAttributeChange change,
            ActiveGameplayEffectId effectExecutionId,
            long sourceId,
            AbilitySpecHandle specHandle,
            AbilityExecutionId abilityExecutionId)
        {
            Assert.That(change.ActiveGameplayEffectId,
                Is.EqualTo(effectExecutionId));
            Assert.That(change.SourceId, Is.EqualTo(sourceId));
            Assert.That(change.EffectLevel, Is.EqualTo(4));
            Assert.That(change.AbilitySpecHandle, Is.EqualTo(specHandle));
            Assert.That(change.AbilityExecutionId,
                Is.EqualTo(abilityExecutionId));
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

        private static AbilitySystemComponent CreateTarget(
            GameplayTagRegistry registry,
            float health)
        {
            return GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Health, "Health", health, 0f, 100f));
        }
    }
}
