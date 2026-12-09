using System;
using UnityEngine;

namespace GameLogic.Combat.GAS
{
    [Serializable]
    internal sealed class ConstantMagnitudeConfig : ModifierMagnitudeConfig
    {
        [SerializeField]
        private float m_Value;

        internal override float Calculate(in ModifierMagnitudeContext context) => m_Value;
    }
}
