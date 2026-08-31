namespace GameLogic.Combat.GAS
{
    internal static class CoreGameplayAttributes
    {
        private sealed class CoreAttributeDefinition : IAttributeDefinition
        {
            internal CoreAttributeDefinition(
                long id,
                float defaultBaseValue,
                float minValue,
                float maxValue)
            {
                Id = id;
                DefaultBaseValue = defaultBaseValue;
                MinValue = minValue;
                MaxValue = maxValue;
            }

            public long Id { get; }

            public float DefaultBaseValue { get; }

            public float MinValue { get; }

            public float MaxValue { get; }
        }

        internal const long TimeScale = -1;

        internal static readonly IAttributeDefinition TimeScaleDefinition =
            new CoreAttributeDefinition(
                TimeScale,
                1f,
                0f,
                1f);

    }
}
