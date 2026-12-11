using System;
using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using NexusEngine.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NexusEngine.UI
{
    public class UIComponent : Entity, IAwake<IResourceManager>, IUpdate, IDestroy
    {
        private GameObject m_UIRoot;
        private UIManager m_UIManager;

        public void Awake(IResourceManager resourceManager)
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

            var uiLoader = new UIResourceLoader(resourceManager);
            var pool = new UIObjectPool(poolRoot, uiLoader);
            m_UIManager = new UIManager(layers, pool);
        }
        
        public void Update(float elapseSeconds, float realElapseSeconds)
        {
            m_UIManager.Update(elapseSeconds, realElapseSeconds);
        }
        
        public async UniTask<T> OpenWindowAsync<T>() where T : UIWindow, new()
        {
            return await m_UIManager.OpenAsync<T>();
        }
        
        public void Hide<T>() where T : UIWindow
        {
            m_UIManager.Hide<T>();
        }
        
        public void Close<T>() where T : UIWindow
        {
            m_UIManager.Close<T>();
        }

        public void OnDestroy()
        {
            m_UIManager?.Dispose();
            m_UIManager = null;

            if (m_UIRoot != null)
            {
                Object.Destroy(m_UIRoot);
            }

            m_UIRoot = null;
        }
    }
}
