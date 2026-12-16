using System;
using NexusEngine.Resource;
using NexusEngine.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NexusEngine.UI
{
    public sealed partial class UIComponent : Entity, IAwake, IUpdate, IDestroy
    {
        private GameObject m_UIRoot;
        private ResourceComponent m_Resource;
        internal Transform PoolRoot { get; private set; }

        public void Awake()
        {
            m_UIRoot = GameObject.Find("UIRoot");
            if (m_UIRoot == null)
            {
                var root = Resources.Load<GameObject>("UIRoot");
                if (root != null)
                {
                    m_UIRoot = Object.Instantiate(root);
                }
            }

            if (m_UIRoot == null)
            {
                throw new InvalidOperationException("UIRoot 不存在，请确保在启动场景中或者 Resources 中存在名为 UIRoot 的预制体.");
            }

            var binder = m_UIRoot.GetComponent<UIBinder>();
            if (binder == null)
            {
                throw new InvalidOperationException("UIRoot 缺少 UIBinder 组件。");
            }

            var layers = new Transform[(int)UILayer.Pool];
            for (int i = 0; i < layers.Length; i++)
            {
                layers[i] = binder.GetComponent<Transform>(i);
                if (layers[i] == null)
                {
                    throw new InvalidOperationException($"UIRoot 的 {(UILayer)i} 根节点未绑定有效的 Transform，Binder 索引：{i}.");
                }
            }

            var poolRoot = binder.GetComponent<Transform>((int)UILayer.Pool);
            if (poolRoot == null)
            {
                throw new InvalidOperationException($"UIRoot 的 Pool 根节点未绑定有效的 Transform, Binder 索引：{(int)UILayer.Pool}.");
            }

            Object.DontDestroyOnLoad(m_UIRoot);
            PoolRoot = poolRoot;
            m_Resource = Root.GetComponent<ResourceComponent>();
            InitializeLayers(layers);
        }

        public void OnDestroy()
        {
            CloseWindows();
            if (m_UIRoot != null) Object.Destroy(m_UIRoot);
            m_UIRoot = null;
            PoolRoot = null;
            m_Resource = null;
            m_Layers = null;
        }
    }
}
