using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal sealed class AttributeEntry
    {
        private readonly List<AttributeModifier> m_Modifiers = new List<AttributeModifier>();

        internal AttributeEntry(AttributeConfig config)
        {
            Config = config;
            BaseValue = Clamp(config.DefaultBaseValue, config.MinValue, config.MaxValue);
            CurrentValue = BaseValue;
        }

        internal AttributeConfig Config { get; }

        internal float BaseValue { get; private set; }

        internal float CurrentValue { get; private set; }

        internal void SetBaseValue(float value)
        {
            BaseValue = Clamp(value, Config.MinValue, Config.MaxValue);
            
            RecalculateCurrentValue();
        }

        internal void AddModifier(AttributeModifier modifier)
        {
            m_Modifiers.Add(modifier);
            
            RecalculateCurrentValue();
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
            var calculation = new AttributeModifierCalculation(Config.Name, BaseValue);
            for (int i = 0; i < m_Modifiers.Count; i++)
            {
                calculation.Add(m_Modifiers[i], i);
            }
            CurrentValue = Clamp(calculation.CalculateValue(), Config.MinValue, Config.MaxValue);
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
