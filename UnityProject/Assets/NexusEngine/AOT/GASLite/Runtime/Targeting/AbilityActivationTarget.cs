using UnityEngine;

namespace GameLogic.Combat.GAS
{
    internal enum AbilityActivationTargetType
    {
        None = 0,
        Entity = 1,
        Position = 2,
        Direction = 3,
    }

    internal readonly struct AbilityActivationTarget
    {
        private readonly AbilitySystemComponent m_Entity;

        private AbilityActivationTarget(
            AbilityActivationTargetType type,
            AbilitySystemComponent entity,
            Vector3 position,
            Vector3 direction)
        {
            Type = type;
            m_Entity = entity;
            Position = position;
            Direction = direction;
        }

        internal static AbilityActivationTarget None => default;

        internal AbilityActivationTargetType Type { get; }

        internal AbilitySystemComponent Entity => m_Entity;

        internal Vector3 Position { get; }

        internal Vector3 Direction { get; }

        internal static AbilityActivationTarget FromEntity(
            AbilitySystemComponent entity)
        {
            return new AbilityActivationTarget(
                AbilityActivationTargetType.Entity,
                entity,
                default,
                default);
        }

        internal static AbilityActivationTarget FromPosition(Vector3 position)
        {
            return new AbilityActivationTarget(
                AbilityActivationTargetType.Position,
                null,
                position,
                default);
        }

        internal static AbilityActivationTarget FromDirection(
            Vector3 direction)
        {
            return new AbilityActivationTarget(
                AbilityActivationTargetType.Direction,
                null,
                default,
                direction.sqrMagnitude > 0f
                    ? direction.normalized
                    : direction);
        }
    }
}
