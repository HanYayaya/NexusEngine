using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class GameplayTagRegistryTests
    {
        private const long StateTag = 100;
        private const long AbilityTag = 101;
        private const long CastingTag = 102;

        [Test]
        public void Create_InvalidId_Throws()
        {
            Assert.Throws<ArgumentException>(() => GameplayTagRegistry.Create(
                new IGameplayTagDefinition[]
                {
                    new TestGameplayTagDefinition(default, "Invalid"),
                }));
        }

        [Test]
        public void Create_DuplicateId_Throws()
        {
            Assert.Throws<ArgumentException>(() => GameplayTagRegistry.Create(
                new IGameplayTagDefinition[]
                {
                    new TestGameplayTagDefinition(StateTag, "State"),
                    new TestGameplayTagDefinition(StateTag, "Replacement"),
                }));
        }

        [Test]
        public void Create_SelfParent_Throws()
        {
            Assert.Throws<ArgumentException>(() => GameplayTagRegistry.Create(
                new IGameplayTagDefinition[]
                {
                    new TestGameplayTagDefinition(StateTag, "State", StateTag),
                }));
        }

        [Test]
        public void Create_ChildBeforeParent_BuildsNearestFirstAncestorChain()
        {
            GameplayTagRegistry registry = GameplayTagRegistry.Create(
                new IGameplayTagDefinition[]
                {
                    new TestGameplayTagDefinition(
                        CastingTag,
                        "State.Ability.Casting",
                        AbilityTag),
                    new TestGameplayTagDefinition(StateTag, "State"),
                    new TestGameplayTagDefinition(
                        AbilityTag,
                        "State.Ability",
                        StateTag),
                });

            var ancestors = registry.GetAncestors(CastingTag);
            Assert.That(registry.Count, Is.EqualTo(3));
            Assert.That(ancestors.Count, Is.EqualTo(2));
            Assert.That(ancestors[0], Is.EqualTo(AbilityTag));
            Assert.That(ancestors[1], Is.EqualTo(StateTag));
        }

        [Test]
        public void Create_MissingParent_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => GameplayTagRegistry.Create(
                new IGameplayTagDefinition[]
                {
                    new TestGameplayTagDefinition(
                        CastingTag,
                        "State.Ability.Casting",
                        AbilityTag),
                }));
        }

        [Test]
        public void Create_TwoNodeCycle_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => GameplayTagRegistry.Create(
                new IGameplayTagDefinition[]
                {
                    new TestGameplayTagDefinition(StateTag, "State", AbilityTag),
                    new TestGameplayTagDefinition(
                        AbilityTag,
                        "State.Ability",
                        StateTag),
                }));
        }

        [Test]
        public void Create_IndirectCycle_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => GameplayTagRegistry.Create(
                new IGameplayTagDefinition[]
                {
                    new TestGameplayTagDefinition(StateTag, "A", AbilityTag),
                    new TestGameplayTagDefinition(AbilityTag, "B", CastingTag),
                    new TestGameplayTagDefinition(CastingTag, "C", StateTag),
                }));
        }

        [Test]
        public void ContainsTag_UsesCreatedIndex()
        {
            GameplayTagRegistry registry = CreateValidRegistry();

            Assert.That(registry.ContainsTag(StateTag), Is.True);
            Assert.That(registry.ContainsTag(default), Is.False);
            Assert.That(registry.ContainsTag(999), Is.False);
            Assert.Throws<ArgumentException>(() => registry.GetAncestors(default));
            Assert.Throws<KeyNotFoundException>(() => registry.GetAncestors(999));
        }

        private static GameplayTagRegistry CreateValidRegistry()
        {
            return GameplayTagRegistry.Create(
                new IGameplayTagDefinition[]
                {
                    new TestGameplayTagDefinition(StateTag, "State"),
                    new TestGameplayTagDefinition(
                        AbilityTag,
                        "State.Ability",
                        StateTag),
                    new TestGameplayTagDefinition(
                        CastingTag,
                        "State.Ability.Casting",
                        AbilityTag),
                });
        }
    }
}
