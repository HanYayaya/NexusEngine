using UnityEngine;

namespace GameLogic
{
    internal readonly struct MovementFacts
    {
        internal bool IsGrounded { get; }

        internal Vector3 Velocity { get; }

        internal MovementFacts(bool isGrounded, Vector3 velocity)
        {
            IsGrounded = isGrounded;
            Velocity = velocity;
        }
    }
}
