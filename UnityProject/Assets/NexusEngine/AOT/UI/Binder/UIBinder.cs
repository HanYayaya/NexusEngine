using System.Collections.Generic;
using UnityEngine;

namespace NexusEngine.UI
{
    [DisallowMultipleComponent]
    public class UIBinder : MonoBehaviour
    {
        [SerializeField] private List<Component> m_Components = new List<Component>();

        public T GetComponent<T>(int index) where T : Component
        {
            if (index < 0 || index >= m_Components.Count)
            {
                Debug.LogError($"UIBinder {name} 的绑定索引越界：{index}，绑定数量：{m_Components.Count}。", this);
                return null;
            }

            var component = m_Components[index] as T;
            if (component == null)
            {
                Debug.LogError($"UIBinder {name} 的索引 {index} 未绑定有效的 {typeof(T).FullName} 组件。", this);
                return null;
            }

            return component;
        }
    }
}
