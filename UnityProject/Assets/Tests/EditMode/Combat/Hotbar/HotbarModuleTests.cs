using System;
using System.Collections.Generic;
using GameLogic.Combat.GAS;
using NUnit.Framework;

namespace GameLogic.Combat.Hotbar.Tests
{
    [TestFixture]
    internal sealed class HotbarModuleTests
    {
        private HotbarModule _module;

        [SetUp]
        public void SetUp()
        {
            _module = new HotbarModule();
            _module.OnInit();
        }

        [TearDown]
        public void TearDown()
        {
            _module?.Shutdown();
        }

        [Test]
        public void Register_EmptyLayoutPublishesSixteenEmptySlots()
        {
            Register(new Dictionary<HotbarSlotId, long>());

            for (int value = (int)HotbarSlotId.Slot01;
                 value <= (int)HotbarSlotId.Slot16;
                 value++)
            {
                HotbarEntry entry = _module.GetEntry((HotbarSlotId)value);
                Assert.That(entry.IsEmpty, Is.True);
            }
        }

        [Test]
        public void CodeProvider_CopiesBindingsAtConstruction()
        {
            var bindings = new Dictionary<HotbarSlotId, long>
            {
                [HotbarSlotId.Slot01] = 101,
            };
            var provider = new CodeHotbarLayoutProvider(bindings);
            bindings[HotbarSlotId.Slot01] = 202;

            _module.RegisterLayoutProvider(provider);

            HotbarEntry entry = _module.GetEntry(HotbarSlotId.Slot01);
            Assert.That(entry.AbilityId, Is.EqualTo(101));
        }

        [Test]
        public void Register_CopiesProviderDataIntoPublishedLayout()
        {
            var provider = new MutableProvider(101);
            _module.RegisterLayoutProvider(provider);
            provider.AbilityId = 202;

            HotbarEntry entry = _module.GetEntry(HotbarSlotId.Slot01);
            Assert.That(entry.AbilityId, Is.EqualTo(101));
        }

        [Test]
        public void Register_InvalidProviderContractThrowsAndAllowsRetry()
        {
            Assert.Throws<InvalidOperationException>(() =>
                _module.RegisterLayoutProvider(
                    new InvalidContractProvider()));

            Register(new Dictionary<HotbarSlotId, long>
            {
                [HotbarSlotId.Slot16] = 303,
            });

            HotbarEntry entry = _module.GetEntry(HotbarSlotId.Slot16);
            Assert.That(entry.AbilityId, Is.EqualTo(303));
        }

        [Test]
        public void Register_NullProviderThrowsAndAllowsRetry()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _module.RegisterLayoutProvider(null));

            Assert.DoesNotThrow(() => Register(
                new Dictionary<HotbarSlotId, long>()));
        }

        [Test]
        public void Register_RejectsReplacement()
        {
            Register(new Dictionary<HotbarSlotId, long>());

            Assert.Throws<InvalidOperationException>(() => Register(
                new Dictionary<HotbarSlotId, long>
                {
                    [HotbarSlotId.Slot01] = 1,
                }));
        }

        [Test]
        public void GetEntry_DistinguishesInvalidSlotFromEmptySlot()
        {
            Register(new Dictionary<HotbarSlotId, long>());

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _module.GetEntry(HotbarSlotId.None));

            HotbarEntry empty = _module.GetEntry(HotbarSlotId.Slot01);
            Assert.That(empty.IsEmpty, Is.True);
        }

        [Test]
        public void GetEntry_WithoutRegisteredLayoutThrows()
        {
            Assert.Throws<InvalidOperationException>(() =>
                _module.GetEntry(HotbarSlotId.Slot01));
        }

        [Test]
        public void Shutdown_ClearsPublishedLayout()
        {
            Register(new Dictionary<HotbarSlotId, long>());

            _module.Shutdown();

            Assert.Throws<InvalidOperationException>(() =>
                _module.GetEntry(HotbarSlotId.Slot01));
        }

        [Test]
        public void CodeProvider_RejectsInvalidCodeBindings()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new CodeHotbarLayoutProvider(
                    new Dictionary<HotbarSlotId, long>
                    {
                        [HotbarSlotId.None] = 1,
                    }));
            Assert.Throws<ArgumentException>(() =>
                new CodeHotbarLayoutProvider(
                    new Dictionary<HotbarSlotId, long>
                    {
                        [HotbarSlotId.Slot01] = default,
                    }));
        }

        private void Register(
            IReadOnlyDictionary<HotbarSlotId, long> bindings)
        {
            _module.RegisterLayoutProvider(
                new CodeHotbarLayoutProvider(bindings));
        }

        private sealed class MutableProvider : IHotbarLayoutProvider
        {
            internal MutableProvider(long abilityId)
            {
                AbilityId = abilityId;
            }

            internal long AbilityId { get; set; }

            public bool TryGetEntry(
                HotbarSlotId slotId,
                out HotbarEntry entry)
            {
                if (slotId == HotbarSlotId.Slot01)
                {
                    entry = new HotbarEntry(AbilityId);
                    return true;
                }

                entry = default;
                return false;
            }
        }

        private sealed class InvalidContractProvider
            : IHotbarLayoutProvider
        {
            public bool TryGetEntry(
                HotbarSlotId slotId,
                out HotbarEntry entry)
            {
                entry = slotId == HotbarSlotId.Slot08
                    ? new HotbarEntry(8)
                    : default;
                return false;
            }
        }
    }
}
