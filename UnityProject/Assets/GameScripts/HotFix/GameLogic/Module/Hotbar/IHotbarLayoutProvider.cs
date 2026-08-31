using GameLogic;

namespace GameLogic.Combat.Hotbar
{
    internal interface IHotbarLayoutProvider
    {
        bool TryGetEntry(HotbarSlotId slotId, out HotbarEntry entry);
    }
}
