namespace GameLogic.Combat.GAS.Tests
{
    internal sealed class TestAbilityExecutionFactory
        : IAbilityExecutionFactory
    {
        internal static readonly TestAbilityExecutionFactory Instance =
            new TestAbilityExecutionFactory();

        private TestAbilityExecutionFactory()
        {
        }

        public bool TryCreate(
            in AbilityExecutionCreationContext context,
            out AbilityExecution execution)
        {
            execution = new TestAbilityExecution(context);
            return true;
        }

        private sealed class TestAbilityExecution : AbilityExecution
        {
            internal TestAbilityExecution(
                in AbilityExecutionCreationContext context)
                : base(context)
            {
            }

            protected override void OnStart()
            {
            }
        }
    }
}
