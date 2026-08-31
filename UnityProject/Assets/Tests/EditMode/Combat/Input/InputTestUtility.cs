using System.Collections.Generic;
using UnityEngine;

namespace GameLogic.Combat.Input.Tests
{
    internal sealed class RecordingInputSink : IGameplayInputSink
    {
        internal readonly List<RecordedInputSnapshot> Snapshots =
            new List<RecordedInputSnapshot>();

        internal bool ThrowOnConsume;

        public void Consume(in GameplayInputSnapshot snapshot)
        {
            var events = new List<GameplayButtonEvent>(
                snapshot.ButtonEvents.Count);
            for (int i = 0; i < snapshot.ButtonEvents.Count; i++)
            {
                events.Add(snapshot.ButtonEvents[i]);
            }

            Snapshots.Add(new RecordedInputSnapshot(
                snapshot.MoveValue,
                snapshot.LookDelta,
                snapshot.ScrollDelta,
                snapshot.CameraViewHeld,
                snapshot.CameraActorHeld,
                events));
            if (ThrowOnConsume)
            {
                throw new System.InvalidOperationException("Sink failure.");
            }
        }
    }

    internal readonly struct RecordedInputSnapshot
    {
        internal RecordedInputSnapshot(
            Vector2 moveValue,
            Vector2 lookDelta,
            float scrollDelta,
            bool cameraViewHeld,
            bool cameraActorHeld,
            IReadOnlyList<GameplayButtonEvent> events)
        {
            MoveValue = moveValue;
            LookDelta = lookDelta;
            ScrollDelta = scrollDelta;
            CameraViewHeld = cameraViewHeld;
            CameraActorHeld = cameraActorHeld;
            Events = events;
        }

        internal Vector2 MoveValue { get; }

        internal Vector2 LookDelta { get; }

        internal float ScrollDelta { get; }

        internal bool CameraViewHeld { get; }

        internal bool CameraActorHeld { get; }

        internal IReadOnlyList<GameplayButtonEvent> Events { get; }
    }
}
