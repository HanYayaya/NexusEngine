using System;

namespace GameLogic.Combat.GAS
{
    [Serializable]
    internal abstract class ModifierMagnitudeConfig
    {
        internal abstract float Calculate(in ModifierMagnitudeContext context);
    }
}
