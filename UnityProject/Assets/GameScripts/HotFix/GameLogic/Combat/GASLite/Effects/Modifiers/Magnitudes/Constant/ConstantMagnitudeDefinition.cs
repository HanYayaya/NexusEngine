namespace GameLogic.Combat.GAS
{
    internal sealed class ConstantMagnitudeDefinition : IModifierMagnitudeDefinition
    {
        internal ConstantMagnitudeDefinition(float magnitude)
        {
            Magnitude = magnitude;
        }

        internal float Magnitude { get; }
    }
}
