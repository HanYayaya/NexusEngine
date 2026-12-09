using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameLogic.Combat.Input
{
    internal readonly struct GameplayInputSnapshot
    {
        internal GameplayInputSnapshot(
            Vector2 moveValue,
            Vector2 lookDelta,
            float scrollDelta,
            bool cameraViewHeld,
            bool cameraActorHeld,
            IReadOnlyList<GameplayButtonEvent> buttonEvents)
        {
            ButtonEvents = buttonEvents ?? throw new ArgumentNullException(nameof(buttonEvents));
            MoveValue = moveValue;
            LookDelta = lookDelta;
            ScrollDelta = scrollDelta;
            CameraViewHeld = cameraViewHeld;
            CameraActorHeld = cameraActorHeld;
        }

        internal Vector2 MoveValue { get; }

        internal Vector2 LookDelta { get; }

        internal float ScrollDelta { get; }

        internal bool CameraViewHeld { get; }

        internal bool CameraActorHeld { get; }

        internal IReadOnlyList<GameplayButtonEvent> ButtonEvents { get; }
    }
}
