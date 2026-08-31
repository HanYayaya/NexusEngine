namespace GameLogic.Combat.GAS.Tests
{
    internal sealed class TestGameplayTagDefinition : IGameplayTagDefinition
    {
        internal TestGameplayTagDefinition(
            long id,
            string debugName,
            long parentId = default)
        {
            Id = id;
            DebugName = debugName;
            ParentId = parentId;
        }

        public long Id { get; }

        internal string DebugName { get; }

        public long ParentId { get; }
    }
}
