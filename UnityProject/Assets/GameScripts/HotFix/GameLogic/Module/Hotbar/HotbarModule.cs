using System;
using GameLogic;
using TEngine;

namespace GameLogic.Combat.Hotbar
{
    internal sealed class HotbarModule : Module, IHotbarModule
    {
        private HotbarLayout _layout;

        public override void OnInit()
        {
        }

        public void RegisterLayoutProvider(IHotbarLayoutProvider provider)
        {
            if (provider == null)
            {
                throw new ArgumentNullException(nameof(provider));
            }

            if (_layout != null)
            {
                throw new InvalidOperationException(
                    "HotbarModule already has a layout provider.");
            }

            var entries = new HotbarEntry[HotbarLayout.SlotCount];
            for (int value = (int)HotbarSlotId.Slot01;
                 value <= (int)HotbarSlotId.Slot16;
                 value++)
            {
                var slotId = (HotbarSlotId)value;
                bool hasEntry = provider.TryGetEntry(
                    slotId,
                    out HotbarEntry entry);
                bool validProviderResult = hasEntry
                    ? !entry.IsEmpty
                    : entry.IsEmpty;
                if (!validProviderResult)
                {
                    throw new InvalidOperationException(
                        "Hotbar layout provider returned an invalid " +
                        $"entry for slot {slotId}.");
                }

                entries[value - 1] = entry;
            }

            _layout = new HotbarLayout(entries);
        }

        public HotbarEntry GetEntry(HotbarSlotId slotId)
        {
            if (_layout == null)
            {
                throw new InvalidOperationException(
                    "HotbarModule has no registered layout provider.");
            }

            return _layout.GetEntry(slotId);
        }

        public override void Shutdown()
        {
            _layout = null;
        }
    }
}
