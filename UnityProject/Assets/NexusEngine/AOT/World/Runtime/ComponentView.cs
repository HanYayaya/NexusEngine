#if UNITY_EDITOR
using UnityEngine;

namespace NexusEngine.World
{
    public sealed class ComponentView : MonoBehaviour
    {
        public Entity Component { get; set; }
    }
}
#endif
