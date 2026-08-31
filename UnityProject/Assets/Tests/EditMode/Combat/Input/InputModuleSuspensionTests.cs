using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameLogic.Combat.Input.Tests
{
    [TestFixture]
    internal sealed class InputModuleSuspensionTests : InputTestFixture
    {
        private Keyboard _keyboard;
        private Mouse _mouse;
        private InputModule _module;
        private RecordingInputSink _sink;

        [SetUp]
        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _module = new InputModule();
            _module.OnInit();
            _sink = new RecordingInputSink();
            _module.BindGameplaySink(_sink);
        }

        [TearDown]
        public override void TearDown()
        {
            _module?.Shutdown();
            base.TearDown();
        }

        [Test]
        public void Suspend_KeepsMapEnabledAndResumeUsesCurrentMove()
        {
            _module.SuspendGameplayInput();
            Press(_keyboard.wKey);
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots, Is.Empty);
            _module.ResumeGameplayInput();
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots, Has.Count.EqualTo(1));
            Assert.That(_sink.Snapshots[0].MoveValue,
                Is.EqualTo(Vector2.up));
        }

        [Test]
        public void Suspend_ReleaseOldHotbarIsDeliveredAfterResume()
        {
            Press(_keyboard.digit1Key);
            _module.Update(0f, 0f);
            _module.SuspendGameplayInput();
            Release(_keyboard.digit1Key);
            _module.Update(0f, 0f);
            _module.ResumeGameplayInput();
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots, Has.Count.EqualTo(2));
            Assert.That(_sink.Snapshots[1].Events, Has.Count.EqualTo(1));
            Assert.That(_sink.Snapshots[1].Events[0].Phase,
                Is.EqualTo(GameplayButtonPhase.Released));
        }

        [Test]
        public void Suspend_PendingReleaseBeforeSuspendIsDeferred()
        {
            Press(_keyboard.digit1Key);
            _module.Update(0f, 0f);
            Release(_keyboard.digit1Key);
            _module.SuspendGameplayInput();
            _module.ResumeGameplayInput();
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots, Has.Count.EqualTo(2));
            Assert.That(_sink.Snapshots[1].Events, Has.Count.EqualTo(1));
            Assert.That(_sink.Snapshots[1].Events[0].Phase,
                Is.EqualTo(GameplayButtonPhase.Released));
        }

        [Test]
        public void Suspend_NewButtonHeldThroughResumeIsNotReplayed()
        {
            _module.SuspendGameplayInput();
            Press(_keyboard.digit1Key);
            Press(_keyboard.spaceKey);
            _module.ResumeGameplayInput();
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots[0].Events, Is.Empty);

            Release(_keyboard.digit1Key);
            Release(_keyboard.spaceKey);
            Press(_keyboard.digit1Key);
            Press(_keyboard.spaceKey);
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots[1].Events, Has.Count.EqualTo(2));
            Assert.That(_sink.Snapshots[1].Events[0].Action,
                Is.EqualTo(GameplayButtonAction.Hotbar01));
            Assert.That(_sink.Snapshots[1].Events[1].Action,
                Is.EqualTo(GameplayButtonAction.Jump));
        }

        [Test]
        public void SuspendAndResume_AreIdempotent()
        {
            _module.SuspendGameplayInput();
            _module.SuspendGameplayInput();
            Press(_keyboard.wKey);
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots, Is.Empty);

            _module.ResumeGameplayInput();
            _module.ResumeGameplayInput();
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots, Has.Count.EqualTo(1));
            Assert.That(_sink.Snapshots[0].MoveValue,
                Is.EqualTo(Vector2.up));
        }

        [Test]
        public void Suspend_ActiveCameraDragReceivesCleanupAndIsSuppressed()
        {
            Press(_mouse.rightButton);
            _module.Update(0f, 0f);

            _module.SuspendGameplayInput();

            Assert.That(_sink.Snapshots, Has.Count.EqualTo(2));
            Assert.That(_sink.Snapshots[0].CameraActorHeld, Is.True);
            Assert.That(_sink.Snapshots[1].CameraActorHeld, Is.False);

            _module.ResumeGameplayInput();
            _module.Update(0f, 0f);
            Assert.That(_sink.Snapshots[^1].CameraActorHeld, Is.False);

            Release(_mouse.rightButton);
            Press(_mouse.rightButton);
            _module.Update(0f, 0f);
            Assert.That(_sink.Snapshots[^1].CameraActorHeld, Is.True);
        }
    }
}
