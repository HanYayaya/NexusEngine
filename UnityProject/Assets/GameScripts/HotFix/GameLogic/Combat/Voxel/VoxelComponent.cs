using GameLogic.World;
using VoxelWorld.Runtime;

namespace GameLogic.Voxel
{
    public class VoxelComponent : Entity, IAwake<VoxelWorldData>
    {
        private VoxelWorld.Runtime.VoxelWorld m_VoxelWorld;
        
        public void Awake(VoxelWorldData a)
        {
            m_VoxelWorld = new VoxelWorld.Runtime.VoxelWorld(a);
        }
    }
}