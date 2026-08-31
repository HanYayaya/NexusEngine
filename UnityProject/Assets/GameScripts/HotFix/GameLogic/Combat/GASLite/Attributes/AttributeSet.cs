using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal sealed class AttributeSet
    {
        private readonly Dictionary<long, AttributeEntry> m_Attributes = new Dictionary<long, AttributeEntry>();

        internal void Register(IAttributeDefinition definition)
        {
            m_Attributes.Add(definition.Id, new AttributeEntry(definition));
        }

        internal bool TryGetBaseValue(long attributeId, out float value)
        {
            if (m_Attributes.TryGetValue(attributeId, out AttributeEntry entry))
            {
                value = entry.BaseValue;
                return true;
            }

            value = 0;
            
            return false;
        }

        internal bool TryGetDefinition(long attributeId, out IAttributeDefinition definition)
        {
            if (m_Attributes.TryGetValue(attributeId, out AttributeEntry entry))
            {
                definition = entry.Definition;
                return true;
            }

            definition = null;
            
            return false;
        }

        internal bool TryGetCurrentValue(long attributeId, out float value)
        {
            if (m_Attributes.TryGetValue(attributeId, out AttributeEntry entry))
            {
                value = entry.CurrentValue;
                return true;
            }

            value = 0;
            
            return false;
        }

        internal void SetBaseValue(long attributeId, float value)
        {
            GetEntry(attributeId).SetBaseValue(value);
        }

        internal AttributeModifier AddModifier(long attributeId, ModifierOperation operation, float magnitude, int priority = 0)
        {
            return GetEntry(attributeId).AddModifier(operation, magnitude, priority);
        }

        internal void RemoveModifier(AttributeModifier modifier)
        {
            GetEntry(modifier.AttributeId).RemoveModifier(modifier);
        }

        internal void Clear()
        {
            m_Attributes.Clear();
        }

        private AttributeEntry GetEntry(long attributeId)
        {
            return m_Attributes[attributeId];
        }
    }
}
