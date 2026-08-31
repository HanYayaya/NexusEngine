namespace GameLogic.Combat.GAS
{
    internal readonly struct AbilityExecutionSnapshot
    {
        internal AbilityExecutionSnapshot(
            AbilityExecutionId executionId,
            AbilitySpecHandle specHandle,
            AbilityDefinition definition,
            int abilityLevel,
            AbilityExecutionState state,
            AbilityEndReason endReason,
            bool hasCommitted,
            ActiveGameplayEffectId cooldownEffectId)
        {
            ExecutionId = executionId;
            SpecHandle = specHandle;
            Definition = definition;
            AbilityId = definition != null ? definition.Id : default;
            AbilityLevel = abilityLevel;
            State = state;
            EndReason = endReason;
            HasCommitted = hasCommitted;
            CooldownEffectId = cooldownEffectId;
        }

        internal AbilityExecutionId ExecutionId { get; }

        internal AbilitySpecHandle SpecHandle { get; }

        internal AbilityDefinition Definition { get; }

        internal long AbilityId { get; }

        internal int AbilityLevel { get; }

        internal AbilityExecutionState State { get; }

        internal AbilityEndReason EndReason { get; }

        internal bool HasCommitted { get; }

        internal ActiveGameplayEffectId CooldownEffectId { get; }

        internal bool IsValid =>
            ExecutionId.IsValid &&
            SpecHandle.IsValid &&
            Definition != null &&
            AbilityId != 0 &&
            AbilityLevel >= 1 &&
            (HasCommitted || !CooldownEffectId.IsValid) &&
            (!CooldownEffectId.IsValid ||
             CooldownEffectId.OwnerId == ExecutionId.OwnerId);
    }
}
