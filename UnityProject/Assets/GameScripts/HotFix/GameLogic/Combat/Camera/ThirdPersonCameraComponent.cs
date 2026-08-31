using GameLogic.CameraSystem;
using GameLogic.Combat.Input;
using GameLogic.World;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace GameLogic
{
    internal sealed class ThirdPersonCameraComponent : Entity, IAwake<IThirdPersonCameraDefinition>, IDestroy
    {
        private const float MinimumLookDeltaSqrMagnitude = 0.000001f;

        private ICameraModule m_CameraModule;
        private Unit m_Unit;
        private Transform m_CameraTarget;
        private Vector2 m_SavedCursorPosition;
        private bool m_HasSavedCursorPosition;
        private bool m_IsDragging;

        internal Transform CameraTarget => m_CameraTarget;

        internal bool IsDragging => m_IsDragging;

        internal Quaternion HorizontalRotation => m_CameraModule.HorizontalRotation;

        public void Awake(IThirdPersonCameraDefinition definition)
        {
            m_Unit = GetParent<GameLogic.Unit>();

            var targetObject = new GameObject("CameraTarget");
            m_CameraTarget = targetObject.transform;
            m_Unit.AttachChild(m_CameraTarget);
            m_CameraTarget.localPosition = definition.CameraTargetOffset;
            m_CameraTarget.localRotation = Quaternion.identity;

            m_CameraModule = GameModule.Camera;
            m_CameraModule.BindThirdPerson(m_CameraTarget, definition);
        }

        internal void Consume(in GameplayInputSnapshot snapshot)
        {
            bool isDragging = snapshot.CameraViewHeld || snapshot.CameraActorHeld;
            if (isDragging && !m_IsDragging)
            {
                BeginDrag();
            }

            if (isDragging && snapshot.LookDelta.sqrMagnitude > MinimumLookDeltaSqrMagnitude)
            {
                m_CameraModule.Rotate(snapshot.LookDelta);
                if (snapshot.CameraActorHeld)
                {
                    m_Unit.SetRotation(m_CameraModule.HorizontalRotation);
                }
            }

            if (!Mathf.Approximately(snapshot.ScrollDelta, 0f))
            {
                m_CameraModule.Zoom(snapshot.ScrollDelta);
            }

            if (!isDragging && m_IsDragging)
            {
                EndDrag();
            }
        }

        public void OnDestroy()
        {
            EndDrag();

            Transform cameraTarget = m_CameraTarget;
            m_CameraTarget = null;
            m_CameraModule.UnbindThirdPerson(cameraTarget);
            m_CameraModule = null;
            m_Unit = null;

            if (cameraTarget != null)
            {
                DestroyObject(cameraTarget.gameObject);
            }
        }

        private void BeginDrag()
        {
            Mouse mouse = Mouse.current;
            m_HasSavedCursorPosition = mouse != null;
            if (m_HasSavedCursorPosition)
            {
                m_SavedCursorPosition = mouse.position.ReadValue();
            }

            m_IsDragging = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void EndDrag()
        {
            if (!m_IsDragging)
            {
                return;
            }

            m_IsDragging = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Mouse mouse = Mouse.current;
            if (m_HasSavedCursorPosition && mouse != null)
            {
                mouse.WarpCursorPosition(m_SavedCursorPosition);
            }

            m_HasSavedCursorPosition = false;
        }

        private static void DestroyObject(GameObject target)
        {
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
