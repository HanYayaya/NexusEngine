namespace GameLogic.Combat.GAS
{
    internal interface IAbilityExecutionFactory
    {
        bool TryCreate(
            in AbilityExecutionCreationContext context,
            out AbilityExecution execution);
    }

    internal readonly struct AbilityExecutionCreationContext
    {
        internal AbilityExecutionCreationContext(
            AbilityExecutionId executionId,
            AbilitySpecHandle specHandle,
            AbilityDefinition definition,
            int abilityLevel)
        {
            ExecutionId = executionId;
            SpecHandle = specHandle;
            Definition = definition;
            AbilityLevel = abilityLevel;
        }

        internal AbilityExecutionId ExecutionId { get; }

        internal AbilitySpecHandle SpecHandle { get; }

        internal AbilityDefinition Definition { get; }

        internal int AbilityLevel { get; }
    }
}
