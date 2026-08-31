using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal sealed class GameplayEffectSpec
    {
        private static readonly IReadOnlyList<GameplayEffectModifier> EmptyModifiers = Array.AsReadOnly(Array.Empty<GameplayEffectModifier>());

        private static readonly IReadOnlyList<long> EmptyTags = Array.AsReadOnly(Array.Empty<long>());

        private readonly IReadOnlyList<GameplayEffectModifier> m_Modifiers;
        private readonly IReadOnlyList<long> m_GrantedTags;

        internal GameplayEffectSpec(
            GameplayEffectDefinition definition,
            long sourceId,
            long targetId,
            int effectLevel,
            float duration,
            IReadOnlyList<GameplayEffectModifier> modifiers,
            IReadOnlyList<long> grantedTags,
            AbilitySpecHandle abilitySpecHandle = default,
            AbilityExecutionId abilityExecutionId = default)
        {
            Definition = definition;
            SourceId = sourceId;
            TargetId = targetId;
            EffectLevel = effectLevel;
            Duration = duration;
            m_Modifiers = CopyModifiers(modifiers);
            m_GrantedTags = CopyTags(grantedTags);
            AbilitySpecHandle = abilitySpecHandle;
            AbilityExecutionId = abilityExecutionId;
        }

        internal GameplayEffectDefinition Definition { get; }

        internal long SourceId { get; }

        internal long TargetId { get; }

        internal int EffectLevel { get; }

        internal float Duration { get; }

        internal IReadOnlyList<GameplayEffectModifier> Modifiers => m_Modifiers;

        internal IReadOnlyList<long> GrantedTags => m_GrantedTags;

        internal AbilitySpecHandle AbilitySpecHandle { get; }

        internal AbilityExecutionId AbilityExecutionId { get; }

        private static IReadOnlyList<GameplayEffectModifier> CopyModifiers(IReadOnlyList<GameplayEffectModifier> modifiers)
        {
            if (modifiers == null || modifiers.Count == 0)
            {
                return EmptyModifiers;
            }

            var result = new GameplayEffectModifier[modifiers.Count];
            for (int i = 0; i < modifiers.Count; i++)
            {
                result[i] = modifiers[i];
            }

            return Array.AsReadOnly(result);
        }

        private static IReadOnlyList<long> CopyTags(IReadOnlyList<long> tags)
        {
            if (tags == null || tags.Count == 0)
            {
                return EmptyTags;
            }

            var result = new long[tags.Count];
            for (int i = 0; i < tags.Count; i++)
            {
                result[i] = tags[i];
            }

            return Array.AsReadOnly(result);
        }
    }
}
