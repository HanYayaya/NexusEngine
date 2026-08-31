using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class GasRuntimeIdentityTests
    {
        [Test]
        public void AbilitySpecHandle_RequiresValidOwnerAndLocalValue()
        {
            long ownerId = 1;

            Assert.That(default(AbilitySpecHandle).IsValid, Is.False);
            Assert.That(new AbilitySpecHandle(default, 1).IsValid, Is.False);
            Assert.That(new AbilitySpecHandle(ownerId, 0).IsValid, Is.False);
            Assert.That(new AbilitySpecHandle(ownerId, 1).IsValid, Is.True);
        }

        [Test]
        public void AbilityExecutionId_RequiresValidOwnerAndLocalValue()
        {
            long ownerId = 1;

            Assert.That(default(AbilityExecutionId).IsValid, Is.False);
            Assert.That(new AbilityExecutionId(default, 1).IsValid, Is.False);
            Assert.That(new AbilityExecutionId(ownerId, 0).IsValid, Is.False);
            Assert.That(new AbilityExecutionId(ownerId, 1).IsValid, Is.True);
        }

        [Test]
        public void ActiveGameplayEffectId_RequiresValidOwnerAndLocalValue()
        {
            long ownerId = 1;

            Assert.That(default(ActiveGameplayEffectId).IsValid, Is.False);
            Assert.That(new ActiveGameplayEffectId(default, 1).IsValid, Is.False);
            Assert.That(new ActiveGameplayEffectId(ownerId, 0).IsValid, Is.False);
            Assert.That(new ActiveGameplayEffectId(ownerId, 1).IsValid, Is.True);
        }

        [Test]
        public void Handles_CompareOwnerAndLocalValue()
        {
            long firstOwner = 1;
            long secondOwner = 2;
            var handle = new AbilitySpecHandle(firstOwner, 5);
            var same = new AbilitySpecHandle(firstOwner, 5);
            var differentOwner = new AbilitySpecHandle(secondOwner, 5);
            var differentLocalValue = new AbilitySpecHandle(firstOwner, 6);

            Assert.That(handle, Is.EqualTo(same));
            Assert.That(handle.GetHashCode(), Is.EqualTo(same.GetHashCode()));
            Assert.That(handle, Is.Not.EqualTo(differentOwner));
            Assert.That(handle, Is.Not.EqualTo(differentLocalValue));
            Assert.That(handle.ToString(), Does.Contain("1"));
            Assert.That(handle.ToString(), Does.Contain("5"));
        }

        [Test]
        public void DifferentHandleTypes_AreIndependentValueTypes()
        {
            long ownerId = 1;
            var specHandle = new AbilitySpecHandle(ownerId, 1);
            var executionId = new AbilityExecutionId(ownerId, 1);
            var effectHandle = new ActiveGameplayEffectId(ownerId, 1);

            Assert.That(specHandle.GetType(), Is.Not.EqualTo(executionId.GetType()));
            Assert.That(specHandle.GetType(), Is.Not.EqualTo(effectHandle.GetType()));
            Assert.That(executionId.GetType(), Is.Not.EqualTo(effectHandle.GetType()));
        }
    }
}
