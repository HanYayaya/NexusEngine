using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class AbilitySystemComponentLifecycleTests
    {
        private const long HealthAttribute = 1;

        private const long StateTag = 100;
        private const long CastingTag = 101;
        private const long UnknownTag = 999;

        [Test]
        public void Queries_ForwardAttributeAndEmptyTagSemanticsWhileActive()
        {
            AbilitySystemComponent component = CreateComponent();

            Assert.That(component.TryGetBaseValue(HealthAttribute, out float baseValue), Is.True);
            Assert.That(component.TryGetCurrentValue(HealthAttribute, out float currentValue), Is.True);
            Assert.That(baseValue, Is.EqualTo(100f));
            Assert.That(currentValue, Is.EqualTo(100f));
            Assert.That(component.TryGetBaseValue(999, out _), Is.False);
            Assert.That(component.HasAny(Array.Empty<long>()), Is.False);
            Assert.That(component.HasAll(Array.Empty<long>()), Is.True);
            Assert.Throws<ArgumentNullException>(() => component.HasAny(null));
            Assert.Throws<ArgumentNullException>(() => component.HasAll(null));
        }

        [Test]
        public void Queries_ForwardHierarchicalTagStateWithoutExposingContainer()
        {
            AbilitySystemComponent component = CreateComponent();
            GameplayTagContainer tagContainer = GetPrivateField<GameplayTagContainer>(
                component,
                "m_TagContainer");
            GameplayTagGrant grant = tagContainer.AddTag(CastingTag);

            Assert.That(grant, Is.Not.Null);
            Assert.That(component.HasTagExact(CastingTag), Is.True);
            Assert.That(component.HasTagExact(StateTag), Is.False);
            Assert.That(component.HasTag(CastingTag), Is.True);
            Assert.That(component.HasTag(StateTag), Is.True);
            Assert.Throws<KeyNotFoundException>(() => component.HasTag(UnknownTag));
        }

        [Test]
        public void Shutdown_ClearsOwnedContainersAndInvalidatesQueries()
        {
            AbilitySystemComponent component = CreateComponent();
            AttributeSet attributeSet = GetPrivateField<AttributeSet>(
                component,
                "m_AttributeSet");
            GameplayTagContainer tagContainer = GetPrivateField<GameplayTagContainer>(
                component,
                "m_TagContainer");
            AttributeModifier modifier = attributeSet.AddModifier(
                HealthAttribute,
                ModifierOperation.Add,
                10f);
            GameplayTagGrant grant = tagContainer.AddTag(CastingTag);

            component.Shutdown();

            Assert.That(component.IsActive, Is.False);
            Assert.That(component.TryGetBaseValue(HealthAttribute, out _), Is.False);
            Assert.That(component.TryGetCurrentValue(HealthAttribute, out _), Is.False);
            Assert.That(component.HasTag(CastingTag), Is.False);
            Assert.That(component.HasAll(Array.Empty<long>()), Is.False);

            Assert.That(attributeSet.TryGetCurrentValue(HealthAttribute, out _), Is.False);
            Assert.Throws<KeyNotFoundException>(
                () => attributeSet.RemoveModifier(modifier));
            Assert.That(tagContainer.HasTag(CastingTag), Is.False);
            Assert.Throws<KeyNotFoundException>(() => tagContainer.RemoveTag(grant));
        }

        [Test]
        public void Shutdown_IsIdempotentAndTickAfterShutdownIsNoOp()
        {
            AbilitySystemComponent component = CreateComponent();

            component.Shutdown();

            Assert.DoesNotThrow(component.Shutdown);
            Assert.DoesNotThrow(() => component.Tick(1f));
            Assert.DoesNotThrow(() => component.Tick(float.NaN));
            Assert.That(component.IsActive, Is.False);
        }

        [Test]
        public void Tick_ZeroAndPositiveDeltaRemainActive()
        {
            AbilitySystemComponent component = CreateComponent();

            component.Tick(0f);
            component.Tick(0.25f);

            Assert.That(component.IsActive, Is.True);
        }

        [TestCase(-0.01f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Tick_InvalidDeltaDoesNotChangeComponentState(float deltaTime)
        {
            AbilitySystemComponent component = CreateComponent();

            Assert.DoesNotThrow(() => component.Tick(deltaTime));

            Assert.That(component.IsActive, Is.True);
        }

        [Test]
        public void Tick_ReentryGuardReturnsWithoutChangingLifecycle()
        {
            AbilitySystemComponent component = CreateComponent();
            SetPrivateField(component, "m_IsTicking", true);

            Assert.DoesNotThrow(() => component.Tick(0.1f));

            SetPrivateField(component, "m_IsTicking", false);
        }

        [Test]
        public void ResolverContract_CanBeImplementedByActorOwnedContext()
        {
            AbilitySystemComponent component = CreateComponent();
            TestResolver resolver = new TestResolver(component);

            Assert.That(resolver.TryResolve(
                    component.AbilitySystemId,
                    out AbilitySystemComponent resolved),
                Is.True);
            Assert.That(resolved, Is.SameAs(component));
            Assert.That(resolver.TryResolve(default, out _), Is.False);

            component.Shutdown();
            Assert.That(
                resolver.TryResolve(component.AbilitySystemId, out _),
                Is.False);
        }

        private static AbilitySystemComponent CreateComponent()
        {
            GameplayTagRegistry registry = CreateSealedRegistry();
            var definitions = new[]
            {
                new TestAttributeDefinition(HealthAttribute, "Health", 100f, 0f, 100f),
            };
            AbilitySystemComponent component = AbilitySystemComponent.Create(
                registry,
                definitions);
            Assert.That(component, Is.Not.Null);
            return component;
        }

        private static GameplayTagRegistry CreateSealedRegistry()
        {
            return GameplayTagRegistry.Create(
                new IGameplayTagDefinition[]
                {
                    new TestGameplayTagDefinition(StateTag, "State"),
                    new TestGameplayTagDefinition(
                        CastingTag,
                        "State.Casting",
                        StateTag),
                });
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

        private sealed class TestResolver
        {
            private readonly AbilitySystemComponent _component;

            internal TestResolver(AbilitySystemComponent component)
            {
                _component = component;
            }

            public bool TryResolve(
                long componentId,
                out AbilitySystemComponent component)
            {
                if (_component.IsActive &&
                    _component.AbilitySystemId == componentId)
                {
                    component = _component;
                    return true;
                }

                component = null;
                return false;
            }
        }
    }
}
