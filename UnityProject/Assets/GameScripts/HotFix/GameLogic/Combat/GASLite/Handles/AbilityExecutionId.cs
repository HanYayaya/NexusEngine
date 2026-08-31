using System;

namespace GameLogic.Combat.GAS
{
    internal readonly struct AbilityExecutionId : IEquatable<AbilityExecutionId>
    {
        internal AbilityExecutionId(
            long ownerId,
            ulong localValue)
        {
            OwnerId = ownerId;
            LocalValue = localValue;
        }

        internal long OwnerId { get; }

        internal ulong LocalValue { get; }

        internal bool IsValid => OwnerId > 0 && LocalValue != 0;

        public bool Equals(AbilityExecutionId other)
        {
            return OwnerId == other.OwnerId && LocalValue == other.LocalValue;
        }

        public override bool Equals(object obj)
        {
            return obj is AbilityExecutionId other && Equals(other);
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
                ? $"AbilityExecution:{OwnerId}:{LocalValue}"
                : "AbilityExecution:Invalid";
        }

        public static bool operator ==(
            AbilityExecutionId left,
            AbilityExecutionId right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            AbilityExecutionId left,
            AbilityExecutionId right)
        {
            return !left.Equals(right);
        }
    }
}
