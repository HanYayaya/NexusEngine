# S3-A Actor Runtime Core 与统一 Entity Tick 详细设计

> 文档状态：设计与代码已完成，独立测试 372/372 通过，Unity 程序集已成功重载，等待原生 EditMode Test Runner 最终验证
>
> 前置设计：[S2-G Ability Target Effect 与 Fixed Damage Core 详细设计](S2GAbilityTargetEffectAndFixedDamageDesign.md)
>
> 本阶段建立 Actor 运行时身份、ActorModule 生命周期、Actor 对 ASC 的所有权和统一实体时间驱动，不实现移动、输入、动画或正式技能。

## 1. 设计目标

S3-A 把 GAS Core 直接接入正式 Actor 生命周期：

```text
TEngine ModuleSystem.Update(elapseSeconds, realElapseSeconds)
  -> ActorModule.Update(elapseSeconds, realElapseSeconds)
  -> Actor 按创建顺序 Tick
  -> Actor 从 ASC 读取一次 CurrentTimeScale
  -> entityDeltaTime = elapseSeconds * CurrentTimeScale
  -> ASC.Tick(entityDeltaTime)
```

本阶段解决：

1. Actor 和 ASC 如何建立明确的一对一身份及所有权。
2. Actor 如何通过配置表 ID 原子创建，并由 ActorModule 统一管理。
3. long ASC ID 如何解析到仍然有效的 ASC。
4. 世界时间、实体 TimeScale 和 ASC Tick 如何形成唯一时间入口。
5. Actor 在更新期间创建或销毁时如何保持稳定顺序和确定行为。
6. TEngine Module、GameModule 和 GameApp 如何接入 Actor 生命周期。

## 2. 前置事实

- Attribute、GameplayTag、ASC、Ability、AbilityTask 和 GameplayEffect Core 已实现。
- Ability Cost/Cooldown 已由 ASC 的 `Tick(deltaTime)` 驱动。
- S2-G 已移除全局 ASC Resolver，目标 ASC 由 Actor/Targeting 上下文直接提供。
- S2-G TargetProvider 选择 `long` ASC ID，不长期持有目标 ASC。
- RootModule 已统一处理 GameSpeed，并向 ModuleSystem 传入 `elapseSeconds` 与 `realElapseSeconds`。
- 游戏是纯单机，不需要网络预测、回滚或服务端时间。
- 当前不拆分新的热更程序集，Combat 代码继续位于 GameLogic 热更程序集。

## 3. 本阶段范围

### 3.1 包含

- ActorId 运行时身份。
- ActorDefinition 与代码版 Definition Provider。
- Actor 创建、查询、收集、销毁和模块关闭。
- Actor 对唯一 ASC 的创建和生命周期所有权。
- `ActorId -> Actor` 主索引。
- Actor 直接拥有并暴露其 ASC 引用，不建立 `ASCId -> ASC` 查询索引。
- 稳定创建顺序和可复用 UpdateSnapshot。
- GAS 内置 TimeScale Attribute。
- Actor 统一计算 entityDeltaTime 并驱动 ASC。
- GameModule.Actor 入口和 GameApp 主动释放。
- EditMode 单元测试及全部 GAS Core 回归。

### 3.2 不包含

- CharacterController、移动、跳跃和位移碰撞。
- 玩家输入、快捷栏和按键重绑定。
- 角色状态机或技能 Phase Pipeline。
- Animancer、动画播放句柄和 Animation Event。
- GameplayCue、表现同步或特效音效。
- 正式目标选择系统。
- 正式 TestCastStrike 技能。
- 死亡流程、State.Dead 或 Actor 自动销毁。
- Periodic GameplayEffect、Stacking 或复杂 Execution。
- 通用 ActorComponent 容器、动态组件优先级或依赖图。
- ECS、并行更新或 Job System。
- Luban Actor 表接入。

## 4. 核心所有权

所有权固定为：

```text
ActorModule
  owns Actor
    owns AbilitySystemComponent
```

规则：

- Actor 只能由 ActorModule 创建。
- 一个 Actor 恰好拥有一个 ASC。
- Actor 创建成功后不能替换 ASC。
- ActorModule 不绕过 Actor 单独管理 ASC 生命周期。
- ASC 不单独建立查询索引，生命周期完全由 Actor 所有权管理。
- Actor Shutdown 时由 Actor 关闭 ASC。
- Actor 引用和 ASC 引用在 Shutdown 后可以保留用于诊断，但不能继续参与运行时逻辑。

## 5. ActorId 与配置 ID

### 5.1 ActorId

```csharp
internal readonly struct ActorId : IEquatable<ActorId>
{
    internal ulong Value { get; }
    internal bool IsValid => Value != 0;
}
```

ActorId 是运行时身份：

- `0` 无效。
- 由 ActorModule 单调分配。
- 成功创建才消耗候选 ID。
- 创建失败不推进计数器。
- 已销毁 ID 永不复用。
- 分配器溢出后返回结构化创建失败。
- 提供相等、哈希、`==`、`!=` 和诊断用 `ToString()`。

### 5.2 actorConfigId

外部创建 API 使用：

```csharp
ActorCreateResult CreateActor(long actorConfigId);
```

`actorConfigId` 是配置表主键：

- 使用普通 `long`，不额外包装结构体。
- `actorConfigId <= 0` 无效。
- 它不代表运行时 Actor 身份。
- 多个 Actor 可以使用同一个 actorConfigId 创建。

```text
ActorId        = 运行时唯一身份
actorConfigId  = 静态配置主键
ASCId          = ASC 运行时唯一身份
```

三种 ID 不互换，也不通过数值相等推导关系。

## 6. Actor 生命周期

对外可观察生命周期只有：

```text
Active -> Shutdown
```

建议状态：

```csharp
internal enum ActorLifecycleState
{
    None = 0,
    Active = 1,
    Shutdown = 2,
}
```

规则：

- Actor 不以半初始化状态发布给外部。
- Actor 的初始化过程属于私有创建事务。
- 创建成功后直接以 Active 状态交给 ActorModule。
- Shutdown 幂等。
- Shutdown 后 Actor 不再 Tick。
- 本阶段不增加 Faulted、Dead、Disabled 或 PendingDestroy 状态。
- Actor.Tick 中的非预期异常不会自动把 Actor 改为 Faulted，也不会自动销毁 Actor。

## 7. ActorDefinition

最小定义：

```csharp
internal sealed class ActorDefinition
{
    internal long Id { get; }
    internal string DebugName { get; }
    internal IReadOnlyList<AttributeDefinition> InitialAttributes { get; }
}
```

构造时复制属性集合，防止创建过程中被调用方修改。

本阶段 ActorDefinition 不包含：

- TimeScale 配置。
- GameObject、Prefab 或 Transform。
- CharacterController 参数。
- Movement、Animation 或 Input 配置。
- Ability、Item 或 Hotbar 配置。

## 8. ActorDefinition 校验

```csharp
internal enum ActorDefinitionError
{
    None = 0,
    InvalidId,
    DefinitionIdMismatch,
    NullInitialAttributes,
    ReservedAttributeId,
    DuplicateAttributeId,
    InvalidAttributeDefinition,
}
```

规则：

- `Definition.Id > 0`。
- Provider 返回的 Definition.Id 必须等于请求的 actorConfigId。
- DebugName 只用于诊断，允许为空。
- InitialAttributes 不能为空引用，但允许空集合。
- 业务 AttributeId 必须大于 `0`。
- `0` 是无效 AttributeId。
- 负数 AttributeId 保留给 GAS Core。
- InitialAttributes 内 AttributeId 不能重复。
- DefaultBaseValue、MinValue 和 MaxValue 必须是有限数。
- 必须满足 `MinValue <= MaxValue`。
- DefaultBaseValue 超出范围仍然合法，由 AttributeSet 注册时 Clamp。
- Provider 不能显式提供内置 TimeScale。

## 9. Definition Provider

保留最小接口：

```csharp
internal interface IActorDefinitionProvider
{
    bool TryGetDefinition(
        long actorConfigId,
        out ActorDefinition definition);
}
```

首切片使用 `CodeActorDefinitionProvider`：

- ActorModule.OnInit 内部创建。
- 不提供外部 Configure 方法。
- 只保存首切片需要的代码 Definition。
- S3-A 提供 `actorConfigId = 1` 的最小测试 Actor，DebugName 为 `S3A.TestActor`，InitialAttributes 为空。
- 该测试 Actor 仍会由 ASC 自动获得 Core TimeScale。
- Provider 不创建 Actor 或 ASC。
- 未来接入 Luban 时替换数据来源，不修改 Actor 创建流程。

失败规则：

- 固定代码配置在 OnInit 中无法建立时，抛出初始化异常，ActorModule 不进入 Active。
- 合法 actorConfigId 查询不到 Definition 时，CreateActor 返回 DefinitionNotFound。
- CreateActor 对每次返回的 Definition 再做防御性校验。
- Provider 抛出的非预期异常不被 ActorModule 吞掉。

## 10. Actor 创建结果

```csharp
internal enum ActorCreateError
{
    None = 0,
    ModuleNotActive,
    InvalidActorConfigId,
    DefinitionNotFound,
    InvalidDefinition,
    ActorIdOverflow,
    AbilitySystemInitializationFailed,
}
```

```csharp
internal readonly struct ActorCreateResult
{
    internal bool Succeeded { get; }
    internal ActorCreateError Error { get; }
    internal Actor Actor { get; }
    internal ActorDefinitionError DefinitionError { get; }
}
```

规则：

- 成功必须满足 `Error == None && Actor != null`。
- 失败时 Actor 为 null。
- Definition 校验失败保留 ActorDefinitionError。
- ASC 初始化失败统一映射为 `AbilitySystemInitializationFailed`，底层异常按 ActorModule 的日志策略记录。
- ActorId 索引冲突属于内部不变量破坏，直接抛异常。
- 不把所有配置问题折叠为一个无法诊断的通用错误。

## 11. 原子创建流程

```text
1. 确认 ActorModule Active
2. 校验 actorConfigId
3. Provider.TryGetDefinition
4. 校验 ActorDefinition
5. 获取但暂不消耗候选 ActorId
6. Actor.TryCreate(actorId, definition, sealedTagRegistry)
7. Actor 内部创建 ASC
8. Actor 初始化成功并进入 Active
9. ActorModule 注册 ActorId -> Actor
10. ActorModule 注册 ASCId -> ASC
11. ActorId 加入 ActorOrder
12. 推进 ActorId 分配器
13. 返回成功结果
```

任何失败都必须满足：

- 不注册 Actor 索引。
- 不注册 ASC 索引。
- 不修改 ActorOrder。
- 不消耗候选 ActorId。
- 已初始化组件按逆序 Shutdown。
- 不向外部返回半初始化 Actor。

## 12. Actor 查询 API

概念接口：

```csharp
internal interface IActorModule
{
    ActorCreateResult CreateActor(long actorConfigId);

    bool TryGetActor(ActorId actorId, out Actor actor);

    ActorDestroyResult DestroyActor(ActorId actorId);

    int CollectActiveActors(List<Actor> results);

    void DestroyAllActors();
}
```

规则：

- 创建和销毁使用结构化 Result。
- 单对象查询使用 TryGet。
- CollectActiveActors 接收调用方拥有的可复用 List。
- CollectActiveActors 先 Clear，再按创建顺序填充 Active Actor。
- 返回值是最终收集数量。
- ActorModule 不执行阵营、距离、视野或死亡过滤。
- Targeting 可以每次收集，但不能跨帧缓存完整 Actor 列表。

## 13. ActorModule 索引

ActorModule 维护：

```text
Dictionary<ActorId, Actor> Actors
List<ActorId> ActorOrder
List<Actor> UpdateSnapshot
```

职责：

- `ActorId -> Actor` 是 Actor 主查询索引。
- Actor 直接持有 ASC，不建立 ASC 查询索引。
- ActorOrder 保存稳定创建顺序。
- UpdateSnapshot 在每帧复用，不作为公开查询结果。

明确不增加：

- `ASCId -> ActorId`。
- `GetActorByASCId`。
- 按 Component 类型建立的通用索引。

## 14. ASC 所有权与目标传递

Actor 直接持有唯一 ASC，ActorModule 不建立 `ASCId -> ASC` 查询字典，也不实现 Resolver 接口。

目标链路改为：

```text
Targeting 选择 TargetActor
  -> 直接取得 TargetActor.AbilitySystem
  -> AbilityExecution 使用仍处于 Active 的目标 ASC
```

DestroyActor 进入销毁流程后，先使 Actor/ASC 引用失效，再关闭 ASC；上层 Targeting 负责拒绝已失效目标。

## 15. Actor 销毁结果

```csharp
internal enum ActorDestroyError
{
    None = 0,
    ModuleNotActive,
    InvalidActorId,
    ActorNotFound,
}
```

```csharp
internal readonly struct ActorDestroyResult
{
    internal bool Succeeded { get; }
    internal ActorDestroyError Error { get; }
}
```

规则：

- ActorModule 的 DestroyActor 不是幂等查询。
- 第一次成功销毁。
- 再次销毁同一 ActorId 返回 ActorNotFound。
- Actor.Shutdown 和 ASC.Shutdown 自身保持幂等。

## 16. 单 Actor 销毁顺序

```text
1. 从 ActorId -> Actor 移除
2. 从 ActorOrder 移除
3. Actor.Shutdown()
4. Actor 通过所有权执行 ASC.Shutdown()
```

先移除索引的目的：

- Shutdown 回调期间不能再次查询到该 Actor。
- Ability 或 Task 的旧回调不能再使用该 ASC。
- 不会出现 Actor 已开始销毁但仍使用其 ASC 的窗口。

ActorModule 不直接调用 ASC.Shutdown，避免出现两个生命周期所有者。

## 17. DestroyAllActors 与模块关闭

`DestroyAllActors()`：

- 按 Actor 创建逆序销毁。
- 清理两个索引、ActorOrder 和 UpdateSnapshot。
- 执行后 ActorModule 仍然 Active。
- 后续仍可创建新 Actor。
- ActorId 不复用，分配器不重置。

`ActorModule.Shutdown()`：

- 永久关闭模块。
- 先按逆序销毁全部 Actor。
- 清空 Definition Provider、GameplayTagRegistry 和运行时集合。
- 进入不可恢复的 Shutdown 状态。
- Shutdown 后 Create、Query、Resolve 和 Update 都不能恢复模块。
- 重复 Shutdown 安全。

## 18. GAS 内置 Attribute ID 约定

统一约定：

```text
negative AttributeId = GAS Core 内置属性
positive AttributeId = 业务或配置属性
0                    = 无效
```

首个内置属性：

```csharp
internal static class CoreGameplayAttributes
{
    internal static readonly GameplayAttributeId TimeScale =
        new GameplayAttributeId(-1);
}
```

固定定义：

```text
Id           = -1
DebugName    = "TimeScale"
DefaultBase  = 1
Min          = 0
Max          = 1
```

## 19. TimeScale 注册边界

TimeScale 由 ASC 自动注册：

```text
ASC.Create
  -> 注册 Core TimeScale
  -> 注册外部业务 InitialAttributes
```

规则：

- 每个成功创建的 ASC 必然拥有 TimeScale。
- 外部不需要为每个 Actor 重复配置 TimeScale。
- ASC 在业务属性之前注册 Core Attribute。
- 外部提供任何负数 AttributeId 时返回 ReservedAttributeId。
- AttributeSet 保持通用，不识别业务/Core ID 区间。
- Core Attribute 注册规则由 ASC 负责。
- 缺少 TimeScale 的 Active ASC 是不变量破坏，不回退为 `1`。

AttributeError 增加：

```text
ReservedAttributeId
```

它只描述外部属性列表侵入 GAS 保留区，不阻止 ASC 内部向 AttributeSet 注册 Core Attribute。

## 20. TimeScale 语义

TimeScale 只表达实体暂停和减速：

```text
0 = 完全暂停
1 = 正常速度
```

规则：

- 当前范围固定为 `[0, 1]`。
- 不通过 TimeScale 表达攻击加速、施法加速或移动加速。
- 攻速、施法速度等以后使用独立 Attribute 或机制。
- 多个减速使用普通 Multiply Modifier，相互乘算。
- TimeScale 可以通过普通 GameplayEffect 修改。
- Add、Multiply 和 Override 仍遵循现有 Attribute/Modifier 规则及 Clamp。
- 不新增 TimeScale 专用 Effect 类型。
- 不增加 EntityTime 对象或独立时间服务。

## 21. TimeScale 读取 API

ASC 提供：

```csharp
internal float CurrentTimeScale { get; }
```

规则：

- 只供 Actor 统一时间驱动使用。
- 不增加额外 ASC 只读接口。
- 业务 Calculator 不应把实体时间当作通用战斗属性读取接口。
- Active ASC 缺失 TimeScale 时抛出不变量异常。
- Shutdown ASC 不再参与 Actor Tick。

## 22. 统一 Entity Tick

Actor Tick 的核心流程：

```csharp
float localTimeScale = AbilitySystem.CurrentTimeScale;
float entityDeltaTime = worldDeltaTime * localTimeScale;

AbilitySystem.Tick(entityDeltaTime);
```

规则：

- ActorModule 只传入 TEngine 提供的 elapseSeconds。
- Actor 和 ASC 不读取 UnityEngine.Time。
- realElapseSeconds 不进入战斗 Actor Tick。
- Actor 每帧只读取一次 CurrentTimeScale。
- 同一帧所有 Actor 子系统共享同一份 localTimeScale 和 entityDeltaTime。
- 本阶段只有 ASC；未来 Movement 和 Animation 同样由 Actor 显式分发这两个局部值。
- 不让每个组件各自读取 TimeScale 并重复计算。

未来概念流程：

```text
Actor.Tick(worldDeltaTime)
  -> snapshot localTimeScale
  -> calculate entityDeltaTime once
  -> AbilitySystem.Tick(entityDeltaTime)
  -> Movement.Tick(entityDeltaTime, localTimeScale)
  -> Animation.Tick(entityDeltaTime, localTimeScale)
```

## 23. 时间修改生效时序

Actor 在 ASC.Tick 前读取 TimeScale 快照到局部变量：

```text
Frame N:
  read TimeScale = 1
  ASC.Tick(1 * worldDeltaTime)
  ASC Tick 中应用 Slow，TimeScale 变为 0.5

Frame N+1:
  read TimeScale = 0.5
  ASC.Tick(0.5 * worldDeltaTime)
```

因此：

- ASC Tick 中发生的 TimeScale 修改从下一帧生效。
- 当前帧不会出现 ASC 前半段与后半段使用不同 deltaTime。
- 不需要 ActorTimeSnapshot 结构体，局部变量就是本帧快照。

## 24. 暂停语义

### 24.1 全局暂停

RootModule/GameSpeed 使 ModuleSystem 的 elapseSeconds 为 `0`：

```text
worldDeltaTime = 0
entityDeltaTime = 0 * localTimeScale = 0
```

Actor 仍调用 ASC.Tick(0)，但：

- Ability、Task、Effect Duration 和 Cooldown 不推进。
- 当前技能不因暂停而取消。
- 恢复后继续原有生命周期。
- UI 使用非缩放时间，保持独立。
- Gameplay 输入禁用由后续 Input 模块负责，不属于 Actor Tick。

### 24.2 实体暂停

TimeScale 为 `0` 时：

- Actor 仍执行一次逻辑入口。
- ASC.Tick 收到 `0`。
- 该实体的 Ability、读条、Cooldown 和 Effect 时间不推进。
- 其他 Actor 不受影响。

## 25. ActorModule Update 输入校验

ActorModule.Update 使用 `elapseSeconds` 作为 worldDeltaTime。

以下值无效：

- 小于 `0`。
- NaN。
- PositiveInfinity 或 NegativeInfinity。

无效时拒绝整帧：

- 不构建部分更新结果。
- 没有 Actor Tick。
- 不使用 realElapseSeconds 兜底。
- 不把无效值 Clamp 为 `0`。

Update 不允许重入。检测到重入属于程序错误，抛出不变量异常，并通过 finally 恢复更新标记。

## 26. 稳定更新集合

ActorModule 每帧构建可复用 UpdateSnapshot：

```text
ActorOrder
  -> 按顺序查询仍然 Active 的 Actor
  -> 填充 UpdateSnapshot
  -> 遍历 Snapshot
```

规则：

- Actor 严格按创建顺序 Tick。
- 不并行 Tick。
- UpdateSnapshot 实例跨帧复用。
- 更新期间创建的 Actor 已进入主索引和 ActorOrder，但不在当前 Snapshot，从下一帧开始 Tick。
- 更新期间销毁 Actor 时立即移除索引并 Shutdown。
- 当前 Snapshot 中稍后遇到该引用时，因为 Actor 已非 Active 而跳过。
- Actor.Tick 的非预期异常不被 ActorModule 广泛捕获。
- finally 只负责恢复 `_isUpdating` 和快照临时状态，不吞掉原异常。

## 27. ActorModule 与 TEngine

类型位于相同命名空间，满足 TEngine 反射约定：

```csharp
namespace GameLogic.Combat.Actor
{
    internal interface IActorModule
    {
    }

    internal sealed class ActorModule :
        TEngine.Module,
        IActorModule,
        IUpdateModule
    {
    }
}
```

规则：

- 使用 TEngine 标准无参创建。
- 不通过外部 RegisterModule 注入实例。
- 不增加 IActorManager、IActorRepository 等额外接口。
- Priority 首版保持 `0`。
- 当前没有需要用优先级表达的真实 Update 依赖。
- 等 Input、Movement 或 Animation 形成明确数据流后再调整优先级。

## 28. ActorModule.OnInit

```text
1. 进入初始化中状态
2. 创建 CodeActorDefinitionProvider
3. 创建 GameplayTagRegistry
4. Seal GameplayTagRegistry
5. 校验代码 ActorDefinition
6. 初始化索引、顺序表和快照
7. 进入 Active
```

规则：

- GameplayTagRegistry 在 ActorModule 内创建和 Seal。
- S3-A 没有正式 Ability 或业务 Tag，首版 Registry 可以为空但必须 Sealed。
- 不提供外部 Configure 阶段。
- ActorModule 不在业务方法中临时补注册 Tag。
- 初始化失败时不进入 Active，并暴露异常。
- Actor 只能共享已经 Sealed 的 Registry。
- ActorModule 必须在游戏配置加载完成后首次访问。

## 29. GameModule.Actor

GameModule 增加缓存入口：

```csharp
internal static IActorModule Actor =>
    _actor ??= Get<IActorModule>();

private static IActorModule _actor;
```

规则：

- GameLogic 业务通过 GameModule.Actor 访问。
- 不重复直接调用 ModuleSystem.GetModule<IActorModule>()。
- GameModule.Shutdown 清空 `_actor` 缓存。
- 当前所有消费者位于同一热更程序集，因此不扩张为跨程序集 public API。

## 30. 启动顺序

```text
游戏配置加载完成
  -> GameModule.Actor
  -> TEngine 创建 ActorModule
  -> ActorModule.OnInit
  -> ActorModule Active
  -> 创建战斗 Actor
```

当前代码 Provider 不依赖异步配置，仍由 `StartGameLogic()` 显式首次访问 GameModule.Actor，避免初始化时机由某个 UI 或技能的偶然调用决定。

未来接入 Luban 后，将该访问放到 Luban 数据加载成功之后，不改变 ActorModule 的创建 API。

## 31. GameApp 释放顺序

当前 Editor 退出流程不能依赖 ModuleSystem.Shutdown 自动发生，因此 GameApp 主动执行：

```text
GameModule.Actor.DestroyAllActors()
  -> SingletonSystem.Release()
  -> GameModule.Shutdown()
```

规则：

- StartGameLogic 已显式创建 ActorModule，因此 Release 访问不会意外首次创建模块。
- DestroyAllActors 先断开全部 Actor/ASC 运行时关系。
- 后续 ActorModule.Shutdown 再执行时仍然安全。
- GameModule.Shutdown 只清理静态缓存，不替代 ActorModule 的生命周期清理。

## 32. 异常策略

预期失败使用 Result：

- 无效配置 ID。
- Definition 不存在或无效。
- ActorId 溢出。
- ASC 配置初始化失败。
- 无效或不存在的 ActorId 销毁请求。

非预期错误直接暴露：

- Actor 索引冲突。
- Active ASC 缺少内置 TimeScale。
- ActorModule Update 重入。
- Provider 自身抛出异常。
- Actor.Tick 内部未被既有 GAS 回调边界处理的异常。

ActorModule 不增加宽泛 catch，不自动销毁异常 Actor，也不引入 Faulted 状态。

## 33. 生产文件规划

```text
Assets/GameScripts/HotFix/GameLogic/Module/CombatModule/
  ActorModule/
    ActorId.cs
    ActorLifecycleState.cs
    ActorDefinition.cs
    ActorDefinitionResult.cs
    IActorDefinitionProvider.cs
    CodeActorDefinitionProvider.cs
    ActorResult.cs
    Actor.cs
    IActorModule.cs
    ActorModule.cs
    Components/
      GASLite/
        AbilitySystemComponent.cs
        AbilitySystemComponent.Ability.cs
        AbilitySystemComponent.Effects.cs
        Attributes/
          AttributeResult.cs
          CoreGameplayAttributes.cs

Assets/GameScripts/HotFix/GameLogic/
  GameModule.cs
  GameApp.cs
```

现有 GAS 文件不移动，只在原位置扩展内置 Attribute 和 CurrentTimeScale。

## 34. 命名空间

```csharp
namespace GameLogic.Combat.Actor
namespace GameLogic.Combat.GAS
```

不增加：

```text
GameLogic.Combat.Actor.Definitions
GameLogic.Combat.Actor.Runtime
GameLogic.Combat.GAS.Attributes
```

文件夹只负责物理组织，不映射为更深命名空间。

当前不拆分程序集，Actor、ActorModule 接口、Definition 和 Result 默认使用 internal。

## 35. 测试文件规划

```text
Assets/Tests/EditMode/Combat/Actors/
  ActorIdTests.cs
  ActorDefinitionTests.cs
  ActorCreationTests.cs
  ActorModuleQueryTests.cs
  ActorModuleTickTests.cs
  ActorTimeScaleTests.cs
  ActorDestructionTests.cs
```

测试继续加入现有 GameLogic.Combat.EditModeTests，不建立新程序集。

## 36. 测试计划

### 36.1 Actor 身份与 Definition

| 用例 | 期望 |
|---|---|
| default ActorId | 无效 |
| ActorId 相等与哈希 | 语义稳定 |
| actorConfigId <= 0 | InvalidActorConfigId |
| 未知配置 ID | DefinitionNotFound |
| Definition ID 不匹配 | InvalidDefinition + DefinitionIdMismatch |
| 负数业务 AttributeId | ReservedAttributeId |
| 重复 AttributeId | DuplicateAttributeId |
| 无效数值范围 | InvalidAttributeDefinition |
| 创建失败后再次成功 | 使用未消耗的候选 ActorId |

### 36.2 创建与查询

| 用例 | 期望 |
|---|---|
| 创建成功 | Actor/ASC 都 Active |
| 多 Actor 同配置 | ActorId 和 ASCId 各自唯一 |
| TryGetActor Active | 返回同一 Actor |
| Actor Shutdown 后查询 | 返回 false |
| Actor 持有 Active ASC | 返回同一 ASC |
| Actor/ASC 已 Shutdown | 目标逻辑拒绝使用 |
| CollectActiveActors | 先 Clear，再按创建顺序填充 |
| 创建失败 | 无 Actor 或顺序残留 |

### 36.3 TimeScale

| 用例 | 期望 |
|---|---|
| ASC 创建 | 自动包含 TimeScale |
| TimeScale 默认值 | Base/Current 都为 1 |
| 定义范围 | Min=0，Max=1 |
| 外部负数 AttributeId | ReservedAttributeId |
| 多 Multiply Slow | 正确相乘 |
| Modifier 结果越界 | Clamp 到 [0,1] |
| TimeScale=0.5 | ASC Tick 收到 worldDeltaTime*0.5 |
| TimeScale=0 | ASC.Tick(0) 仍被调用 |
| Tick 内修改 TimeScale | 下一帧生效 |
| Active ASC 缺失 TimeScale | 不变量异常 |

### 36.4 更新稳定性

| 用例 | 期望 |
|---|---|
| 多 Actor 更新 | 按创建顺序 Tick |
| Update 中创建 Actor | 下一帧开始 Tick |
| Update 中销毁后续 Actor | 立即 Shutdown，当前快照跳过 |
| Update 重入 | 抛出不变量异常且状态恢复 |
| elapseSeconds < 0 | 整帧无 Actor Tick |
| elapseSeconds NaN/Infinity | 整帧无 Actor Tick |
| realElapseSeconds 非零 | 不进入 Actor Tick |
| worldDeltaTime=0 | 每个 Active Actor 仍 Tick(0) |

### 36.5 销毁与关闭

| 用例 | 期望 |
|---|---|
| DestroyActor | 先移除索引，再 Shutdown |
| 重复 DestroyActor | ActorNotFound |
| Actor/ASC 重复 Shutdown | 安全 |
| DestroyAllActors | 按创建逆序销毁 |
| DestroyAllActors 后创建 | 模块仍可用，ID 不复用 |
| ActorModule.Shutdown | 全部清理并永久关闭 |
| Shutdown 后 Create/Query/Resolve/Update | 不恢复运行 |

### 36.6 回归与程序集边界

- 当前 317 项 GAS Core 测试全部继续通过。
- 新增 S3-A EditMode 测试全部通过。
- 生产代码和测试代码严格编译为 0 warning、0 error。
- GameLogic.csproj 编译为 0 warning、0 error。
- Unity Editor 刷新程序集后执行完整 EditMode Test Runner。
- 若当前环境无法刷新 Unity 生成的 csproj，交付说明必须明确标记原生验证待执行。

## 37. 验收标准

- ActorId、actorConfigId 和 ASCId 职责明确且不混用。
- Actor 只能由 ActorModule 原子创建。
- 一个 Actor 固定拥有一个不可替换 ASC。
- 创建失败不发布 Actor、不残留索引且不消耗 ActorId。
- ActorModule 只提供 ActorId 主索引；Actor 直接持有 ASC。
- Targeting 以 Actor/ASC 引用传递目标，不建立 ASC 全局索引。
- Actor 按稳定创建顺序更新。
- 更新中创建从下一帧生效，更新中销毁立即失效。
- 每个 ASC 自动拥有范围 `[0,1]` 的内置 TimeScale。
- 外部负数 AttributeId 被拒绝，AttributeSet 仍保持通用。
- Actor 每帧只读取一次 TimeScale 并统一计算 entityDeltaTime。
- ASC 的 Ability、Task、Effect 和 Cooldown 使用同一 entityDeltaTime。
- 全局暂停与实体暂停均执行 Tick(0)，不会取消当前技能。
- realElapseSeconds 和 UnityEngine.Time 不进入战斗 Tick。
- ActorModule 使用标准 TEngine Module 创建并通过 GameModule.Actor 访问。
- GameApp 主动销毁 Actor，不依赖 Editor 自动调用 ModuleSystem.Shutdown。
- 不引入 Movement、Input、Animancer、Death、GameplayCue 或通用 ActorComponent 框架。
- 所有现有 GAS Core 测试继续通过。

## 38. 已确认规则汇总

1. S3-A 实现 Actor Runtime Core 和统一 Entity Tick，不进入移动、输入或动画。
2. ActorId 是独立运行时结构体，单调分配、成功后消耗且永不复用。
3. actorConfigId 使用普通 long，仅表示配置表主键。
4. 一个 Actor 恰好拥有一个不可替换 ASC。
5. Actor 对外生命周期只有 Active 到 Shutdown，Shutdown 幂等。
6. Actor 创建必须原子完成，失败按逆序清理且不注册任何索引。
7. ActorModule 保存 ActorId 到 Actor 主索引，ASC 由 Actor 直接持有。
8. 不保存 ASCId 到 ActorId，不提供 GetActorByASCId，也不回退扫描 Actor。
9. Targeting 只传递 Active Actor 所属的 Active ASC。
10. CollectActiveActors 清空调用方 List，并按创建顺序返回 Active Actor。
11. ActorDefinition 首版只包含 Id、DebugName 和不可变 InitialAttributes。
12. Provider 首版使用代码实现，未来 Luban 只替换数据来源。
13. ActorModule 在 OnInit 内创建并 Seal GameplayTagRegistry，不接受外部 Configure。
14. 创建和销毁预期失败使用结构化 Result，意外不变量异常直接暴露。
15. ActorModule 使用稳定 ActorOrder 和可复用 UpdateSnapshot 串行更新。
16. 更新中创建的 Actor 下一帧 Tick，更新中销毁的 Actor立即失效。
17. 无效 deltaTime 拒绝整帧，Update 重入属于不变量错误。
18. TimeScale 是 GAS 内置 Attribute，ID 为 -1，默认 1，范围 0 到 1。
19. 负数 AttributeId 保留给 GAS Core，正数用于业务，0 无效。
20. TimeScale 只表达暂停和减速，不表达攻速或施法加速。
21. 多个 Slow 使用普通 Multiply Modifier 相乘。
22. Actor 每帧读取一次 CurrentTimeScale，并计算 worldDeltaTime*localTimeScale。
23. ASC Tick 内修改 TimeScale 从下一帧生效。
24. TimeScale 为 0 或全局暂停时仍调用 ASC.Tick(0)。
25. realElapseSeconds 不传入战斗 Actor Tick，Actor 不读取 UnityEngine.Time。
26. 不创建 EntityTime 或 ActorTimeSnapshot 对象。
27. ActorModule 是 TEngine Module，并实现 IActorModule、IUpdateModule。
28. ActorModule Priority 首版为 0，等真实模块依赖出现后再调整。
29. 业务统一通过 GameModule.Actor 访问 ActorModule。
30. GameApp 释放时主动 DestroyAllActors，再释放 Singleton 和 GameModule 缓存。
31. 文件夹不扩张命名空间，继续使用 GameLogic.Combat.Actor 和 GameLogic.Combat.GAS。
32. 当前不拆分程序集，S3-A 类型默认 internal。

以上规则已经全部确认，并已按本文档完成 S3-A 运行时代码和测试实现。

## 39. 实现记录

### 39.1 已实现内容

- 新增 ActorId、ActorLifecycleState、ActorDefinition、Definition Validator 和结构化创建/销毁 Result。
- 新增代码版 CodeActorDefinitionProvider，提供 S3-A 最小测试 Actor 配置。
- 新增 Actor，由 Actor 原子创建并固定持有一个不可替换 ASC。
- 新增 ActorModule，实现 IActorModule、IUpdateModule。
- ActorModule 已实现 ActorId 主索引、稳定 ActorOrder 和可复用 UpdateSnapshot；ASC 由 Actor 直接持有。
- Actor 创建失败不会发布半初始化对象，也不会消耗 ActorId。
- Actor 销毁会先移除 Actor 索引和创建顺序，再通过 Actor 所有权关闭 ASC。
- DestroyAllActors 已按创建逆序执行，并保持模块可继续使用。
- ActorModule.Shutdown 已实现永久关闭和幂等清理。
- GAS Core 新增内置 TimeScale，固定 ID=-1、默认值 1、范围 [0,1]。
- ASC.Create 会先注册 Core TimeScale，再注册业务 Attribute。
- 外部负数 AttributeId 会返回 AttributeError.ReservedAttributeId。
- ASC 新增 CurrentTimeScale，并在 Active 状态缺失 Core Attribute 时抛出不变量异常。
- Actor 每帧只读取一次 CurrentTimeScale，并以 worldDeltaTime*localTimeScale 驱动 ASC。
- TimeScale 在 ASC Tick 中发生的修改从下一帧生效，TimeScale=0 与全局暂停仍调用 Tick(0)。
- GameModule 已增加缓存入口 GameModule.Actor。
- GameApp 启动时显式初始化 ActorModule，退出时主动 DestroyAllActors 并清理 GameModule 缓存。
- 测试程序集已增加对 TEngine.Runtime 的直接引用，以覆盖 ActorModule 的真实基类边界。

### 39.2 测试与验证

- 新增 ActorId、Definition、创建、查询、Tick、TimeScale 和销毁测试。
- 共新增 55 个 NUnit 测试实例，完整独立回归累计 Passed: 372、Failed: 0、Total: 372。
- 测试覆盖 ActorId 单调性、失败不消耗 ID、ASC 独立身份和原子发布。
- 测试覆盖 Actor 主索引、ASC 所有权生命周期和创建顺序收集。
- 测试覆盖创建顺序 Tick、更新中创建下一帧生效、更新中销毁立即跳过和 Update 重入保护。
- 测试覆盖默认 TimeScale、保留 AttributeId、多 Slow 乘算、Clamp、Override 和缺失 Core Attribute 不变量。
- 测试覆盖实体减速、实体暂停、全局暂停、realElapseSeconds 隔离和下一帧 TimeScale 生效。
- 测试覆盖索引先移除后 Shutdown、逆序 DestroyAll、重复 Shutdown 和模块永久关闭。
- 测试覆盖 TEngine 的 IActorModule 到 ActorModule 反射命名及公开无参构造约定。
- 独立生产与测试程序集在 warning-as-error 下均为 0 warning、0 error。
- Unity 生成的 GameLogic.csproj 在排除项目既有 CS8632 后严格构建为 0 warning、0 error。
- Unity 生成的 GameLogic.Combat.EditModeTests.csproj 严格构建为 0 warning、0 error。
- Unity Editor 已刷新 asmdef、完成脚本编译和 Domain Reload，最新日志没有编译错误。
- 当前 Editor 正在占用项目，尚未通过命令行执行原生 Unity EditMode Test Runner；该项保留为最终编辑器验证。
