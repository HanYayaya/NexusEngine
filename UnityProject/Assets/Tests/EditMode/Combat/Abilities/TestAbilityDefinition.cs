using GameLogic.Combat.GAS;

namespace GameLogic.Combat.GAS.Tests
{
    internal sealed class TestAbilityDefinition : AbilityDefinition
    {
        internal TestAbilityDefinition(
            long id,
            string debugName,
            int maxLevel,
            IAbilityExecutionFactory executionFactory,
            GameplayEffectDefinition costEffectDefinition = null,
            GameplayEffectDefinition cooldownEffectDefinition = null)
            : base(id, debugName, maxLevel, executionFactory, costEffectDefinition, cooldownEffectDefinition)
        {
        }

        internal bool IsValid =>
            Id != 0 &&
            !string.IsNullOrWhiteSpace(DebugName) &&
            MaxLevel >= 1 &&
            ExecutionFactory != null;

        internal bool SupportsLevel(int level)
        {
            return level >= 1 && level <= MaxLevel;
        }
    }
}
