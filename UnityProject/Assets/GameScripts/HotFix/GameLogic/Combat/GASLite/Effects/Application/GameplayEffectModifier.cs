namespace GameLogic.Combat.GAS
{
    internal readonly struct GameplayEffectModifier
    {
        internal GameplayEffectModifier(
            long attributeId,
            ModifierOperation operation,
            float magnitude,
            int priority = 0)
        {
            AttributeId = attributeId;
            Operation = operation;
            Magnitude = magnitude;
            Priority = priority;
        }

        internal long AttributeId { get; }

        internal ModifierOperation Operation { get; }

        internal float Magnitude { get; }

        internal int Priority { get; }
    }
}
