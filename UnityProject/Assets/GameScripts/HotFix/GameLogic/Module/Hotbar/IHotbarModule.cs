using GameLogic;

namespace GameLogic.Combat.Hotbar
{
    internal interface IHotbarModule
    {
        void RegisterLayoutProvider(IHotbarLayoutProvider provider);

        HotbarEntry GetEntry(HotbarSlotId slotId);
    }
}
