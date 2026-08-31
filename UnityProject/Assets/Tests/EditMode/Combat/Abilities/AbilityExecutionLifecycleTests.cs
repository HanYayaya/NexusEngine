using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    [TestFixture]
    internal sealed class AbilityExecutionExecutionTests
    {
        private static readonly long TestAbilityId = 401;

        [Test]
        public void Definition_NullFactoryIsInvalidAndCannotBeGranted()
        {
            AbilitySystemComponent component = CreateComponent();
            var definition = new TestAbilityDefinition(
                TestAbilityId,
                "MissingFactory",
                1,
                null);

            Assert.That(definition.IsValid, Is.False);
            Assert.Throws<ArgumentException>(() =>
                component.GrantAbility(definition));
        }

        [Test]
        public void Factory_ReceivesCreationContextAndCreatesRunningExecution()
        {
            AbilitySystemComponent component = CreateComponent();
            var factory = new RecordingFactory();
            AbilityDefinition definition = CreateDefinition(factory);
            AbilitySpecHandle grant = component.GrantAbility(definition, 3);

            ExecuteAbilityError result = component.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That(resultId.IsValid, Is.True, result.ToString());
            Assert.That(resultId.IsValid, Is.True);
            Assert.That(factory.CallCount, Is.EqualTo(1));
            Assert.That(factory.LastContext.ExecutionId, Is.EqualTo(resultId));
            Assert.That(factory.LastContext.SpecHandle, Is.EqualTo(grant));
            Assert.That(factory.LastContext.Definition, Is.SameAs(definition));
            Assert.That(factory.LastContext.AbilityLevel, Is.EqualTo(3));
            Assert.That(factory.StateAtCreation,
                Is.EqualTo(AbilityExecutionState.Created));
            Assert.That(factory.LastExecution.StartCount, Is.EqualTo(1));
            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Running));
            Assert.That(factory.LastExecution.HasOwner, Is.True);
        }

        [Test]
        public void SharedFactory_CreatesIndependentExecutions()
        {
            AbilitySystemComponent firstComponent = CreateComponent();
            AbilitySystemComponent secondComponent = CreateComponent();
            var factory = new RecordingFactory();
            AbilityDefinition firstDefinition = CreateDefinition(factory, 401);
            AbilityDefinition secondDefinition = CreateDefinition(factory, 402);
            AbilitySpecHandle firstGrant = firstComponent.GrantAbility(firstDefinition);
            AbilitySpecHandle secondGrant = secondComponent.GrantAbility(secondDefinition);

            firstComponent.TryExecuteAbility(firstGrant);
            RecordingExecution firstExecution = factory.LastExecution;
            secondComponent.TryExecuteAbility(secondGrant);
            RecordingExecution secondExecution = factory.LastExecution;

            Assert.That(factory.CallCount, Is.EqualTo(2));
            Assert.That(firstExecution, Is.Not.SameAs(secondExecution));
            Assert.That(firstExecution.Definition, Is.SameAs(firstDefinition));
            Assert.That(secondExecution.Definition, Is.SameAs(secondDefinition));
        }

        [TestCase(FactoryMode.ReturnFalse)]
        [TestCase(FactoryMode.ReturnNull)]
        [TestCase(FactoryMode.Throw)]
        [TestCase(FactoryMode.WrongExecutionId)]
        [TestCase(FactoryMode.WrongSpecHandle)]
        [TestCase(FactoryMode.WrongDefinition)]
        [TestCase(FactoryMode.WrongLevel)]
        [TestCase(FactoryMode.AlreadyRunning)]
        public void Factory_InvalidCreationDoesNotConsumeExecutionId(
            FactoryMode mode)
        {
            AbilitySystemComponent component = CreateComponent();
            var invalidFactory = new RecordingFactory(mode, owner: component);
            AbilitySpecHandle invalidGrant = component.GrantAbility(
                CreateDefinition(invalidFactory));

            ExecuteAbilityError failure =
                component.TryExecuteAbility(invalidGrant, out AbilityExecutionId failureId);
            AbilitySpecHandle validGrant = component.GrantAbility(
                CreateDefinition(
                    TestAbilityExecutionFactory.Instance,
                    499));
            ExecuteAbilityError success =
                component.TryExecuteAbility(validGrant, out AbilityExecutionId successId);

            Assert.That(failure,
                Is.EqualTo(ExecuteAbilityError.ExecutionCreationFailed));
            Assert.That((failure==ExecuteAbilityError.None), Is.False);
            Assert.That(failureId.IsValid, Is.False);
            Assert.That(failureId.IsValid, Is.False);
            Assert.That((success==ExecuteAbilityError.None), Is.True, success.ToString());
            Assert.That(successId.LocalValue, Is.EqualTo(1));
        }

        [TestCase(StartMode.Complete, AbilityEndReason.Completed)]
        [TestCase(StartMode.Cancel, AbilityEndReason.Cancelled)]
        public void OnStart_CanEndImmediatelyAndExecutionStillSucceeds(
            StartMode mode,
            AbilityEndReason expectedReason)
        {
            AbilitySystemComponent component = CreateComponent();
            var factory = new RecordingFactory(startMode: mode);
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(factory));

            ExecuteAbilityError result = component.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That(resultId.IsValid, Is.True, result.ToString());
            Assert.That(resultId.IsValid, Is.True);
            Assert.That(resultId.IsValid, Is.True);
            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(factory.LastExecution.EndReason, Is.EqualTo(expectedReason));
            Assert.That(factory.LastExecution.HasOwner, Is.False);
            Assert.That(component.HasActiveAbility, Is.False);
            Assert.That(component.TryGetCurrentAbilityExecution(out _), Is.False);
        }

        [Test]
        public void OnStart_ExceptionConsumesIdAndReturnsStartFailed()
        {
            AbilitySystemComponent component = CreateComponent();
            var throwingFactory = new RecordingFactory(startMode: StartMode.Throw);
            AbilitySpecHandle throwingGrant = component.GrantAbility(
                CreateDefinition(throwingFactory));

            ExecuteAbilityError failure =
                component.TryExecuteAbility(throwingGrant, out AbilityExecutionId failureId);
            AbilitySpecHandle nextGrant = component.GrantAbility(
                CreateDefinition(
                    TestAbilityExecutionFactory.Instance,
                    499));
            ExecuteAbilityError next = component.TryExecuteAbility(nextGrant, out AbilityExecutionId nextId);

            Assert.That(failure,
                Is.EqualTo(ExecuteAbilityError.ExecutionStartFailed));
            Assert.That((failure==ExecuteAbilityError.None), Is.False);
            Assert.That(failureId.IsValid, Is.False);
            Assert.That(throwingFactory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(throwingFactory.LastExecution.EndReason,
                Is.EqualTo(AbilityEndReason.InternalError));
            Assert.That(throwingFactory.LastExecution.HasOwner, Is.False);
            Assert.That(nextId.LocalValue, Is.EqualTo(2));
        }

        [Test]
        public void OnStart_EndThenThrowKeepsFirstEndReasonButReturnsStartFailed()
        {
            AbilitySystemComponent component = CreateComponent();
            var factory = new RecordingFactory(startMode: StartMode.CompleteThenThrow);
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(factory));

            ExecuteAbilityError result = component.TryExecuteAbility(grant, out AbilityExecutionId resultId);

            Assert.That(result,
                Is.EqualTo(ExecuteAbilityError.ExecutionStartFailed));
            Assert.That(resultId.IsValid, Is.False);
            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(factory.LastExecution.EndReason,
                Is.EqualTo(AbilityEndReason.Completed));
            Assert.That(component.HasActiveAbility, Is.False);
        }

        [Test]
        public void Start_CannotRunTwice()
        {
            AbilitySystemComponent component = CreateComponent();
            var factory = new RecordingFactory();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(factory));
            component.TryExecuteAbility(grant);

            bool repeated = factory.LastExecution.Start();

            Assert.That(repeated, Is.False);
            Assert.That(factory.LastExecution.StartCount, Is.EqualTo(1));
        }

        [Test]
        public void Tick_ForwardsZeroAndPositiveDeltaTime()
        {
            AbilitySystemComponent component = CreateComponent();
            var factory = new RecordingFactory();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(factory));
            component.TryExecuteAbility(grant);

            component.Tick(0f);
            component.Tick(0.25f);

            Assert.That(factory.LastExecution.TickValues,
                Is.EqualTo(new[] { 0f, 0.25f }));
            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Running));
        }

        [Test]
        public void OnTick_CanEndExecutionInSameTick()
        {
            AbilitySystemComponent component = CreateComponent();
            var factory = new RecordingFactory(tickMode: TickMode.Complete);
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(factory));
            component.TryExecuteAbility(grant);

            component.Tick(0.1f);

            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(factory.LastExecution.EndReason,
                Is.EqualTo(AbilityEndReason.Completed));
            Assert.That(factory.LastExecution.HasOwner, Is.False);
            Assert.That(component.HasActiveAbility, Is.False);
        }

        [Test]
        public void OnTick_ExceptionEndsExecutionWithInternalError()
        {
            AbilitySystemComponent component = CreateComponent();
            var factory = new RecordingFactory(tickMode: TickMode.Throw);
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(factory));
            component.TryExecuteAbility(grant);

            Assert.DoesNotThrow(() => component.Tick(0.1f));

            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(factory.LastExecution.EndReason,
                Is.EqualTo(AbilityEndReason.InternalError));
            Assert.That(factory.LastExecution.HasOwner, Is.False);
            Assert.That(component.HasActiveAbility, Is.False);
        }

        [Test]
        public void OnTick_EndThenThrowDoesNotEndLaterExecution()
        {
            AbilitySystemComponent component = CreateComponent();
            var firstFactory = new RecordingFactory(
                tickMode: TickMode.CompleteThenThrow);
            AbilitySpecHandle firstGrant = component.GrantAbility(
                CreateDefinition(firstFactory));
            component.TryExecuteAbility(firstGrant);

            component.Tick(0.1f);
            AbilitySpecHandle secondGrant = component.GrantAbility(
                CreateDefinition(
                    TestAbilityExecutionFactory.Instance,
                    499));
            ExecuteAbilityError second = component.TryExecuteAbility(secondGrant, out AbilityExecutionId secondId);

            Assert.That(firstFactory.LastExecution.EndReason,
                Is.EqualTo(AbilityEndReason.Completed));
            Assert.That((second==ExecuteAbilityError.None), Is.True);
            Assert.That(component.TryGetCurrentAbilityExecution(
                out AbilityExecutionSnapshot current), Is.True);
            Assert.That(current.ExecutionId, Is.EqualTo(secondId));
        }

        [Test]
        public void EndAbility_OnEndRunsWhileEndingAndOwnerIsAttached()
        {
            AbilitySystemComponent component = CreateComponent();
            var factory = new RecordingFactory();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(factory));
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);
            bool currentWasVisible = false;
            factory.LastExecution.OnEndCallback = current =>
            {
                component.TryGetCurrentAbilityExecution(
                    out AbilityExecutionSnapshot query);
                currentWasVisible =
                    query.IsValid &&
                    query.ExecutionId == current.Id;
            };

            AbilityExecutionSnapshot result = component.EndAbility(
executionId,
                AbilityEndReason.Interrupted);

            Assert.That(result.IsValid, Is.True);
            Assert.That(factory.LastExecution.EndCount, Is.EqualTo(1));
            Assert.That(factory.LastExecution.StateObservedInOnEnd,
                Is.EqualTo(AbilityExecutionState.Ending));
            Assert.That(factory.LastExecution.HadOwnerInOnEnd, Is.True);
            Assert.That(factory.LastExecution.LastEndReason,
                Is.EqualTo(AbilityEndReason.Interrupted));
            Assert.That(currentWasVisible, Is.True);
            Assert.That(factory.LastExecution.HasOwner, Is.False);
        }

        [Test]
        public void OnEnd_ExceptionStillCompletesAndDetachesExecution()
        {
            AbilitySystemComponent component = CreateComponent();
            var factory = new RecordingFactory(throwOnEnd: true);
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(factory));
            ExecuteAbilityError execution = component.TryExecuteAbility(grant, out AbilityExecutionId executionId);

            AbilityExecutionSnapshot result = component.EndAbility(
executionId,
                AbilityEndReason.Completed);

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.State,
                Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(result.EndReason, Is.EqualTo(AbilityEndReason.Completed));
            Assert.That(factory.LastExecution.EndCount, Is.EqualTo(1));
            Assert.That(factory.LastExecution.HasOwner, Is.False);
            Assert.That(component.HasActiveAbility, Is.False);
        }

        [TestCase(false, AbilityEndReason.AbilityRemoved)]
        [TestCase(true, AbilityEndReason.OwnerShutdown)]
        public void RemoveAndShutdown_ForwardExpectedReasonToOnEnd(
            bool shutdown,
            AbilityEndReason expectedReason)
        {
            AbilitySystemComponent component = CreateComponent();
            var factory = new RecordingFactory();
            AbilitySpecHandle grant = component.GrantAbility(CreateDefinition(factory));
            component.TryExecuteAbility(grant);

            if (shutdown)
            {
                component.Shutdown();
            }
            else
            {
                component.RemoveAbility(grant);
            }

            Assert.That(factory.LastExecution.EndCount, Is.EqualTo(1));
            Assert.That(factory.LastExecution.LastEndReason,
                Is.EqualTo(expectedReason));
            Assert.That(factory.LastExecution.State,
                Is.EqualTo(AbilityExecutionState.Ended));
            Assert.That(factory.LastExecution.HasOwner, Is.False);
        }

        [Test]
        public void EndedExecution_CannotEndNewExecution()
        {
            AbilitySystemComponent component = CreateComponent();
            var firstFactory = new RecordingFactory();
            AbilitySpecHandle firstGrant = component.GrantAbility(
                CreateDefinition(firstFactory));
            ExecuteAbilityError first = component.TryExecuteAbility(firstGrant, out AbilityExecutionId firstId);
            component.EndAbility(firstId, AbilityEndReason.Completed);
            AbilitySpecHandle secondGrant = component.GrantAbility(
                CreateDefinition(
                    TestAbilityExecutionFactory.Instance,
                    499));
            ExecuteAbilityError second = component.TryExecuteAbility(secondGrant, out AbilityExecutionId secondId);

            bool staleRequest = firstFactory.LastExecution.RequestEndForTest(
                AbilityEndReason.Interrupted);

            Assert.That(staleRequest, Is.False);
            Assert.That(component.TryGetCurrentAbilityExecution(
                out AbilityExecutionSnapshot current), Is.True);
            Assert.That(current.ExecutionId, Is.EqualTo(secondId));
        }

        [Test]
        public void DefaultActivateResultWasNotCreated()
        {
            ExecuteAbilityError result = default;

            Assert.That(result, Is.EqualTo(ExecuteAbilityError.None));
        }

        private static AbilityDefinition CreateDefinition(
            IAbilityExecutionFactory factory,
            long? abilityId = null)
        {
            return new TestAbilityDefinition(
                abilityId ?? TestAbilityId,
                "ExecutionTestAbility",
                5,
                factory);
        }

        private static AbilitySystemComponent CreateComponent()
        {
            GameplayTagRegistry registry = GameplayTagRegistry.Create(
                Array.Empty<IGameplayTagDefinition>());
            AbilitySystemComponent component = AbilitySystemComponent.Create(
                registry,
                Array.Empty<IAttributeDefinition>());
            Assert.That(component, Is.Not.Null);
            return component;
        }

        internal enum FactoryMode
        {
            Valid,
            ReturnFalse,
            ReturnNull,
            Throw,
            WrongExecutionId,
            WrongSpecHandle,
            WrongDefinition,
            WrongLevel,
            AlreadyRunning,
        }

        internal enum StartMode
        {
            None,
            Complete,
            Cancel,
            Throw,
            CompleteThenThrow,
        }

        private enum TickMode
        {
            None,
            Complete,
            Throw,
            CompleteThenThrow,
        }

        private sealed class RecordingFactory : IAbilityExecutionFactory
        {
            private readonly FactoryMode _mode;
            private readonly StartMode _startMode;
            private readonly TickMode _tickMode;
            private readonly bool _throwOnEnd;
            private readonly AbilitySystemComponent m_Owner;

            internal RecordingFactory(
                FactoryMode mode = FactoryMode.Valid,
                StartMode startMode = StartMode.None,
                TickMode tickMode = TickMode.None,
                bool throwOnEnd = false,
                AbilitySystemComponent owner = null)
            {
                _mode = mode;
                _startMode = startMode;
                _tickMode = tickMode;
                _throwOnEnd = throwOnEnd;
                m_Owner = owner;
            }

            internal int CallCount { get; private set; }

            internal AbilityExecutionCreationContext LastContext { get; private set; }

            internal AbilityExecutionState StateAtCreation { get; private set; }

            internal RecordingExecution LastExecution { get; private set; }

            public bool TryCreate(
                in AbilityExecutionCreationContext context,
                out AbilityExecution execution)
            {
                CallCount++;
                LastContext = context;
                if (_mode == FactoryMode.Throw)
                {
                    throw new InvalidOperationException("Factory failure.");
                }

                if (_mode == FactoryMode.ReturnFalse)
                {
                    execution = null;
                    return false;
                }

                if (_mode == FactoryMode.ReturnNull)
                {
                    execution = null;
                    return true;
                }

                AbilityExecutionCreationContext actualContext =
                    CreateActualContext(context);
                var created = new RecordingExecution(
                    actualContext,
                    _startMode,
                    _tickMode,
                    _throwOnEnd);
                StateAtCreation = created.State;
                LastExecution = created;

                if (_mode == FactoryMode.AlreadyRunning)
                {
                    Assert.That(m_Owner, Is.Not.Null);
                    Assert.That(created.AttachOwner(m_Owner), Is.True);
                    Assert.That(created.Start(), Is.True);
                }

                execution = created;
                return true;
            }

            private AbilityExecutionCreationContext CreateActualContext(
                in AbilityExecutionCreationContext context)
            {
                switch (_mode)
                {
                    case FactoryMode.WrongExecutionId:
                        return new AbilityExecutionCreationContext(
                            new AbilityExecutionId(
                                context.ExecutionId.OwnerId,
                                context.ExecutionId.LocalValue + 1),
                            context.SpecHandle,
                            context.Definition,
                            context.AbilityLevel);
                    case FactoryMode.WrongSpecHandle:
                        return new AbilityExecutionCreationContext(
                            context.ExecutionId,
                            new AbilitySpecHandle(
                                context.SpecHandle.OwnerId,
                                context.SpecHandle.LocalValue + 1),
                            context.Definition,
                            context.AbilityLevel);
                    case FactoryMode.WrongDefinition:
                        return new AbilityExecutionCreationContext(
                            context.ExecutionId,
                            context.SpecHandle,
                            new TestAbilityDefinition(
                                999,
                                "WrongDefinition",
                                1,
                                TestAbilityExecutionFactory.Instance),
                            context.AbilityLevel);
                    case FactoryMode.WrongLevel:
                        return new AbilityExecutionCreationContext(
                            context.ExecutionId,
                            context.SpecHandle,
                            context.Definition,
                            context.AbilityLevel + 1);
                    default:
                        return context;
                }
            }
        }

        private sealed class RecordingExecution : AbilityExecution
        {
            private readonly StartMode _startMode;
            private readonly TickMode _tickMode;
            private readonly bool _throwOnEnd;

            internal RecordingExecution(
                in AbilityExecutionCreationContext context,
                StartMode startMode,
                TickMode tickMode,
                bool throwOnEnd)
                : base(context)
            {
                _startMode = startMode;
                _tickMode = tickMode;
                _throwOnEnd = throwOnEnd;
                TickValues = new List<float>();
            }

            internal int StartCount { get; private set; }

            internal List<float> TickValues { get; }

            internal int EndCount { get; private set; }

            internal AbilityEndReason LastEndReason { get; private set; }

            internal AbilityExecutionState StateObservedInOnEnd { get; private set; }

            internal bool HadOwnerInOnEnd { get; private set; }

            internal Action<RecordingExecution> OnEndCallback { get; set; }

            internal bool RequestEndForTest(AbilityEndReason reason)
            {
                return TryEndAbility(reason);
            }

            protected override void OnStart()
            {
                StartCount++;
                switch (_startMode)
                {
                    case StartMode.Complete:
                        TryEndAbility(AbilityEndReason.Completed);
                        return;
                    case StartMode.Cancel:
                        TryEndAbility(AbilityEndReason.Cancelled);
                        return;
                    case StartMode.Throw:
                        throw new InvalidOperationException("Start failure.");
                    case StartMode.CompleteThenThrow:
                        TryEndAbility(AbilityEndReason.Completed);
                        throw new InvalidOperationException("Failure after completion.");
                }
            }

            protected override void OnTick(float deltaTime)
            {
                TickValues.Add(deltaTime);
                switch (_tickMode)
                {
                    case TickMode.Complete:
                        TryEndAbility(AbilityEndReason.Completed);
                        return;
                    case TickMode.Throw:
                        throw new InvalidOperationException("Tick failure.");
                    case TickMode.CompleteThenThrow:
                        TryEndAbility(AbilityEndReason.Completed);
                        throw new InvalidOperationException("Failure after completion.");
                }
            }

            protected override void OnEnd(AbilityEndReason reason)
            {
                EndCount++;
                LastEndReason = reason;
                StateObservedInOnEnd = State;
                HadOwnerInOnEnd = HasOwner;
                OnEndCallback?.Invoke(this);
                if (_throwOnEnd)
                {
                    throw new InvalidOperationException("End failure.");
                }
            }
        }
    }
}
