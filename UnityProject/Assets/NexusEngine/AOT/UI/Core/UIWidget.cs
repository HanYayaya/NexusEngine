namespace NexusEngine.UI
{
    public abstract class UIWidget : UIBase
    {
        public override bool Visible
        {
            get => IsCreated && GameObject.activeSelf;
            set
            {
                if (!IsCreated || Visible == value || (value && !IsOpen)) return;

                GameObject.SetActive(value);
                OnSetVisible(value);
            }
        }
    }
}
