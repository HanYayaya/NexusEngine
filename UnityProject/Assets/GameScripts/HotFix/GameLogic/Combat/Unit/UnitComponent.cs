using GameLogic.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameLogic
{
    internal sealed class UnitComponent : Entity, IAwake, IDestroy
    {
        internal Transform RootTransform { get; private set; }

        public void Awake()
        {
            GameObject root = new GameObject("UnitRoot");
            RootTransform = root.transform;
            Object.DontDestroyOnLoad(root);
        }

        public void OnDestroy()
        {
            Transform rootTransform = RootTransform;
            RootTransform = null;
            DestroyObject(rootTransform.gameObject);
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
