using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal sealed class ModifierMagnitudeCalculatorRegistry
    {
        private readonly Dictionary<Type, ModifierMagnitudeCalculator> m_Calculators =
            new Dictionary<Type, ModifierMagnitudeCalculator>();

        internal void Register(ModifierMagnitudeCalculator calculator)
        {
            m_Calculators[calculator.DefinitionType] = calculator;
        }

        internal bool TryCalculate(
            IModifierMagnitudeDefinition definition,
            in ModifierMagnitudeCalculationContext context,
            out float magnitude)
        {
            if (!m_Calculators.TryGetValue(
                    definition.GetType(),
                    out ModifierMagnitudeCalculator calculator))
            {
                magnitude = default;
                return false;
            }

            return calculator.TryCalculate(definition, in context, out magnitude);
        }
    }
}
