namespace GameLogic.Combat.GAS
{
    internal sealed class AttributeModifier
    {
        internal AttributeModifier(long attributeId, ModifierOperation operation, float magnitude, int priority)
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
