using System;
using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using UnityEngine;
using UnityEngine.UI;

namespace NexusEngine.UI
{
    public abstract partial class UIBase
    {
        private readonly AssetReference m_Assets = new AssetReference();

        private async UniTask<GameObject> InstantiateViewAsync(UIObjectPool pool, string location, UIResources source)
        {
            var prefab = await pool.LoadAssetAsync<GameObject>(location, source);
            m_Assets.BindPrefab(prefab);

            var view = await prefab.InstantiateAsync(pool.PoolRoot);
            if (view == null) throw new InvalidOperationException($"UI 实例化失败：{location}");

            return view;
        }

        protected void SetSprite(Image image, string location)
        {
            SetSpriteAsync(image, location).Forget(Debug.LogException);
        }

        private async UniTask SetSpriteAsync(Image image, string location)
        {
            var instanceId = InstanceId;
            var asset = await m_Pool.LoadAssetAsync<Sprite>(location);

            if (instanceId == 0 || InstanceId != instanceId || image == null)
            {
                asset.Release();
                return;
            }

            image.SetSprite(asset, m_Assets);
        }
    }
}
