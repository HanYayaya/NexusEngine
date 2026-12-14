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
                Log.Error(this, "UIBinder {0} 的绑定索引越界：{1}，绑定数量：{2}。", name, index, m_Components.Count);
                return null;
            }

            var component = m_Components[index] as T;
            if (component == null)
            {
                Log.Error(this, "UIBinder {0} 的索引 {1} 未绑定有效的 {2} 组件。", name, index, typeof(T).FullName);
                return null;
            }

            return component;
        }
    }
}
