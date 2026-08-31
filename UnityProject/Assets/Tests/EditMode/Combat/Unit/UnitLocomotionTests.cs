using GameLogic.Combat.Movement;
using GameLogic.World;
using NUnit.Framework;
using UnityEngine;

namespace GameLogic.Combat.UnitControl.Tests
{
    [TestFixture]
    internal sealed class UnitLocomotionTests
    {
        private Scene m_Scene;
        private Unit m_Unit;

        [SetUp]
        public void SetUp()
        {
            m_Scene = Scene.CreateRoot("UnitControlTestRoot");
            m_Unit = m_Scene.AddChild<Unit>();
            m_Unit.AddComponent<MoveComponent, IMovementDefinition>(new TestMovementDefinition());
        }

        [TearDown]
        public void TearDown()
        {
            m_Scene?.Dispose();
            m_Unit = null;
            m_Scene = null;
        }

        [Test]
        public void Awake_CreatesLocomotionInInitializingState()
        {
            Assert.That(m_Unit.GetLocomotionState(), Is.EqualTo(LocomotionState.Initializing));
            Assert.That(m_Unit.GetMoveIntent(), Is.EqualTo(Vector3.zero));
            Assert.That(m_Unit.HasPendingJump(), Is.False);
        }

        [Test]
        public void Submit_QueuesMoveAndJumpUntilUnitTick()
        {
            m_Unit.SetMoveIntent(new Vector3(2f, 5f, 0f));
            m_Unit.RequestJump();

            Assert.That(
                m_Unit.GetMoveIntent(),
                Is.EqualTo(new Vector3(1f, 0f, 0f)));
            Assert.That(m_Unit.HasPendingJump(), Is.True);
        }

        [Test]
        public void JumpRequest_IsQueuedUntilConsumed()
        {
            m_Unit.RequestJump();

            Assert.That(m_Unit.HasPendingJump(), Is.True);
            Assert.That(m_Unit.ConsumeJumpRequest(), Is.True);
            Assert.That(m_Unit.HasPendingJump(), Is.False);
            Assert.That(m_Unit.ConsumeJumpRequest(), Is.False);
        }

        [Test]
        public void Update_TransitionsAndAppliesJumpThroughMoveComponent()
        {
            m_Unit.SetMoveIntent(Vector3.forward);
            m_Unit.RequestJump();

            m_Scene.Update(0.1f, 0.1f);

            Assert.That(m_Unit.GetLocomotionState(), Is.EqualTo(LocomotionState.JumpRise));
            Assert.That(m_Unit.Position.z, Is.GreaterThan(0f));
            Assert.That(m_Unit.Position.y, Is.GreaterThan(0f));
            Assert.That(m_Unit.HasPendingJump(), Is.False);
        }

        [Test]
        public void Dispose_ClearsLocomotion()
        {
            m_Unit.Dispose();
            Assert.That(m_Unit.IsDisposed, Is.True);
        }
    }
}
