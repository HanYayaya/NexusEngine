#if UNITY_EDITOR
using UnityEngine;

namespace NexusEngine.Core
{
    public sealed class ComponentView : MonoBehaviour
    {
        public Entity Component { get; set; }
    }
}
#endif
