using NexusEngine.Resource;
using UnityEngine;
using UnityEngine.UI;

namespace NexusEngine.UI
{
    public static class ImageEx
    {
        public static void SetSprite(this Image image, AssetObject asset, AssetReference reference)
        {
            image.sprite = asset.GetAsset<Sprite>();
            reference.Bind(image, nameof(Image.sprite), asset);
        }
    }
}
