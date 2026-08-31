using System.Reflection;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class AbilitySpecIdentityTests
    {
        [Test]
        public void Snapshot_CopiesSpecStateAndImmutableDefinitionReference()
        {
            var definition = new TestAbilityDefinition(
                100,
                "TestAbility",
                5,
                TestAbilityExecutionFactory.Instance);
            var handle = new AbilitySpecHandle(1L, 1);
            var spec = new AbilitySpec(handle, definition, 3);

            AbilitySpecSnapshot snapshot = spec.CreateSnapshot();

            Assert.That(snapshot.IsValid, Is.True);
            Assert.That(snapshot.Handle, Is.EqualTo(handle));
            Assert.That(snapshot.Definition, Is.SameAs(definition));
            Assert.That(snapshot.AbilityId, Is.EqualTo(definition.Id));
            Assert.That(snapshot.Level, Is.EqualTo(3));
            Assert.That(snapshot.IsEnabled, Is.True);
        }

        [Test]
        public void Snapshot_DoesNotChangeWhenSpecChanges()
        {
            var definition = new TestAbilityDefinition(
                100,
                "TestAbility",
                5,
                TestAbilityExecutionFactory.Instance);
            var spec = new AbilitySpec(
                new AbilitySpecHandle(1L, 1),
                definition,
                1);
            AbilitySpecSnapshot snapshot = spec.CreateSnapshot();

            spec.SetLevel(4);
            spec.SetEnabled(false);

            Assert.That(snapshot.Level, Is.EqualTo(1));
            Assert.That(snapshot.IsEnabled, Is.True);
            Assert.That(spec.Level, Is.EqualTo(4));
            Assert.That(spec.IsEnabled, Is.False);
        }

        [Test]
        public void DefaultHandlesAndSnapshots_AreInvalid()
        {
            Assert.That(default(AbilitySpecSnapshot).IsValid, Is.False);
            Assert.That(default(AbilitySpecHandle).IsValid, Is.False);
        }

        [Test]
        public void DefinitionAndSpec_DoNotExposeTickOrSourceObject()
        {
            const BindingFlags Flags =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            Assert.That(typeof(AbilityDefinition).GetMethod("Tick", Flags), Is.Null);
            Assert.That(typeof(AbilitySpec).GetMethod("Tick", Flags), Is.Null);
            Assert.That(typeof(AbilitySpec).GetProperty("SourceObject", Flags), Is.Null);
            Assert.That(typeof(AbilitySpec).GetProperty("GrantSource", Flags), Is.Null);
        }
    }
}
