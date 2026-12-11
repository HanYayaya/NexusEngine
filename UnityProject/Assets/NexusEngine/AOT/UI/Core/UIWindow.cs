using UnityEngine;
using UnityEngine.UI;

namespace NexusEngine.UI
{
    public abstract class UIWindow : UIBase
    {
        private bool m_IsVisible;

        public Canvas Canvas { get; private set; }

        public CanvasGroup CanvasGroup { get; private set; }

        public GraphicRaycaster GraphicRaycaster { get; private set; }

        public int SortingOrder
        {
            get => Canvas != null ? Canvas.sortingOrder : 0;
            set
            {
                if (Canvas != null)
                {
                    Canvas.sortingOrder = value;
                }
            }
        }

        protected sealed override void BindView(GameObject gameObject)
        {
            base.BindView(gameObject);
            Canvas = gameObject.GetComponent<Canvas>();
            if (Canvas == null)
            {
                throw new MissingComponentException("UIWindow 根节点需要 Canvas 组件。");
            }

            CanvasGroup = gameObject.GetComponent<CanvasGroup>();
            if (CanvasGroup == null)
            {
                CanvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            CanvasGroup.alpha = 0f;
            CanvasGroup.interactable = false;
            CanvasGroup.blocksRaycasts = false;

            GraphicRaycaster = gameObject.GetComponent<GraphicRaycaster>();
            Canvas.overrideSorting = true;
            Canvas.enabled = true;
        }

        public override bool Visible
        {
            get => IsCreated && m_IsVisible;
            set
            {
                if (!IsCreated || m_IsVisible == value || (value && !IsOpen)) return;

                m_IsVisible = value;
                CanvasGroup.alpha = value ? 1f : 0f;
                CanvasGroup.interactable = value;
                CanvasGroup.blocksRaycasts = value;
                OnSetVisible(value);
            }
        }

        protected override void OnDestroy()
        {
            Canvas = null;
            CanvasGroup = null;
            GraphicRaycaster = null;
            m_IsVisible = false;
        }
    }
}
