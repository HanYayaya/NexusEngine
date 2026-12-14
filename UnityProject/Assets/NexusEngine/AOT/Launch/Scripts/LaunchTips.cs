using NexusEngine.UI;
using NexusEngine.ObjectPool;
using System;
using UnityEngine.UI;

namespace NexusEngine.Launch
{
    [PoolSettings(Capacity = 1)]
    [Window("LaunchTips", UILayer.Loading, Source = UIResources.Resources)]
    public sealed class LaunchTips : UIWindow
    {
        private Text m_Message;
        private Button m_Confirm;
        private Text m_ConfirmText;
        private Button m_Cancel;
        private Text m_CancelText;
        private Action m_OnConfirm;
        private Action m_OnCancel;

        protected override void OnCreate()
        {
            m_Message = Transform.Find("BgImage/m_textDesc").GetComponent<Text>();
            m_Confirm = Transform.Find("BgImage/ButtonGroup/m_btnConfirm").GetComponent<Button>();
            m_ConfirmText = m_Confirm.transform.Find("m_textConfirm").GetComponent<Text>();
            m_Cancel = Transform.Find("BgImage/ButtonGroup/m_btnCancel").GetComponent<Button>();
            m_CancelText = m_Cancel.transform.Find("m_textCancel").GetComponent<Text>();
            Transform.Find("BgImage/ButtonGroup/m_btnUpdate").gameObject.SetActive(false);

            // 当前预制体只有 Canvas，按钮需要本 Canvas 上的 GraphicRaycaster。
            if (GraphicRaycaster == null)
            {
                GameObject.AddComponent<GraphicRaycaster>();
            }

            m_Confirm.onClick.AddListener(OnConfirmClick);
            m_Cancel.onClick.AddListener(OnCancelClick);
        }

        public void Show(string message, string confirmText, Action onConfirm, string cancelText, Action onCancel)
        {
            m_Message.text = message;
            m_ConfirmText.text = confirmText;
            m_CancelText.text = cancelText;
            m_OnConfirm = onConfirm;
            m_OnCancel = onCancel;
            m_Confirm.gameObject.SetActive(onConfirm != null);
            m_Cancel.gameObject.SetActive(onCancel != null);
        }

        private void OnConfirmClick()
        {
            var callback = m_OnConfirm;
            m_OnConfirm = null;
            m_OnCancel = null;
            callback?.Invoke();
        }

        private void OnCancelClick()
        {
            var callback = m_OnCancel;
            m_OnConfirm = null;
            m_OnCancel = null;
            callback?.Invoke();
        }

        protected override void OnClose()
        {
            m_OnConfirm = null;
            m_OnCancel = null;
        }

        protected override void OnDestroy()
        {
            m_Confirm.onClick.RemoveListener(OnConfirmClick);
            m_Cancel.onClick.RemoveListener(OnCancelClick);
            m_OnConfirm = null;
            m_OnCancel = null;
            m_Message = null;
            m_Confirm = null;
            m_ConfirmText = null;
            m_Cancel = null;
            m_CancelText = null;
            base.OnDestroy();
        }
    }
}
