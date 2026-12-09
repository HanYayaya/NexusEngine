namespace GameLogic.Combat.GAS
{
    internal sealed class AttributeModifier
    {
        internal AttributeModifier(string attributeName, ModifierOperation operation, float magnitude, int priority = 0)
        {
            AttributeName = attributeName;
            Operation = operation;
            Magnitude = magnitude;
            Priority = priority;
        }

        internal string AttributeName { get; }

        internal ModifierOperation Operation { get; }

        internal float Magnitude { get; }

        internal int Priority { get; }
    }
}
