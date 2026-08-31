# EntityModule 最小核心设计（已被 ET Runtime 迁移设计取代）

> 文档状态：历史设计。已被 [EntityModule ET Runtime 迁移设计](EntityModuleETRuntimeMigrationDesign.md) 取代。
>
> 本文只冻结第一阶段 EntityModule 核心闭环。后续能力在本阶段完成并验证后，再分别讨论和补充。

## 1. 目标

在不迁移现有 Actor、Module 和业务代码的前提下，为 TEngine 增加一套独立的运行时所有权与生命周期框架：

```text
TEngine
  -> EntityModule
     -> World
        -> Scene
           -> Entity
              -> Component
```

预期启动方式为：

```text
GameApp.StartGameLogic
  -> CreateWorld
  -> World.AddComponent(...)
  -> World.CreateScene()
  -> Scene.AddComponent(...)
  -> Scene.AddChild(...)
```

本阶段只实现框架核心，不修改 `GameApp`，也不迁移现有业务。

## 2. 第一阶段范围

第一阶段只实现以下最小闭环：

- `EntityModule` 接入现有 `ModuleSystem`。
- `World`、`Scene`、`Entity`、`Component` 类型。
- `IAwake`、`IAwake<T>`、`IUpdate`、`IDestroy` 生命周期接口。
- 无参和单参数的 Child、Component 创建接口。
- Parent、Child、Component 所有权关系。
- 一个 World 同时最多持有一个 Scene。
- 统一 Update 注册、可复用执行快照和稳定执行顺序。
- Parent 驱动的递归逆序销毁。

本阶段不实现：

- Unity 或 YooAsset 场景加载、卸载及切换流程。
- `GameApp`、`GameModule` 或现有业务接入。
- Actor、ActorComponent 或现有 Module 迁移。
- `CurrentScene`、`CurrentSceneComponent` 或 `RootScene`。
- EntityId、对象池、Update 优先级、FixedUpdate、LateUpdate。
- 启用/禁用、暂停、自动容错或递归 Update 保护。
- 多参数 `IAwake<T1, T2>` 等扩展。
- 组件依赖图、批量查询或其他查询扩展。

## 3. 类型与命名

私有字段统一使用 `m_` 加大驼峰命名，例如：

```csharp
private World m_World;
private readonly List<Entity> m_UpdateSnapshot = new List<Entity>();
```

不使用 `_world` 或 `_updateSnapshot`。

核心类型直接使用领域名称：

```csharp
GameLogic.EntityModule.World
GameLogic.EntityModule.Scene
GameLogic.EntityModule.Entity
GameLogic.EntityModule.Component
GameLogic.EntityModule.EntityModule
```

即使与 Unity 的 `Scene`、`Component` 冲突，也不改成 `EntityScene` 或 `EntityComponent`。使用方通过完整命名空间或别名消除歧义：

```csharp
using LogicScene = GameLogic.EntityModule.Scene;
using LogicComponent = GameLogic.EntityModule.Component;
```

这些类型位于 `Assets/GameScripts/HotFix/GameLogic/EntityModule/`，编译到热更 `GameLogic` 程序集。类型保持公开，使其他业务代码能够继承 `Entity`、`Component` 并实现生命周期接口。

## 4. 继承与所有权

继承关系为：

```text
Entity
  <- World
  <- Scene
  <- Component
  <- 业务 Entity
```

所有权树和 Update 调度相互独立：

- Entity 树只负责 Parent、Child、Component 所有权和递归销毁。
- EntityModule 统一维护需要 Update 的对象集合。
- Update 不递归遍历 Entity 树。

Parent 内部必须区分两种挂载关系：

- Child：允许存在多个同类型对象，并保留添加顺序。
- Component：按具体类型管理，同一 Parent 默认只能拥有一个相同具体类型的 Component。

在挂载语义上，同一个对象只能是普通 Entity 或 Component，不能混用。逻辑层负责选择 `AddChild` 或 `AddComponent`，框架不额外检查调用方式，也不记录挂载类型。

## 5. Parent 约束

- `World` 没有 Parent，只能由 `EntityModule.CreateWorld()` 创建并由 EntityModule 跟踪。
- 第一版 EntityModule 同时只允许一个存活 World；旧 World 销毁后可以重新创建。
- `Scene` 的 Parent 必须是 `World`，只能由 `World.CreateScene()` 创建。
- 一个 World 同时最多持有一个 Scene；切换前必须先销毁旧 Scene。
- 逻辑层约定 World 只直接持有 Scene 和 Component，不直接挂普通 Child Entity。
- 逻辑层负责通过 `AddChild<TEntity>()` 创建普通 Entity，通过 `AddComponent<TComponent>()` 创建 Component。
- Scene、普通 Entity 和 Component 都可以继续拥有自己的 Child 与 Component。
- Entity 不验证 `AddChild` 的具体类型，也不限制 World 调用继承得到的 `AddChild`；入口使用错误属于逻辑层错误。

## 6. 最小创建 API

第一阶段的概念 API 为：

```csharp
IEntityModule.CreateWorld()
World.CreateScene()

Entity.AddChild<TEntity>()
Entity.AddChild<TEntity, TArg>(TArg arg)

Entity.AddComponent<TComponent>()
Entity.AddComponent<TComponent, TArg>(TArg arg)

Entity.Destroy()
```

`IEntityModule` 是现有 `ModuleSystem.GetModule<T>()` 所要求的模块接口。第一版只暴露创建 World 所需的最小入口，不在接口中加入查询、收集或场景切换能力。

创建和 Awake 的固定顺序为：

```text
创建实例
  -> 设置 Parent
  -> 加入 Parent 对应集合
  -> 若实现 IUpdate，则注册到 EntityModule
  -> 根据创建接口调用对应 Awake
  -> 返回实例
```

创建过程不使用 Result，也不使用无意义的 `try/catch`。构造或 Awake 出现异常时直接向上传播。

## 7. Awake 分派

Awake 不是固定的无参虚函数，而是根据调用的创建接口和对象实现的接口进行分派。

无参创建：

```csharp
AddComponent<TComponent>()
AddChild<TEntity>()
```

- 对象实现 `IAwake` 时调用 `Awake()`。
- 对象未实现 `IAwake` 时，只完成创建和挂载。

单参数创建：

```csharp
AddComponent<TComponent, TArg>(TArg arg)
AddChild<TEntity, TArg>(TArg arg)
```

- 对象必须实现 `IAwake<TArg>`。
- 挂载完成后调用 `Awake(arg)`。
- 参数接口不匹配属于开发错误，由泛型约束直接拒绝调用，不静默跳过。

第一阶段不增加两个或更多 Awake 参数。出现明确消费者后，再按相同规则扩展。

## 8. Update 调度

`EntityModule` 继承 `TEngine.Module` 并实现 `IUpdateModule`，由现有调用链驱动：

```text
RootModule.Update
  -> ModuleSystem.Update(elapseSeconds, realElapseSeconds)
  -> EntityModule.Update(elapseSeconds, realElapseSeconds)
```

EntityModule 不直接订阅 `IUpdateDriver.AddUpdateListener()`。

任何 World、Scene、Entity 或 Component 只要实现 `IUpdate`，就在挂载时注册到统一集合。每帧执行规则为：

```text
清空并复用 UpdateSnapshot
  -> 复制当前 Update 集合
  -> 按注册顺序遍历快照
  -> 跳过已经开始销毁的对象
  -> 调用 IUpdate.Update(elapseSeconds, realElapseSeconds)
```

固定语义：

- Update 顺序只由注册顺序决定，不考虑 Entity 树层级。
- UpdateSnapshot 跨帧复用，不产生每帧 List 分配。
- 当前帧 Update 期间创建的对象从下一帧开始 Update。
- 某对象在轮到自己之前被销毁，当前快照会跳过它。
- 销毁开始时立即从正式 Update 集合注销。
- Update 异常直接向上传播，不捕获后继续执行。
- 不增加 `IsUpdating`；递归调用 EntityModule.Update 属于业务逻辑错误，不由框架兜底。

## 9. 销毁语义

对象内部只记录销毁是否已经开始：

```csharp
private bool m_DestroyStarted;
```

`m_EntityModule == null` 表示对象尚未挂载或已经完成销毁。`m_DestroyStarted` 从 `false` 变为 `true` 后不再恢复。两者共同判断对象能否修改或更新，不再使用 `EntityLifecycleState`。

这不是启用状态或异常恢复机制。重复或递归调用 `Destroy()` 直接抛出异常，暴露逻辑错误。

销毁顺序固定为：

```text
Entity.Destroy()
  -> 将 m_DestroyStarted 设置为 true
  -> 从 EntityModule Update 集合注销
  -> 调用自身的 IDestroy.OnDestroy()
  -> 按添加逆序销毁 Child Entity
  -> 按添加逆序销毁 Component
  -> 从 Parent 对应集合摘除
  -> 清空 Parent
  -> 清空 EntityModule 引用
```

销毁自身回调时，Child 和 Component 仍然可访问；Child 销毁期间，Parent 及 Parent Component 仍然存在。

生命周期回调使用 `IDestroy.OnDestroy()`，避免与公开销毁入口 `Entity.Destroy()` 发生方法签名冲突。

`OnDestroy()` 不使用 `try/catch`。异常直接向上传播，框架不记录后继续并伪装为销毁成功。

World 销毁时递归销毁当前 Scene 和自身 Component。Scene 销毁时递归销毁其全部 Child 与 Component。EntityModule 关闭时销毁仍由其跟踪且尚未销毁的 World。

## 10. 模块边界

最小模块形态为：

```csharp
namespace GameLogic.EntityModule
{
    public interface IEntityModule
    {
        World CreateWorld();
    }

    public sealed class EntityModule : Module, IEntityModule, IUpdateModule
    {
    }
}
```

`IEntityModule` 与 `EntityModule` 同命名空间、同程序集，满足现有 ModuleSystem 根据接口名称反射实现类型的规则。`EntityModule` 继续继承 `TEngine.Module` 并实现 `TEngine.IUpdateModule`。

第一阶段不修改业务层 `GameModule`。等 GameApp 接入阶段开始后，再决定业务访问属性的具体命名和 World 的持有位置。

## 11. 异常原则

以下情况直接抛出异常：

- World 已有未销毁 Scene 时再次创建 Scene。
- 重复添加相同具体类型的 Component。
- 绕过泛型约束后，单参数创建接口与 `IAwake<TArg>` 不匹配。
- 对已经开始销毁的对象继续添加 Child 或 Component。
- 重复或递归销毁同一对象。
- Awake、Update 或 OnDestroy 内部出现未处理异常。

第一阶段不提供 Result、不记录日志后返回 null、不自动修复结构，也不增加 Faulted 状态。

## 12. 实现与验证边界

生产代码只进入 `Assets/GameScripts/HotFix/GameLogic/EntityModule/`，不改动现有 Actor、ActorComponent、业务 Module 或 GameApp。

最小验证覆盖：

- World、Scene、Child 和 Component 能完成创建及挂载。
- 同类型 Component 重复添加会抛出异常。
- 无参与单参数 Awake 分派正确。
- Update 按注册顺序执行。
- Update 中新增对象从下一帧执行。
- Update 中销毁后续对象时，后续对象在当前快照被跳过。
- 销毁顺序为自身回调、Child 逆序、Component 逆序。
- 销毁后能从 Parent 和 Update 集合正确摘除。
- World 同时只能拥有一个 Scene，旧 Scene 销毁后可以创建新 Scene。
- EntityModule.Shutdown 能清理尚未销毁的 World。

## 13. 后续阶段

以下内容全部延后，完成第一阶段后再逐项讨论，不在本轮实现中预埋接口：

- EntityModule 是否扩展为支持多个并存 World，以及对应查询 API。
- Unity/YooAsset Scene 与逻辑 Scene 的切换协作。
- GameApp 创建和释放 World 的正式接入。
- `GameModule` 对 EntityModule 的统一访问入口。
- 现有 Actor、Input、Camera、Hotbar 等业务迁移。
- EntityId、跨 Entity 引用和查询策略。
- Component 主动移除、替换或启用/禁用。
- 更多 Awake 参数、Update 阶段或执行优先级。
- 对象池及其他基于实际性能数据的优化。

## 14. 已确认规则汇总

1. 架构命名使用 World、Scene、Entity、Component，不使用规避冲突的替代名称。
2. World 替代 RootScene，不再设计 CurrentScene。
3. World 上的 Component 跨 Scene 存活，Scene 子树随 Scene 递归销毁。
4. World、Scene 和 Component 都继承 Entity，共用生命周期和所有权能力。
5. Component 可以拥有自己的 Component 和 Child Entity。
6. Parent 分别维护 Child 与 Component 集合；逻辑层保证两种入口不混用，框架不保存挂载类型枚举或验证具体类型。
7. Awake 根据无参或单参数创建接口分派，不强制所有对象实现无参 Awake。
8. Entity 树负责所有权，EntityModule 负责统一 Update 调度。
9. EntityModule 通过 ModuleSystem 的唯一 Update 链路运行，不直接监听 UpdateDriver。
10. 更新期间创建的对象下一帧执行，已销毁对象在当前快照跳过。
11. 销毁先执行自身回调，再逆序销毁 Child 和 Component。
12. 框架不使用 Result、对象池、宽泛异常捕获或额外状态保护隐藏逻辑错误。
13. 第一阶段只实现最小核心，完成并验证后再逐项扩展。

## 15. 实现记录

生产代码：

```text
Assets/GameScripts/HotFix/GameLogic/EntityModule/
  Component.cs
  Entity.cs
  EntityModule.cs
  IEntityModule.cs
  Lifecycle.cs
  Scene.cs
  World.cs
```

测试代码：

```text
Assets/Tests/EditMode/Combat/EntityModule/
  EntityModuleTests.cs
```

验证结果：

- EntityModule 核心与测试源码引用真实 `TEngine.Runtime` 严格编译通过：0 warning、0 error。
- 8 个 EntityModule 核心 NUnit 测试通过：Passed 8、Failed 0。
- 测试覆盖所有权、Awake 分派、重复 Component、单 World/单 Scene、Update 快照、销毁顺序、递归销毁错误、Shutdown 和模块反射命名。
- Unity Editor 已刷新生成的 `.csproj`；`GameLogic.csproj` 编译为 0 error，仅有 1 条与 EntityModule 无关的既有 `UIBase.cs` nullable warning。
- `GameLogic.Combat.EditModeTests.csproj` 编译为 0 warning、0 error。
- Unity EditMode Test Runner 原生验证保留为待执行项。
