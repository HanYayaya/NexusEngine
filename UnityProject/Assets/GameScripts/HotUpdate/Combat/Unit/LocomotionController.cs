using UnityEngine;

namespace GameLogic
{
    internal sealed class LocomotionController
    {
        private LocomotionState m_State;
        private Vector3 m_MoveIntent;
        private bool m_HasPendingJump;

        internal LocomotionController()
        {
            m_State = LocomotionState.Initializing;
            m_MoveIntent = Vector3.zero;
        }

        public LocomotionState State => m_State;

        public Vector3 MoveIntent => m_MoveIntent;

        public bool HasPendingJump => m_HasPendingJump;

        public void SetMoveIntent(Vector3 worldIntent)
        {
            worldIntent.y = 0f;
            m_MoveIntent = Vector3.ClampMagnitude(worldIntent, 1f);
        }

        public void RequestJump()
        {
            m_HasPendingJump = true;
        }

        internal MovementCommand Tick(in MovementFacts facts)
        {
            if (m_State == LocomotionState.Initializing)
            {
                m_State = facts.IsGrounded
                    ? LocomotionState.GroundedIdle
                    : LocomotionState.Falling;
            }

            if (facts.IsGrounded)
            {
                if (m_HasPendingJump)
                {
                    m_HasPendingJump = false;
                    m_State = LocomotionState.JumpRise;
                    return new MovementCommand(m_MoveIntent, true);
                }

                m_State = m_MoveIntent.sqrMagnitude > 0.0001f
                    ? LocomotionState.GroundedMove
                    : LocomotionState.GroundedIdle;
                return new MovementCommand(m_MoveIntent, false);
            }

            m_HasPendingJump = false;
            if (m_State == LocomotionState.JumpRise && facts.Velocity.y <= 0f)
            {
                m_State = LocomotionState.Falling;
            }
            else if (m_State != LocomotionState.JumpRise)
            {
                m_State = LocomotionState.Falling;
            }

            return new MovementCommand(m_MoveIntent, false);
        }

        internal void SetState(LocomotionState state)
        {
            m_State = state;
        }

        internal bool ConsumeJumpRequest()
        {
            if (!m_HasPendingJump)
            {
                return false;
            }

            m_HasPendingJump = false;
            return true;
        }

    }
}
