namespace GameLogic.Combat.GAS
{
    internal readonly struct ActiveGameplayEffectSnapshot
    {
        internal ActiveGameplayEffectSnapshot(
            ActiveGameplayEffectId id,
            long gameplayEffectId,
            long sourceId,
            long targetId,
            int effectLevel,
            GameplayEffectDurationPolicy durationPolicy,
            float duration,
            float elapsedTime,
            ActiveGameplayEffectState state,
            GameplayEffectEndReason endReason,
            AbilitySpecHandle abilitySpecHandle,
            AbilityExecutionId abilityExecutionId)
        {
            Id = id;
            GameplayEffectId = gameplayEffectId;
            SourceId = sourceId;
            TargetId = targetId;
            EffectLevel = effectLevel;
            DurationPolicy = durationPolicy;
            Duration = duration;
            ElapsedTime = elapsedTime;
            State = state;
            EndReason = endReason;
            AbilitySpecHandle = abilitySpecHandle;
            AbilityExecutionId = abilityExecutionId;
        }

        internal ActiveGameplayEffectId Id { get; }

        internal long GameplayEffectId { get; }

        internal long SourceId { get; }

        internal long TargetId { get; }

        internal int EffectLevel { get; }

        internal GameplayEffectDurationPolicy DurationPolicy { get; }

        internal float Duration { get; }

        internal float ElapsedTime { get; }

        internal ActiveGameplayEffectState State { get; }

        internal GameplayEffectEndReason EndReason { get; }

        internal AbilitySpecHandle AbilitySpecHandle { get; }

        internal AbilityExecutionId AbilityExecutionId { get; }

        internal bool IsValid =>
            Id.IsValid &&
            GameplayEffectId != 0 &&
            TargetId > 0 &&
            EffectLevel >= 1 &&
            DurationPolicy != GameplayEffectDurationPolicy.Instant;
    }
}
