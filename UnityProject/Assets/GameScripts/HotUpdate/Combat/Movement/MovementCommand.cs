using UnityEngine;

namespace GameLogic
{
    internal readonly struct MovementCommand
    {
        internal Vector3 MoveIntent { get; }

        internal bool Jump { get; }

        internal MovementCommand(Vector3 moveIntent, bool jump)
        {
            MoveIntent = moveIntent;
            Jump = jump;
        }
    }
}
