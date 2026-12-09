using UnityEngine;

namespace NexusEngine.Launch
{
    /// <summary>仅依赖主包的启动视图，可替换为项目自己的 Canvas 表现。</summary>
    public sealed class LoadingView : MonoBehaviour
    {
        private string m_Message = "正在启动";
        private float m_Progress;
        private bool m_Failed;

        public void SetProgress(string message, float progress)
        {
            m_Message = message;
            m_Progress = Mathf.Clamp01(progress);
        }

        public void ShowError(string message)
        {
            m_Failed = true;
            m_Message = "启动失败\n" + message;
        }

        private void OnGUI()
        {
            float width = Mathf.Min(640, Screen.width - 40);
            var area = new Rect((Screen.width - width) / 2, Screen.height / 2 - 70, width, 150);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 20, area.y + 20, width - 40, 110));
            GUILayout.Label(m_Message);
            if (!m_Failed)
                GUILayout.Label($"{m_Progress:P0}");
            GUILayout.EndArea();
        }
    }
}
