using System;
using Cinemachine;
using GameLogic;
using TEngine;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameLogic.CameraSystem
{
    internal sealed class CameraModule : Module, ICameraModule
    {
        private const string RootObjectName = "[CameraModule]";
        private const float ScrollDeltaPerStep = 120f;

        private GameObject _rootObject;
        private CinemachineFreeLook _freeLook;
        private CinemachineBrain _brain;
        private bool _ownsBrain;
        private Transform _target;
        private IThirdPersonCameraDefinition _definition;
        private float _distance;

        public override int Priority => 10;

        public Quaternion HorizontalRotation
        {
            get
            {
                EnsureTargetBound();
                return Quaternion.Euler(
                    0f,
                    _freeLook.m_XAxis.Value,
                    0f);
            }
        }

        public override void OnInit()
        {
            _rootObject = new GameObject(RootObjectName);
            if (Application.isPlaying)
            {
                Object.DontDestroyOnLoad(_rootObject);
            }

            _freeLook = _rootObject.AddComponent<CinemachineFreeLook>();
            _freeLook.enabled = false;
        }

        public void BindThirdPerson(
            Transform target,
            IThirdPersonCameraDefinition definition)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            if (_target != null)
            {
                throw new InvalidOperationException(
                    "CameraModule already has a third-person target.");
            }

            EnsureBrain();
            _target = target;
            _definition = definition;
            _distance = definition.InitialDistance;

            ConfigureFreeLook();
            _freeLook.m_Follow = target;
            _freeLook.m_LookAt = target;
            _freeLook.enabled = true;
        }

        public void UnbindThirdPerson(Transform target)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (!ReferenceEquals(_target, target))
            {
                throw new InvalidOperationException(
                    "The target is not bound to CameraModule.");
            }

            _freeLook.enabled = false;
            _freeLook.m_Follow = null;
            _freeLook.m_LookAt = null;
            _target = null;
            _definition = null;
        }

        public void Rotate(Vector2 lookDelta)
        {
            EnsureTargetBound();

            float horizontal = _freeLook.m_XAxis.Value +
                               lookDelta.x *
                               _definition.HorizontalSensitivity;
            _freeLook.m_XAxis.Value = NormalizeAngle(horizontal);
            _freeLook.m_YAxis.Value = Mathf.Clamp01(
                _freeLook.m_YAxis.Value -
                lookDelta.y * _definition.VerticalSensitivity);
        }

        public void Zoom(float scrollDelta)
        {
            EnsureTargetBound();

            float steps = scrollDelta / ScrollDeltaPerStep;
            _distance = Mathf.Clamp(
                _distance - steps * _definition.ZoomStep,
                _definition.MinimumDistance,
                _definition.MaximumDistance);
            ApplyOrbits();
        }

        public override void Shutdown()
        {
            _target = null;
            _definition = null;
            _freeLook = null;

            CinemachineBrain brain = _brain;
            _brain = null;
            bool ownsBrain = _ownsBrain;
            _ownsBrain = false;
            if (ownsBrain && brain != null)
            {
                DestroyComponent(brain);
            }

            GameObject rootObject = _rootObject;
            _rootObject = null;
            DestroyObject(rootObject);
        }

        private void EnsureBrain()
        {
            if (_brain != null)
            {
                return;
            }

            Camera mainCamera = Camera.main;
            if (mainCamera == null)
            {
                throw new InvalidOperationException(
                    "CameraModule requires a camera tagged MainCamera.");
            }

            _brain = mainCamera.GetComponent<CinemachineBrain>();
            if (_brain != null)
            {
                return;
            }

            _brain = mainCamera.gameObject.AddComponent<CinemachineBrain>();
            _ownsBrain = true;
        }

        private void ConfigureFreeLook()
        {
            _freeLook.m_BindingMode =
                CinemachineTransposer.BindingMode.WorldSpace;
            _freeLook.m_Heading.m_Definition =
                CinemachineOrbitalTransposer.Heading
                    .HeadingDefinition.WorldForward;
            _freeLook.m_RecenterToTargetHeading.m_enabled = false;
            _freeLook.m_YAxisRecentering.m_enabled = false;

            _freeLook.m_XAxis.m_InputAxisName = string.Empty;
            _freeLook.m_XAxis.m_InputAxisValue = 0f;
            _freeLook.m_XAxis.m_MaxSpeed = 0f;
            _freeLook.m_XAxis.Value = 0f;

            _freeLook.m_YAxis.m_InputAxisName = string.Empty;
            _freeLook.m_YAxis.m_InputAxisValue = 0f;
            _freeLook.m_YAxis.m_MaxSpeed = 0f;
            _freeLook.m_YAxis.Value = _definition.InitialVerticalAxis;

            ApplyOrbits();
            for (int i = 0; i < 3; i++)
            {
                CinemachineVirtualCamera rig = _freeLook.GetRig(i);
                CinemachineOrbitalTransposer transposer =
                    rig.GetCinemachineComponent<
                        CinemachineOrbitalTransposer>();
                transposer.m_XDamping = _definition.FollowDamping;
                transposer.m_YDamping = _definition.FollowDamping;
                transposer.m_ZDamping = _definition.FollowDamping;

                CinemachineComposer composer =
                    rig.GetCinemachineComponent<CinemachineComposer>();
                composer.m_HorizontalDamping = 0f;
                composer.m_VerticalDamping = 0f;
            }
        }

        private void ApplyOrbits()
        {
            _freeLook.m_Orbits[0] = new CinemachineFreeLook.Orbit(
                _distance * 0.75f,
                _distance * 0.75f);
            _freeLook.m_Orbits[1] = new CinemachineFreeLook.Orbit(
                _distance * 0.25f,
                _distance);
            _freeLook.m_Orbits[2] = new CinemachineFreeLook.Orbit(
                _distance * -0.15f,
                _distance * 0.65f);
        }

        private void EnsureTargetBound()
        {
            if (_target == null)
            {
                throw new InvalidOperationException(
                    "CameraModule has no third-person target.");
            }
        }

        private static float NormalizeAngle(float angle)
        {
            return Mathf.Repeat(angle + 180f, 360f) - 180f;
        }

        private static void DestroyObject(GameObject target)
        {
            if (target == null)
            {
                return;
            }

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                Object.DestroyImmediate(target);
                return;
            }
#endif
            Object.Destroy(target);
        }

        private static void DestroyComponent(Component target)
        {
            if (target == null)
            {
                return;
            }

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                Object.DestroyImmediate(target);
                return;
            }
#endif
            Object.Destroy(target);
        }
    }
}
