using System;

namespace GameLogic.Combat.GAS
{
    internal readonly struct ActiveGameplayEffectId
        : IEquatable<ActiveGameplayEffectId>
    {
        internal ActiveGameplayEffectId(
            long ownerId,
            ulong localValue)
        {
            OwnerId = ownerId;
            LocalValue = localValue;
        }

        internal long OwnerId { get; }

        internal ulong LocalValue { get; }

        internal bool IsValid => OwnerId > 0 && LocalValue != 0;

        public bool Equals(ActiveGameplayEffectId other)
        {
            return OwnerId == other.OwnerId && LocalValue == other.LocalValue;
        }

        public override bool Equals(object obj)
        {
            return obj is ActiveGameplayEffectId other && Equals(other);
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
                ? $"ActiveGameplayEffect:{OwnerId}:{LocalValue}"
                : "ActiveGameplayEffect:Invalid";
        }

        public static bool operator ==(
            ActiveGameplayEffectId left,
            ActiveGameplayEffectId right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            ActiveGameplayEffectId left,
            ActiveGameplayEffectId right)
        {
            return !left.Equals(right);
        }
    }
}
