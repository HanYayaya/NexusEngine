namespace GameLogic.Combat.GAS
{
    internal class AbilityDefinition
    {
        internal AbilityDefinition(
            long id,
            string debugName,
            int maxLevel,
            IAbilityExecutionFactory executionFactory,
            GameplayEffectDefinition costEffectDefinition = null,
            GameplayEffectDefinition cooldownEffectDefinition = null)
        {
            Id = id;
            DebugName = debugName;
            MaxLevel = maxLevel;
            ExecutionFactory = executionFactory;
            CostEffectDefinition = costEffectDefinition;
            CooldownEffectDefinition = cooldownEffectDefinition;
        }

        internal long Id { get; }
        internal string DebugName { get; }
        internal int MaxLevel { get; }
        internal IAbilityExecutionFactory ExecutionFactory { get; }
        internal GameplayEffectDefinition CostEffectDefinition { get; }
        internal GameplayEffectDefinition CooldownEffectDefinition { get; }
    }
}
