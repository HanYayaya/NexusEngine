using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameLogic.Combat.GAS
{
    [CreateAssetMenu(fileName = "GameplayTagConfig", menuName = "GASLite/Gameplay Tag Config")]
    public sealed class GameplayTagConfig : ScriptableObject
    {
        [SerializeField]
        private long m_NextId = 1;

        [SerializeField]
        private List<GameplayTagNode> m_Tags = new List<GameplayTagNode>();

        internal long NextId => m_NextId;
        internal IReadOnlyList<GameplayTagNode> Tags => m_Tags;

        internal static GameplayTagConfig CreateRuntime(IReadOnlyList<GameplayTagNode> tags)
        {
            if (tags == null)
            {
                throw new ArgumentNullException(nameof(tags));
            }

            var config = CreateInstance<GameplayTagConfig>();
            config.hideFlags = HideFlags.HideAndDontSave;
            config.m_Tags = new List<GameplayTagNode>(tags);
            return config;
        }
    }
}
