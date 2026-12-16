using NexusEngine.Pooling;
using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using UnityEngine;
using UnityEngine.UI;

namespace NexusEngine.UI
{
    public abstract partial class UIBase
    {
        internal AssetReference Assets { get; } = new();

        protected void SetSprite(Image image, string location)
        {
            SetSpriteAsync(image, location).Forget(Log.Exception);
        }

        private async UniTask SetSpriteAsync(Image image, string location)
        {
            ObjectRef<UIBase> owner = this;
            var asset = await UI.LoadAssetAsync<Sprite>(location);

            if (owner.Value == null || image == null)
            {
                asset.Release();
                return;
            }

            image.SetSprite(asset, Assets);
        }
    }
}
