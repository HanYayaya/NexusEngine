using System;
using System.Collections.Generic;
using System.Reflection;
using GameLogic;
using GameLogic.Combat.GAS;
using GameLogic.Combat.Hotbar;
using GameLogic.Combat.Movement;
using GameLogic.Voxel;
using GameLogic.World;
#if ENABLE_OBFUZ
using Obfuz;
#endif
using TEngine;
using UnityEngine;
using VoxelWorld.Runtime;
using Object = UnityEngine.Object;

#pragma warning disable CS0436


/// <summary>
/// 游戏App。
/// </summary>
#if ENABLE_OBFUZ
[ObfuzIgnore(ObfuzScope.TypeName | ObfuzScope.MethodName)]
#endif
public partial class GameApp
{
    private static List<Assembly> _hotfixAssembly;

    /// <summary>
    /// 热更域App主入口。
    /// </summary>
    /// <param name="objects"></param>
    public static void Entrance(object[] objects)
    {
        GameEventHelper.Init();
        _hotfixAssembly = (List<Assembly>)objects[0];
        GlobalEventSystem.Initialize(_hotfixAssembly);
        Log.Warning("======= 看到此条日志代表你成功运行了热更新代码 =======");
        Log.Warning("======= Entrance GameApp =======");
        Utility.Unity.AddDestroyListener(Release);
        Log.Warning("======= StartGameLogic =======");
        StartGameLogic();
    }
    
    private static void StartGameLogic()
    {
        var root = GameModule.World.Root;

        var currentSceneComponent = root.AddComponent<CurrentSceneComponent>();
        var gameScene = Scene.CreateScene(currentSceneComponent, "GameScene");

        currentSceneComponent.CurrentScene = gameScene;
        
        // var voxelWorldData = Object.FindObjectOfType<VoxelWorldData>();
        // currentSceneComponent.AddComponent<VoxelComponent, VoxelWorldData>(voxelWorldData);

        GameEvent.Get<ICurrentSceneCreated>().OnCurrentSceneCreated(gameScene);

        GameModule.Hotbar.RegisterLayoutProvider(new CodeHotbarLayoutProvider(new Dictionary<HotbarSlotId, long>()));

        var unitComponent = gameScene.GetComponent<UnitComponent>();
        var playerUnit = UnitHelper.CreateUnit(unitComponent);

        // GAS 基础能力测试数据：全部在 GameApp 中硬编码，后续替换为配置数据。
        var attributes = new AttributeConfig[]
        {
            // AttributeConfig.CreateRuntime("Health", 100f, 0f, 100f),
            // AttributeConfig.CreateRuntime("Mana", 100f, 0f, 100f),
        };
        var factionTag = new GameplayTag(2000L);
        var tagConfig = GameplayTagConfig.CreateRuntime(new GameplayTagNode[]
        {
            new GameplayTagNode(factionTag, "Faction", default),
            new GameplayTagNode(new GameplayTag(2001L), "Ally", factionTag),
            new GameplayTagNode(new GameplayTag(2002L), "Enemy", factionTag),
        });
        GameplayTagRegistry.Initialize(tagConfig);

        playerUnit.AddComponent<MoveComponent, IMovementDefinition>(new TestMovementDefinition());
        playerUnit.AddComponent<ThirdPersonCameraComponent, IThirdPersonCameraDefinition>(new TestThirdPersonCameraDefinition());

        var player = GameObject.Find("Player");
        playerUnit.AddComponent<UnitViewComponent, GameObject>(player);
        
    }

    private static void Release()
    {
        GlobalEventSystem.Shutdown();
        GameEvent.Shutdown();
        GameModule.Shutdown();
        Log.Warning("======= Release GameApp =======");
    }

}
