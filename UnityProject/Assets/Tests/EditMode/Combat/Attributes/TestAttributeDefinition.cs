namespace GameLogic.Combat.GAS.Tests
{
    internal sealed class TestAttributeDefinition : IAttributeDefinition
    {
        internal TestAttributeDefinition(
            long id,
            string debugName,
            float defaultBaseValue,
            float minValue,
            float maxValue)
        {
            Id = id;
            DebugName = debugName;
            DefaultBaseValue = defaultBaseValue;
            MinValue = minValue;
            MaxValue = maxValue;
        }

        public long Id { get; }

        internal string DebugName { get; }

        public float DefaultBaseValue { get; }

        public float MinValue { get; }

        public float MaxValue { get; }
    }
}
