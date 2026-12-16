using System;
using Cysharp.Threading.Tasks;
using NexusEngine.Pooling;

namespace NexusEngine.UI
{
    public sealed partial class UIComponent
    {
        internal async UniTask<T> CreateAsync<T>(string location, UIResources source) where T : UIBase, new()
        {
            ObjectRef<UIComponent> owner = this;
            var pool = ObjectPool.Instance;
            var value = pool.Fetch<T>();
            while (value.IsCreated && (value.Transform == null || value.Transform.parent != PoolRoot))
            {
                value.Discard();
                value = pool.Fetch<T>();
            }

            value.Bind(this);
            
            if (value.IsCreated) return value;
            
            try
            {
                var prefab = await LoadPrefabAsync(location, source);
                value.Assets.BindPrefab(prefab);
                if (owner.Value == null) throw new OperationCanceledException();
                var view = await prefab.InstantiateAsync(PoolRoot);
                if (owner.Value == null)
                {
                    UnityEngine.Object.Destroy(view);
                    throw new OperationCanceledException();
                }
                if (view == null) throw new InvalidOperationException($"UI instantiation failed: {location}");
                value.Create(view);
                return value;
            }
            catch
            {
                value.Discard();
                throw;
            }
        }
    }
}
