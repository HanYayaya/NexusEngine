using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal sealed class AttributeEntry
    {
        private readonly List<AttributeModifier> m_Modifiers = new List<AttributeModifier>();

        internal AttributeEntry(IAttributeDefinition definition)
        {
            Definition = definition;
            BaseValue = Clamp(definition.DefaultBaseValue, definition.MinValue, definition.MaxValue);
            CurrentValue = BaseValue;
        }

        internal IAttributeDefinition Definition { get; }

        internal float BaseValue { get; private set; }

        internal float CurrentValue { get; private set; }

        internal void SetBaseValue(float value)
        {
            BaseValue = Clamp(value, Definition.MinValue, Definition.MaxValue);
            
            RecalculateCurrentValue();
        }

        internal AttributeModifier AddModifier(ModifierOperation operation, float magnitude, int priority)
        {
            var modifier = new AttributeModifier(Definition.Id, operation, magnitude, priority);
            m_Modifiers.Add(modifier);
            
            RecalculateCurrentValue();
            
            return modifier;
        }

        internal void RemoveModifier(AttributeModifier modifier)
        {
            int index = m_Modifiers.IndexOf(modifier);
            if (index < 0)
            {
                throw new KeyNotFoundException("Attribute modifier is not registered.");
            }

            m_Modifiers.RemoveAt(index);
            
            RecalculateCurrentValue();
        }

        private void RecalculateCurrentValue()
        {
            float addSum = 0f;
            float multiplyProduct = 1f;
            AttributeModifier selectedOverride = null;

            for (int i = 0; i < m_Modifiers.Count; i++)
            {
                AttributeModifier modifier = m_Modifiers[i];
                switch (modifier.Operation)
                {
                    case ModifierOperation.Add:
                        addSum += modifier.Magnitude;
                        break;
                    case ModifierOperation.Multiply:
                        multiplyProduct *= modifier.Magnitude;
                        break;
                    case ModifierOperation.Override:
                        if (selectedOverride == null ||
                            modifier.Priority >= selectedOverride.Priority)
                        {
                            selectedOverride = modifier;
                        }

                        break;
                }
            }

            float value = selectedOverride?.Magnitude ?? (BaseValue + addSum) * multiplyProduct;
            
            CurrentValue = Clamp(value, Definition.MinValue, Definition.MaxValue);
        }

        private static float Clamp(float value, float minValue, float maxValue)
        {
            if (value < minValue)
            {
                return minValue;
            }

            return value > maxValue ? maxValue : value;
        }
    }
}
