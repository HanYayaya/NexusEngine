namespace GameLogic.Combat.GAS
{
    internal enum GameplayEffectAttributeChangeReason
    {
        InstantApplied = 0,
        PersistentApplied = 1,
        Removed = 2,
        Expired = 3,
    }

    internal readonly struct GameplayEffectAttributeChange
    {
        internal GameplayEffectAttributeChange(
            long attributeId,
            float oldBaseValue,
            float newBaseValue,
            float oldCurrentValue,
            float newCurrentValue,
            long gameplayEffectId,
            ActiveGameplayEffectId activeGameplayEffectId,
            long sourceId,
            int effectLevel,
            AbilitySpecHandle abilitySpecHandle,
            AbilityExecutionId abilityExecutionId,
            GameplayEffectAttributeChangeReason reason)
        {
            AttributeId = attributeId;
            OldBaseValue = oldBaseValue;
            NewBaseValue = newBaseValue;
            OldCurrentValue = oldCurrentValue;
            NewCurrentValue = newCurrentValue;
            GameplayEffectId = gameplayEffectId;
            ActiveGameplayEffectId = activeGameplayEffectId;
            SourceId = sourceId;
            EffectLevel = effectLevel;
            AbilitySpecHandle = abilitySpecHandle;
            AbilityExecutionId = abilityExecutionId;
            Reason = reason;
        }

        internal long AttributeId { get; }

        internal float OldBaseValue { get; }

        internal float NewBaseValue { get; }

        internal float OldCurrentValue { get; }

        internal float NewCurrentValue { get; }

        internal long GameplayEffectId { get; }

        internal ActiveGameplayEffectId ActiveGameplayEffectId { get; }

        internal long SourceId { get; }

        internal int EffectLevel { get; }

        internal AbilitySpecHandle AbilitySpecHandle { get; }

        internal AbilityExecutionId AbilityExecutionId { get; }

        internal GameplayEffectAttributeChangeReason Reason { get; }

        internal bool HasBaseValueChange => !OldBaseValue.Equals(NewBaseValue);

        internal bool HasCurrentValueChange => !OldCurrentValue.Equals(NewCurrentValue);
    }

    internal enum GameplayEffectLifecycleChangeType
    {
        Applied = 0,
        Ended = 1,
    }

    internal readonly struct GameplayEffectLifecycleChange
    {
        internal GameplayEffectLifecycleChange(
            GameplayEffectLifecycleChangeType changeType,
            ActiveGameplayEffectSnapshot effect,
            bool hadCleanupError)
        {
            ChangeType = changeType;
            Effect = effect;
            HadCleanupError = hadCleanupError;
        }

        internal GameplayEffectLifecycleChangeType ChangeType { get; }

        internal ActiveGameplayEffectSnapshot Effect { get; }

        internal bool HadCleanupError { get; }
    }
}
