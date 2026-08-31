using System;

namespace GameLogic.Combat.GAS
{
    internal readonly struct AbilityTaskId : IEquatable<AbilityTaskId>
    {
        internal AbilityTaskId(
            AbilityExecutionId executionId,
            ulong localValue)
        {
            ExecutionId = executionId;
            LocalValue = localValue;
        }

        internal AbilityExecutionId ExecutionId { get; }

        internal ulong LocalValue { get; }

        internal bool IsValid => ExecutionId.IsValid && LocalValue != 0;

        public bool Equals(AbilityTaskId other)
        {
            return ExecutionId == other.ExecutionId &&
                   LocalValue == other.LocalValue;
        }

        public override bool Equals(object obj)
        {
            return obj is AbilityTaskId other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (ExecutionId.GetHashCode() * 397) ^
                       LocalValue.GetHashCode();
            }
        }

        public override string ToString()
        {
            return IsValid
                ? $"AbilityTask:{ExecutionId.OwnerId}:" +
                  $"{ExecutionId.LocalValue}:{LocalValue}"
                : "AbilityTask:Invalid";
        }

        public static bool operator ==(AbilityTaskId left, AbilityTaskId right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(AbilityTaskId left, AbilityTaskId right)
        {
            return !left.Equals(right);
        }
    }
}
