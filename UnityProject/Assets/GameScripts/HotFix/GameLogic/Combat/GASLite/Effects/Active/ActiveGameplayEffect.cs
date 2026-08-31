using System;

namespace GameLogic.Combat.GAS
{
    internal sealed class ActiveGameplayEffect
    {
        private readonly AttributeModifier[] m_Modifiers;
        private readonly GameplayTagGrant[] m_TagGrants;

        internal ActiveGameplayEffect(
            ActiveGameplayEffectId id,
            GameplayEffectSpec spec,
            AttributeModifier[] modifiers,
            GameplayTagGrant[] tagGrants)
        {
            Id = id;
            GameplayEffectId = spec.Definition.Id;
            SourceId = spec.SourceId;
            TargetId = spec.TargetId;
            EffectLevel = spec.EffectLevel;
            DurationPolicy = spec.Definition.DurationPolicy;
            Duration = spec.Duration;
            AbilitySpecHandle = spec.AbilitySpecHandle;
            AbilityExecutionId = spec.AbilityExecutionId;
            m_Modifiers = modifiers ?? Array.Empty<AttributeModifier>();
            m_TagGrants = tagGrants ?? Array.Empty<GameplayTagGrant>();
            State = ActiveGameplayEffectState.Created;
        }

        internal ActiveGameplayEffectId Id { get; }

        internal long GameplayEffectId { get; }

        internal long SourceId { get; }

        internal long TargetId { get; }

        internal int EffectLevel { get; }

        internal GameplayEffectDurationPolicy DurationPolicy { get; }

        internal float Duration { get; }

        internal AbilitySpecHandle AbilitySpecHandle { get; }

        internal AbilityExecutionId AbilityExecutionId { get; }

        internal float ElapsedTime { get; private set; }

        internal ActiveGameplayEffectState State { get; private set; }

        internal GameplayEffectEndReason EndReason { get; private set; }

        internal int ModifierCount => m_Modifiers.Length;

        internal int TagGrantCount => m_TagGrants.Length;

        internal void Start()
        {
            if (State != ActiveGameplayEffectState.Created)
            {
                throw new InvalidOperationException(
                    "ActiveGameplayEffect can only be started once.");
            }

            State = ActiveGameplayEffectState.Running;
        }

        internal bool Tick(float deltaTime)
        {
            if (State != ActiveGameplayEffectState.Running ||
                DurationPolicy != GameplayEffectDurationPolicy.Duration ||
                deltaTime <= 0f)
            {
                return false;
            }

            double elapsed = (double)ElapsedTime + deltaTime;
            ElapsedTime = elapsed >= Duration
                ? Duration
                : (float)elapsed;
            return ElapsedTime >= Duration;
        }

        internal bool BeginEnding(GameplayEffectEndReason endReason)
        {
            if (State != ActiveGameplayEffectState.Running ||
                endReason == GameplayEffectEndReason.None)
            {
                return false;
            }

            State = ActiveGameplayEffectState.Ending;
            EndReason = endReason;
            return true;
        }

        internal void CompleteEnding()
        {
            if (State != ActiveGameplayEffectState.Ending)
            {
                throw new InvalidOperationException(
                    "ActiveGameplayEffect must be ending before completion.");
            }

            State = ActiveGameplayEffectState.Ended;
        }

        internal AttributeModifier GetModifier(int index)
        {
            return m_Modifiers[index];
        }

        internal GameplayTagGrant GetTagGrant(int index)
        {
            return m_TagGrants[index];
        }

        internal ActiveGameplayEffectSnapshot CreateSnapshot()
        {
            return new ActiveGameplayEffectSnapshot(
                Id,
                GameplayEffectId,
                SourceId,
                TargetId,
                EffectLevel,
                DurationPolicy,
                Duration,
                ElapsedTime,
                State,
                EndReason,
                AbilitySpecHandle,
                AbilityExecutionId);
        }
    }
}
