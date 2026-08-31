namespace GameLogic.Combat.GAS
{
    internal readonly struct AbilitySpecSnapshot
    {
        internal AbilitySpecSnapshot(
            AbilitySpecHandle handle,
            AbilityDefinition definition,
            int level,
            bool isEnabled)
        {
            Handle = handle;
            Definition = definition;
            AbilityId = definition != null ? definition.Id : default;
            Level = level;
            IsEnabled = isEnabled;
        }

        internal AbilitySpecHandle Handle { get; }

        internal AbilityDefinition Definition { get; }

        internal long AbilityId { get; }

        internal int Level { get; }

        internal bool IsEnabled { get; }

        internal bool IsValid => Handle.IsValid && Definition != null && AbilityId != 0;
    }
}
