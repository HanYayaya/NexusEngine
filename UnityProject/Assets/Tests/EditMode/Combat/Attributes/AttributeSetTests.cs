using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class AttributeSetTests
    {
        private const long TestAttributeId = 1000;
        private const long TimeScaleAttributeId = 3;

        [Test]
        public void Register_ValidDefinition_ClampsDefaultValue()
        {
            var set = new AttributeSet();
            var definition = new TestAttributeDefinition(TestAttributeId, "Test", 150f, 0f, 100f);

            set.Register(definition);

            Assert.That(GetBaseValue(set, TestAttributeId), Is.EqualTo(100f));
            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(100f));
        }

        [Test]
        public void Register_DuplicateId_DoesNotReplaceExistingAttribute()
        {
            var set = CreateSet();
            var replacement = new TestAttributeDefinition(TestAttributeId, "Replacement", 50f, 0f, 1000f);

            Assert.Throws<ArgumentException>(() => set.Register(replacement));
            Assert.That(GetBaseValue(set, TestAttributeId), Is.EqualTo(100f));
        }

        [Test]
        public void SetBaseValue_ValidValue_RecalculatesCurrentValue()
        {
            var set = CreateSet();

            set.SetBaseValue(TestAttributeId, 80f);

            Assert.That(GetBaseValue(set, TestAttributeId), Is.EqualTo(80f));
            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(80f));
        }

        [Test]
        public void SetBaseValue_AboveMaximum_ClampsStoredBaseAndCurrentValue()
        {
            var set = CreateSet(maxValue: 100f);

            set.SetBaseValue(TestAttributeId, 200f);
            Assert.That(GetBaseValue(set, TestAttributeId), Is.EqualTo(100f));
            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(100f));
        }

        [Test]
        public void SetBaseValue_UnknownAttribute_DoesNotCreateAttribute()
        {
            var set = new AttributeSet();

            Assert.Throws<KeyNotFoundException>(
                () => set.SetBaseValue(TestAttributeId, 80f));
            Assert.That(set.TryGetBaseValue(TestAttributeId, out _), Is.False);
        }

        [Test]
        public void AddAndMultiply_MultipliesBaseAndAddSum()
        {
            var set = CreateSet();

            set.AddModifier(TestAttributeId, ModifierOperation.Add, 20f);
            set.AddModifier(TestAttributeId, ModifierOperation.Add, -10f);
            set.AddModifier(TestAttributeId, ModifierOperation.Multiply, 1.5f);

            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(165f));
        }

        [Test]
        public void MultiplyModifiers_ComposeAndCanBeRemovedIndependently()
        {
            var set = CreateSet(TimeScaleAttributeId, 1f, 0f, 10f);
            AttributeModifier slowA = set.AddModifier(
                TimeScaleAttributeId,
                ModifierOperation.Multiply,
                0.2f);
            AttributeModifier slowB = set.AddModifier(
                TimeScaleAttributeId,
                ModifierOperation.Multiply,
                0.5f);

            Assert.That(GetCurrentValue(set, TimeScaleAttributeId), Is.EqualTo(0.1f).Within(0.00001f));

            set.RemoveModifier(slowB);
            Assert.That(GetCurrentValue(set, TimeScaleAttributeId), Is.EqualTo(0.2f).Within(0.00001f));

            set.RemoveModifier(slowA);
            Assert.That(GetCurrentValue(set, TimeScaleAttributeId), Is.EqualTo(1f));
        }

        [Test]
        public void ModifierChange_CurrentValueUnchangedByClamp_StillStoresModifier()
        {
            var set = CreateSet(maxValue: 100f);

            AttributeModifier modifier = set.AddModifier(
                TestAttributeId,
                ModifierOperation.Add,
                10f);

            Assert.That(modifier, Is.Not.Null);

            set.SetBaseValue(TestAttributeId, 80f);
            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(90f));
        }

        [Test]
        public void MultiplyModifier_OutsideRange_ClampsCurrentValue()
        {
            var set = CreateSet(maxValue: 150f);

            set.AddModifier(
                TestAttributeId,
                ModifierOperation.Multiply,
                2f);

            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(150f));
        }

        [Test]
        public void Override_IgnoresBaseAddAndMultiply()
        {
            var set = CreateSet();
            set.AddModifier(TestAttributeId, ModifierOperation.Add, 20f);
            set.AddModifier(TestAttributeId, ModifierOperation.Multiply, 1.5f);

            set.AddModifier(TestAttributeId, ModifierOperation.Override, 50f);

            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(50f));
        }

        [Test]
        public void Override_HigherPriorityWinsRegardlessOfAddOrder()
        {
            var set = CreateSet();
            set.AddModifier(TestAttributeId, ModifierOperation.Override, 30f, priority: 10);
            set.AddModifier(TestAttributeId, ModifierOperation.Override, 70f, priority: 5);

            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(30f));
        }

        [Test]
        public void Override_SamePriorityUsesMostRecentlyAdded()
        {
            var set = CreateSet();
            set.AddModifier(TestAttributeId, ModifierOperation.Override, 30f, priority: 10);
            set.AddModifier(TestAttributeId, ModifierOperation.Override, 70f, priority: 10);

            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(70f));
        }

        [Test]
        public void Override_RemovalRestoresNextOverrideThenNormalFormula()
        {
            var set = CreateSet();
            set.AddModifier(TestAttributeId, ModifierOperation.Add, 20f);
            set.AddModifier(TestAttributeId, ModifierOperation.Multiply, 1.5f);
            AttributeModifier lower = set.AddModifier(
                TestAttributeId,
                ModifierOperation.Override,
                30f,
                priority: 5);
            AttributeModifier higher = set.AddModifier(
                TestAttributeId,
                ModifierOperation.Override,
                70f,
                priority: 10);

            set.RemoveModifier(higher);
            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(30f));

            set.RemoveModifier(lower);
            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(180f));
        }

        [Test]
        public void TimeScale_OverrideZero_StopsSingleActorValue()
        {
            var set = CreateSet(TimeScaleAttributeId, 1f, 0f, 10f);

            set.AddModifier(
                TimeScaleAttributeId,
                ModifierOperation.Override,
                0f);

            Assert.That(GetCurrentValue(set, TimeScaleAttributeId), Is.EqualTo(0f));
        }

        [Test]
        public void ModifierReferences_AreDistinctAndSecondRemovalThrows()
        {
            var set = CreateSet();
            AttributeModifier first = set.AddModifier(
                TestAttributeId,
                ModifierOperation.Add,
                10f);
            AttributeModifier second = set.AddModifier(
                TestAttributeId,
                ModifierOperation.Add,
                20f);

            Assert.That(first, Is.Not.SameAs(second));

            set.RemoveModifier(first);
            Assert.Throws<KeyNotFoundException>(
                () => set.RemoveModifier(first));
        }

        [Test]
        public void Clear_InvalidatesOldModifierReferences()
        {
            var set = CreateSet();
            AttributeModifier oldModifier = set.AddModifier(
                TestAttributeId,
                ModifierOperation.Add,
                10f);

            set.Clear();
            Register(set, TestAttributeId, 100f, 0f, 1000f);
            AttributeModifier newModifier = set.AddModifier(
                TestAttributeId,
                ModifierOperation.Add,
                20f);

            Assert.That(newModifier, Is.Not.SameAs(oldModifier));
            Assert.Throws<KeyNotFoundException>(
                () => set.RemoveModifier(oldModifier));
            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(120f));
        }

        [Test]
        public void RemoveModifier_ThatWasMaskedByOverride_PreservesCurrentValue()
        {
            var set = CreateSet();
            AttributeModifier add = set.AddModifier(
                TestAttributeId,
                ModifierOperation.Add,
                20f);
            set.AddModifier(TestAttributeId, ModifierOperation.Override, 50f);

            set.RemoveModifier(add);

            Assert.That(GetCurrentValue(set, TestAttributeId), Is.EqualTo(50f));
        }

        private static AttributeSet CreateSet(
            long? attributeId = null,
            float defaultValue = 100f,
            float minValue = 0f,
            float maxValue = 1000f)
        {
            var set = new AttributeSet();
            Register(set, attributeId ?? TestAttributeId, defaultValue, minValue, maxValue);
            return set;
        }

        private static void Register(
            AttributeSet set,
            long attributeId,
            float defaultValue,
            float minValue,
            float maxValue)
        {
            var definition = new TestAttributeDefinition(
                attributeId,
                "Test",
                defaultValue,
                minValue,
                maxValue);
            set.Register(definition);
        }

        private static float GetBaseValue(AttributeSet set, long attributeId)
        {
            Assert.That(set.TryGetBaseValue(attributeId, out float value), Is.True);
            return value;
        }

        private static float GetCurrentValue(AttributeSet set, long attributeId)
        {
            Assert.That(set.TryGetCurrentValue(attributeId, out float value), Is.True);
            return value;
        }
    }
}
