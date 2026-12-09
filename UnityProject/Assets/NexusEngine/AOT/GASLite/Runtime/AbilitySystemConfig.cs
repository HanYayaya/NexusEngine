using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameLogic.Combat.GAS
{
    [CreateAssetMenu(fileName = "AbilitySystemConfig", menuName = "GASLite/Ability System Config")]
    public sealed class AbilitySystemConfig : ScriptableObject
    {
        [SerializeField]
        private string m_DebugName;

        [SerializeField]
        private AttributeConfig[] m_Attributes = Array.Empty<AttributeConfig>();

        [SerializeField]
        private GameplayTag[] m_InitialTags = Array.Empty<GameplayTag>();

        internal string DebugName => m_DebugName;

        internal IReadOnlyList<AttributeConfig> Attributes => m_Attributes;

        internal IReadOnlyList<GameplayTag> InitialTags => m_InitialTags;
    }
}
