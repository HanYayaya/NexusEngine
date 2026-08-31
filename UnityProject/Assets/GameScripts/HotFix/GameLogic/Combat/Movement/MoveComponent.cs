using GameLogic.World;
using UnityEngine;

namespace GameLogic.Combat.Movement
{
    internal sealed class MoveComponent : Entity, IAwake<IMovementDefinition>, GameLogic.World.IUpdate
    {
        private IMovementDefinition m_Definition;
        private Unit m_Unit;
        private Vector3 m_Velocity;
        private bool m_IsGrounded;

        public void Awake(IMovementDefinition definition)
        {
            m_Definition = definition;
            m_Unit = GetParent<Unit>();
            m_Velocity = Vector3.zero;
            m_IsGrounded = m_Unit.Position.y <= 0f;
        }

        internal MovementFacts GetFacts()
        {
            return new MovementFacts(m_IsGrounded, m_Velocity);
        }

        public void Update(float elapseSeconds, float realElapseSeconds)
        {
            MovementCommand command = m_Unit.GetMovementCommand();
            if (command.Jump && m_IsGrounded)
            {
                m_Velocity.y = m_Definition.JumpSpeed;
                m_IsGrounded = false;
            }

            m_Velocity.y += m_Definition.Gravity * elapseSeconds;
            Vector3 velocity = command.MoveIntent * m_Definition.MoveSpeed;
            velocity.y = m_Velocity.y;
            m_Unit.SetPosition(m_Unit.Position + velocity * elapseSeconds);

            if (m_Unit.Position.y <= 0f)
            {
                Vector3 position = m_Unit.Position;
                position.y = 0f;
                m_Unit.SetPosition(position);
                m_Velocity.y = 0f;
                m_IsGrounded = true;
            }
            else
            {
                m_IsGrounded = false;
            }
        }
    }
}
