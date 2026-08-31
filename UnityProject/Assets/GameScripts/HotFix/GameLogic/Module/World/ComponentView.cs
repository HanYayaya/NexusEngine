#if UNITY_EDITOR
using UnityEngine;

namespace GameLogic.World
{
    public sealed class ComponentView : MonoBehaviour
    {
        public Entity Component { get; set; }
    }
}
#endif
