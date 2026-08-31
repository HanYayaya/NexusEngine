using System;

namespace GameLogic.Combat.GAS
{
    internal readonly struct AbilitySpecHandle : IEquatable<AbilitySpecHandle>
    {
        internal AbilitySpecHandle(
            long ownerId,
            ulong localValue)
        {
            OwnerId = ownerId;
            LocalValue = localValue;
        }

        internal long OwnerId { get; }

        internal ulong LocalValue { get; }

        internal bool IsValid => OwnerId > 0 && LocalValue != 0;

        public bool Equals(AbilitySpecHandle other)
        {
            return OwnerId == other.OwnerId && LocalValue == other.LocalValue;
        }

        public override bool Equals(object obj)
        {
            return obj is AbilitySpecHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (OwnerId.GetHashCode() * 397) ^ LocalValue.GetHashCode();
            }
        }

        public override string ToString()
        {
            return IsValid
                ? $"AbilitySpec:{OwnerId}:{LocalValue}"
                : "AbilitySpec:Invalid";
        }

        public static bool operator ==(AbilitySpecHandle left, AbilitySpecHandle right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(AbilitySpecHandle left, AbilitySpecHandle right)
        {
            return !left.Equals(right);
        }
    }
}
