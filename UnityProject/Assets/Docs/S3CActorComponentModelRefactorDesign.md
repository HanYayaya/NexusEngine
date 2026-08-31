# S3-C Actor-Component 模型重构详细设计

> 文档状态：Actor Core、Unity ActorRoot 与 ActorViewComponent 已实现；生产、EditMode 和 PlayMode 测试程序集严格编译通过，ActorRoot 接入前基线为 Actor 定向测试 38/38 通过，本轮 ActorRoot PlayMode 测试等待 Unity 原生 Test Runner 验证
>
> 关联设计：[S3-A Actor Runtime Core 与统一 Entity Tick 详细设计](S3AActorRuntimeCoreAndEntityTickDesign.md)、[S3-B Actor View 与 Movement Runtime 详细设计](S3BActorViewAndMovementRuntimeDesign.md)
>
> 本文是对 S3-A、S3-B 中 Actor 部分的重构后新规范。与旧文档冲突时，Actor、ActorModule、ActorComponent 及其生命周期以本文为准。已经独立实现的 GAS、Movement、Input、Hotbar 等代码不因本次重构而删除，只是暂时不重新挂接到 Actor。

## 1. 设计目标

本阶段只建立一个稳定、最小且可扩展的运行时实体容器：

```text
TEngine ModuleSystem
  -> ActorModule
       owns Actor<TData>
         owns ActorComponent
```

需要解决：

1. Actor 如何在不依赖统一配置表结构的情况下携带外部只读数据。
2. ActorModule、Actor、ActorComponent 如何形成明确的所有权和生命周期驱动链。
3. Component 如何通过泛型 API 添加、查询和移除。
4. Component 如何通过 `IAwake` 或 `IAwake<TArg>` 接收初始化参数。
5. 只有需要逐帧逻辑的 Component 如何参与更新。
6. 生命周期函数中动态添加、移除、创建和销毁时，行为如何保持确定。
7. 初始化或销毁发生异常时，索引、Owner 和剩余对象如何被完整清理。

本阶段不把 ASC、Movement 或 View 重新接入 Actor。先把容器和生命周期做正确，再逐个讨论业务组件适配。

## 2. 重构背景

旧 S3-A Actor 同时固定持有：

- 配置表 ID。
- `ActorDefinition`。
- `AbilitySystemComponent`。
- TimeScale 与 Entity Tick 逻辑。

旧 S3-B 又继续固定加入 View 和 Movement。这样会使 ActorModule 必须理解每个业务子系统的配置结构、创建顺序和销毁规则，并迫使所有 Actor 使用同一份 Definition。

本次重构后的 Actor 只回答两个问题：

```text
我是谁：ActorId
我由什么原始数据创建：TData
```

Actor 具备 Component 容器能力，但不认识任何具体业务 Component。玩家、怪物、NPC 或场景对象之间的差异由外部 Factory 选择 `TData` 并组合 Component 表达。

## 3. 核心原则

### 3.1 组合优先

Actor 不通过继承层级固定玩家、怪物、NPC 的能力。业务能力通过 Component 组合：

```text
Player Actor
  + AbilitySystemComponentAdapter
  + MovementComponent
  + AnimationComponent
  + PlayerCommandComponent

Monster Actor
  + AbilitySystemComponentAdapter
  + MovementComponent
  + AnimationComponent
  + AIComponent
```

以上仅用于说明未来组合方式，本阶段不实现这些适配。

### 3.2 Module 只保存核心模型

`Module/CombatModule/ActorModule` 可以保存 ActorModule 独占的核心数据模型：

- `ActorModule`、`IActorModule`。
- `Actor`、`Actor<TData>`、`ActorId`、Actor Result。
- `ActorComponent`。
- `IAwake`、`IAwake<TArg>`、`IUpdate`。

具体 ASC、Movement、Animation、AI、Inventory 等业务 Component 应位于 `GameLogic/Combat` 对应业务目录。ActorModule 不引用这些具体类型。

### 3.3 数据由外部定义

ActorModule 不提供统一 `ActorDefinition`，也不要求 `TData` 一定是配置表的一行。

`TData` 可以是：

- Luban 生成的角色表或怪物表数据。
- `ScriptableObject` 配置对象。
- 业务层自行组合的只读结构。
- 测试使用的简单数据对象。

ActorModule 不读取、不修改、不序列化、不释放 `TData`。

## 4. 范围

### 4.1 包含

- `Actor<TData>` 最小数据模型。
- Actor 的初始化、更新和销毁生命周期。
- `ActorComponent` 所有权模型。
- `IAwake`、`IAwake<TArg>`、`IUpdate` 能力接口。
- Component 精确类型索引。
- Add、Get、Remove 泛型 API。
- Actor 与 ActorModule 的稳定更新快照。
- 生命周期内同步动态添加和移除。
- 创建失败回滚和销毁异常聚合。
- ActorModule 查询、收集、单体销毁和整体销毁。
- 对应 EditMode 测试设计。

### 4.2 不包含

- ASC 接入 ActorComponent。
- EntityTime、TimeScale Provider 或实体时间计算。
- Movement 接入。
- ActorView 或 GameObject 生命周期。
- PlayerInputController 接入。
- 角色状态机、Animancer 和技能表现。
- Component 依赖图、优先级和自动级联删除。
- 延迟 Component 命令队列。
- Component 接口查询或父类查询。
- 存档、`TData` 序列化、Luban/SO 加载。
- ActorModule 所依赖的 Factory 注册。

## 5. 所有权与驱动关系

唯一所有权关系：

```text
ActorModule
  owns Actor<TData>
    owns ActorComponent
```

规则：

- Actor 只能由 ActorModule 创建并注册。
- ActorModule 是 Actor 运行时生命周期的唯一拥有者。
- Actor 是挂载在其身上的 Component 的唯一拥有者。
- 外部业务可以持有 Actor 或 Component 引用并调用业务 API，但不拥有其生命周期。
- 外部不得直接构造后注册 Actor，也不得直接 Attach Component。
- ActorModule 更新 Actor，Actor 更新自己和实现 `IUpdate` 的 Component。
- Actor 销毁时统一销毁仍由它持有的全部 Component。

## 6. ActorId

ActorId 继续作为 Actor 的运行时唯一身份：

```csharp
internal readonly struct ActorId : IEquatable<ActorId>
{
    internal ulong Value { get; }
    internal bool IsValid => Value != 0;
}
```

规则：

- `0` 表示无效 ID。
- 由 ActorModule 的全局单调分配器产生。
- 已分配 ID 永不复用。
- Actor 初始化失败时，已经分配的 ID 仍永久消耗。
- 溢出后创建返回 `ActorIdOverflow`。
- ActorId 只表示运行时 Actor，不表示配置行、Prefab、ASC 或存档对象。

初始化前推进 ID 是必要规则。Actor 的 `OnAwake` 或 Component 的 `Awake` 可能嵌套创建另一个 Actor；候选 ID 若尚未推进，嵌套创建会得到重复 ID。

## 7. Actor 数据模型

最小结构：

```csharp
internal abstract class Actor
{
    internal ActorId Id { get; }
}

internal sealed class Actor<TData> : Actor
{
    internal TData Data { get; }
}
```

规则：

- Actor 只固定保存 `ActorId`。
- `Actor<TData>` 额外保存创建时传入的只读 `Data` 引用或值。
- Actor 不保存统一 `ConfigId`。
- 如果 `TData` 是配置表行，业务可从 `TData` 自己读取表 ID。
- 如果 `TData` 是组合结构，则不需要伪造配置表 ID。
- ActorModule 只做精确的 `Actor<TData>` 类型查询，不解释数据含义。
- Component 不直接依赖 `Actor<TData>.Data`；业务 Factory 从 `TData` 提取所需配置，再通过 Awake Args 注入 Component。

最后一条用于避免 Component 与某一种 Actor 数据结构重新耦合。例如 Movement Component 接收 `MovementAwakeArgs`，而不是强制把 Owner 转成 `Actor<MonsterTableRow>`。

## 8. Actor 生命周期

Actor 生命周期固定为：

```text
构造
  -> Awake
       -> OnAwake
  -> Tick
       -> OnUpdate
       -> Component IUpdate
  -> Destroy
       -> OnDestroy
       -> Component Destroy
```

建议内部入口与扩展点：

```csharp
internal void Awake();
internal void Tick(float elapseSeconds, float realElapseSeconds);
internal void Destroy();

protected virtual void OnAwake() { }
protected virtual void OnUpdate(
    float elapseSeconds,
    float realElapseSeconds) { }
protected virtual void OnDestroy() { }
```

规则：

- 构造 Actor 后立即由 ActorModule 调用 `Awake()`。
- `Awake()` 成功后才允许 Actor 注册到 ActorModule。
- `OnAwake` 可添加所有 Actor 通用的核心 Component。
- 初始化成功后 Actor 直接参与下一次 ActorModule Update。
- Actor 不恢复公开 `ActorLifecycleState`。
- 死亡、眩晕、禁用、施法等游戏状态不属于 Actor 容器生命周期。

## 9. 私有生命周期控制

Actor 只记录销毁是否已经开始：

```csharp
private bool m_DestroyStarted;
```

规则：

- ActorModule 保证 `Initialize -> 注册 -> Tick -> Destroy` 的合法调用顺序。
- `m_DestroyStarted` 在 Destroy 最开始设置，此后不再恢复为 false。
- `m_DestroyStarted` 只用于禁止 Add 并保证 Destroy 幂等；Tick 通过 Remove 时将快照项置为 null 来跳过已销毁 Component。
- Actor 不额外防御重复 Initialize 或直接 Tick 重入；这些属于调用方代码错误。

该字段不是可供业务切换的 Actor 状态，也不对外表达“存活”或“激活”。Actor 是否仍由模块管理，以 ActorModule 主索引为唯一权威。

## 10. ActorComponent 基类

基础契约：

```csharp
internal abstract class ActorComponent
{
    internal Actor Owner { get; private set; }

    internal void Attach(Actor owner);
    internal void Destroy();

    protected virtual void OnDestroy() { }
}
```

ActorComponent 不提供统一虚 `OnInit` 或虚 `OnUpdate`。初始化和更新通过能力接口选择性启用。

Owner 规则：

1. Actor 创建 Component 后，在调用 Awake 前绑定 Owner。
2. `Awake`、`IUpdate.OnUpdate`、`OnDestroy` 执行期间 Owner 始终有效。
3. `OnDestroy` 返回或抛出后，都在 `finally` 中清空 Owner。
4. 已清空 Owner 的 Component 不得重新 Attach 到另一个 Actor。
5. `Attach` 只允许 Actor 内部调用，并拒绝 null、重复绑定或复用已销毁实例。
6. Component 的 `Destroy` 重入和重复调用幂等。

ActorComponent 当前采用直接构造，不使用 TEngine `MemoryPool`：

- `AddComponent<T>()` 使用 `new T()` 创建组件。
- ActorComponent 通常与 Actor 同生命周期，不属于高频申请和释放对象。
- 不为组件增加 `InstanceId` 或 `ActorComponentRef<TComponent>`。
- 跨帧系统保存 `ActorId`，使用前重新解析 Actor 和当前组件；组件间通过 Owner 按需查询兄弟组件。
- 如果后续性能数据证明组件分配是实际瓶颈，再针对具体组件或完整 Actor 组合设计池化。

## 11. Component 能力接口

```csharp
internal interface IAwake
{
    void Awake();
}

internal interface IAwake<TArg>
{
    void Awake(TArg arg);
}

internal interface IUpdate
{
    void OnUpdate(float elapseSeconds, float realElapseSeconds);
}
```

含义：

- `IAwake`：不需要额外初始化参数。
- `IAwake<TArg>`：需要一个强类型初始化参数。
- `IUpdate`：需要参与 Actor 每次 Tick。

一个 Component 可以同时实现多个能力接口，例如实现 `IAwake<MovementAwakeArgs>` 和 `IUpdate`。接口只描述能力，不参与 Component 身份和查询。

## 12. Awake 参数规则

AddComponent 只提供零参数和一个强类型参数两类初始化形式：

```csharp
TComponent AddComponent<TComponent>();
TComponent AddComponent<TComponent, TArg>(TArg arg);
```

若 Component 需要多个初始化值，应定义单一 Args 结构：

```csharp
internal readonly struct ExampleAwakeArgs
{
    internal ExampleAwakeArgs(int value, object dependency)
    {
        Value = value;
        Dependency = dependency;
    }

    internal int Value { get; }
    internal object Dependency { get; }
}
```

不继续增加 `AddComponent<T, T1, T2>`、`AddComponent<T, T1, T2, T3>` 等重载。这样可以保持 API 面积稳定，并使调用点具有明确参数语义。

`TArg` 是否允许 null 由具体 `Awake(TArg)` 自行校验。Actor 容器不对任意泛型参数做统一 null 假设。

## 13. Component 身份与集合

一个 Actor 对同一具体 Component 类型只能持有一个实例。

建议集合：

```csharp
private readonly Dictionary<Type, ActorComponent> m_ComponentMap;
private readonly List<ActorComponent> m_Components;
private readonly List<ActorComponent> m_ComponentUpdateSnapshot;
```

各集合职责：

- `m_ComponentMap`：以 `typeof(TComponent)` 为 Key 的精确类型索引。
- `m_Components`：记录添加顺序，用于稳定诊断和逆序销毁。
- `m_ComponentUpdateSnapshot`：Actor Tick 时复用的组件快照，避免遍历集合期间修改导致失效。

Actor 不维护独立 IUpdate 列表。组件数量少且生命周期长，Tick 时直接对组件快照执行 Owner 与 `IUpdate` 能力检查，减少集合同步和失效扫描。

Component 的身份永远是添加时的具体 `typeof(TComponent)`：

- 不按接口查询。
- 不按父类查询。
- 不因为一个 Component 实现多个接口而注册多个身份。
- 不允许两个相同具体类型实例同时存在。

## 14. Component API

```csharp
internal TComponent AddComponent<TComponent>()
    where TComponent : ActorComponent, IAwake, new();

internal TComponent AddComponent<TComponent, TArg>(TArg arg)
    where TComponent : ActorComponent, IAwake<TArg>, new();

internal TComponent GetComponent<TComponent>()
    where TComponent : ActorComponent;

internal bool RemoveComponent<TComponent>()
    where TComponent : ActorComponent;
```

返回与失败规则：

- Add 成功返回新挂载的 `TComponent`。
- Add 的重复类型、非法 Actor 状态、Awake 失败或 Awake 后不再挂载均抛异常。
- Get 存在时返回精确类型实例，不存在返回 null。
- Remove 存在时先摘除再销毁并返回 true。
- Remove 不存在返回 false。
- Remove 的 `OnDestroy` 若抛异常，异常继续向上传递；组件仍必须完成摘除和 Owner 清空，此时没有 bool 返回值到达调用方。

Add 失败属于无法构成调用方请求对象的编程或初始化错误，不使用 Result/null 隐藏错误。

## 15. AddComponent 顺序

无参数和有参数重载共享同一条注册事务：

```text
1. 检查 Actor 允许添加
2. 检查具体类型未重复
3. new TComponent
4. Attach Owner
5. 加入 m_ComponentMap
6. 加入 m_Components
7. 调用 Awake 或 Awake(arg)
8. 返回 Component
```

必须先注册再调用 Awake。这样 Awake 内可以：

- 通过 Owner 查询自己。
- 查询已经存在的其他 Component。
- 添加另一个 Component。
- 移除其他 Component。

Awake 正常执行期间不得移除自己。违反该约定属于业务代码错误，Actor 不额外检测。

## 16. Awake 失败回滚

如果 Awake 抛出异常：

```text
从 map 和添加顺序列表摘除
-> 调用该实例 Destroy
-> 继续向上传递异常
```

若回滚调用 `OnDestroy` 也抛出异常，则 OnDestroy 异常按普通 C# 异常传播规则覆盖当前 catch 中尚未重新抛出的 Awake 异常。框架不为两个业务异常额外构造 AggregateException。

## 17. GetComponent 语义

Get 只按具体泛型类型精确查询：

```csharp
MovementComponent movement = actor.GetComponent<MovementComponent>();
```

以下能力不在本阶段提供：

```csharp
actor.GetComponent<IUpdate>();
actor.GetComponent<ActorComponent>();
actor.GetComponentsByInterface<T>();
```

原因不是这些查询永远无用，而是当前没有真实需求。精确类型规则能保持唯一性、返回值和移除语义清晰。

## 18. RemoveComponent 顺序

```text
1. 按具体 Type 查询当前实例
2. 不存在则返回 false
3. 从 m_ComponentMap 摘除
4. 从 m_Components 摘除
5. 调用 Component.Destroy
6. Destroy finally 清空 Owner
7. 返回 true
```

必须先摘除再执行 `OnDestroy`。因此 `OnDestroy` 中：

- Get 自己返回 null。
- 可以添加同类型替代实例，前提是 Actor 没有进入整体销毁。
- 可以移除其他 Component。
- 对自己再次 Remove 返回 false，不会递归销毁。

## 19. 动态结构修改

框架允许在以下回调中同步 Add/Remove：

- Actor.OnAwake。
- Component.Awake。
- Actor.OnUpdate。
- Component.OnUpdate。
- Actor.OnDestroy。
- Component.OnDestroy。

不使用延迟命令队列。每次操作立即修改 Actor 当前集合并立即执行相应生命周期。

边界：

- Actor 整体销毁期间禁止 AddComponent。
- Actor 整体销毁期间允许 RemoveComponent。
- Component 的手动 Remove 所触发的 OnDestroy 可以添加替代 Component，因为 Actor 本身尚未销毁。
- Component 在自己的 OnUpdate 中移除自己时，OnDestroy 会在 OnUpdate 返回前同步执行；业务代码应在 Remove 后结束当前回调，不再访问自身运行状态。
- 框架不尝试检测业务层 Component 的循环添加、循环移除或相互递归，这些属于业务逻辑错误。

## 20. Actor Tick

Actor Tick 顺序：

```text
1. 将 m_Components 复制到 m_ComponentUpdateSnapshot
2. 调用 Actor.OnUpdate(elapseSeconds, realElapseSeconds)
3. 按快照顺序遍历 ActorComponent
4. 组件仍属于当前 Actor 且实现 IUpdate 时调用 IUpdate.OnUpdate
5. finally 清空快照
```

Actor.OnUpdate 先于 Component.OnUpdate，用于 Actor 级调度。当前普通 `Actor<TData>` 可以使用空实现。

## 21. Component 更新快照语义

快照使同一帧的动态修改具有以下确定行为：

- 在 Actor.OnUpdate 或 Component.OnUpdate 中新增的 IUpdate Component，从下一次 Actor Tick 开始更新。
- Component 被移除后 Owner 清空；轮到旧快照引用时通过 Owner 检查跳过。
- 同类型旧实例被移除后又添加新实例，旧实例跳过，新实例下一次 Tick 更新。
- 非 IUpdate Component 进入组件快照但不会收到更新调用。
- Component 更新顺序默认等于成功添加顺序。

快照只复制引用。RemoveComponent 不扫描或修改当前快照；Owner 检查负责拒绝已移除实例，同类型新实例不在本帧快照中，因此不会提前更新。

## 22. Actor Tick 输入与异常

Actor 接收 ActorModule 传入的两种时间：

- `elapseSeconds`：受全局 GameSpeed 影响的逻辑时间。
- `realElapseSeconds`：不受全局 GameSpeed 影响的真实时间。

当前 Actor 没有实体 TimeScale，因此两个参数都原样向 Actor.OnUpdate 和 Component.OnUpdate 分发。后续接入实体 TimeScale 时，只对第一项继续乘算实体倍率，第二项保持不变。

规则：

- `elapseSeconds == 0` 仍然执行 Actor Tick 和 Component Update，使明确使用真实时间的逻辑仍可运行。
- Actor.OnUpdate 或 Component.OnUpdate 抛出的异常向上传递。
- 异常终止当前 Actor 剩余 Component 更新。
- 异常继续终止 ActorModule 本帧后续 Actor 更新。
- Actor Tick 必须在 `finally` 中清空快照。
- Actor 不检测直接 Tick 重入，合法 Tick 入口由 ActorModule 保证。
- 本阶段不捕获并自动销毁发生 Update 异常的 Actor。

## 23. Actor 创建 API

```csharp
Actor<TData> CreateActor<TData>(TData data);
```

前置校验：

- ActorId 分配器不能已溢出。

`TData` 是 ActorModule 不解释的外部载荷，可以为 null。其业务字段是否合法由外部 Factory 或配置层校验。

## 24. Actor 原子创建流程

```text
1. 分配 ActorId，并立即推进全局 ActorId 分配器
2. 构造 Actor<TData>
3. Actor.Awake
4. 注册到主索引和顺序列表
5. 直接返回 Actor<TData>
```

关键规则：

- ActorId 在 `OnAwake` 前永久消耗。
- 初始化失败也不复用 ID。
- Actor 在 OnAwake 成功前不发布到 ActorModule 索引。
- OnAwake/Component.Awake 中可以通过 Owner 使用当前 Actor，但不能通过 ActorModule 查询到尚未注册的自己。
- OnAwake/Component.Awake 中嵌套创建的新 Actor 可以独立完成初始化和注册。
- 嵌套创建时，ActorModule 的稳定顺序以“成功初始化并注册”的实际顺序为准。

## 25. 创建失败

Actor 创建过程不捕获或转换异常：

```text
1. ActorId 耗尽时抛 OverflowException
2. Awake 或索引注册异常原样向上传递
3. ActorModule 不对创建失败对象调用 Destroy
4. 已消耗 ActorId 不回退
```

ActorModule 不记录创建失败日志；异常由具备业务上下文的上层入口统一处理。

## 26. 默认组件规则

Actor.OnAwake 只允许添加满足全部条件的默认 Component：

- 所有 Actor 都需要。
- 属于 ActorModule 核心职责。
- 不读取某一种特定 `TData`。
- 不要求 ActorModule 依赖具体业务系统。

当前阶段可以没有默认 Component。ASC、Movement、Animation、AI、Inventory 都不满足上述边界，由业务 Factory 在 Actor 创建成功后添加。

## 27. 业务 Factory 边界

本阶段不在 ActorModule 中设计或注册 `IActorFactory<TData>`。业务层可以自行实现普通 Factory：

```text
读取/接收 TData
  -> ActorModule.CreateActor(data)
  -> 从 TData 提取各 Component 所需 Args
  -> actor.AddComponent<ComponentA, ArgsA>(argsA)
  -> actor.AddComponent<ComponentB, ArgsB>(argsB)
  -> 返回业务创建结果
```

任一业务 Component 添加失败时，Factory 必须调用：

```csharp
ActorModule.DestroyActor(actor.Id);
```

回滚整个 Actor，避免向运行时留下只完成部分组装的业务实体。Factory 自己决定如何保留原始异常和销毁异常。

## 28. Actor 查询 API

```csharp
bool TryGetActor(ActorId actorId, out Actor actor);
```

规则：

- 非泛型查询返回模块当前注册的 Actor。
- Actor 已从主索引摘除后立即查询失败，即使其 Destroy 回调仍在执行。
- Actor 本身不公开 Registered、Active 或 LifecycleState。

## 29. Actor 收集 API

本阶段不提供全量 Actor 收集接口。当前没有生产消费者；调试器、存档或范围查询出现真实需求后，再按消费者需要设计只读查询，而不是提前泄漏 ActorModule 的内部顺序集合。

## 30. ActorModule 索引

建议保留：

```csharp
private readonly Dictionary<ActorId, Actor> m_Actors;
private readonly List<Actor> m_ActorOrder;
private readonly List<Actor> m_ActorUpdateSnapshot;
```

职责：

- `m_Actors` 是 Actor 是否已注册的唯一权威来源。
- `m_ActorOrder` 保存成功注册顺序。
- `m_ActorUpdateSnapshot` 为每次 Module Update 复用的 Actor 引用快照。

本阶段 ActorModule 不保留：

- `ASCId -> ASC` 索引。
- `ASCId -> ActorId` 索引。
- Definition Provider。
- Movement、View、TimeScale 索引或 Provider。

GAS 和 Movement 的独立实现仍保留，待后续作为业务 Component 接入时再讨论所需解析接口。

## 31. ActorModule Update

TEngine 驱动入口沿用模块实际签名：

```csharp
public void Update(
    float elapseSeconds,
    float realElapseSeconds);
```

ActorModule 将两个时间参数原样传给 Actor。Actor 再将它们传给 Actor.OnUpdate 和实现 IUpdate 的 Component。

流程：

```text
1. Module 非 Active 则返回
2. 校验 elapseSeconds
3. 拒绝 ActorModule Update 重入
4. 复制 m_ActorOrder 到 m_ActorUpdateSnapshot
5. 按快照 ActorId 查询 m_Actors，并校验仍是同一 Actor 引用
6. 仍存在则 actor.Tick(elapseSeconds, realElapseSeconds)
7. finally 清空快照并解除重入标记
```

## 32. Actor 更新快照语义

- Module Update 开始后新创建并注册的 Actor，下一次 Module Update 才参与更新。
- 本帧快照中的 Actor 若在轮到它之前被销毁，则主索引查询或引用校验失败并跳过。
- Actor 在自身 Tick 中被同步销毁，当前回调返回后停止该 Actor 剩余 Component 更新。
- Actor 销毁后即使创建新 Actor，新 Actor 也不会复用旧 ID，不会误命中旧快照项。
- Actor 按成功注册顺序更新，而不是 ActorId 数值排序。

## 33. ActorModule Update 输入规则

- `elapseSeconds` 和 `realElapseSeconds` 均由 GameTime 与 ModuleSystem 保证，ActorModule 不重复校验。
- 两个时间参数均原样向 Actor 和 IUpdate Component 分发，`elapseSeconds == 0` 仍执行整帧更新。
- 非法时间和 Update 重入都属于调用方逻辑错误，ActorModule 不增加恢复或静默跳帧分支。

无效时间跳过时不修改快照，不调用任何 Actor，也不改变 ActorModule 生命周期。

## 34. ActorModule 更新异常

若某个 Actor Tick 抛出异常：

- 异常直接向 ModuleSystem 调用方传播。
- 当前 Actor 的剩余 Component 不再更新。
- 本帧快照中的后续 Actor 不再更新。
- ActorModule 不自动 Destroy 故障 Actor。
- ActorModule 在 `finally` 中清空快照并解除 Update 重入标记。

选择快速暴露异常，是因为单机热更业务阶段需要保留完整堆栈，且当前没有定义 Faulted Actor 的恢复语义。

## 35. 单 Actor 销毁

ActorModule API：

```csharp
bool DestroyActor(ActorId actorId);
```

模块侧顺序：

```text
1. 查询 Actor；ActorId 无效或 Actor 不存在时返回 false
3. 先从 m_Actors 摘除
4. 从 m_ActorOrder 摘除
5. 调用 Actor.Destroy
6. 返回 Success
```

必须先从 Module 索引摘除再执行 Actor 生命周期。这样销毁回调中通过 ActorModule 查询当前 Actor会失败，也不会发生销毁重入时再次命中同一实例。

若 Actor.Destroy 抛出 AggregateException，Actor 已经从 Module 摘除，异常继续向上传递，不返回 Success。

## 36. Actor.Destroy 顺序

```text
1. 若正在销毁或已经销毁，直接返回
2. 将 m_DestroyStarted 设置为 true
3. 调用 Actor.OnDestroy
4. 持续获取 m_Components 当前最后一个实例
5. 先从所有集合摘除
6. 调用 Component.Destroy
7. 直到组件集合为空
8. finally 标记 destroyed，解除 destroying
9. 若收集到异常，抛 AggregateException
```

规则：

- Actor.OnDestroy 执行时，可以查询和 Remove 当前 Component。
- Actor.OnDestroy 执行时不能 Add，因为 Actor 已进入整体销毁。
- 剩余 Component 按添加顺序逆序销毁。
- 使用“持续取当前末尾”而不是固定销毁快照，以兼容 OnDestroy 中同步移除其他 Component。
- 一个 Component 销毁异常不能阻止剩余 Component 清理。
- Actor.OnDestroy 与所有 Component.OnDestroy 异常全部收集，清理完成后统一抛出 AggregateException。
- Destroy 重入或重复调用直接返回。

## 37. Tick 中销毁 Actor

允许 Actor 或 Component 在 Tick 中调用 ActorModule.DestroyActor 销毁当前 Actor。

时序：

```text
Component.OnUpdate
  -> ActorModule.DestroyActor(owner.Id)
       -> Module 索引立即摘除
       -> Actor.Destroy 同步执行
  -> 返回 Component.OnUpdate
  -> Actor.Tick 检测 m_DestroyStarted
  -> 停止后续 Component 更新
```

触发销毁的回调在调用 DestroyActor 后不应继续访问自身或兄弟 Component。框架保证停止后续调度，但不能阻止当前方法中的业务代码继续执行。

## 38. DestroyAllActors

```csharp
void DestroyAllActors();
```

规则：

- 按 `m_ActorOrder` 逆序销毁。
- 每个 Actor 都先从 Module 索引和顺序列表摘除，再调用 Destroy。
- 一个 Actor 销毁异常不能阻止其他 Actor 销毁。
- 收集全部 Actor 销毁异常，所有清理完成后抛 AggregateException。
- 在 ActorModule Update 中允许调用 DestroyAllActors。
- 调用后本帧 Actor Update 快照中的后续 Actor 均查询失败并跳过。

## 39. ActorModule Shutdown

Shutdown 规则：

- 幂等。
- ActorModule Update 执行期间禁止调用 Shutdown，违反时抛 `InvalidOperationException`。
- 非 Update 期间先调用整体 Actor 清理。
- 即使 Actor 销毁出现异常，也必须在 finally 中清空索引并将 Module 标记为 Shutdown。
- 所有 Actor 清理完成后，若存在异常则聚合抛出。
- Shutdown 后 Create、查询和更新均不能继续产生运行时对象或 Tick。

`DestroyActor` 和 `DestroyAllActors` 允许在 Update 中调用；`Shutdown` 不允许。Shutdown 涉及 Module 自身状态切换，不应在其更新栈内部重入。

## 40. ActorModule API 汇总

```csharp
internal interface IActorModule
{
    Actor<TData> CreateActor<TData>(TData data);

    bool TryGetActor(
        ActorId actorId,
        out Actor actor);

    bool DestroyActor(ActorId actorId);

    void DestroyAllActors();
}
```

Actor 的 Component API 由 Actor 自身提供，不上提到 ActorModule。ActorModule 不充当 Component Service Locator。

## 41. 异常策略汇总

### 41.1 直接抛出

- 重复 Add 同类型 Component。
- Actor 销毁期间 Add。
- Awake 失败。
- Awake 返回后新实例已不再挂载。
- Actor 或 ActorModule Update 重入。
- Actor/Component Update 业务异常。
- 非法内部索引不变量。

### 41.2 返回 null/false

- GetComponent 不存在返回 null。
- RemoveComponent 不存在返回 false。
- TryGetActor 不存在返回 false。
- DestroyActor 使用无效 ActorId 或找不到 Actor 时返回 false。

### 41.3 聚合异常

- Actor.OnDestroy 或多个 Component.OnDestroy 失败。
- DestroyAllActors 中多个 Actor 销毁失败。
- Shutdown 清理多个 Actor 失败。

清理异常不得覆盖导致清理发生的原始异常。

## 42. 目录规划

ActorModule 核心新增或修改：

```text
Assets/GameScripts/HotFix/GameLogic/Module/CombatModule/ActorModule/
  ActorModule.cs
  IActorModule.cs
  Actor/
    Actor.cs
    ActorId.cs
  Components/
    ActorComponent.cs
    IAwake.cs
    IUpdate.cs
```

可根据现有文件粒度把 `IAwake` 与 `IUpdate` 放在同一生命周期契约文件中，但职责必须保持上述边界。

业务 Component 的目标位置示例：

```text
Assets/GameScripts/HotFix/GameLogic/Combat/
  GAS/
  Movement/
  Animation/
  Actor/
```

本阶段不执行旧 GAS/Movement 目录迁移，以免把容器重构扩大为无关的目录调整。

## 43. 命名空间

命名空间最多保持三层业务语义，不随物理子目录继续加深：

```csharp
namespace GameLogic.Combat.Actor
```

未来具体 GAS、Movement、Animation Component 分别使用既有三层命名空间，例如：

```csharp
namespace GameLogic.Combat.GAS
namespace GameLogic.Combat.Movement
namespace GameLogic.Combat.Animation
```

### 43.1 字段命名

- 私有实例字段使用 `m_PascalCase`，例如 `m_DestroyStarted`。
- 私有静态字段使用 `s_PascalCase`，例如 `s_NextActorId`。
- 常量使用 `PascalCase`。
- 参数和局部变量使用 `camelCase`。
- 本阶段先统一 Actor、ActorComponent 和 ActorModule，其他 Combat 代码在后续 Review 时处理。

## 44. 实现步骤

建议按以下顺序实现，避免同时破坏 Module 和 Component 两侧：

1. 新增 `IAwake`、`IAwake<TArg>`、`IUpdate` 和 `ActorComponent`。
2. 在 Actor 中实现 Component 索引、Add/Get/Remove 和失败回滚。
3. 在 Actor 中实现 Initialize、Tick、Destroy 与动态修改语义。
4. 调整 ActorModule 创建顺序：先消耗 ID、初始化成功后注册。
5. 为 ActorModule 增加 Update 快照和时间输入校验。
6. 调整 DestroyActor、DestroyAllActors、Shutdown 的摘除顺序与异常聚合。
7. 收缩 ActorModule 查询接口，只保留 ActorId 非泛型查询。
8. 更新和补充测试。
9. 运行 ActorModule 定向测试及 GameLogic 全量编译回归。

## 45. 测试计划

### 45.1 Actor 数据与身份

- `CreateActor<TData>` 原样保存引用类型 Data。
- `CreateActor<TData>` 原样保存值类型 Data。
- null 引用数据返回 InvalidData。
- 创建失败后的 ActorId 不复用。
- 初始化中嵌套创建得到不同 ActorId。

### 45.2 Component 基础 API

- 无参数 Add 调用 `IAwake.Awake` 并返回同一实例。
- 有参数 Add 把 Args 原样传给 `IAwake<TArg>`。
- Awake 前 Owner 已绑定。
- Get 只按精确具体类型命中。
- 重复具体类型 Add 抛异常。
- Remove 不存在返回 false。
- Remove 存在先摘除，再执行 OnDestroy。
- OnDestroy 期间 Owner 有效，完成后 Owner 清空。
- 同一 Component 不会 Attach 第二次或跨 Actor 复用。
- 移除后重新添加同类型 Component 会创建新实例，不复用已销毁对象。

### 45.3 Awake 动态操作与回滚

- Awake 可以查询自己。
- Awake 可以添加其他 Component。
- Awake 可以移除其他 Component。
- Awake 抛异常时从全部集合移除并销毁。
- Awake 正常执行期间不允许移除自己，该约束由业务代码遵守。

### 45.4 IUpdate 与 Actor 快照

- 未实现 IUpdate 的 Component 不更新。
- IUpdate Component 按添加顺序更新。
- Actor.OnUpdate 先于 Component 更新。
- Update 中新增 Component 下一 Tick 才更新。
- Update 中移除尚未轮到的 Component，本 Tick 跳过。
- Update 中移除并重加同类型时，旧实例跳过，新实例下一 Tick 更新。
- Component 自移除会同步 OnDestroy，Actor 停止再次调度它。
- elapseSeconds 为 0 时仍更新，并原样传递 realElapseSeconds。

### 45.5 ActorModule 更新快照

- Actor 按成功注册顺序更新。
- Update 中创建 Actor 下一帧才更新。
- Update 中销毁尚未轮到的 Actor，本帧跳过。
- Actor 在自身 Tick 中销毁后停止剩余 Component 更新。
- Actor Update 异常终止本帧后续 Actor，但 Module 下一帧可再次进入 Update。
- ActorModule Update 重入抛异常。

### 45.6 销毁与异常

- Actor.OnDestroy 先于剩余 Component 销毁。
- Component 按添加顺序逆序销毁。
- Actor.OnDestroy 可 Remove Component。
- Actor 整体销毁期间 Add 抛异常。
- 手动 Remove 的 OnDestroy 可添加同类型替代 Component。
- DestroyActor 先从 Module 索引摘除。
- Destroy 重入和重复调用幂等。
- 一个 Component OnDestroy 抛异常不阻止其他 Component 清理。
- DestroyAllActors 一个 Actor 失败不阻止其他 Actor 清理。
- Shutdown 即使清理失败也进入最终关闭状态。
- Update 中 Shutdown 被拒绝。

### 45.7 回归

- ActorModule 既有创建、查询和销毁结果语义未被意外改变。
- GAS、Movement、Input、Hotbar 的独立代码仍可编译。
- 不在本阶段强行恢复 Actor 对 GAS/Movement/View 的引用。
- Unity 热更程序集成功重载。

## 46. 验收标准

满足以下条件才认为 S3-C 实现完成：

1. Actor 只固定保存 ActorId，`Actor<TData>` 只额外保存 Data。
2. Actor 不再依赖统一 ActorDefinition、ConfigId、ASC、Movement 或 View。
3. Actor 可以通过精确泛型 API管理唯一具体类型 Component。
4. Awake 替代 Component.OnInit，并支持零参数或单 Args 参数。
5. 只有 IUpdate Component 被 Actor 逐帧驱动。
6. 生命周期内同步 Add/Remove 的本帧语义全部由测试固定。
7. 创建失败不会发布半初始化 Actor，已消耗 ID 不回退。
8. 单体和整体销毁即使出现异常也完成剩余清理。
9. ActorModule 和 Actor 的更新快照不会误更新已销毁或已替换实例。
10. 所有旧独立系统继续编译，但未被提前耦合回 Actor。

## 47. 已确认规则汇总

- ActorModule -> Actor -> ActorComponent 构成唯一生命周期驱动链。
- Actor 只保留 ActorId；Actor<TData> 只读保存外部定义的 Data。
- Actor 不保留 ConfigId，也不解释 TData。
- 不设计 ActorDefinition Provider 泛型化，也不设计 Module 内 Factory 注册。
- 一个 Actor 同一具体类型只能有一个 Component。
- Component 按精确具体类型查询。
- Add 成功返回 T，失败抛异常。
- Get 不存在返回 null，Remove 不存在返回 false。
- Component 使用 IAwake 或 IAwake<TArg> 初始化，不保留 Component.OnInit。
- 多参数统一封装为单个 Args struct。
- 只有实现 IUpdate 的 Component 参与逐帧更新。
- Awake 前绑定 Owner，OnDestroy 后 finally 清空 Owner。
- Add 先注册再 Awake；Remove 先摘除再 OnDestroy。
- 生命周期函数中允许同步 Add/Remove，不使用延迟命令队列。
- Actor 整体销毁期间禁止 Add、允许 Remove。
- 更新使用快照，新对象下一帧更新，已移除旧对象本帧跳过。
- Actor 初始化成功后才注册，ActorId 在 OnAwake 前永久消耗。
- 业务 Factory 负责从 TData 提取配置并组合业务 Component。
- DestroyActor 先摘除 Module 索引，再执行 Actor.Destroy。
- Actor.OnDestroy 先执行，剩余 Component 按添加逆序销毁。
- 销毁异常聚合，不能阻断其余清理。
- Actor 不恢复公开 LifecycleState，只保留 `m_DestroyStarted`。
- ActorComponent 直接构造，不进入 MemoryPool，不使用 InstanceId 或 ActorComponentRef。
- Actor 只维护组件索引、添加顺序和单个组件更新快照，不维护独立 IUpdate 集合。
- ActorModule 只提供 ActorId 非泛型查询，不提供类型化查询或全量收集。
- ActorModule 以 Actor 引用保存稳定顺序和更新快照，私有索引不变量不增加恢复分支。
- ActorModule 不保存 Active 或 Updating 状态；ModuleSystem 调用纪律不由 ActorModule 兜底。
- ActorModule 直接返回创建的 Actor，TData 可以为 null；创建异常不捕获、不记录、不转换。
- DestroyActor 返回 bool，不再提供创建或销毁结果包装。
- 本阶段不讨论 ASC TimeScale、Movement、View 或 Input 的重新接入。

## 48. 实现记录

### 48.1 已实现内容

- 新增 `ActorComponent`、`IAwake`、`IAwake<TArg>` 和 `IUpdate` 核心契约。
- Actor 完成精确类型 Component 容器、初始化事务、更新快照和逆序销毁。
- ActorComponent 使用直接构造，不接入 MemoryPool；组件移除后不复用实例。
- AddComponent 完成先注册后 Awake、失败回滚、Owner 清理和同类型替换保护。
- ActorModule 实现 TEngine `IUpdateModule`，按成功注册顺序驱动 Actor。
- ActorModule 直接完成 ActorId 分配、Actor 构造、Awake 和注册，不处理创建失败回滚。
- ActorModule 完成单体销毁、整体销毁和 Shutdown 清理；销毁异常直接向上传递。
- Actor 与 ActorModule 的更新集合已收缩为单快照模型。
- ActorModule 已删除类型化查询、全量收集和私有索引损坏恢复分支。
- ActorModule 已删除 Active、Updating 状态及其生命周期防御分支。
- GAS、Movement、Input、Hotbar 保持独立，未在本阶段重新接入 Actor。

### 48.2 测试与验证

- `GameLogic.csproj` 编译通过。
- `GameLogic.Combat.EditModeTests.csproj` 在 warnings-as-errors 下以 0 warning、0 error 编译通过。
- Actor 命名空间定向测试当前为 38 项；使用 Unity 2022.3.62f2 自带 Mono 执行，38/38 通过。
- 已删除类型化查询、全量收集和无效 Module 生命周期调用测试，并以“移除后重新添加同类型会创建新实例”替换池复用用例。
- 定向测试覆盖 Component Add/Get/Remove、直接构造、Awake 回滚、动态替换、Actor/Module 更新快照、Tick 内销毁和逆序销毁。
- 当前 Unity Editor 持有项目锁，未启动第二个批处理 Editor；仍需在现有编辑器的原生 EditMode Test Runner 中做最终确认。

## 49. ActorModule 生命周期防御收缩决策

- `ActorModule` 仅负责 Actor 的创建、索引、更新和销毁，不负责校验 `ModuleSystem` 的调用纪律。
- `OnInit`、`Update` 和 `Shutdown` 只允许由 `ModuleSystem` 按合法顺序驱动。
- `ModuleSystem.Update` 递归、Update 期间 Shutdown、重复初始化和 Shutdown 后继续使用旧模块引用均属于调用方逻辑错误。
- ActorModule 不再为上述错误调用维护 Active、Updating 状态，也不定义恢复、忽略或结构化失败行为。
- ActorModule 不再提供创建或销毁结果类型；ActorId 溢出直接抛异常，销毁目标不存在返回 false。

## 50. ActorResult 删除决策

- 删除 `ActorResult.cs`，不再定义 ActorCreateResult、ActorCreateError、ActorDestroyResult 或 ActorDestroyError。
- CreateActor 成功时直接返回 `Actor<TData>`；TData 可以为 null。
- ActorId 耗尽、Awake 或注册失败时异常原样向上传递，ActorModule 不记录日志，也不执行失败回滚。
- DestroyActor 返回 bool；ActorId 无效或目标不存在返回 false，成功销毁返回 true。

## 51. ActorModule 辅助层收缩

- 删除默认值为 0 的 Priority 覆盖，直接使用 Module 基类默认实现。
- DestroyActor 直接摘除 Actor 索引和顺序记录，不保留 DestroyActorCore。
- DestroyAllActors 按逆序直接销毁 Actor，不捕获或聚合销毁异常，也不保留 AddException 或 DestroyAllActorsCore。
- Shutdown 直接调用 DestroyAllActors，不重复维护集合清理分支。
- 上述实现依赖 Actor 私有索引始终一致，并继续把 Update 期间 Shutdown 视为调用方逻辑错误。

## 52. ActorViewComponent 接入决策

- ActorViewComponent 继承 ActorComponent，通过 `IAwake<GameObject>` 接收已经实例化的 View 根对象。
- View 的资源加载和实例化由外部 Factory 或 Spawner 完成，ActorModule 不感知 View。
- ActorViewComponent 只保存 ViewObject，并提供对应 Transform；不实现 IUpdate。
- 传入 ViewObject 后，其生命周期由 ActorViewComponent 接管。
- 移除 ActorViewComponent 或销毁 Actor 时，组件调用 `UnityEngine.Object.Destroy` 销毁 ViewObject，并立即清空内部引用。
- View 替换使用 RemoveComponent 后重新 AddComponent，不增加 Bind、Replace、Unbind、BindingHandle 或 Result 接口。
- 第一版不增加 ActorView MonoBehaviour，不反向监听外部 GameObject 销毁，也不接入 Movement、CharacterController、Animator 或资源模块。
- 本节取代 S3-B 中由 ActorModule 管理 IActorView BindingHandle 的旧方案。

## 53. Unity ActorRoot 接入决策

本节是 Actor Unity 场景身份的新决策，取代本文前面“Actor 只固定保存 ActorId”的对应限制，但不改变 Actor 不直接引用具体业务 Component 的原则。

### 53.1 ActorModule Root

- ActorModule 仍然是普通 TEngine Module，不增加 MonoBehaviour 代理。
- ActorModule.OnInit 创建名为 `[ActorModule]` 的 GameObject 根节点。
- PlayMode 下 ActorModule Root 使用 `DontDestroyOnLoad`，生命周期与 ActorModule 一致。
- ActorModule.Shutdown 先销毁全部 Actor，再销毁 ActorModule Root。
- ActorModule Root 只用于场景层级组织和生命周期所有权，不承载业务 Component。

### 53.2 创建接口与默认 Pose

IActorModule 和 ActorModule 提供以下创建接口：

```csharp
Actor<TData> CreateActor<TData>(TData data);
Actor<TData> CreateActor<TData>(TData data, Vector3 position);
Actor<TData> CreateActor<TData>(TData data, Vector3 position, Quaternion rotation);
Actor<TData> CreateActor<TData>(TData data, Pose pose);
```

- 只传 data 时使用 `Pose.identity`。
- 只传 position 时使用该世界位置和 `Quaternion.identity`。
- position + rotation 和 Pose 重载使用调用方传入的完整世界姿态。
- 前三个重载只负责参数转换，实际创建统一进入 Pose 重载。
- TData 继续允许为 null，ActorModule 不解释 TData。
- Actor 构造函数只接收 ActorId 和 TData，不传入 GameObject、Transform 或 Pose。
- Actor.Awake 无参数，并在内部创建名为 `Actor_{ActorId.Value}` 的 ActorRoot；localScale 固定为 Vector3.one。
- ActorRoot 创建完成后调用 Actor.OnAwake；此时 ActorRoot 尚未挂到 ActorModule Root，也尚未应用创建接口传入的 Pose。
- Actor.Awake 返回后，ActorModule 依次调用 Actor.SetParent 和 Actor.SetPose，再把 Actor 注册到模块索引。
- Awake 异常不捕获、不回滚，也不转换异常；异常发生时不会继续设置 Parent、Pose 或注册 Actor。
- 显式传入 default(Pose) 时不做修正；非法 Pose 属于调用方逻辑错误。

### 53.3 ActorRoot 能力面

- Actor 直接持有自己的 ActorRoot，但不向 Component 暴露 Root GameObject 或 Transform。
- Actor 当前只提供 `SetParent`、`SetPosition`、`SetRotation`、`SetPose` 和 `AttachChild` 五个按需操作。
- SetParent 只由 ActorModule 在创建流程中使用，把 ActorRoot 挂到 ActorModule Root。
- SetPosition 和 SetRotation 修改 ActorRoot 的世界位置和旋转。
- SetPose 一次设置 ActorRoot 的世界位置和旋转，由 ActorModule 的 Pose 创建入口使用。
- AttachChild 只把目标 Transform 挂到 ActorRoot，不修改子对象的本地位置、旋转或缩放。
- 不暴露 ActorRoot GameObject 或 Transform，也不增加 Position/Rotation 读取属性、Translate、Rotate 或通用 Unity Component 查询接口。
- 后续只有出现明确生产消费者时才扩展 ActorRoot 操作面。

### 53.4 ActorView 与销毁

- ActorViewComponent.Awake 通过 Owner.AttachChild 将 View 挂到 ActorRoot，并由自身把 localPosition 归零、localRotation 设为 Quaternion.identity；Actor 不替 View 决定本地姿态。
- ActorRoot 的 Transform 是当前唯一位置与旋转权威，View 依靠 Unity 父子层级自动跟随。
- 移除 ActorViewComponent 时仍只销毁 ViewObject，不影响 ActorRoot。
- 销毁 Actor 时先执行 Actor 和所有 ActorComponent 的销毁流程，最后销毁 ActorRoot。
- 本轮不修改 MovementComponent 或 CharacterControllerDriver；MoveComponent 重新接入 ActorComponent 时只使用真实需要的 ActorRoot 操作。

## 54. MovementComponent 最小接入决策

本节取代 S3-B 中 Movement 的 Driver、CharacterController、跳跃、重力、锁、自动朝向和 Result 设计，也取代 53.3 中“不增加 Position 读取属性”的阶段性限制。

- `MovementComponent` 继承 `ActorComponent`，实现 `IAwake<MovementDefinition>` 和 `IUpdate`，通过 `Actor.AddComponent<MovementComponent, MovementDefinition>` 动态组合。
- `MovementDefinition` 当前只保存 `MoveSpeed`，不增加校验器或 Result 类型。
- `SetMoveIntent(Vector3)` 直接保存调用方传入值，不归一化、不限幅、不投影 Y 轴，也不返回 Result。
- 每帧只使用 `elapseSeconds` 计算位移：`MoveIntent * MoveSpeed * elapseSeconds`；`realElapseSeconds` 保持接口签名但不参与移动。
- Actor 新增只读 `Position`，Movement 读取当前位置后调用 `Owner.SetPosition` 写回，不在组件内复制位置状态。
- Movement 不依赖 ActorView；没有 View 或 View 尚未加载时，ActorRoot 仍可正常移动。
- View 挂载后依靠 ActorRoot 父子层级自动跟随，不需要 Movement 与 ActorView 相互引用或逐帧同步。
- 移除 MovementComponent 后立即停止后续移动，不维护独立 Active、Shutdown 或 Driver 状态。
- 当前最小版本不包含 CharacterController、碰撞、重力、跳跃、Grounded、加速度、Movement Lock 或自动朝向；这些能力等专门设计后再扩展。
