using System.Collections.Generic;

namespace NexusEngine.World
{
    public class Scene : Entity, IScene
    {
        private readonly Queue<EntityRef<Entity>> m_Updates = new Queue<EntityRef<Entity>>();

        public string Name { get; private set; }

        public static Scene CreateScene(string name)
        {
            Scene scene = CreateEntity<Scene>();
            scene.Name = name;
            return scene;
        }

        public static Scene CreateScene(Entity parent, string name)
        {
            Scene scene = CreateScene(name);
            parent?.AddChild(scene);
            return scene;
        }

        internal static Scene CreateRoot(string name)
        {
            Scene root = CreateEntity<Scene>();
            root.Name = name;
            root.IScene = root;
            return root;
        }

        internal void RegisterSystem(Entity entity)
        {
            if (entity is IUpdate)
            {
                m_Updates.Enqueue(entity);
            }
        }

        internal void Update(float elapseSeconds, float realElapseSeconds)
        {
            int count = m_Updates.Count;
            while (count-- > 0)
            {
                Entity entity = m_Updates.Dequeue();
                if (entity == null)
                {
                    continue;
                }

                if (entity.IsDisposed)
                {
                    continue;
                }

                if (entity is not IUpdate update)
                {
                    continue;
                }

                m_Updates.Enqueue(entity);
                update.Update(elapseSeconds, realElapseSeconds);
            }
        }

        public override void Dispose()
        {
            base.Dispose();
            m_Updates.Clear();
        }
    }
}
