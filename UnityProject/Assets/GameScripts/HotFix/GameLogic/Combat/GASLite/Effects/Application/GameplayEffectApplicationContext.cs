namespace GameLogic.Combat.GAS
{
    internal readonly struct GameplayEffectApplicationContext
    {
        internal GameplayEffectApplicationContext(
            AbilitySystemComponent source,
            int effectLevel,
            AbilitySpecHandle abilitySpecHandle = default,
            AbilityExecutionId abilityExecutionId = default)
        {
            Source = source;
            EffectLevel = effectLevel;
            AbilitySpecHandle = abilitySpecHandle;
            AbilityExecutionId = abilityExecutionId;
        }

        internal AbilitySystemComponent Source { get; }

        internal int EffectLevel { get; }

        internal AbilitySpecHandle AbilitySpecHandle { get; }

        internal AbilityExecutionId AbilityExecutionId { get; }
    }

    internal readonly struct GameplayEffectSpecCreationContext
    {
        internal GameplayEffectSpecCreationContext(
            GameplayEffectDefinition definition,
            AbilitySystemComponent source,
            AbilitySystemComponent target,
            int effectLevel,
            AbilitySpecHandle abilitySpecHandle,
            AbilityExecutionId abilityExecutionId)
        {
            Definition = definition;
            Source = source;
            Target = target;
            EffectLevel = effectLevel;
            AbilitySpecHandle = abilitySpecHandle;
            AbilityExecutionId = abilityExecutionId;
        }

        internal GameplayEffectDefinition Definition { get; }

        internal AbilitySystemComponent Source { get; }

        internal AbilitySystemComponent Target { get; }

        internal int EffectLevel { get; }

        internal AbilitySpecHandle AbilitySpecHandle { get; }

        internal AbilityExecutionId AbilityExecutionId { get; }
    }
}
