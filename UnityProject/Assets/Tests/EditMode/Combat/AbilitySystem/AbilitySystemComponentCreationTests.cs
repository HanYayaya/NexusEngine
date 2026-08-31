using System;
using System.Collections.Generic;
using System.Reflection;
using GameLogic;
using GameLogic.World;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class AbilitySystemComponentCreationTests
    {
        private const long HealthAttribute = 1;

        [Test]
        public void Create_NullRegistry_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => AbilitySystemComponent.Create(
                null,
                Array.Empty<IAttributeDefinition>()));
        }

        [Test]
        public void Create_NullAttributeDefinitions_ThrowsArgumentNullException()
        {
            GameplayTagRegistry registry = CreateSealedRegistry();

            Assert.Throws<ArgumentNullException>(() => AbilitySystemComponent.Create(
                registry,
                null));
        }

        [Test]
        public void Create_EmptyAttributeDefinitions_ReturnsActiveComponent()
        {
            AbilitySystemComponent component = AbilitySystemComponent.Create(
                CreateSealedRegistry(),
                Array.Empty<IAttributeDefinition>());

            Assert.That(component, Is.Not.Null);
            Assert.That(component.AbilitySystemId, Is.GreaterThan(0));
            Assert.That(component.IsActive, Is.True);
        }

        [Test]
        public void Create_ValidDefinitions_RegistersEveryAttribute()
        {
            const long manaAttribute = 2;
            var definitions = new[]
            {
                new TestAttributeDefinition(HealthAttribute, "Health", 100f, 0f, 100f),
                new TestAttributeDefinition(manaAttribute, "Mana", 75f, 0f, 200f),
            };

            AbilitySystemComponent component = CreateComponent(
                CreateSealedRegistry(),
                definitions);

            Assert.That(component.TryGetBaseValue(HealthAttribute, out float health), Is.True);
            Assert.That(component.TryGetCurrentValue(manaAttribute, out float mana), Is.True);
            Assert.That(health, Is.EqualTo(100f));
            Assert.That(mana, Is.EqualTo(75f));
        }

        [Test]
        public void Create_DuplicateAttribute_Throws()
        {
            var definitions = new[]
            {
                new TestAttributeDefinition(HealthAttribute, "Health", 100f, 0f, 100f),
                new TestAttributeDefinition(HealthAttribute, "Duplicate", 50f, 0f, 100f),
            };

            Assert.Throws<InvalidOperationException>(() =>
                AbilitySystemComponent.Create(CreateSealedRegistry(), definitions));
        }

        [Test]
        public void Create_InvalidAttribute_Throws()
        {
            var invalid = new TestAttributeDefinition(
                HealthAttribute,
                "Health",
                float.NaN,
                0f,
                100f);

            Assert.Throws<ArgumentException>(() =>
                AbilitySystemComponent.Create(
                    CreateSealedRegistry(),
                    new[] { invalid }));
        }

        [Test]
        public void Create_FailureDoesNotConsumeComponentId()
        {
            GameplayTagRegistry registry = CreateSealedRegistry();
            AbilitySystemComponent first = CreateComponent(
                registry,
                Array.Empty<IAttributeDefinition>());

            Assert.Throws<InvalidOperationException>(() =>
                AbilitySystemComponent.Create(
                    registry,
                    new[]
                    {
                        new TestAttributeDefinition(
                            HealthAttribute,
                            "Health",
                            100f,
                            0f,
                            100f),
                        new TestAttributeDefinition(
                            HealthAttribute,
                            "Duplicate",
                            100f,
                            0f,
                            100f),
                    }));

            AbilitySystemComponent second = CreateComponent(
                registry,
                Array.Empty<IAttributeDefinition>());

            Assert.That(
                second.AbilitySystemId,
                Is.EqualTo(first.AbilitySystemId + 1));
        }

        [Test]
        public void Create_TwoComponents_UsesUniqueIdsAndIndependentContainers()
        {
            GameplayTagRegistry registry = CreateSealedRegistry();
            var definitions = new[]
            {
                new TestAttributeDefinition(HealthAttribute, "Health", 100f, 0f, 100f),
            };

            AbilitySystemComponent first = CreateComponent(registry, definitions);
            AbilitySystemComponent second = CreateComponent(registry, definitions);

            Assert.That(
                first.AbilitySystemId,
                Is.Not.EqualTo(second.AbilitySystemId));
            Assert.That(GetPrivateField<AttributeSet>(first, "m_AttributeSet"),
                Is.Not.SameAs(GetPrivateField<AttributeSet>(second, "m_AttributeSet")));
            Assert.That(GetPrivateField<GameplayTagContainer>(first, "m_TagContainer"),
                Is.Not.SameAs(GetPrivateField<GameplayTagContainer>(second, "m_TagContainer")));

            first.Shutdown();
            Assert.That(second.TryGetCurrentValue(HealthAttribute, out float health), Is.True);
            Assert.That(health, Is.EqualTo(100f));
        }

        [Test]
        public void Component_HasNoPublicConstructor()
        {
            ConstructorInfo[] constructors = typeof(AbilitySystemComponent).GetConstructors(
                BindingFlags.Instance | BindingFlags.Public);

            Assert.That(constructors, Is.Empty);
        }

        private static AbilitySystemComponent CreateComponent(
            GameplayTagRegistry registry,
            IReadOnlyList<IAttributeDefinition> definitions)
        {
            AbilitySystemComponent component = AbilitySystemComponent.Create(
                registry,
                definitions);
            Assert.That(component, Is.Not.Null);
            return component;
        }

        private static GameplayTagRegistry CreateSealedRegistry()
        {
            return GameplayTagRegistry.Create(
                Array.Empty<IGameplayTagDefinition>());
        }

        private static T GetPrivateField<T>(object owner, string fieldName)
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(owner);
        }
    }
}
