using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal sealed class AttributeSet
    {
        private readonly Dictionary<string, AttributeEntry> m_Attributes = new Dictionary<string, AttributeEntry>(StringComparer.Ordinal);

        internal void Register(AttributeConfig config)
        {
            m_Attributes.Add(config.Name, new AttributeEntry(config));
        }

        internal bool TryGetBaseValue(string attributeName, out float value)
        {
            if (m_Attributes.TryGetValue(attributeName, out AttributeEntry entry))
            {
                value = entry.BaseValue;
                return true;
            }

            value = 0;
            
            return false;
        }

        internal bool TryGetConfig(string attributeName, out AttributeConfig config)
        {
            if (m_Attributes.TryGetValue(attributeName, out AttributeEntry entry))
            {
                config = entry.Config;
                return true;
            }

            config = null;
            
            return false;
        }

        internal bool TryGetCurrentValue(string attributeName, out float value)
        {
            if (m_Attributes.TryGetValue(attributeName, out AttributeEntry entry))
            {
                value = entry.CurrentValue;
                return true;
            }

            value = 0;
            
            return false;
        }

        internal void SetBaseValue(string attributeName, float value)
        {
            GetEntry(attributeName).SetBaseValue(value);
        }

        internal bool CanApplyInstantModifiers(IReadOnlyList<AttributeModifier> modifiers)
        {
            for (int i = 0; i < modifiers.Count; i++)
            {
                if (!m_Attributes.ContainsKey(modifiers[i].AttributeName))
                {
                    return false;
                }
            }

            List<AttributeModifierCalculation> calculations = CreateCalculations(modifiers);
            for (int i = 0; i < calculations.Count; i++)
            {
                AttributeModifierCalculation calculation = calculations[i];
                if (calculation.CalculateValue() < GetEntry(calculation.AttributeName).Config.MinValue)
                {
                    return false;
                }
            }
            return true;
        }

        internal void ApplyInstantModifiers(IReadOnlyList<AttributeModifier> modifiers)
        {
            List<AttributeModifierCalculation> calculations = CreateCalculations(modifiers);
            var finalValues = new float[calculations.Count];
            for (int i = 0; i < calculations.Count; i++)
            {
                finalValues[i] = calculations[i].CalculateValue();
            }
            for (int i = 0; i < calculations.Count; i++)
            {
                GetEntry(calculations[i].AttributeName).SetBaseValue(finalValues[i]);
            }
        }

        internal void AddModifier(AttributeModifier modifier)
        {
            GetEntry(modifier.AttributeName).AddModifier(modifier);
        }

        internal void RemoveModifier(AttributeModifier modifier)
        {
            GetEntry(modifier.AttributeName).RemoveModifier(modifier);
        }

        internal void Clear()
        {
            m_Attributes.Clear();
        }

        private AttributeEntry GetEntry(string attributeName)
        {
            return m_Attributes[attributeName];
        }

        private List<AttributeModifierCalculation> CreateCalculations(IReadOnlyList<AttributeModifier> modifiers)
        {
            var calculationsByAttribute = new Dictionary<string, AttributeModifierCalculation>(StringComparer.Ordinal);
            var calculations = new List<AttributeModifierCalculation>();
            for (int i = 0; i < modifiers.Count; i++)
            {
                AttributeModifier modifier = modifiers[i];
                if (!calculationsByAttribute.TryGetValue(modifier.AttributeName, out AttributeModifierCalculation calculation))
                {
                    calculation = new AttributeModifierCalculation(modifier.AttributeName, GetEntry(modifier.AttributeName).BaseValue);
                    calculationsByAttribute.Add(modifier.AttributeName, calculation);
                    calculations.Add(calculation);
                }
                calculation.Add(modifier, i);
            }
            return calculations;
        }
    }
}
