using GameLogic;
using UnityEngine;

namespace GameLogic.CameraSystem
{
    internal interface ICameraModule
    {
        Quaternion HorizontalRotation { get; }

        void BindThirdPerson(
            Transform target,
            IThirdPersonCameraDefinition definition);

        void UnbindThirdPerson(Transform target);

        void Rotate(Vector2 lookDelta);

        void Zoom(float scrollDelta);
    }
}
