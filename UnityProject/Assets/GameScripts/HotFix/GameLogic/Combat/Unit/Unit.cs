using GameLogic.Combat.Movement;
using GameLogic.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameLogic
{
    internal sealed class Unit : Entity, IAwake, IAwake<Pose>, IUpdate, IDestroy
    {
        private LocomotionController m_Locomotion;
        private MovementCommand m_MovementCommand;

        internal GameObject GameObject { get; private set; }

        internal Transform Transform => GameObject.transform;

        internal Vector3 Position => Transform.position;

        internal Quaternion Rotation => Transform.rotation;

        internal Pose Pose => new Pose(Position, Rotation);

        public void Awake()
        {
            GameObject = new GameObject($"Unit_{Id}");
            Transform.localScale = Vector3.one;
            m_Locomotion = new LocomotionController();
        }

        public void Awake(Pose pose)
        {
            Awake();
            SetPose(pose);
        }

        internal void SetParent(Transform parent)
        {
            Transform.SetParent(parent, false);
        }

        internal void SetPosition(Vector3 position)
        {
            Transform.position = position;
        }

        internal void SetRotation(Quaternion rotation)
        {
            Transform.rotation = rotation;
        }

        internal void SetPose(Pose pose)
        {
            Transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        internal void SetMoveIntent(Vector3 worldIntent)
        {
            m_Locomotion.SetMoveIntent(worldIntent);
        }

        internal Vector3 GetMoveIntent()
        {
            return m_Locomotion.MoveIntent;
        }

        internal LocomotionState GetLocomotionState()
        {
            return m_Locomotion.State;
        }

        internal bool HasPendingJump()
        {
            return m_Locomotion.HasPendingJump;
        }

        internal bool ConsumeJumpRequest()
        {
            return m_Locomotion.ConsumeJumpRequest();
        }

        internal void RequestJump()
        {
            m_Locomotion.RequestJump();
        }

        internal MovementCommand GetMovementCommand()
        {
            return m_MovementCommand;
        }

        public void Update(float elapseSeconds, float realElapseSeconds)
        {
            MoveComponent movement = GetComponent<MoveComponent>();
            if (movement == null)
            {
                return;
            }

            MovementFacts facts = movement.GetFacts();
            m_MovementCommand = m_Locomotion.Tick(in facts);
        }

        internal void AttachChild(Transform child)
        {
            child.SetParent(Transform, false);
        }

        public void OnDestroy()
        {
            GameObject gameObject = GameObject;
            GameObject = null;
            m_Locomotion = null;
            m_MovementCommand = default;
            DestroyObject(gameObject);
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
    }
}
