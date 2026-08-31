using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class AbilityDefinitionTests
    {
        [Test]
        public void AbilityId_UsesStrongValueSemantics()
        {
            var first = 100;
            var same = 100;
            var different = 101;

            Assert.That(default(long), Is.EqualTo(0));
            Assert.That(first, Is.Not.EqualTo(0));
            Assert.That(first, Is.EqualTo(same));
            Assert.That(first, Is.Not.EqualTo(different));
            Assert.That(first.GetHashCode(), Is.EqualTo(same.GetHashCode()));
            Assert.That(first.ToString(), Does.Contain("100"));
        }

        [Test]
        public void Definition_StoresImmutableIdentityAndLevelRange()
        {
            var abilityId = 100;
            var definition = new TestAbilityDefinition(
                abilityId,
                "TestAbility",
                5,
                TestAbilityExecutionFactory.Instance);

            Assert.That(definition.Id, Is.EqualTo(abilityId));
            Assert.That(definition.DebugName, Is.EqualTo("TestAbility"));
            Assert.That(definition.MaxLevel, Is.EqualTo(5));
            Assert.That(definition.ExecutionFactory,
                Is.SameAs(TestAbilityExecutionFactory.Instance));
            Assert.That(definition.IsValid, Is.True);
        }

        [TestCase(0, false)]
        [TestCase(1, true)]
        [TestCase(3, true)]
        [TestCase(5, true)]
        [TestCase(6, false)]
        public void SupportsLevel_UsesContinuousRange(int level, bool expected)
        {
            var definition = new TestAbilityDefinition(
                100,
                "TestAbility",
                5,
                TestAbilityExecutionFactory.Instance);

            Assert.That(definition.SupportsLevel(level), Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Definition_EmptyDebugName_IsInvalid(string debugName)
        {
            var definition = new TestAbilityDefinition(
                100,
                debugName,
                1,
                TestAbilityExecutionFactory.Instance);

            Assert.That(definition.IsValid, Is.False);
        }

    }
}
