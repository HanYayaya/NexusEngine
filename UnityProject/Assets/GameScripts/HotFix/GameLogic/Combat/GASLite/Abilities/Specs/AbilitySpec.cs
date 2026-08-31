namespace GameLogic.Combat.GAS
{
    internal sealed class AbilitySpec
    {
        internal AbilitySpec(
            AbilitySpecHandle handle,
            AbilityDefinition definition,
            int level)
        {
            Handle = handle;
            Definition = definition;
            Level = level;
            IsEnabled = true;
        }

        internal AbilitySpecHandle Handle { get; }

        internal AbilityDefinition Definition { get; }

        internal int Level { get; private set; }

        internal bool IsEnabled { get; private set; }

        internal AbilitySpecSnapshot CreateSnapshot()
        {
            return new AbilitySpecSnapshot(
                Handle,
                Definition,
                Level,
                IsEnabled);
        }

        internal void SetLevel(int level)
        {
            Level = level;
        }

        internal void SetEnabled(bool isEnabled)
        {
            IsEnabled = isEnabled;
        }
    }
}
