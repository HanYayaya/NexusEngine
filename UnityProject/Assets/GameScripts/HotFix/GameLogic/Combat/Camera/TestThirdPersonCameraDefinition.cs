
using UnityEngine;

namespace GameLogic
{
    public sealed class TestThirdPersonCameraDefinition : IThirdPersonCameraDefinition
    {
        public Vector3 CameraTargetOffset => new Vector3(0f, 1.5f, 0f);

        public float HorizontalSensitivity => 0.2f;

        public float VerticalSensitivity => 0.002f;

        public float InitialDistance => 6f;

        public float MinimumDistance => 2f;

        public float MaximumDistance => 12f;

        public float ZoomStep => 1f;

        public float InitialVerticalAxis => 0.5f;

        public float FollowDamping => 0.15f;
    }
}