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
using UnityEngine.InputSystem;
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
        var allyTargetUnit = UnitHelper.CreateUnit(unitComponent);
        var enemyTargetUnit = UnitHelper.CreateUnit(unitComponent);
        allyTargetUnit.SetPosition(new Vector3(3f, 0f, 0f));
        enemyTargetUnit.SetPosition(new Vector3(6f, 0f, 0f));

        // GAS 基础能力测试数据：全部在 GameApp 中硬编码，后续替换为配置数据。
        const long healthAttributeId = 1001L;
        const long manaAttributeId = 1002L;
        const long allyFactionTagId = 2001L;
        const long enemyFactionTagId = 2002L;

        var attributeDefinitions = new IAttributeDefinition[]
        {
            new TestAttributeDefinition(healthAttributeId, 100f, 0f, 100f),
            new TestAttributeDefinition(manaAttributeId, 100f, 0f, 100f),
        };
        var tagRegistry = GameplayTagRegistry.Create(new IGameplayTagDefinition[]
        {
            new TestGameplayTagDefinition(allyFactionTagId, 0L),
            new TestGameplayTagDefinition(enemyFactionTagId, 0L),
        });

        // 玩家 Unit、友方目标和敌方目标都拥有基础 ASC；只有玩家 Unit 挂载操作/表现组件。
        var playerAbilitySystem = AddTestAbilitySystem(playerUnit, tagRegistry, attributeDefinitions);
        var allyAbilitySystem = AddTestAbilitySystem(allyTargetUnit, tagRegistry, attributeDefinitions);
        var enemyAbilitySystem = AddTestAbilitySystem(enemyTargetUnit, tagRegistry, attributeDefinitions);

        var fireballDamage = new GameplayEffectDefinition(
            4001L,
            "Test.Fireball.Damage",
            GameplayEffectDurationPolicy.Instant,
            modifiers: new[]
            {
                new GameplayEffectModifierDefinition(
                    healthAttributeId,
                    ModifierOperation.Add,
                    new ConstantMagnitudeDefinition(-30f)),
            });
        AbilitySystemComponent selectedTarget = null;
        var fireball = new AbilityDefinition(
            5001L,
            "Test.Fireball",
            1,
            new FireballAbilityExecutionFactory(
                () => selectedTarget,
                fireballDamage,
                1.5f));
        AbilitySpecHandle fireballHandle = playerAbilitySystem.GrantAbility(fireball);

        playerUnit.AddComponent<MoveComponent, IMovementDefinition>(new TestMovementDefinition());
        playerUnit.AddComponent<ThirdPersonCameraComponent, IThirdPersonCameraDefinition>(new TestThirdPersonCameraDefinition());
        playerUnit.AddComponent<PlayerInputComponent, Action>(() =>
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
            {
                return;
            }

            selectedTarget = SelectTestTarget(
                allyTargetUnit,
                allyAbilitySystem,
                enemyTargetUnit,
                enemyAbilitySystem);
            if (selectedTarget == null)
            {
                Log.Warning("Fireball target selection failed."); 
                return;
            }

            ExecuteAbilityError result = playerAbilitySystem.TryExecuteAbility(fireballHandle);
            Log.Info($"Fireball cast started: result={result}");
        });

        var player = GameObject.Find("Player");
        playerUnit.AddComponent<UnitViewComponent, GameObject>(player);
        
    }

    private static AbilitySystemComponent AddTestAbilitySystem(
        Unit unit,
        GameplayTagRegistry tagRegistry,
        IReadOnlyList<IAttributeDefinition> attributeDefinitions)
    {
        return unit.AddComponent<AbilitySystemComponent, GameplayTagRegistry, IReadOnlyList<IAttributeDefinition>>(
            tagRegistry,
            attributeDefinitions);
    }

    private static AbilitySystemComponent SelectTestTarget(
        Unit allyUnit,
        AbilitySystemComponent allyAbilitySystem,
        Unit enemyUnit,
        AbilitySystemComponent enemyAbilitySystem)
    {
        Camera camera = Camera.main;
        Mouse mouse = Mouse.current;
        if (camera == null || mouse == null)
        {
            return null;
        }

        Vector2 pointer = mouse.position.ReadValue();
        float allyDistance = ScreenDistance(camera, allyUnit.Position, pointer);
        float enemyDistance = ScreenDistance(camera, enemyUnit.Position, pointer);
        const float selectionRadius = 80f;
        bool allySelected = allyDistance <= selectionRadius;
        bool enemySelected = enemyDistance <= selectionRadius;
        if (!allySelected && !enemySelected)
        {
            return null;
        }

        if (allySelected && (!enemySelected || allyDistance <= enemyDistance))
        {
            return allyAbilitySystem;
        }

        return enemyAbilitySystem;
    }

    private static float ScreenDistance(
        Camera camera,
        Vector3 worldPosition,
        Vector2 screenPosition)
    {
        Vector3 projected = camera.WorldToScreenPoint(worldPosition);
        if (projected.z <= 0f)
        {
            return float.PositiveInfinity;
        }

        return Vector2.Distance(
            new Vector2(projected.x, projected.y),
            screenPosition);
    }
    
    private static void Release()
    {
        GlobalEventSystem.Shutdown();
        GameEvent.Shutdown();
        GameModule.Shutdown();
        Log.Warning("======= Release GameApp =======");
    }

    private sealed class TestAttributeDefinition : IAttributeDefinition
    {
        internal TestAttributeDefinition(long id, float defaultBaseValue, float minValue, float maxValue)
        {
            Id = id;
            DefaultBaseValue = defaultBaseValue;
            MinValue = minValue;
            MaxValue = maxValue;
        }

        public long Id { get; }

        public float DefaultBaseValue { get; }

        public float MinValue { get; }

        public float MaxValue { get; }
    }

    private sealed class TestGameplayTagDefinition : IGameplayTagDefinition
    {
        internal TestGameplayTagDefinition(long id, long parentId)
        {
            Id = id;
            ParentId = parentId;
        }

        public long Id { get; }

        public long ParentId { get; }
    }
}
