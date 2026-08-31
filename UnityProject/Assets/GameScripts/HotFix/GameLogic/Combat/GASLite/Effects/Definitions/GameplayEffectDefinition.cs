using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal class GameplayEffectDefinition
    {
        internal GameplayEffectDefinition(
            long id,
            string debugName,
            GameplayEffectDurationPolicy durationPolicy,
            float duration = 0f,
            IReadOnlyList<GameplayEffectModifierDefinition> modifiers = null,
            IReadOnlyList<long> grantedTags = null,
            GameplayTagRequirements sourceRequirements = default(GameplayTagRequirements),
            GameplayTagRequirements targetRequirements = default(GameplayTagRequirements))
        {
            Id = id;
            DebugName = debugName;
            DurationPolicy = durationPolicy;
            Duration = duration;
            Modifiers = modifiers == null
                ? Array.Empty<GameplayEffectModifierDefinition>()
                : new List<GameplayEffectModifierDefinition>(modifiers).AsReadOnly();
            GrantedTags = grantedTags == null
                ? Array.Empty<long>()
                : new List<long>(grantedTags).AsReadOnly();
            SourceRequirements = sourceRequirements;
            TargetRequirements = targetRequirements;
        }

        internal long Id { get; }
        internal string DebugName { get; }
        internal GameplayEffectDurationPolicy DurationPolicy { get; }
        internal float Duration { get; }
        internal IReadOnlyList<GameplayEffectModifierDefinition> Modifiers { get; }
        internal IReadOnlyList<long> GrantedTags { get; }
        internal GameplayTagRequirements SourceRequirements { get; }
        internal GameplayTagRequirements TargetRequirements { get; }
    }
}
