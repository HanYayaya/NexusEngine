using System;
using System.Collections.Generic;
using TEngine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameLogic.Combat.Input
{
    internal sealed class InputModule : Module, IInputModule, IUpdateModule
    {
        private const int ButtonActionCount = (int)GameplayButtonAction.Count;

        private readonly List<GameplayButtonEvent> _buttonEvents = new List<GameplayButtonEvent>(16);
        private readonly bool[] _physicalHeld = new bool[ButtonActionCount];
        private readonly bool[] _sessionOpen = new bool[ButtonActionCount];
        private readonly bool[] _sessionDelivered = new bool[ButtonActionCount];
        private readonly bool[] _suppressedUntilRelease = new bool[ButtonActionCount];
        private readonly bool[] _releasedDuringSuspension = new bool[ButtonActionCount];

        private GameplayInputActions _actions;
        private InputAction[] _hotbarActions;
        private IGameplayInputSink _sink;
        private Vector2 _moveValue;
        private Vector2 _lookDelta;
        private float _scrollDelta;
        private bool _cameraViewPhysicalHeld;
        private bool _cameraActorPhysicalHeld;
        private bool _cameraViewHeld;
        private bool _cameraActorHeld;
        private bool _cameraViewSuppressedUntilRelease;
        private bool _cameraActorSuppressedUntilRelease;
        private bool _isGameplaySuspended;
        private bool _ignoreActionCallbacks;
        private bool _hasApplicationFocus = true;

        public override int Priority => 100;

        public override void OnInit()
        {
            _actions = new GameplayInputActions();
            _hotbarActions = GetHotbarActions();
            RegisterCallbacks();
            Application.focusChanged += OnApplicationFocusChanged;
            InputSystem.onDeviceChange += OnInputDeviceChanged;
            _actions.Gameplay.Enable();
            _hasApplicationFocus = Application.isFocused;
        }

        public void BindGameplaySink(IGameplayInputSink sink)
        {
            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            if (_sink != null)
            {
                throw new InvalidOperationException("InputModule already has a gameplay input sink.");
            }

            _buttonEvents.Clear();
            ResetUndeliveredSessions();
            SuppressCurrentlyHeldButtons();

            _sink = sink;
        }

        public void UnbindGameplaySink(IGameplayInputSink sink)
        {
            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            if (!ReferenceEquals(_sink, sink))
            {
                throw new InvalidOperationException("The gameplay input sink is not bound to InputModule.");
            }

            ReleaseSink();
        }

        public void SuspendGameplayInput()
        {
            if (_isGameplaySuspended)
            {
                return;
            }

            _isGameplaySuspended = true;
            DeferPendingDeliveredReleases();
            _buttonEvents.Clear();
            ResetUndeliveredSessions();
            SuppressUndeliveredHeldButtons();

            bool hadCameraDrag = CancelCameraInput();
            if (hadCameraDrag && _sink != null)
            {
                var snapshot = new GameplayInputSnapshot(
                    Vector2.zero,
                    Vector2.zero,
                    0f,
                    false,
                    false,
                    _buttonEvents);
                _sink.Consume(in snapshot);
            }
        }

        public void ResumeGameplayInput()
        {
            if (!_isGameplaySuspended)
            {
                return;
            }

            _isGameplaySuspended = false;
            for (int i = (int)GameplayButtonAction.Hotbar01;
                 i <= (int)GameplayButtonAction.Hotbar16;
                 i++)
            {
                if (!_releasedDuringSuspension[i])
                {
                    continue;
                }

                _releasedDuringSuspension[i] = false;
                if (_sink != null)
                {
                    _buttonEvents.Add(new GameplayButtonEvent(
                        (GameplayButtonAction)i,
                        GameplayButtonPhase.Released));
                }
                else
                {
                    _sessionDelivered[i] = false;
                }
            }
        }

        public void Update(float elapseSeconds, float realElapseSeconds)
        {
            if (_isGameplaySuspended || _sink == null)
            {
                ClearFrameInput();
                return;
            }

            try
            {
                ApplyPendingEventState();
                var snapshot = new GameplayInputSnapshot(
                    _moveValue,
                    _lookDelta,
                    _scrollDelta,
                    _cameraViewHeld,
                    _cameraActorHeld,
                    _buttonEvents);
                _sink.Consume(in snapshot);
            }
            finally
            {
                ClearFrameInput();
            }
        }

        public override void Shutdown()
        {
            try
            {
                if (_sink != null)
                {
                    ReleaseSink();
                }
            }
            finally
            {
                _isGameplaySuspended = false;
                CleanupActions();
                ClearAllState();
            }
        }

        private void RegisterCallbacks()
        {
            _actions.Gameplay.Move.performed += OnMovePerformed;
            _actions.Gameplay.Move.canceled += OnMoveCanceled;
            _actions.Gameplay.Jump.performed += OnButtonPerformed;
            _actions.Gameplay.Jump.canceled += OnButtonCanceled;
            _actions.Gameplay.Look.performed += OnLookPerformed;
            _actions.Gameplay.CameraZoom.performed += OnZoomPerformed;
            _actions.Gameplay.CameraView.performed +=
                OnCameraButtonPerformed;
            _actions.Gameplay.CameraView.canceled +=
                OnCameraButtonCanceled;
            _actions.Gameplay.CameraActor.performed +=
                OnCameraButtonPerformed;
            _actions.Gameplay.CameraActor.canceled +=
                OnCameraButtonCanceled;

            RegisterHotbarCallbacks(subscribe: true);
        }

        private void UnregisterCallbacks()
        {
            if (_actions == null)
            {
                return;
            }

            _actions.Gameplay.Move.performed -= OnMovePerformed;
            _actions.Gameplay.Move.canceled -= OnMoveCanceled;
            _actions.Gameplay.Jump.performed -= OnButtonPerformed;
            _actions.Gameplay.Jump.canceled -= OnButtonCanceled;
            _actions.Gameplay.Look.performed -= OnLookPerformed;
            _actions.Gameplay.CameraZoom.performed -= OnZoomPerformed;
            _actions.Gameplay.CameraView.performed -=
                OnCameraButtonPerformed;
            _actions.Gameplay.CameraView.canceled -=
                OnCameraButtonCanceled;
            _actions.Gameplay.CameraActor.performed -=
                OnCameraButtonPerformed;
            _actions.Gameplay.CameraActor.canceled -=
                OnCameraButtonCanceled;
            RegisterHotbarCallbacks(subscribe: false);
        }

        private void RegisterHotbarCallbacks(bool subscribe)
        {
            for (int i = 0; i < _hotbarActions.Length; i++)
            {
                if (subscribe)
                {
                    _hotbarActions[i].performed += OnButtonPerformed;
                    _hotbarActions[i].canceled += OnButtonCanceled;
                }
                else
                {
                    _hotbarActions[i].performed -= OnButtonPerformed;
                    _hotbarActions[i].canceled -= OnButtonCanceled;
                }
            }
        }

        private InputAction[] GetHotbarActions()
        {
            return new[]
            {
                _actions.Gameplay.Hotbar01,
                _actions.Gameplay.Hotbar02,
                _actions.Gameplay.Hotbar03,
                _actions.Gameplay.Hotbar04,
                _actions.Gameplay.Hotbar05,
                _actions.Gameplay.Hotbar06,
                _actions.Gameplay.Hotbar07,
                _actions.Gameplay.Hotbar08,
                _actions.Gameplay.Hotbar09,
                _actions.Gameplay.Hotbar10,
                _actions.Gameplay.Hotbar11,
                _actions.Gameplay.Hotbar12,
                _actions.Gameplay.Hotbar13,
                _actions.Gameplay.Hotbar14,
                _actions.Gameplay.Hotbar15,
                _actions.Gameplay.Hotbar16,
            };
        }

        private void CleanupActions()
        {
            Application.focusChanged -= OnApplicationFocusChanged;
            InputSystem.onDeviceChange -= OnInputDeviceChanged;

            if (_actions == null)
            {
                return;
            }

            _ignoreActionCallbacks = true;
            try
            {
                if (_actions.Gameplay.enabled)
                {
                    _actions.Gameplay.Disable();
                }

                UnregisterCallbacks();
                _actions.Dispose();
                _actions = null;
                _hotbarActions = null;
            }
            finally
            {
                _ignoreActionCallbacks = false;
            }
        }

        private void OnMovePerformed(InputAction.CallbackContext context)
        {
            if (_ignoreActionCallbacks)
            {
                return;
            }

            _moveValue = context.ReadValue<Vector2>();
        }

        private void OnMoveCanceled(InputAction.CallbackContext context)
        {
            if (!_ignoreActionCallbacks)
            {
                _moveValue = Vector2.zero;
            }
        }

        private void OnLookPerformed(InputAction.CallbackContext context)
        {
            if (_ignoreActionCallbacks ||
                _isGameplaySuspended ||
                _sink == null)
            {
                return;
            }

            _lookDelta += context.ReadValue<Vector2>();
        }

        private void OnZoomPerformed(InputAction.CallbackContext context)
        {
            if (_ignoreActionCallbacks ||
                _isGameplaySuspended ||
                _sink == null)
            {
                return;
            }

            _scrollDelta += context.ReadValue<float>();
        }

        private void OnCameraButtonPerformed(
            InputAction.CallbackContext context)
        {
            if (_ignoreActionCallbacks)
            {
                return;
            }

            if (ReferenceEquals(
                    context.action,
                    _actions.Gameplay.CameraView))
            {
                if (_cameraViewPhysicalHeld)
                {
                    return;
                }

                _cameraViewPhysicalHeld = true;
                if (_isGameplaySuspended ||
                    _sink == null ||
                    _cameraViewSuppressedUntilRelease)
                {
                    _cameraViewSuppressedUntilRelease = true;
                    return;
                }

                _cameraViewHeld = true;
                return;
            }

            if (_cameraActorPhysicalHeld)
            {
                return;
            }

            _cameraActorPhysicalHeld = true;
            if (_isGameplaySuspended ||
                _sink == null ||
                _cameraActorSuppressedUntilRelease)
            {
                _cameraActorSuppressedUntilRelease = true;
                return;
            }

            _cameraActorHeld = true;
        }

        private void OnCameraButtonCanceled(
            InputAction.CallbackContext context)
        {
            if (_ignoreActionCallbacks)
            {
                return;
            }

            if (ReferenceEquals(
                    context.action,
                    _actions.Gameplay.CameraView))
            {
                _cameraViewPhysicalHeld = false;
                _cameraViewHeld = false;
                if (_hasApplicationFocus)
                {
                    _cameraViewSuppressedUntilRelease = false;
                }

                return;
            }

            _cameraActorPhysicalHeld = false;
            _cameraActorHeld = false;
            if (_hasApplicationFocus)
            {
                _cameraActorSuppressedUntilRelease = false;
            }
        }

        private void OnButtonPerformed(InputAction.CallbackContext context)
        {
            if (_ignoreActionCallbacks)
            {
                return;
            }

            GameplayButtonAction action = ResolveButtonAction(context.action);
            int index = (int)action;
            if (_physicalHeld[index])
            {
                return;
            }

            _physicalHeld[index] = true;
            if (_isGameplaySuspended ||
                _sink == null ||
                _suppressedUntilRelease[index])
            {
                _suppressedUntilRelease[index] = true;
                return;
            }

            _buttonEvents.Add(new GameplayButtonEvent(
                action,
                GameplayButtonPhase.Pressed));
            if (IsHotbar(action))
            {
                _sessionOpen[index] = true;
            }
        }

        private void OnButtonCanceled(InputAction.CallbackContext context)
        {
            if (_ignoreActionCallbacks)
            {
                return;
            }

            GameplayButtonAction action = ResolveButtonAction(context.action);
            int index = (int)action;
            _physicalHeld[index] = false;
            if (_hasApplicationFocus)
            {
                _suppressedUntilRelease[index] = false;
            }

            if (!IsHotbar(action) || !_sessionOpen[index])
            {
                return;
            }

            _sessionOpen[index] = false;
            if (_isGameplaySuspended)
            {
                if (_sessionDelivered[index])
                {
                    _releasedDuringSuspension[index] = true;
                }

                return;
            }

            _buttonEvents.Add(new GameplayButtonEvent(
                action,
                GameplayButtonPhase.Released));
        }

        private void OnApplicationFocusChanged(bool hasFocus)
        {
            _hasApplicationFocus = hasFocus;
            if (!hasFocus)
            {
                CancelCurrentInputSessions();
            }
        }

        private void OnInputDeviceChanged(
            InputDevice device,
            InputDeviceChange change)
        {
            if (!(device is Keyboard) && !(device is Mouse))
            {
                return;
            }

            if (change == InputDeviceChange.Disconnected ||
                change == InputDeviceChange.Removed)
            {
                CancelCurrentInputSessions();
            }
        }

        private void ReleaseSink()
        {
            _sink = null;
            CancelCurrentInputSessions();
            _isGameplaySuspended = false;
        }

        private void CancelCurrentInputSessions()
        {
            _buttonEvents.Clear();
            for (int i = (int)GameplayButtonAction.Hotbar01;
                 i <= (int)GameplayButtonAction.Hotbar16;
                 i++)
            {
                if (_sessionDelivered[i])
                {
                    _buttonEvents.Add(new GameplayButtonEvent(
                        (GameplayButtonAction)i,
                        GameplayButtonPhase.Canceled));
                }

                _sessionOpen[i] = false;
                _sessionDelivered[i] = false;
                _releasedDuringSuspension[i] = false;
            }

            CancelCameraInput();

            try
            {
                if (_sink != null)
                {
                    var snapshot = new GameplayInputSnapshot(
                        Vector2.zero,
                        Vector2.zero,
                        0f,
                        false,
                        false,
                        _buttonEvents);
                    _sink.Consume(in snapshot);
                }
            }
            finally
            {
                _buttonEvents.Clear();
                for (int i = (int)GameplayButtonAction.Jump;
                     i < ButtonActionCount;
                     i++)
                {
                    if (_physicalHeld[i])
                    {
                        _suppressedUntilRelease[i] = true;
                    }

                    _physicalHeld[i] = false;
                }

                _moveValue = Vector2.zero;
                _cameraViewPhysicalHeld = false;
                _cameraActorPhysicalHeld = false;
            }
        }

        private void ApplyPendingEventState()
        {
            for (int i = 0; i < _buttonEvents.Count; i++)
            {
                GameplayButtonEvent buttonEvent = _buttonEvents[i];
                if (!IsHotbar(buttonEvent.Action))
                {
                    continue;
                }

                int index = (int)buttonEvent.Action;
                _sessionDelivered[index] =
                    buttonEvent.Phase == GameplayButtonPhase.Pressed;
            }
        }

        private void ResetUndeliveredSessions()
        {
            for (int i = (int)GameplayButtonAction.Hotbar01;
                 i <= (int)GameplayButtonAction.Hotbar16;
                 i++)
            {
                if (!_sessionDelivered[i])
                {
                    _sessionOpen[i] = false;
                }
            }
        }

        private void DeferPendingDeliveredReleases()
        {
            for (int i = 0; i < _buttonEvents.Count; i++)
            {
                GameplayButtonEvent buttonEvent = _buttonEvents[i];
                if (buttonEvent.Phase != GameplayButtonPhase.Released ||
                    !IsHotbar(buttonEvent.Action))
                {
                    continue;
                }

                int index = (int)buttonEvent.Action;
                if (_sessionDelivered[index])
                {
                    _releasedDuringSuspension[index] = true;
                }
            }
        }

        private void SuppressCurrentlyHeldButtons()
        {
            for (int i = (int)GameplayButtonAction.Jump;
                 i < ButtonActionCount;
                 i++)
            {
                if (_physicalHeld[i])
                {
                    _suppressedUntilRelease[i] = true;
                }
            }

            if (_cameraViewPhysicalHeld)
            {
                _cameraViewSuppressedUntilRelease = true;
            }

            if (_cameraActorPhysicalHeld)
            {
                _cameraActorSuppressedUntilRelease = true;
            }
        }

        private void SuppressUndeliveredHeldButtons()
        {
            for (int i = (int)GameplayButtonAction.Jump;
                 i < ButtonActionCount;
                 i++)
            {
                if (_physicalHeld[i] && !_sessionDelivered[i])
                {
                    _suppressedUntilRelease[i] = true;
                }
            }
        }

        private void ClearAllState()
        {
            ClearFrameInput();
            Array.Clear(_physicalHeld, 0, _physicalHeld.Length);
            Array.Clear(_sessionOpen, 0, _sessionOpen.Length);
            Array.Clear(_sessionDelivered, 0, _sessionDelivered.Length);
            Array.Clear(
                _suppressedUntilRelease,
                0,
                _suppressedUntilRelease.Length);
            Array.Clear(
                _releasedDuringSuspension,
                0,
                _releasedDuringSuspension.Length);
            _moveValue = Vector2.zero;
            _cameraViewPhysicalHeld = false;
            _cameraActorPhysicalHeld = false;
            _cameraViewHeld = false;
            _cameraActorHeld = false;
            _cameraViewSuppressedUntilRelease = false;
            _cameraActorSuppressedUntilRelease = false;
            _sink = null;
        }

        private bool CancelCameraInput()
        {
            bool hadCameraDrag = _cameraViewHeld || _cameraActorHeld;
            _cameraViewHeld = false;
            _cameraActorHeld = false;
            _lookDelta = Vector2.zero;
            _scrollDelta = 0f;

            if (_cameraViewPhysicalHeld)
            {
                _cameraViewSuppressedUntilRelease = true;
            }

            if (_cameraActorPhysicalHeld)
            {
                _cameraActorSuppressedUntilRelease = true;
            }

            return hadCameraDrag;
        }

        private void ClearFrameInput()
        {
            _buttonEvents.Clear();
            _lookDelta = Vector2.zero;
            _scrollDelta = 0f;
        }

        private static GameplayButtonAction ResolveButtonAction(
            InputAction action)
        {
            switch (action.name)
            {
                case "Jump": return GameplayButtonAction.Jump;
                case "Hotbar01": return GameplayButtonAction.Hotbar01;
                case "Hotbar02": return GameplayButtonAction.Hotbar02;
                case "Hotbar03": return GameplayButtonAction.Hotbar03;
                case "Hotbar04": return GameplayButtonAction.Hotbar04;
                case "Hotbar05": return GameplayButtonAction.Hotbar05;
                case "Hotbar06": return GameplayButtonAction.Hotbar06;
                case "Hotbar07": return GameplayButtonAction.Hotbar07;
                case "Hotbar08": return GameplayButtonAction.Hotbar08;
                case "Hotbar09": return GameplayButtonAction.Hotbar09;
                case "Hotbar10": return GameplayButtonAction.Hotbar10;
                case "Hotbar11": return GameplayButtonAction.Hotbar11;
                case "Hotbar12": return GameplayButtonAction.Hotbar12;
                case "Hotbar13": return GameplayButtonAction.Hotbar13;
                case "Hotbar14": return GameplayButtonAction.Hotbar14;
                case "Hotbar15": return GameplayButtonAction.Hotbar15;
                case "Hotbar16": return GameplayButtonAction.Hotbar16;
                default:
                    throw new InvalidOperationException(
                        $"Unknown Gameplay button action '{action.name}'.");
            }
        }

        private static bool IsHotbar(GameplayButtonAction action)
        {
            return action >= GameplayButtonAction.Hotbar01 &&
                   action <= GameplayButtonAction.Hotbar16;
        }
    }
}
