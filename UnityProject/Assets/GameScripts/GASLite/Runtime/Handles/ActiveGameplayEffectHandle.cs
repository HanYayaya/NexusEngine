using System;

namespace GameLogic.Combat.GAS
{
    internal readonly struct ActiveGameplayEffectHandle : IEquatable<ActiveGameplayEffectHandle>
    {
        internal ActiveGameplayEffectHandle(long ownerId, ulong localValue)
        {
            OwnerId = ownerId;
            LocalValue = localValue;
        }

        internal long OwnerId { get; }

        internal ulong LocalValue { get; }

        internal bool IsValid => OwnerId > 0 && LocalValue != 0;

        public bool Equals(ActiveGameplayEffectHandle other)
        {
            return OwnerId == other.OwnerId && LocalValue == other.LocalValue;
        }

        public override bool Equals(object obj)
        {
            return obj is ActiveGameplayEffectHandle other && Equals(other);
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
            return IsValid ? $"ActiveGameplayEffect:{OwnerId}:{LocalValue}" : "ActiveGameplayEffect:Invalid";
        }

        public static bool operator ==(ActiveGameplayEffectHandle left, ActiveGameplayEffectHandle right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(ActiveGameplayEffectHandle left, ActiveGameplayEffectHandle right)
        {
            return !left.Equals(right);
        }
    }
}
