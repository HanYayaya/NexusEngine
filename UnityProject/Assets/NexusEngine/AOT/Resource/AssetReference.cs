using System.Collections.Generic;
using UnityEngine;

namespace NexusEngine.Resource
{
    public sealed class AssetReference
    {
        private AssetObject m_Prefab;
        
        private Dictionary<(Component Target, string Property), AssetObject> m_Assets;

        public void BindPrefab(AssetObject prefab)
        {
            var previous = m_Prefab;
            m_Prefab = prefab;
            previous?.Release();
        }

        public void Bind(Component target, string property, AssetObject asset)
        {
            m_Assets ??= new Dictionary<(Component, string), AssetObject>();
            
            var key = (target, property);
            m_Assets.TryGetValue(key, out var previous);
            
            if (asset == null)
            {
                m_Assets.Remove(key);
            }
            else
            {
                m_Assets[key] = asset;
            }
            
            previous?.Release();
        }

        public void ReleaseAll()
        {
            if (m_Assets != null)
            {
                foreach (var asset in m_Assets.Values)
                {
                    asset.Release();
                }
                m_Assets.Clear();
            }

            BindPrefab(null);
        }
    }
}
