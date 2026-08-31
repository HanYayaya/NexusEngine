using System;

namespace GameLogic.Combat.GAS
{
    internal abstract class ModifierMagnitudeCalculator
    {
        internal abstract Type DefinitionType { get; }

        internal abstract bool TryCalculate(IModifierMagnitudeDefinition definition, in ModifierMagnitudeCalculationContext context, out float magnitude);
    }

    internal abstract class ModifierMagnitudeCalculator<TDefinition> : ModifierMagnitudeCalculator where TDefinition : IModifierMagnitudeDefinition
    {
        internal override Type DefinitionType => typeof(TDefinition);

        internal sealed override bool TryCalculate(IModifierMagnitudeDefinition definition, in ModifierMagnitudeCalculationContext context, out float magnitude)
        {
            return TryCalculate((TDefinition)definition, in context, out magnitude);
        }

        protected abstract bool TryCalculate(TDefinition definition, in ModifierMagnitudeCalculationContext context, out float magnitude);
    }
}
