using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal sealed class GameplayEffectSpecResolver
    {
        private readonly ModifierMagnitudeCalculatorRegistry m_CalculatorRegistry;

        internal GameplayEffectSpecResolver(
            ModifierMagnitudeCalculatorRegistry calculatorRegistry)
        {
            m_CalculatorRegistry = calculatorRegistry;
        }

        internal bool TryCreate(
            in GameplayEffectSpecCreationContext context,
            out GameplayEffectSpec spec)
        {
            return TryCreateFromDefinition(in context, out spec);
        }

        private bool TryCreateFromDefinition(
            in GameplayEffectSpecCreationContext context,
            out GameplayEffectSpec spec)
        {
            var modifiers = new List<GameplayEffectModifier>(
                context.Definition.Modifiers.Count);
            var calculationContext = new ModifierMagnitudeCalculationContext(
                context.Definition,
                context.Source,
                context.Target,
                context.EffectLevel);

            for (int i = 0; i < context.Definition.Modifiers.Count; i++)
            {
                GameplayEffectModifierDefinition definition =
                    context.Definition.Modifiers[i];
                if (!m_CalculatorRegistry.TryCalculate(
                        definition.MagnitudeDefinition,
                        in calculationContext,
                        out float magnitude))
                {
                    spec = null;
                    return false;
                }

                modifiers.Add(new GameplayEffectModifier(
                    definition.AttributeId,
                    definition.Operation,
                    magnitude,
                    definition.Priority));
            }

            long sourceId = context.Source != null
                ? context.Source.AbilitySystemId
                : 0L;
            spec = new GameplayEffectSpec(
                context.Definition,
                sourceId,
                context.Target.AbilitySystemId,
                context.EffectLevel,
                context.Definition.Duration,
                modifiers,
                context.Definition.GrantedTags,
                context.AbilitySpecHandle,
                context.AbilityExecutionId);
            return true;
        }
    }
}
