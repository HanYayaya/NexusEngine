using System;
using UnityEngine;

namespace GameLogic.Combat.GAS
{
    [Serializable]
    internal sealed class AttributeModifierConfig
    {
        [SerializeField]
        private AttributeConfig m_Attribute;

        [SerializeField]
        private ModifierOperation m_Operation;

        [SerializeReference]
        private ModifierMagnitudeConfig m_Magnitude = new ConstantMagnitudeConfig();

        [SerializeField]
        private int m_Priority;

        internal AttributeConfig Attribute => m_Attribute;
        internal ModifierOperation Operation => m_Operation;
        internal ModifierMagnitudeConfig Magnitude => m_Magnitude;
        internal int Priority => m_Priority;

        internal AttributeModifier Resolve(in ModifierMagnitudeContext context)
        {
            return new AttributeModifier(m_Attribute.Name, m_Operation, m_Magnitude.Calculate(in context), m_Priority);
        }
    }
}
