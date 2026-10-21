namespace GameLogic.Combat.GAS
{
    internal sealed class AttributeModifierCalculation
    {
        internal AttributeModifierCalculation(string attributeName, float baseValue)
        {
            AttributeName = attributeName;
            BaseValue = baseValue;
            Multiplier = 1.0;
        }

        internal string AttributeName { get; }

        internal float BaseValue { get; }

        private double AdditiveValue { get; set; }

        private double Multiplier { get; set; }

        private bool HasOverride { get; set; }

        private float OverrideValue { get; set; }

        private int OverridePriority { get; set; }

        private int OverrideOrder { get; set; }

        internal void Add(AttributeModifier modifier, int order)
        {
            switch (modifier.Operation)
            {
                case ModifierOperation.Add:
                    AdditiveValue += modifier.Magnitude;
                    break;
                case ModifierOperation.Multiply:
                    Multiplier *= modifier.Magnitude;
                    break;
                case ModifierOperation.Override:
                    if (!HasOverride || modifier.Priority > OverridePriority || modifier.Priority == OverridePriority && order > OverrideOrder)
                    {
                        HasOverride = true;
                        OverrideValue = modifier.Magnitude;
                        OverridePriority = modifier.Priority;
                        OverrideOrder = order;
                    }
                    break;
            }
        }

        internal float CalculateValue()
        {
            return HasOverride ? OverrideValue : (float)((BaseValue + AdditiveValue) * Multiplier);
        }
    }
}
