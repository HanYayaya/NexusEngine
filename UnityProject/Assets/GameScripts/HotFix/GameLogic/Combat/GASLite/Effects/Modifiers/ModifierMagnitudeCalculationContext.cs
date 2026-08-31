namespace GameLogic.Combat.GAS
{
    internal readonly struct ModifierMagnitudeCalculationContext
    {
        internal ModifierMagnitudeCalculationContext(
            GameplayEffectDefinition effectDefinition,
            AbilitySystemComponent source,
            AbilitySystemComponent target,
            int effectLevel)
        {
            EffectDefinition = effectDefinition;
            Source = source;
            Target = target;
            EffectLevel = effectLevel;
        }

        internal GameplayEffectDefinition EffectDefinition { get; }

        internal AbilitySystemComponent Source { get; }

        internal AbilitySystemComponent Target { get; }

        internal int EffectLevel { get; }
    }
}
