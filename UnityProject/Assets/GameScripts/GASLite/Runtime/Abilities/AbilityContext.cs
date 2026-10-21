namespace GameLogic.Combat.GAS
{
    internal class AbilityContext
    {
        internal AbilityContext(AbilityConfig config, int abilityLevel, AbilitySystemComponent source, in AbilityActivationTarget activationTarget)
        {
            Config = config;
            AbilityLevel = abilityLevel;
            Source = source;
            ActivationTarget = activationTarget;
        }

        internal AbilityConfig Config { get; }

        internal int AbilityLevel { get; }

        internal AbilitySystemComponent Source { get; }

        internal AbilityActivationTarget ActivationTarget { get; }
    }
}
