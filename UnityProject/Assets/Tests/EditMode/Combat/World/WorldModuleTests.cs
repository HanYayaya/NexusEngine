using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GameLogic.World.Tests
{
    [TestFixture]
    internal sealed class WorldModuleTests
    {
        private WorldModule m_WorldModule;

        [SetUp]
        public void SetUp()
        {
            m_WorldModule = new WorldModule();
            m_WorldModule.OnInit();
        }

        [TearDown]
        public void TearDown()
        {
            m_WorldModule?.Shutdown();
        }

        [Test]
        public void OnInit_CreatesRootScene()
        {
            Scene root = m_WorldModule.Root;

            Assert.That(root, Is.Not.Null);
            Assert.That(root.Name, Is.EqualTo("Root"));
            Assert.That(root.Parent, Is.Null);
            Assert.That(root.Scene, Is.SameAs(root));
            Assert.That(root.Root, Is.SameAs(root));
            Assert.That(root.Id, Is.Not.Zero);
            Assert.That(root.InstanceId, Is.Not.Zero);
        }

        [Test]
        public void AddChildAndComponent_AssignsEtIdentityAndScope()
        {
            Scene root = m_WorldModule.Root;
            TestEntity child = root.AddChild<TestEntity>();
            TestComponent component = root.AddComponent<TestComponent>();
            Scene currentScene = Scene.CreateScene(component, "Current");
            TestEntity sceneChild = currentScene.AddChild<TestEntity>();

            Assert.That(child.Parent, Is.SameAs(root));
            Assert.That(child.Scene, Is.SameAs(root));
            Assert.That(child.Root, Is.SameAs(root));
            Assert.That(child.Id, Is.Not.EqualTo(root.Id));

            Assert.That(component.Parent, Is.SameAs(root));
            Assert.That(component.Scene, Is.SameAs(root));
            Assert.That(component.Root, Is.SameAs(root));
            Assert.That(component.Id, Is.EqualTo(root.Id));

            Assert.That(currentScene.Parent, Is.SameAs(component));
            Assert.That(currentScene.Scene, Is.SameAs(currentScene));
            Assert.That(currentScene.Root, Is.SameAs(root));

            Assert.That(sceneChild.Parent, Is.SameAs(currentScene));
            Assert.That(sceneChild.Scene, Is.SameAs(currentScene));
            Assert.That(sceneChild.Root, Is.SameAs(root));
        }

        [Test]
        public void AddChild_ReparentsEntityAndPropagatesSceneToSubtree()
        {
            Scene root = m_WorldModule.Root;
            TestEntity persistentParent = root.AddChild<TestEntity>();
            TestEntity entity = persistentParent.AddChild<TestEntity>();
            TestComponent component = entity.AddComponent<TestComponent>();
            TestEntity nestedChild = component.AddChild<TestEntity>();
            Scene currentScene = Scene.CreateScene(root, "Current");

            currentScene.AddChild(entity);

            Assert.That(persistentParent.ChildrenCount(), Is.Zero);
            Assert.That(entity.Parent, Is.SameAs(currentScene));
            Assert.That(entity.Scene, Is.SameAs(currentScene));
            Assert.That(component.Scene, Is.SameAs(currentScene));
            Assert.That(nestedChild.Scene, Is.SameAs(currentScene));
            Assert.That(entity.Root, Is.SameAs(root));
            Assert.That(component.Root, Is.SameAs(root));
            Assert.That(nestedChild.Root, Is.SameAs(root));
        }

        [Test]
        public void AddComponent_RejectsDuplicateConcreteType()
        {
            Scene root = m_WorldModule.Root;
            root.AddComponent<TestComponent>();

            Assert.Throws<Exception>(() => root.AddComponent<TestComponent>());
        }

        [Test]
        public void RemoveChildAndComponent_DisposesImmediately()
        {
            Scene root = m_WorldModule.Root;
            TestEntity child = root.AddChild<TestEntity>();
            TestComponent component = root.AddComponent<TestComponent>();
            EntityRef<TestEntity> childRef = child;
            EntityRef<TestComponent> componentRef = component;

            root.RemoveChild(child.Id);
            root.RemoveComponent<TestComponent>();

            Assert.That(child.IsDisposed, Is.True);
            Assert.That(component.IsDisposed, Is.True);
            Assert.That(child.Parent, Is.Null);
            Assert.That(component.Parent, Is.Null);
            Assert.That((TestEntity)childRef, Is.Null);
            Assert.That((TestComponent)componentRef, Is.Null);
            Assert.That(root.ChildrenCount(), Is.Zero);
            Assert.That(root.ComponentsCount(), Is.Zero);
        }

        [Test]
        public void Update_UsesEtQueueSnapshotAndEntityRefInvalidation()
        {
            Scene root = m_WorldModule.Root;
            var calls = new List<string>();
            UpdateEntity second = null;
            int frame = 1;

            root.AddChild<UpdateEntity, Action<UpdateEntity>>(entity =>
            {
                calls.Add("first");
                if (frame != 1)
                {
                    return;
                }

                root.AddChild<UpdateEntity, Action<UpdateEntity>>(
                    _ => calls.Add("created"));
                second.Dispose();
            });
            second = root.AddChild<UpdateEntity, Action<UpdateEntity>>(
                _ => calls.Add("second"));

            m_WorldModule.Update(0.1f, 0.2f);
            Assert.That(calls, Is.EqualTo(new[] { "first" }));

            frame = 2;
            m_WorldModule.Update(0.3f, 0.4f);
            Assert.That(calls, Is.EqualTo(new[] { "first", "first", "created" }));
        }

        [Test]
        public void Dispose_UsesEtChildrenComponentsOwnerOrderAndIsIdempotent()
        {
            var order = new List<string>();
            DestroyEntity owner = m_WorldModule.Root.AddChild<DestroyEntity, DestroyArgs>(
                new DestroyArgs("owner", order));
            owner.AddChild<DestroyEntity, DestroyArgs>(
                new DestroyArgs("child-a", order));
            owner.AddChild<DestroyEntity, DestroyArgs>(
                new DestroyArgs("child-b", order));
            owner.AddComponent<DestroyComponentA, DestroyArgs>(
                new DestroyArgs("component-a", order));
            owner.AddComponent<DestroyComponentB, DestroyArgs>(
                new DestroyArgs("component-b", order));

            owner.Dispose();
            owner.Dispose();

            Assert.That(order.Count, Is.EqualTo(5));
            Assert.That(order[0], Is.EqualTo("child-a"));
            Assert.That(order[1], Is.EqualTo("child-b"));
            Assert.That(order[4], Is.EqualTo("owner"));
            Assert.That(
                new[] { order[2], order[3] },
                Is.EquivalentTo(new[] { "component-a", "component-b" }));
        }

        [Test]
        public void EntityPool_ReusesInstanceAndOldEntityRefRemainsInvalid()
        {
            Scene root = m_WorldModule.Root;
            PooledEntity first = root.AddChild<PooledEntity, string>("first", true);
            long firstId = first.Id;
            long firstInstanceId = first.InstanceId;
            EntityRef<PooledEntity> firstRef = first;

            first.Dispose();
            PooledEntity second = root.AddChild<PooledEntity, string>("second", true);

            Assert.That(second, Is.SameAs(first));
            Assert.That(second.Id, Is.Not.EqualTo(firstId));
            Assert.That(second.InstanceId, Is.Not.EqualTo(firstInstanceId));
            Assert.That(second.Value, Is.EqualTo("second"));
            Assert.That((PooledEntity)firstRef, Is.Null);
        }

        [Test]
        public void Shutdown_DisposesRootScene()
        {
            Scene root = m_WorldModule.Root;
            TestEntity child = root.AddChild<TestEntity>();

            m_WorldModule.Shutdown();

            Assert.That(root.IsDisposed, Is.True);
            Assert.That(child.IsDisposed, Is.True);
            Assert.That(m_WorldModule.Root, Is.Null);
        }

        [Test]
        public void ModuleInterface_ResolvesConventionImplementationType()
        {
            Type implementationType = typeof(IWorldModule).Assembly.GetType(
                $"{typeof(IWorldModule).Namespace}.WorldModule");

            Assert.That(implementationType, Is.EqualTo(typeof(WorldModule)));
            Assert.That(typeof(TEngine.Module).IsAssignableFrom(implementationType), Is.True);
            Assert.That(typeof(TEngine.IUpdateModule).IsAssignableFrom(implementationType), Is.True);
        }

        private sealed class TestEntity : Entity, IAwake
        {
            public void Awake()
            {
            }
        }

        private sealed class TestComponent : Entity, IAwake
        {
            public void Awake()
            {
            }
        }

        private sealed class UpdateEntity : Entity, IAwake<Action<UpdateEntity>>, IUpdate
        {
            private Action<UpdateEntity> m_Update;

            public void Awake(Action<UpdateEntity> update)
            {
                m_Update = update;
            }

            public void Update(float elapseSeconds, float realElapseSeconds)
            {
                m_Update(this);
            }
        }

        private sealed class PooledEntity : Entity, IAwake<string>, IDestroy
        {
            internal string Value { get; private set; }

            public void Awake(string value)
            {
                Value = value;
            }

            public void OnDestroy()
            {
                Value = null;
            }
        }

        private sealed class DestroyEntity : Entity, IAwake<DestroyArgs>, IDestroy
        {
            private DestroyArgs m_Args;

            public void Awake(DestroyArgs args)
            {
                m_Args = args;
            }

            public void OnDestroy()
            {
                m_Args.Order.Add(m_Args.Name);
            }
        }

        private abstract class DestroyComponent : Entity, IAwake<DestroyArgs>, IDestroy
        {
            private DestroyArgs m_Args;

            public void Awake(DestroyArgs args)
            {
                m_Args = args;
            }

            public void OnDestroy()
            {
                m_Args.Order.Add(m_Args.Name);
            }
        }

        private sealed class DestroyComponentA : DestroyComponent
        {
        }

        private sealed class DestroyComponentB : DestroyComponent
        {
        }

        private sealed class DestroyArgs
        {
            internal DestroyArgs(string name, List<string> order)
            {
                Name = name;
                Order = order;
            }

            internal string Name { get; }

            internal List<string> Order { get; }
        }
    }
}
