using System;
using UnityEngine;

namespace GameLogic.Combat.GAS
{
    [Serializable]
    internal struct GameplayTag : IEquatable<GameplayTag>
    {
        [SerializeField]
        private long m_Id;

        internal GameplayTag(long id)
        {
            m_Id = id;
        }

        internal long Id => m_Id;
        internal bool IsValid => m_Id != 0;

        public bool Equals(GameplayTag other)
        {
            return m_Id == other.m_Id;
        }

        public override bool Equals(object obj)
        {
            return obj is GameplayTag other && Equals(other);
        }

        public override int GetHashCode()
        {
            return m_Id.GetHashCode();
        }

        public override string ToString()
        {
            return m_Id.ToString();
        }

        public static bool operator ==(GameplayTag left, GameplayTag right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(GameplayTag left, GameplayTag right)
        {
            return !left.Equals(right);
        }
    }
}
