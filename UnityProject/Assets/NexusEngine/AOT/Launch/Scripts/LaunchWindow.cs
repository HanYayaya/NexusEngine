using NexusEngine.UI;
using NexusEngine.Pooling;
using UnityEngine;
using UnityEngine.UI;

namespace NexusEngine.Launch
{
    [PoolSetting(1, 60)]
    [Window("LaunchWindow", UILayer.Loading, Source = UIResources.Resources)]
    public sealed class LaunchWindow : UIWindow
    {
        private Text m_Status;
        private Scrollbar m_Progress;

        protected override void OnCreate()
        {
            m_Status = Transform.Find("m_scrollBarProgress/m_textUpdateDesc").GetComponent<Text>();
            m_Progress = Transform.Find("m_scrollBarProgress").GetComponent<Scrollbar>();
            SetProgress(0f);
        }

        public void SetStatus(string message)
        {
            m_Status.text = message;
        }

        public void SetProgress(float progress)
        {
            m_Progress.size = Mathf.Clamp01(progress);
        }

        protected override void OnDestroy()
        {
            m_Status = null;
            m_Progress = null;
            base.OnDestroy();
        }
    }
}
