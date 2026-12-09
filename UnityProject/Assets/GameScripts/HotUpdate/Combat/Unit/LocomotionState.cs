namespace GameLogic
{
    internal enum LocomotionState : byte
    {
        Initializing = 0,
        GroundedIdle = 1,
        GroundedMove = 2,
        JumpRise = 3,
        Falling = 4,
    }
}
