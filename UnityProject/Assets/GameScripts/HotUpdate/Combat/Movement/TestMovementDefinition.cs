namespace GameLogic.Combat.Movement
{
    public class TestMovementDefinition : IMovementDefinition
    {
        public float MoveSpeed => 5f;

        public float JumpSpeed => 5f;

        public float Gravity => -9.81f;
    }
}
