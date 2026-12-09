using System;
using System.Collections.Generic;
using GameLogic.Combat.GAS;
using GameLogic.Combat.Hotbar;

namespace GameLogic
{
    internal sealed class CodeHotbarLayoutProvider : IHotbarLayoutProvider
    {
        private readonly HotbarEntry[] _entries =
            new HotbarEntry[HotbarLayout.SlotCount];

        internal CodeHotbarLayoutProvider(
            IReadOnlyDictionary<HotbarSlotId, long> bindings)
        {
            if (bindings == null)
            {
                throw new ArgumentNullException(nameof(bindings));
            }

            foreach (KeyValuePair<HotbarSlotId, long> binding in bindings)
            {
                if (!HotbarLayout.IsValidSlot(binding.Key))
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(bindings),
                        binding.Key,
                        "Hotbar binding contains an invalid slot.");
                }

                if (binding.Value == 0)
                {
                    throw new ArgumentException(
                        "Hotbar binding contains an invalid AbilityId.",
                        nameof(bindings));
                }

                _entries[(int)binding.Key - 1] =
                    new HotbarEntry(binding.Value);
            }
        }

        public bool TryGetEntry(
            HotbarSlotId slotId,
            out HotbarEntry entry)
        {
            if (!HotbarLayout.IsValidSlot(slotId))
            {
                entry = default;
                return false;
            }

            entry = _entries[(int)slotId - 1];
            return !entry.IsEmpty;
        }
    }
}
