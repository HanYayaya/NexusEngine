namespace GameLogic.Combat.GAS
{
    internal sealed class ConstantMagnitudeCalculator : ModifierMagnitudeCalculator<ConstantMagnitudeDefinition>
    {
        protected override bool TryCalculate(ConstantMagnitudeDefinition definition, in ModifierMagnitudeCalculationContext context, out float magnitude)
        {
            magnitude = definition.Magnitude;
            return true;
        }
    }
}
