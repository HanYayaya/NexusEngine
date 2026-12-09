using System;
using GameLogic.Combat.Input;
using UnityEngine;

namespace GameLogic
{
    internal sealed class PlayerInputComponent// : Entity, IAwake, IAwake<Action>, IDestroy, IGameplayInputSink
    {
        private IInputModule m_InputModule;
        private Action m_AbilityInputHandler;

        public void Awake()
        {
            BindInput(null);
        }

        public void Awake(Action abilityInputHandler)
        {
            BindInput(abilityInputHandler);
        }

        private void BindInput(Action abilityInputHandler)
        {
            m_AbilityInputHandler = abilityInputHandler;
            // m_InputModule.BindGameplaySink(this);
        }

        public void Consume(in GameplayInputSnapshot snapshot)
        {
            // ThirdPersonCameraComponent camera = Parent.GetComponent<ThirdPersonCameraComponent>();
            // camera.Consume(in snapshot);
            //
            // Unit unit = Parent as Unit;
            // unit.SetMoveIntent(GetWorldMoveIntent(
            //     snapshot.MoveValue,
            //     camera.HorizontalRotation));
            //
            // for (int i = 0; i < snapshot.ButtonEvents.Count; i++)
            // {
            //     GameplayButtonEvent buttonEvent = snapshot.ButtonEvents[i];
            //     if (buttonEvent.Action == GameplayButtonAction.Jump &&
            //         buttonEvent.Phase == GameplayButtonPhase.Pressed)
            //     {
            //         unit.RequestJump();
            //     }
            // }

            m_AbilityInputHandler?.Invoke();
        }

        public void OnDestroy()
        {
            // m_InputModule.UnbindGameplaySink(this);
            // m_InputModule = null;
            // m_AbilityInputHandler = null;
        }

        private static Vector3 GetWorldMoveIntent(
            Vector2 moveValue,
            Quaternion horizontalRotation)
        {
            moveValue = Vector2.ClampMagnitude(moveValue, 1f);
            return horizontalRotation *
                   new Vector3(moveValue.x, 0f, moveValue.y);
        }
    }
}
