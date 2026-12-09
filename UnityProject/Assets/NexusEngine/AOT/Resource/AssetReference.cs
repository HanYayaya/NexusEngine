using System;
using System.Collections.Generic;
using UnityEngine;

namespace NexusEngine.Resource
{
    [DisallowMultipleComponent]
    public sealed class AssetReference : MonoBehaviour
    {
        private readonly List<IDisposable> m_References = new List<IDisposable>();

        /// <summary>
        /// 接管资源引用，在所属实例销毁时释放。
        /// </summary>
        public void Ref(IDisposable reference)
        {
            m_References.Add(reference);
        }

        private void OnDestroy()
        {
            foreach (var reference in m_References)
            {
                reference.Dispose();
            }

            m_References.Clear();
        }
    }
}
