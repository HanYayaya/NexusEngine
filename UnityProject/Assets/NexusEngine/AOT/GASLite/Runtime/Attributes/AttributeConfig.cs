using UnityEngine;

namespace GameLogic.Combat.GAS
{
    [CreateAssetMenu(fileName = "AttributeConfig", menuName = "GASLite/Attribute Config")]
    public sealed class AttributeConfig : ScriptableObject
    {
        [SerializeField]
        private string m_AttributeName;

        [SerializeField]
        private float m_DefaultBaseValue;

        [SerializeField]
        private float m_MinValue = float.MinValue;

        [SerializeField]
        private float m_MaxValue = float.MaxValue;

        internal string Name => m_AttributeName;
        internal float DefaultBaseValue => m_DefaultBaseValue;
        internal float MinValue => m_MinValue;
        internal float MaxValue => m_MaxValue;
    }
}
