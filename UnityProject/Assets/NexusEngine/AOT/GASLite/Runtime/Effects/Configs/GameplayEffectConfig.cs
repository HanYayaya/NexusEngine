using System.Collections.Generic;
using UnityEngine;

namespace GameLogic.Combat.GAS
{
    [CreateAssetMenu(fileName = "GameplayEffectConfig", menuName = "GASLite/Gameplay Effect Config")]
    public sealed class GameplayEffectConfig : ScriptableObject
    {
        [SerializeField]
        private long m_Id;

        [SerializeField]
        private string m_DebugName;

        [SerializeField]
        private GameplayEffectDurationPolicy m_DurationPolicy;

        [SerializeField]
        private float m_Duration;

        [SerializeField]
        private List<AttributeModifierConfig> m_Modifiers = new List<AttributeModifierConfig>();

        [SerializeField]
        private List<GameplayTag> m_GrantedTags = new List<GameplayTag>();

        [SerializeField]
        private GameplayTagRequirements m_SourceRequirements;

        [SerializeField]
        private GameplayTagRequirements m_TargetRequirements;

        internal long Id => m_Id;
        internal string DebugName => m_DebugName;
        internal GameplayEffectDurationPolicy DurationPolicy => m_DurationPolicy;
        internal float Duration => m_Duration;
        internal IReadOnlyList<AttributeModifierConfig> Modifiers => m_Modifiers;
        internal IReadOnlyList<GameplayTag> GrantedTags => m_GrantedTags;
        internal GameplayTagRequirements SourceRequirements => m_SourceRequirements;
        internal GameplayTagRequirements TargetRequirements => m_TargetRequirements;
    }
}
