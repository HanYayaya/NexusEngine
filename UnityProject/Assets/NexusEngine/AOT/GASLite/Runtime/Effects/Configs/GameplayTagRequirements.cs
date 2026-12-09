using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameLogic.Combat.GAS
{
    [Serializable]
    internal struct GameplayTagRequirements
    {
        private static readonly IReadOnlyList<GameplayTag> EmptyTags = Array.AsReadOnly(Array.Empty<GameplayTag>());

        [SerializeField]
        private List<GameplayTag> m_RequiredTags;

        [SerializeField]
        private List<GameplayTag> m_BlockedTags;

        internal IReadOnlyList<GameplayTag> RequiredTags => (IReadOnlyList<GameplayTag>)m_RequiredTags ?? EmptyTags;

        internal IReadOnlyList<GameplayTag> BlockedTags => (IReadOnlyList<GameplayTag>)m_BlockedTags ?? EmptyTags;
    }
}
