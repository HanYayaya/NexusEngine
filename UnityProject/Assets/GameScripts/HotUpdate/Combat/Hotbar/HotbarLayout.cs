using System;

namespace GameLogic
{
    internal sealed class HotbarLayout
    {
        internal const int SlotCount = 16;

        private readonly HotbarEntry[] _entries;

        internal HotbarLayout(HotbarEntry[] entries)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            if (entries.Length != SlotCount)
            {
                throw new ArgumentException(
                    $"Hotbar layout must contain exactly {SlotCount} entries.",
                    nameof(entries));
            }

            _entries = new HotbarEntry[SlotCount];
            Array.Copy(entries, _entries, SlotCount);
        }

        internal HotbarEntry GetEntry(HotbarSlotId slotId)
        {
            if (!IsValidSlot(slotId))
            {
                throw new ArgumentOutOfRangeException(nameof(slotId));
            }

            return _entries[(int)slotId - 1];
        }

        internal static bool IsValidSlot(HotbarSlotId slotId)
        {
            return slotId >= HotbarSlotId.Slot01 &&
                   slotId <= HotbarSlotId.Slot16;
        }
    }
}
