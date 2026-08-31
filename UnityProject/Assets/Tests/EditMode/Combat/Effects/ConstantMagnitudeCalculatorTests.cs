using System;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class ConstantMagnitudeCalculatorTests
    {
        private const long Health = 1;

        [Test]
        public void Calculate_ReturnsConfiguredMagnitude()
        {
            var calculator = new ConstantMagnitudeCalculator();
            var definition = new ConstantMagnitudeDefinition(-25f);
            var context = new ModifierMagnitudeCalculationContext(
                null,
                null,
                null,
                1);

            bool succeeded = calculator.TryCalculate(
                definition,
                in context,
                out float magnitude);

            Assert.That(succeeded, Is.True);
            Assert.That(magnitude, Is.EqualTo(-25f));
        }

        [Test]
        public void Apply_ConstantMagnitude_ChangesHealth()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Health, "Health", 100f, 0f, 100f));
            var definition = new TestGameplayEffectDefinition(
                1,
                "Damage.1",
                GameplayEffectDurationPolicy.Instant,
                modifiers: new[]
                {
                    new TestGameplayEffectModifierDefinition(
                        Health,
                        ModifierOperation.Add,
                        new ConstantMagnitudeDefinition(-25f)),
                });

            GameplayEffectTestUtility.Apply(target, definition);

            Assert.That(target.TryGetBaseValue(Health, out float health), Is.True);
            Assert.That(health, Is.EqualTo(75f));
        }

        [Test]
        public void Apply_NonFiniteMagnitude_FailsSpecValidation()
        {
            GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
            AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(
                registry,
                new TestAttributeDefinition(Health, "Health", 100f, 0f, 100f));
            var definition = new TestGameplayEffectDefinition(
                1,
                "Damage.1",
                GameplayEffectDurationPolicy.Instant,
                modifiers: new[]
                {
                    new TestGameplayEffectModifierDefinition(
                        Health,
                        ModifierOperation.Add,
                        new ConstantMagnitudeDefinition(float.NaN)),
                });

            Assert.Throws<ArgumentException>(
                () => GameplayEffectTestUtility.Apply(target, definition));
        }
    }
}
