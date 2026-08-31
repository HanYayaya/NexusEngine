using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class AbilitySystemComponentAbilityTests
    {
        private static readonly long TestAbilityId = 100;
        private static readonly long OtherAbilityId = 200;

        [Test]
        public void GrantAbility_DefaultLevelCreatesEnabledOwnedSpec()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilityDefinition definition = CreateDefinition();

            AbilitySpecHandle grant = component.GrantAbility(definition);
            AbilitySpecSnapshot query = component.GetAbilitySpec(grant);

            Assert.That(grant.IsValid, Is.True);
            Assert.That(
                grant.OwnerId,
                Is.EqualTo(component.AbilitySystemId));
            Assert.That(grant.LocalValue, Is.EqualTo(1));
            Assert.That(query.IsValid, Is.True);
            Assert.That(query.Definition, Is.SameAs(definition));
            Assert.That(query.AbilityId, Is.EqualTo(TestAbilityId));
            Assert.That(query.Level, Is.EqualTo(1));
            Assert.That(query.IsEnabled, Is.True);
        }

        [Test]
        public void GrantAbility_ValidSpecifiedLevelIsPreserved()
        {
            AbilitySystemComponent component = CreateComponent();

            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(), 4);

            Assert.That(grant.IsValid, Is.True);
            Assert.That(component.GetAbilitySpec(grant).Level, Is.EqualTo(4));
        }

        [Test]
        public void GrantAbility_NullDefinitionFailsWithoutAllocatingHandle()
        {
            AbilitySystemComponent component = CreateComponent();

            Assert.Throws<ArgumentNullException>(() =>
                component.GrantAbility(null));
            AbilitySpecHandle success = component.GrantAbility(CreateDefinition());

            Assert.That(success.LocalValue, Is.EqualTo(1));
        }

        [Test]
        public void GrantAbility_InvalidAbilityIdReturnsSpecificError()
        {
            AbilitySystemComponent component = CreateComponent();
            var definition = new TestAbilityDefinition(
                default,
                "Invalid",
                1,
                TestAbilityExecutionFactory.Instance);

            Assert.Throws<ArgumentException>(() =>
                component.GrantAbility(definition));
            Assert.That(component.HasAbility(default), Is.False);
        }

        [TestCase(null, 1)]
        [TestCase("", 1)]
        [TestCase("   ", 1)]
        [TestCase("Invalid", 0)]
        public void GrantAbility_InvalidDefinitionFailsWithoutMutation(
            string debugName,
            int maxLevel)
        {
            AbilitySystemComponent component = CreateComponent();
            var definition = new TestAbilityDefinition(
                TestAbilityId,
                debugName,
                maxLevel,
                TestAbilityExecutionFactory.Instance);

            Assert.Throws<ArgumentException>(() =>
                component.GrantAbility(definition));
            Assert.That(component.HasAbility(TestAbilityId), Is.False);
        }

        [Test]
        public void GrantAbility_InvalidAndUnsupportedLevelUseDifferentErrors()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilityDefinition definition = CreateDefinition(maxLevel: 3);

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                component.GrantAbility(definition, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                component.GrantAbility(definition, 4));
            AbilitySpecHandle success = component.GrantAbility(definition, 3);

            Assert.That(success.LocalValue, Is.EqualTo(1));
        }

        [Test]
        public void GrantAbility_DuplicateAbilityIdCreatesIndependentSpecs()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilityDefinition definition = CreateDefinition();

            AbilitySpecHandle first = component.GrantAbility(definition, 2);
            AbilitySpecHandle second = component.GrantAbility(definition, 4);

            Assert.That(first.IsValid, Is.True);
            Assert.That(second.IsValid, Is.True);
            Assert.That(first, Is.Not.EqualTo(second));
            Assert.That(component.GetAbilitySpec(first).Level, Is.EqualTo(2));
            Assert.That(component.GetAbilitySpec(second).Level, Is.EqualTo(4));
        }

        [Test]
        public void GrantAbility_SharedDefinitionUsesDifferentOwnersPerAsc()
        {
            AbilitySystemComponent first = CreateComponent();
            AbilitySystemComponent second = CreateComponent();
            AbilityDefinition definition = CreateDefinition();

            AbilitySpecHandle firstGrant = first.GrantAbility(definition);
            AbilitySpecHandle secondGrant = second.GrantAbility(definition);

            Assert.That(
                firstGrant.OwnerId,
                Is.EqualTo(first.AbilitySystemId));
            Assert.That(
                secondGrant.OwnerId,
                Is.EqualTo(second.AbilitySystemId));
            Assert.That(firstGrant, Is.Not.EqualTo(secondGrant));
            Assert.That(first.GetAbilitySpec(firstGrant).Definition,
                Is.SameAs(second.GetAbilitySpec(secondGrant).Definition));
        }

        [Test]
        public void GrantAbility_HandleOverflowDoesNotCreateRecord()
        {
            AbilitySystemComponent component = CreateComponent();
            SetPrivateField(component, "m_NextAbilitySpecLocalValue", 0UL);

            Assert.Throws<OverflowException>(() =>
                component.GrantAbility(CreateDefinition()));
            Assert.That(component.HasAbility(TestAbilityId), Is.False);
        }

        [Test]
        public void GetAbilitySpec_DistinguishesInvalidWrongOwnerAndNotFound()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySystemComponent other = CreateComponent();
            AbilitySpecHandle otherGrant = other.GrantAbility(CreateDefinition());
            var missing = new AbilitySpecHandle(component.AbilitySystemId, 999);

            Assert.Throws<ArgumentException>(() =>
                component.GetAbilitySpec(default));
            Assert.Throws<ArgumentException>(() =>
                component.GetAbilitySpec(otherGrant));
            Assert.Throws<KeyNotFoundException>(() =>
                component.GetAbilitySpec(missing));
        }

        [Test]
        public void GetAbilitySpecHandles_AppendsMatchesInGrantOrder()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilityDefinition definition = CreateDefinition();
            AbilitySpecHandle first = component.GrantAbility(definition);
            component.GrantAbility(CreateDefinition(OtherAbilityId));
            AbilitySpecHandle second = component.GrantAbility(definition);
            var sentinel = new AbilitySpecHandle(999L, 999);
            var results = new List<AbilitySpecHandle> { sentinel };

            int added = component.GetAbilitySpecHandles(TestAbilityId, results);

            Assert.That(added, Is.EqualTo(2));
            Assert.That(results, Is.EqualTo(new[] { sentinel, first, second }));
        }

        [Test]
        public void GetAbilitySpecHandles_RemovalPreservesRemainingOrder()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilityDefinition definition = CreateDefinition();
            AbilitySpecHandle first = component.GrantAbility(definition);
            AbilitySpecHandle middle = component.GrantAbility(definition);
            AbilitySpecHandle last = component.GrantAbility(definition);
            component.RemoveAbility(middle);
            var results = new List<AbilitySpecHandle>();

            component.GetAbilitySpecHandles(TestAbilityId, results);

            Assert.That(results, Is.EqualTo(new[] { first, last }));
        }

        [Test]
        public void AbilityIdQueries_HandleNullInvalidAndMissingInputs()
        {
            AbilitySystemComponent component = CreateComponent();
            component.GrantAbility(CreateDefinition());

            Assert.That(component.GetAbilitySpecHandles(TestAbilityId, null), Is.EqualTo(0));
            Assert.That(component.GetAbilitySpecHandles(default, new List<AbilitySpecHandle>()),
                Is.EqualTo(0));
            Assert.That(component.GetAbilitySpecHandles(
                999,
                new List<AbilitySpecHandle>()), Is.EqualTo(0));
            Assert.That(component.HasAbility(default), Is.False);
            Assert.That(component.HasAbility(999), Is.False);
        }

        [Test]
        public void HasAbility_IncludesDisabledSpec()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            component.SetAbilityEnabled(grant, false);

            Assert.That(component.HasAbility(TestAbilityId), Is.True);
            Assert.That(component.GetAbilitySpec(grant).IsEnabled, Is.False);
        }

        [Test]
        public void SetAbilityLevel_ChangesLevelWithoutChangingHandle()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(), 1);

            component.SetAbilityLevel(grant, 4);

            Assert.That(component.GetAbilitySpec(grant).Level, Is.EqualTo(4));
        }

        [Test]
        public void SetAbilityLevel_SameLevelIsSuccessfulNoChange()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(), 3);

            component.SetAbilityLevel(grant, 3);

            Assert.That(component.GetAbilitySpec(grant).Level, Is.EqualTo(3));
        }

        [Test]
        public void SetAbilityLevel_InvalidTargetsPreserveOldLevel()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(maxLevel: 3), 2);

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                component.SetAbilityLevel(grant, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                component.SetAbilityLevel(grant, 4));
            Assert.That(component.GetAbilitySpec(grant).Level, Is.EqualTo(2));
        }

        [Test]
        public void SetAbilityLevel_DistinguishesWrongOwnerAndNotFound()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySystemComponent other = CreateComponent();
            AbilitySpecHandle otherGrant = other.GrantAbility(CreateDefinition());
            var missing = new AbilitySpecHandle(component.AbilitySystemId, 999);

            Assert.Throws<ArgumentException>(() =>
                component.SetAbilityLevel(default, 1));
            Assert.Throws<ArgumentException>(() =>
                component.SetAbilityLevel(otherGrant, 1));
            Assert.Throws<KeyNotFoundException>(() =>
                component.SetAbilityLevel(missing, 1));
        }

        [Test]
        public void SetAbilityLevel_DoesNotMutateEarlierSnapshot()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(), 1);
            AbilitySpecSnapshot before = component.GetAbilitySpec(grant);

            component.SetAbilityLevel(grant, 5);

            Assert.That(before.Level, Is.EqualTo(1));
            Assert.That(component.GetAbilitySpec(grant).Level, Is.EqualTo(5));
        }

        [Test]
        public void SetAbilityEnabled_ChangesAndRestoresSameSpec()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());

            component.SetAbilityEnabled(grant, false);
            Assert.That(component.GetAbilitySpec(grant).IsEnabled, Is.False);
            component.SetAbilityEnabled(grant, false);
            component.SetAbilityEnabled(grant, true);

            Assert.That(component.GetAbilitySpec(grant).IsEnabled, Is.True);
        }

        [Test]
        public void SetAbilityEnabled_DistinguishesHandleErrors()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySystemComponent other = CreateComponent();
            AbilitySpecHandle otherGrant = other.GrantAbility(CreateDefinition());
            var missing = new AbilitySpecHandle(component.AbilitySystemId, 999);

            Assert.Throws<ArgumentException>(() =>
                component.SetAbilityEnabled(default, false));
            Assert.Throws<ArgumentException>(() =>
                component.SetAbilityEnabled(otherGrant, false));
            Assert.Throws<KeyNotFoundException>(() =>
                component.SetAbilityEnabled(missing, false));
        }

        [Test]
        public void RemoveAbility_ReturnsSnapshotAndMakesHandleNotFound()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilityDefinition definition = CreateDefinition();
            AbilitySpecHandle grant = component.GrantAbility(definition, 3);
            component.SetAbilityEnabled(grant, false);

            AbilitySpecSnapshot removal = component.RemoveAbility(grant);

            Assert.That(removal.IsValid, Is.True);
            Assert.That(removal.Handle, Is.EqualTo(grant));
            Assert.That(removal.Definition, Is.SameAs(definition));
            Assert.That(removal.Level, Is.EqualTo(3));
            Assert.That(removal.IsEnabled, Is.False);
            Assert.Throws<KeyNotFoundException>(() =>
                component.GetAbilitySpec(grant));
            Assert.Throws<KeyNotFoundException>(() =>
                component.RemoveAbility(grant));
        }

        [Test]
        public void RemoveAbility_OnlyRemovesSpecifiedDuplicate()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilityDefinition definition = CreateDefinition();
            AbilitySpecHandle first = component.GrantAbility(definition);
            AbilitySpecHandle second = component.GrantAbility(definition);

            component.RemoveAbility(first);

            Assert.Throws<KeyNotFoundException>(() =>
                component.GetAbilitySpec(first));
            Assert.That(component.GetAbilitySpec(second).IsValid, Is.True);
            Assert.That(component.HasAbility(TestAbilityId), Is.True);
        }

        [Test]
        public void RemoveAbility_DoesNotReuseLocalValue()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle first = component.GrantAbility(CreateDefinition());
            component.RemoveAbility(first);

            AbilitySpecHandle second = component.GrantAbility(CreateDefinition());

            Assert.That(second.LocalValue, Is.GreaterThan(first.LocalValue));
            Assert.That(second, Is.Not.EqualTo(first));
        }

        [Test]
        public void RemoveAbility_DistinguishesInvalidAndWrongOwner()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySystemComponent other = CreateComponent();
            AbilitySpecHandle otherGrant = other.GrantAbility(CreateDefinition());

            Assert.Throws<ArgumentException>(() =>
                component.RemoveAbility(default));
            Assert.Throws<ArgumentException>(() =>
                component.RemoveAbility(otherGrant));
        }

        [Test]
        public void Shutdown_ClearsSpecRecordsAndRejectsAllAbilityCommands()
        {
            AbilitySystemComponent component = CreateComponent();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition());
            ulong nextLocalValue = GetPrivateField<ulong>(
                component,
                "m_NextAbilitySpecLocalValue");

            component.Shutdown();

            Assert.That(GetPrivateField<Dictionary<AbilitySpecHandle, AbilitySpec>>(
                component,
                "m_AbilitySpecs"), Is.Empty);
            Assert.That(GetPrivateField<List<AbilitySpecHandle>>(
                component,
                "m_AbilitySpecOrder"), Is.Empty);
            Assert.That(GetPrivateField<ulong>(component, "m_NextAbilitySpecLocalValue"),
                Is.EqualTo(nextLocalValue));
            Assert.Throws<InvalidOperationException>(() =>
                component.GetAbilitySpec(grant));
            Assert.Throws<InvalidOperationException>(() =>
                component.SetAbilityLevel(grant, 2));
            Assert.Throws<InvalidOperationException>(() =>
                component.SetAbilityEnabled(grant, false));
            Assert.Throws<InvalidOperationException>(() =>
                component.RemoveAbility(grant));
            Assert.Throws<InvalidOperationException>(() =>
                component.GrantAbility(CreateDefinition()));
            Assert.That(component.HasAbility(TestAbilityId), Is.False);
            Assert.That(component.GetAbilitySpecHandles(
                TestAbilityId,
                new List<AbilitySpecHandle>()), Is.EqualTo(0));
        }

        private static AbilityDefinition CreateDefinition(
            long? abilityId = null,
            int maxLevel = 5)
        {
            return new TestAbilityDefinition(
                abilityId ?? TestAbilityId,
                "TestAbility",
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
