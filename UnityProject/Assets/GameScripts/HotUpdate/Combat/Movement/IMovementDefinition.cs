namespace GameLogic.Combat.Movement
{
    internal interface IMovementDefinition
    {
        float MoveSpeed { get; }

        float JumpSpeed { get; }

        float Gravity { get; }
    }
}
