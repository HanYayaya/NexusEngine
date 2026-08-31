using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace GameLogic.Combat.Input.Tests
{
    [TestFixture]
    internal sealed class InputModuleTests : InputTestFixture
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
        public void Move_WasdProducesCurrentRawVectorAndReturnsToZero()
        {
            Press(_keyboard.wKey);
            Press(_keyboard.dKey);
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots[^1].MoveValue,
                Is.EqualTo(new Vector2(1f, 1f)));

            Release(_keyboard.wKey);
            Release(_keyboard.dKey);
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots[^1].MoveValue,
                Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Jump_ProducesOnePressedAndNoReleaseEvent()
        {
            Press(_keyboard.spaceKey);
            _module.Update(0f, 0f);
            _module.Update(0f, 0f);
            Release(_keyboard.spaceKey);
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots[0].Events, Has.Count.EqualTo(1));
            Assert.That(_sink.Snapshots[0].Events[0].Action,
                Is.EqualTo(GameplayButtonAction.Jump));
            Assert.That(_sink.Snapshots[0].Events[0].Phase,
                Is.EqualTo(GameplayButtonPhase.Pressed));
            Assert.That(_sink.Snapshots[1].Events, Is.Empty);
            Assert.That(_sink.Snapshots[2].Events, Is.Empty);
        }

        [Test]
        public void CameraInput_ProducesRawDragAndZoomState()
        {
            Press(_mouse.leftButton);
            Press(_mouse.rightButton);
            Set(_mouse.delta, new Vector2(8f, -4f));
            Set(_mouse.scroll, new Vector2(0f, 120f));

            _module.Update(0f, 0f);

            RecordedInputSnapshot snapshot = _sink.Snapshots[^1];
            Assert.That(snapshot.LookDelta,
                Is.EqualTo(new Vector2(8f, -4f)));
            Assert.That(snapshot.ScrollDelta, Is.EqualTo(120f));
            Assert.That(snapshot.CameraViewHeld, Is.True);
            Assert.That(snapshot.CameraActorHeld, Is.True);

            Release(_mouse.leftButton);
            Release(_mouse.rightButton);
            _module.Update(0f, 0f);

            snapshot = _sink.Snapshots[^1];
            Assert.That(snapshot.LookDelta, Is.EqualTo(Vector2.zero));
            Assert.That(snapshot.ScrollDelta, Is.Zero);
            Assert.That(snapshot.CameraViewHeld, Is.False);
            Assert.That(snapshot.CameraActorHeld, Is.False);
        }

        [Test]
        public void Hotbar_AllBindingsProduceMatchingPressAndRelease()
        {
            KeyControl[] keys =
            {
                _keyboard.digit1Key, _keyboard.digit2Key,
                _keyboard.digit3Key, _keyboard.digit4Key,
                _keyboard.digit5Key, _keyboard.qKey, _keyboard.eKey,
                _keyboard.rKey, _keyboard.tKey, _keyboard.fKey,
                _keyboard.gKey, _keyboard.zKey, _keyboard.xKey,
                _keyboard.cKey, _keyboard.vKey, _keyboard.bKey,
            };

            for (int i = 0; i < keys.Length; i++)
            {
                Press(keys[i]);
                Release(keys[i]);
                _module.Update(0f, 0f);

                RecordedInputSnapshot snapshot = _sink.Snapshots[^1];
                Assert.That(snapshot.Events, Has.Count.EqualTo(2));
                Assert.That(snapshot.Events[0].Action,
                    Is.EqualTo((GameplayButtonAction)(i + 2)));
                Assert.That(snapshot.Events[0].Phase,
                    Is.EqualTo(GameplayButtonPhase.Pressed));
                Assert.That(snapshot.Events[1].Action,
                    Is.EqualTo((GameplayButtonAction)(i + 2)));
                Assert.That(snapshot.Events[1].Phase,
                    Is.EqualTo(GameplayButtonPhase.Released));
            }
        }

        [Test]
        public void SinkFailure_ClearsOrderedBufferBeforeNextUpdate()
        {
            _sink.ThrowOnConsume = true;
            Press(_keyboard.digit1Key);

            Assert.Throws<InvalidOperationException>(
                () => _module.Update(0f, 0f));
            _sink.ThrowOnConsume = false;
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots[^1].Events, Is.Empty);
        }

        [Test]
        public void Unbind_CancelsOnlyDeliveredHotbarSessionAndZerosMove()
        {
            Press(_keyboard.wKey);
            Press(_keyboard.digit1Key);
            _module.Update(0f, 0f);

            _module.UnbindGameplaySink(_sink);

            RecordedInputSnapshot cleanup = _sink.Snapshots[^1];
            Assert.That(cleanup.MoveValue, Is.EqualTo(Vector2.zero));
            Assert.That(cleanup.LookDelta, Is.EqualTo(Vector2.zero));
            Assert.That(cleanup.CameraViewHeld, Is.False);
            Assert.That(cleanup.CameraActorHeld, Is.False);
            Assert.That(cleanup.Events, Has.Count.EqualTo(1));
            Assert.That(cleanup.Events[0].Action,
                Is.EqualTo(GameplayButtonAction.Hotbar01));
            Assert.That(cleanup.Events[0].Phase,
                Is.EqualTo(GameplayButtonPhase.Canceled));
        }

        [Test]
        public void Binding_RejectsDuplicateAndMismatchedSinks()
        {
            Assert.Throws<InvalidOperationException>(
                () => _module.BindGameplaySink(new RecordingInputSink()));
            _module.UnbindGameplaySink(_sink);

            var secondSink = new RecordingInputSink();
            _module.BindGameplaySink(secondSink);

            Assert.Throws<InvalidOperationException>(
                () => _module.UnbindGameplaySink(_sink));
        }

        [Test]
        public void Binding_RejectsNullSink()
        {
            Assert.Throws<ArgumentNullException>(
                () => _module.BindGameplaySink(null));
            Assert.Throws<ArgumentNullException>(
                () => _module.UnbindGameplaySink(null));
        }

        [Test]
        public void BindWhileHeld_SuppressesUntilPhysicalRelease()
        {
            _module.UnbindGameplaySink(_sink);
            Press(_keyboard.digit1Key);
            var newSink = new RecordingInputSink();
            _module.BindGameplaySink(newSink);

            _module.Update(0f, 0f);
            Release(_keyboard.digit1Key);
            Press(_keyboard.digit1Key);
            _module.Update(0f, 0f);

            Assert.That(newSink.Snapshots[0].Events, Is.Empty);
            Assert.That(newSink.Snapshots[1].Events, Has.Count.EqualTo(1));
            Assert.That(newSink.Snapshots[1].Events[0].Phase,
                Is.EqualTo(GameplayButtonPhase.Pressed));
        }

        [Test]
        public void FocusLoss_CancelsOnceAndHeldKeyIsNotReplayed()
        {
            Press(_keyboard.digit1Key);
            _module.Update(0f, 0f);

            InvokeFocusChanged(false);
            _module.Update(0f, 0f);

            Assert.That(_sink.Snapshots[1].Events, Has.Count.EqualTo(1));
            Assert.That(_sink.Snapshots[1].Events[0].Phase,
                Is.EqualTo(GameplayButtonPhase.Canceled));
            Assert.That(_sink.Snapshots[2].Events, Is.Empty);

            InvokeFocusChanged(true);
            Release(_keyboard.digit1Key);
            Press(_keyboard.digit1Key);
            _module.Update(0f, 0f);
            Assert.That(_sink.Snapshots[^1].Events[0].Phase,
                Is.EqualTo(GameplayButtonPhase.Pressed));
        }

        private void InvokeFocusChanged(bool hasFocus)
        {
            MethodInfo method = typeof(InputModule).GetMethod(
                "OnApplicationFocusChanged",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(_module, new object[] { hasFocus });
        }
    }
}
