namespace GameLogic.Combat.GAS
{
    internal readonly struct ModifierMagnitudeContext
    {
        internal ModifierMagnitudeContext(AbilitySystemComponent source, AbilitySystemComponent target, int level)
        {
            Source = source;
            Target = target;
            Level = level;
        }

        internal AbilitySystemComponent Source { get; }

        internal AbilitySystemComponent Target { get; }

        internal int Level { get; }
    }
}
