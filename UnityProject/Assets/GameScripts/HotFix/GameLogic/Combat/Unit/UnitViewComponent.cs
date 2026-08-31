using GameLogic.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameLogic
{
    internal sealed class UnitViewComponent : Entity, IAwake<string>, IAwake<GameObject>, IDestroy
    {
        private GameObject GameObject { get; set; }

        private Transform Transform => GameObject.transform;

        public void Awake(string location)
        {
            Unit unit = GetParent<Unit>();
            GameObject = GameModule.Resource.LoadGameObject(location, unit.Transform);
            Transform.localPosition = Vector3.zero;
            Transform.localRotation = Quaternion.identity;
        }

        public void Awake(GameObject obj)
        {
            GameObject = obj;
            
            GameObject.transform.SetParent(GetParent<Unit>().Transform, false);
            Transform.localPosition = Vector3.zero;
            Transform.localRotation = Quaternion.identity;
        }

        public void OnDestroy()
        {
            GameObject gameObject = GameObject;
            GameObject = null;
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
