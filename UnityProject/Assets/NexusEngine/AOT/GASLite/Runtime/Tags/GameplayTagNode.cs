using System;
using UnityEngine;

namespace GameLogic.Combat.GAS
{
    [Serializable]
    internal sealed class GameplayTagNode
    {
        [SerializeField]
        private GameplayTag m_Tag;

        [SerializeField]
        private string m_Name;

        [SerializeField]
        private GameplayTag m_Parent;

        internal GameplayTagNode(GameplayTag tag, string name, GameplayTag parent)
        {
            m_Tag = tag;
            m_Name = name;
            m_Parent = parent;
        }

        internal GameplayTag Tag => m_Tag;
        internal string Name => m_Name;
        internal GameplayTag Parent => m_Parent;
    }
}
