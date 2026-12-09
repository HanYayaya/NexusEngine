using System;
using GameLogic.Combat.GAS;

namespace GameLogic
{
    internal readonly struct HotbarEntry
    {
        internal HotbarEntry(long abilityId)
        {
            if (abilityId == 0)
            {
                throw new ArgumentException(
                    "Hotbar long must be valid.",
                    nameof(abilityId));
            }

            AbilityId = abilityId;
        }

        internal long AbilityId { get; }

        internal bool IsEmpty => AbilityId == 0;
    }
}
