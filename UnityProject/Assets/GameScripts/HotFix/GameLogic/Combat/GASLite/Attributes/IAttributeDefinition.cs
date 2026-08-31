namespace GameLogic.Combat.GAS
{
    public interface IAttributeDefinition
    {
        long Id { get; }

        float DefaultBaseValue { get; }

        float MinValue { get; }

        float MaxValue { get; }
    }
}
