using System.Linq;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace GameLogic.Combat.Input.Tests
{
    [TestFixture]
    internal sealed class GameplayInputActionsTests
    {
        [Test]
        public void Asset_ContainsOnlyConfirmedGameplayActionsAndBindings()
        {
            using var actions = new GameplayInputActions();

            Assert.That(actions.asset.actionMaps, Has.Count.EqualTo(1));
            InputActionMap map = actions.asset.actionMaps[0];
            Assert.That(map.name, Is.EqualTo("Gameplay"));
            Assert.That(map.actions, Has.Count.EqualTo(22));
            Assert.That(actions.Gameplay.Move.type,
                Is.EqualTo(InputActionType.Value));
            Assert.That(actions.Gameplay.Move.expectedControlType,
                Is.EqualTo("Vector2"));
            Assert.That(actions.Gameplay.Jump.bindings.Single().path,
                Is.EqualTo("<Keyboard>/space"));

            string[] expectedPaths =
            {
                "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3",
                "<Keyboard>/4", "<Keyboard>/5", "<Keyboard>/q",
                "<Keyboard>/e", "<Keyboard>/r", "<Keyboard>/t",
                "<Keyboard>/f", "<Keyboard>/g", "<Keyboard>/z",
                "<Keyboard>/x", "<Keyboard>/c", "<Keyboard>/v",
                "<Keyboard>/b",
            };
            for (int i = 0; i < expectedPaths.Length; i++)
            {
                InputAction action = map.FindAction(
                    $"Hotbar{i + 1:00}",
                    true);
                Assert.That(action.type, Is.EqualTo(InputActionType.Button));
                Assert.That(action.bindings.Single().path,
                    Is.EqualTo(expectedPaths[i]));
                Assert.That(string.IsNullOrEmpty(action.interactions), Is.True);
            }

            Assert.That(actions.Gameplay.Look.type,
                Is.EqualTo(InputActionType.PassThrough));
            Assert.That(actions.Gameplay.Look.bindings.Single().path,
                Is.EqualTo("<Mouse>/delta"));
            Assert.That(actions.Gameplay.CameraZoom.bindings.Single().path,
                Is.EqualTo("<Mouse>/scroll/y"));
            Assert.That(actions.Gameplay.CameraView.bindings.Single().path,
                Is.EqualTo("<Mouse>/leftButton"));
            Assert.That(actions.Gameplay.CameraActor.bindings.Single().path,
                Is.EqualTo("<Mouse>/rightButton"));

            Assert.That(map.FindAction("UI"), Is.Null);
            Assert.That(map.FindAction("Rebinding"), Is.Null);
        }

        [Test]
        public void Wrapper_EnableDisableAndDispose_AreUsable()
        {
            var actions = new GameplayInputActions();

            actions.Gameplay.Enable();
            Assert.That(actions.Gameplay.enabled, Is.True);
            actions.Gameplay.Disable();
            Assert.That(actions.Gameplay.enabled, Is.False);

            Assert.DoesNotThrow(actions.Dispose);
        }
    }
}
