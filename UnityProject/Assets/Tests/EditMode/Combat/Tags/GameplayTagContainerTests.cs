using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class GameplayTagContainerTests
    {
        private const long StateTag = 100;
        private const long AbilityTag = 101;
        private const long CastingTag = 102;
        private const long ChannelingTag = 103;
        private const long CooldownTag = 200;
        private const long UnknownTag = 999;

        [Test]
        public void Constructor_NullRegistry_IsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new GameplayTagContainer(null));
        }

        [Test]
        public void AddChild_ExactAndHierarchicalQueriesUseSingleDirection()
        {
            GameplayTagContainer container = CreateContainer();

            container.AddTag(CastingTag);

            Assert.That(container.HasTagExact(CastingTag), Is.True);
            Assert.That(container.HasTagExact(AbilityTag), Is.False);
            Assert.That(container.HasTag(CastingTag), Is.True);
            Assert.That(container.HasTag(AbilityTag), Is.True);
            Assert.That(container.HasTag(StateTag), Is.True);
            Assert.That(container.HasTag(CooldownTag), Is.False);
        }

        [Test]
        public void AddParent_DoesNotMatchChildQuery()
        {
            GameplayTagContainer container = CreateContainer();

            container.AddTag(AbilityTag);

            Assert.That(container.HasTag(AbilityTag), Is.True);
            Assert.That(container.HasTag(StateTag), Is.True);
            Assert.That(container.HasTag(CastingTag), Is.False);
        }

        [Test]
        public void InvalidAndUnknownQueries_Throw()
        {
            GameplayTagContainer container = CreateContainer();

            Assert.Throws<ArgumentException>(() => container.HasTag(default));
            Assert.Throws<ArgumentException>(() => container.HasTagExact(default));
            Assert.Throws<KeyNotFoundException>(() => container.HasTag(UnknownTag));
            Assert.Throws<KeyNotFoundException>(() => container.HasTagExact(UnknownTag));
        }

        [Test]
        public void HasAnyAndHasAll_UseHierarchicalAndEmptyCollectionRules()
        {
            GameplayTagContainer container = CreateContainer();
            container.AddTag(CastingTag);

            Assert.That(container.HasAny(Array.Empty<long>()), Is.False);
            Assert.That(container.HasAll(Array.Empty<long>()), Is.True);
            Assert.Throws<ArgumentNullException>(() => container.HasAny(null));
            Assert.Throws<ArgumentNullException>(() => container.HasAll(null));
            Assert.That(container.HasAny(new[] { CooldownTag, AbilityTag }), Is.True);
            Assert.That(container.HasAll(new[] { StateTag, AbilityTag, CastingTag }), Is.True);
            Assert.Throws<KeyNotFoundException>(
                () => container.HasAll(new[] { StateTag, UnknownTag }));
            Assert.That(container.HasAll(new[] { AbilityTag, AbilityTag }), Is.True);
        }

        [Test]
        public void FirstGrant_UpdatesDirectAndMatchCountsAndReturnsGrant()
        {
            GameplayTagContainer container = CreateContainer();

            GameplayTagGrant grant = container.AddTag(CastingTag);

            Assert.That(grant, Is.Not.Null);
            Assert.That(grant.TagId, Is.EqualTo(CastingTag));
            AssertCount(container, CastingTag, direct: 1, match: 1);
            AssertCount(container, AbilityTag, direct: 0, match: 1);
            AssertCount(container, StateTag, direct: 0, match: 1);
        }

        [Test]
        public void TwoSourcesGrantSameTag_RemovingOneKeepsTagPresent()
        {
            GameplayTagContainer container = CreateContainer();
            GameplayTagGrant first = container.AddTag(CastingTag);
            GameplayTagGrant second = container.AddTag(CastingTag);

            Assert.That(first, Is.Not.EqualTo(second));
            AssertCount(container, CastingTag, direct: 2, match: 2);
            AssertCount(container, AbilityTag, direct: 0, match: 2);

            container.RemoveTag(first);
            Assert.That(container.HasTagExact(CastingTag), Is.True);
            AssertCount(container, CastingTag, direct: 1, match: 1);

            container.RemoveTag(second);
            Assert.That(container.HasTag(CastingTag), Is.False);
            Assert.That(container.HasTag(AbilityTag), Is.False);
        }

        [Test]
        public void SiblingTags_KeepSharedAncestorsPresentUntilLastChildIsRemoved()
        {
            GameplayTagContainer container = CreateContainer();
            GameplayTagGrant casting = container.AddTag(CastingTag);
            GameplayTagGrant channeling = container.AddTag(ChannelingTag);

            AssertCount(container, AbilityTag, direct: 0, match: 2);
            AssertCount(container, StateTag, direct: 0, match: 2);

            container.RemoveTag(casting);
            Assert.That(container.HasTag(AbilityTag), Is.True);

            container.RemoveTag(channeling);
            Assert.That(container.HasTag(StateTag), Is.False);
        }

        [Test]
        public void DuplicateRemoval_ThrowsWithoutChangingOtherSources()
        {
            GameplayTagContainer container = CreateContainer();
            GameplayTagGrant first = container.AddTag(CastingTag);
            GameplayTagGrant second = container.AddTag(CastingTag);
            container.RemoveTag(first);

            Assert.Throws<KeyNotFoundException>(() => container.RemoveTag(first));

            AssertCount(container, CastingTag, direct: 1, match: 1);
            container.RemoveTag(second);
        }

        [Test]
        public void Remove_GrantFromAnotherContainer_ThrowsWithoutMutation()
        {
            GameplayTagContainer firstContainer = CreateContainer();
            GameplayTagContainer secondContainer = CreateContainer();
            GameplayTagGrant grant = firstContainer.AddTag(CastingTag);

            Assert.Throws<KeyNotFoundException>(() => secondContainer.RemoveTag(grant));
            AssertCount(firstContainer, CastingTag, direct: 1, match: 1);
            AssertCount(secondContainer, CastingTag, direct: 0, match: 0);
        }

        [Test]
        public void Remove_NullGrant_Throws()
        {
            GameplayTagContainer container = CreateContainer();

            Assert.Throws<KeyNotFoundException>(() => container.RemoveTag(null));
        }

        [Test]
        public void Add_InvalidOrUnknownTag_ThrowsWithoutMutation()
        {
            GameplayTagContainer container = CreateContainer();

            Assert.Throws<ArgumentException>(() => container.AddTag(default));
            Assert.Throws<KeyNotFoundException>(() => container.AddTag(UnknownTag));

            AssertCount(container, StateTag, direct: 0, match: 0);
        }

        [Test]
        public void Clear_InvalidatesOldGrants()
        {
            GameplayTagContainer container = CreateContainer();
            GameplayTagGrant oldGrant = container.AddTag(CastingTag);

            container.Clear();
            GameplayTagGrant newGrant = container.AddTag(CastingTag);

            Assert.That(newGrant, Is.Not.EqualTo(oldGrant));
            Assert.Throws<KeyNotFoundException>(() => container.RemoveTag(oldGrant));
            AssertCount(container, CastingTag, direct: 1, match: 1);
        }

        private static GameplayTagContainer CreateContainer()
        {
            GameplayTagRegistry registry = GameplayTagRegistry.Create(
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
                    new TestGameplayTagDefinition(
                        ChannelingTag,
                        "State.Ability.Channeling",
                        AbilityTag),
                    new TestGameplayTagDefinition(CooldownTag, "Cooldown"),
                });
            return new GameplayTagContainer(registry);
        }

        private static void AssertCount(
            GameplayTagContainer container,
            long tagId,
            int direct,
            int match)
        {
            FieldInfo field = typeof(GameplayTagContainer).GetField(
                "m_Tags",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            var tags = (Dictionary<long, GameplayTagEntry>)field.GetValue(container);

            if (!tags.TryGetValue(tagId, out GameplayTagEntry entry))
            {
                Assert.That(direct, Is.EqualTo(0));
                Assert.That(match, Is.EqualTo(0));
                return;
            }

            Assert.That(entry.DirectCount, Is.EqualTo(direct));
            Assert.That(entry.MatchCount, Is.EqualTo(match));
        }

    }
}
