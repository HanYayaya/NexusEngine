namespace GameLogic.Combat.GAS
{
    internal class GameplayEffectModifierDefinition
    {
        internal GameplayEffectModifierDefinition(
            long attributeId,
            ModifierOperation operation,
            IModifierMagnitudeDefinition magnitudeDefinition,
            int priority = 0)
        {
            AttributeId = attributeId;
            Operation = operation;
            MagnitudeDefinition = magnitudeDefinition;
            Priority = priority;
        }

        internal long AttributeId { get; }
        internal ModifierOperation Operation { get; }
        internal IModifierMagnitudeDefinition MagnitudeDefinition { get; }
        internal int Priority { get; }
    }
}
