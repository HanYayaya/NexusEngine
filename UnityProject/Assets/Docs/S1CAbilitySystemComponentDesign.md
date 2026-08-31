# S1-C GAS 运行时身份与最小 ASC 容器详细设计

> 文档状态：代码已实现，等待 Unity EditMode 验证
>
> 上级设计：[首个垂直切片详细设计](FirstVerticalSliceDetailedDesign.md)
>
> 前置任务：[S1-A Attribute 与 Modifier 设计](S1AAttributeModifierDesign.md)、[S1-B GameplayTag Core 详细设计](S1BGameplayTagDesign.md)
>
> 本文档只定义 GAS 运行时身份、Handle 归属、ASC 创建与生命周期边界，不实现 Ability、GameplayEffect 或 GameplayCue 业务。

## 1. 任务目标

在现有 Attribute 和 GameplayTag Core 之上建立最小 `AbilitySystemComponent`，使每个 Actor 拥有一个可识别、可查询、可 Tick、可确定清理的 GAS 运行时容器。

本阶段需要解决以下基础问题：

1. 不同 ASC 产生的运行时对象如何避免 Handle 冲突和误操作。
2. ASC 的 ID 由谁创建，生命周期由谁管理。
3. AttributeSet 和 GameplayTagContainer 如何被 ASC 独占并隐藏可变接口。
4. Actor、ASC 与 TEngine Module 的更新边界如何保持单向。
5. Actor 销毁时如何拒绝新命令并确定性清理运行时状态。
6. 后续 Ability、Execution 和 GameplayEffect 如何在不依赖静态全局表的情况下解析 ASC。

核心边界如下：

```text
ActorModule
  -> Actor
      -> AbilitySystemComponent
          -> AttributeSet
          -> GameplayTagContainer
          -> future AbilitySpec records
          -> future AbilityExecution records
          -> future ActiveGameplayEffect records
```

ASC 是 Actor 持有的纯 C# 功能组件，不是 TEngine Module，也不继承 `MonoBehaviour`。

## 2. 本任务范围

### 2.1 包含

- ASC 身份 `long`。
- `AbilitySpecHandle`。
- `AbilityExecutionId`。
- `ActiveGameplayEffectId`。
- Handle 的 `OwnerId + LocalValue` 值语义。
- ASC ID 与各类 LocalValue 的分配规则。
- `AbilitySystemComponentState` 生命周期状态。
- `AbilitySystemComponent.Create(...)` 原子工厂。
- ASC 独占 `AttributeSet` 和 `GameplayTagContainer`。
- Attribute 和 GameplayTag 的只读 ASC 查询入口。
- `Tick(float deltaTime)` 驱动边界。
- 幂等 `Shutdown()` 和确定性清理顺序。
- ASC 直接由 Actor 持有，不在 GAS Core 提供跨 Actor 查找接口。
- 创建、关闭、错误分支和基础身份语义的 EditMode 测试。

### 2.2 不包含

- AbilityDefinition、AbilitySpec 记录及授予/移除流程。
- AbilityExecution 状态机、阶段、Task、Commit 和打断。
- GameplayEffect Definition、Spec、ActiveGameplayEffect 记录和 Modifier 应用。
- GameplayCue Handle、动画 Handle、Hotbar Handle 或 Actor Handle。
- Attribute/Tag 公共变化事件和 TEngine `GameEvent` 桥接。
- GameplayEffect、Ability 或调试命令的 Attribute/Tag 写入 API。
- ActorModule、Actor 注册表和跨 Actor 目标查找的具体实现。
- 对象池、存档、网络复制、线程安全和 Runtime Debugger。
- Luban 配置和生成代码。

本阶段定义未来三类业务 Handle，但不提供脱离业务对象的公开分配方法。对应记录和命令在后续阶段实现。

## 3. 核心职责边界

### 3.1 ASC 是 ActorComponent，不是 Module

```text
RootModule
  -> ModuleSystem.Update(elapseSeconds, realElapseSeconds)
  -> ActorModule.Update
  -> Actor.Tick(elapseSeconds)
  -> ASC.Tick(entityDeltaTime)
```

规则：

- `ActorModule` 是 TEngine 更新入口和 Actor 管理器。
- 每个 Actor 创建并独占一个 ASC。
- ASC 不向 `ModuleSystem` 注册，不自行寻找 Actor，也不遍历其他 ASC。
- ASC 不依赖具体 `Actor`、`ActorModule`、移动或动画类型。
- Actor 先关闭 ASC，再销毁移动、动画和其他表现组件。
- 不创建隐藏的 GAS Host GameObject。

### 3.2 ASC 独占可变运行时容器

每个 ASC 创建并独占：

```text
一个 AttributeSet
一个 GameplayTagContainer
未来各自的 AbilitySpec / Execution / ActiveEffect 记录表
```

规则：

- 不允许两个 ASC 共享 `AttributeSet` 或 `GameplayTagContainer`。
- 多个 ASC 可以共享同一个已经 Seal 的只读 `GameplayTagRegistry`。
- ASC 不向外返回可变容器引用。
- 外部只能通过 ASC 的只读查询或具有业务语义的命令访问状态。
- 后续 Attribute 和 Tag 修改只能通过 ASC、GameplayEffect 或 Ability 生命周期进入，不能绕过 ASC 直接操作底层容器。

### 3.3 本阶段不提前开放底层写接口

S1-C 不为了测试而公开以下接口：

```text
SetBaseValue
AddModifier
RemoveModifier
AddTag
RemoveTag
AllocateAbilitySpecHandle
AllocateAbilityExecutionId
AllocateActiveGameplayEffectId
```

创建时的 Attribute 注册由 ASC 工厂内部完成。后续业务阶段再增加 Effect、Ability 等命令入口，并由 ASC 在内部调用现有容器写接口。

## 4. 运行时身份模型

### 4.1 ASC 身份 ID

ASC 身份直接使用 `long`，与 `Entity.InstanceId` 保持一致：

```csharp
internal long Id { get; }
```

规则：

- `0` 为无效 ID。
- 使用 Entity 的单调递增 `long` 实例 ID。
- 有效值从 `1` 开始。
- 已经发放的值不回收、不复用。
- 不公开 Reset API，测试不能依赖某个 ASC 获得固定数值。
- Domain Reload 后静态计数允许重新从初始状态开始，因为旧 ASC 已经全部销毁。
- ASC ID 仅用于当前运行时，不进入存档，也不作为跨启动稳定身份。
- `0` 和负数均视为无效。
- ID 的创建逻辑只负责读取 Entity 身份，不负责注册表或生命周期管理。

只有 ASC/Entity 生命周期可以产生新的 ID。其他模块只读取 `asc.Id`，不得自行伪造有效 ASC ID。

### 4.2 外部 Handle 结构

初期定义三种彼此独立的只读结构：

```csharp
internal readonly struct AbilitySpecHandle
    : IEquatable<AbilitySpecHandle>
{
    internal long OwnerId { get; }
    internal ulong LocalValue { get; }
    internal bool IsValid { get; }
}

internal readonly struct AbilityExecutionId
    : IEquatable<AbilityExecutionId>
{
    internal long OwnerId { get; }
    internal ulong LocalValue { get; }
    internal bool IsValid { get; }
}

internal readonly struct ActiveGameplayEffectId
    : IEquatable<ActiveGameplayEffectId>
{
    internal long OwnerId { get; }
    internal ulong LocalValue { get; }
    internal bool IsValid { get; }
}
```

不使用统一的 `Handle<T>` 泛型。原因是三类身份具有不同生命周期、错误类型和业务语义，独立类型可以阻止误传，也便于后续分别扩展调试信息。

### 4.3 IsValid 语义

```text
IsValid = OwnerId > 0 && LocalValue != 0
```

`IsValid` 只表示结构有效，不表示：

- Owner ASC 仍然存在。
- Owner ASC 仍为 Active。
- 对应 AbilitySpec、Execution 或 ActiveGameplayEffect 记录仍然存在。
- Handle 当前仍可执行任何命令。

对象是否存活必须由所属 ASC 的记录表判断。

### 4.4 相等、哈希与日志

- 相等比较同时比较 `OwnerId` 和 `LocalValue`。
- 不同 Handle 类型之间不能比较或隐式转换。
- Handle 不与 `ulong` 隐式转换。
- `GetHashCode` 必须同时包含 Owner 和 LocalValue。
- 默认值可以安全比较、作为失败结果返回。
- `ToString` 应同时包含类型、Owner 和 LocalValue，便于日志定位。
- 日志格式不是存档或序列化协议，不承诺跨版本稳定。

## 5. Handle 分配与归属

### 5.1 独立 LocalValue 计数器

每个 ASC 为每种业务身份维护独立计数器：

```text
NextAbilitySpecLocalValue
NextAbilityExecutionLocalValue
NextActiveGameplayEffectLocalValue
```

规则：

- 每种计数从 `1` 开始。
- 不同类型可以出现相同 LocalValue，因为类型和 Owner 都不同。
- LocalValue 不回收、不复用。
- 删除记录和 `Shutdown` 都不回退计数器。
- 某一类计数器溢出只阻止该类新对象创建，不影响已有对象。
- 每类溢出通过对应业务 Result/Error 返回，不使用全局 `GasError`。

### 5.2 Handle 只能随业务对象成功创建

禁止提供脱离记录的 Handle 分配 API：

```text
错误：先 AllocateHandle，再尝试创建对象
正确：完整校验 -> 创建记录 -> 分配并绑定 Handle -> 返回成功对象
```

后续业务对象创建失败时：

- 不返回有效 Handle。
- 不插入部分记录。
- 不消耗可观察的业务 Handle 值。

S1-C 只建立结构和计数器归属，不创建空 AbilitySpec、空 Execution 或空 ActiveGameplayEffect 作为占位数据。

### 5.3 Owner 校验顺序

ASC 在 Active 状态下接收 Handle 命令时，统一按以下顺序校验：

```text
Handle 结构是否有效
  -> OwnerId 是否等于当前 ASC.Id
  -> 对应记录是否存在
  -> 业务状态是否允许当前操作
```

结果语义：

- 结构无效：对应操作的 `InvalidHandle`。
- Owner 不匹配：对应操作的 `WrongOwner`。
- Owner 正确但记录不存在：对应操作的 `NotFound`。
- ASC 已进入 `ShuttingDown` 或 `Shutdown`：`ComponentShutdown` 优先，拒绝继续解析旧 Handle。

不同业务操作使用独立 Result/Error，例如 AbilitySpec、Execution 和 GameplayEffect 各自定义错误，不共享全局错误枚举。

## 6. ASC 查找边界

### 6.1 不提供静态全局表

ASC 不维护以下结构：

```csharp
static Dictionary<long, AbilitySystemComponent>
```

原因：

- 静态表会把 Actor 注册、场景退出和 Domain Reload 生命周期泄漏到 GAS Core。
- ASC ID 唯一性与 ASC 是否仍存在是两个不同问题。
- 单元测试需要显式提供上下文，不能依赖残留全局状态。

### 6.2 ASC 所有权边界

- ASC 直接挂载在 Actor 上，由 Actor 负责持有和销毁。
- GAS Core 不维护 `ASCId -> ASC` 全局字典，也不提供 Resolver 接口。
- 需要跨 Actor 选择目标时，由上层 Targeting/Actor 逻辑直接提供仍有效的目标 Actor 或 ASC。
- ASC 进入 Shutdown 后，Actor 持有的引用立即视为不可用。

## 7. ASC 原子创建

### 7.1 工厂接口

```csharp
internal static AbilitySystemComponent Create(
    GameplayTagRegistry tagRegistry,
    IReadOnlyList<IAttributeDefinition> attributeDefinitions);
```

输入规则：

- `tagRegistry` 不能为 `null`，并且必须已经 Seal。
- ASC 保存共享的只读 Registry 引用，不复制 Registry。
- `attributeDefinitions` 不能为 `null`，但允许为空集合。
- ASC Core 不硬编码要求 `Health`、`Mana` 或 `TimeScale`。
- Actor 的 Definition Provider 决定注册哪些 Attribute。
- 初始 BaseValue 使用每个 `AttributeDefinition.DefaultBaseValue`。
- 不在本阶段增加第二套初始值覆盖参数。

### 7.2 创建顺序

```text
校验 tagRegistry 非空且已 Seal
  -> 校验 attributeDefinitions 非空引用
  -> 创建临时 GameplayTagContainer
  -> 创建临时 AttributeSet
  -> 按输入顺序注册全部 AttributeDefinition
  -> 验证临时容器构建全部成功
  -> 读取 Entity.InstanceId 作为 ASC 身份
  -> 创建 Active 状态 ASC 并接管临时容器
  -> 返回已初始化的 ASC
```

任何步骤失败时直接抛出参数或初始化异常：

- 不返回半初始化 ASC。
- 不分配或不消耗 ASC ID。
- 不修改共享 GameplayTagRegistry。
- 不向外暴露临时 AttributeSet 或 GameplayTagContainer。
- 不触发运行时事件。

### 7.3 创建失败语义

- `tagRegistry` 或 `attributeDefinitions` 为 `null` 时抛出 `ArgumentNullException`。
- Attribute 注册、Tag 容器构建或其他初始化不变量失败时直接抛出原始异常。
- 失败发生在实体创建之前，因此不分配、不消耗 ASC ID，也不发布半初始化对象。
- 普通参数和配置错误直接抛出异常，不包装为 ASC 创建 Result。
- 只有违反内部不变量的程序错误才使用断言或开发期异常。

## 8. 最小公开查询与命令

### 8.1 身份与状态

```csharp
internal long Id { get; }
internal bool IsActive { get; }
```

生命周期状态仅为 ASC 内部实现细节，外部只通过 `IsActive` 和命令/查询结果观察行为。

### 8.2 Attribute 查询

```csharp
internal bool TryGetBaseValue(
    GameplayAttributeId attributeId,
    out float value);

internal bool TryGetCurrentValue(
    GameplayAttributeId attributeId,
    out float value);
```

### 8.3 GameplayTag 查询

```csharp
internal bool HasTagExact(GameplayTagId tagId);
internal bool HasTag(GameplayTagId tagId);
internal bool HasAny(IReadOnlyList<GameplayTagId> tagIds);
internal bool HasAll(IReadOnlyList<GameplayTagId> tagIds);

internal bool TryGetDirectTagCount(
    GameplayTagId tagId,
    out int count);

internal bool TryGetMatchTagCount(
    GameplayTagId tagId,
    out int count);
```

### 8.4 查询失败语义

- 查询不使用 Result，避免给高频只读路径增加业务包装。
- Active 状态下沿用 AttributeSet 和 GameplayTagContainer 已确认的查询语义。
- Attribute 不存在时 `TryGet...` 返回 `false`，输出默认值。
- Tag 无效或未注册时 `Has...` 返回 `false`。
- ASC 非 Active 时所有 `TryGet...` 返回 `false`，所有 `Has...` 返回 `false`。
- 因此 ASC Shutdown 后的 `HasAll(empty)` 也返回 `false`，表示容器整体不可查询；Active 状态下仍保持 `HasAll(empty) == true`。
- 调用方通过查询返回值和操作错误区分“不存在”和“ASC 已关闭”。
- 本阶段不提供 Attribute、Tag、Ability 或 Effect 的集合枚举和可变快照。

### 8.5 生命周期命令

```csharp
internal void Tick(float deltaTime);
internal void Shutdown();
```

会改变业务状态的 Ability、GameplayEffect、Commit 等命令在各自阶段增加，并继续使用独立 Result/Error。

## 9. 生命周期状态机

### 9.1 状态定义

```csharp
private enum AbilitySystemComponentState
{
    Active = 0,
    ShuttingDown = 1,
    Shutdown = 2,
}
```

状态转换只有：

```text
Create Success -> Active
Active         -> ShuttingDown
ShuttingDown   -> Shutdown
```

不支持从 `Shutdown` 回到 `Active`，也不提供重新 Initialize。角色重新创建时必须创建新的 ASC 和新的 OwnerId。

### 9.2 Shutdown 顺序

```text
进入 ShuttingDown，拒绝新命令
  -> 终止全部 AbilityExecution
  -> 取消 Execution 拥有的 AbilityTask
  -> 移除全部 ActiveGameplayEffect
  -> 清理 Effect 持有的 AttributeModifierHandle
  -> 清理 Effect/Ability 持有的 GameplayTagGrantHandle
  -> 清除全部 AbilitySpec
  -> Clear GameplayTagContainer
  -> Clear AttributeSet
  -> 进入 Shutdown
```

即使某个未来子对象清理失败，也要继续执行剩余清理，并由 ASC 汇总开发期诊断，不能让一个失败项阻止整个 Actor 销毁。

### 9.3 Shutdown 行为

- `Shutdown()` 幂等。
- Active 状态首次调用时完整执行清理。
- ShuttingDown 或 Shutdown 状态再次调用时安全返回。
- 进入 ShuttingDown 后拒绝新的 Ability、Effect、Tag 或 Attribute 命令。
- 旧业务 Handle 对原 ASC 的操作返回该操作定义的 `ComponentShutdown`。
- Shutdown 后只读查询安全失败。
- Shutdown 后 `Tick` 是无害空操作。
- 不实现 `IDisposable`、终结器或依赖 GC 的隐式清理。
- Actor 所有者必须显式调用 `Shutdown()`。

## 10. Tick 与实体时间

### 10.1 ASC 不读取全局时间

ASC 不读取：

```text
UnityEngine.Time.deltaTime
UnityEngine.Time.unscaledDeltaTime
RootModule.GameSpeed
TEngine GameTime
```

Actor 是实体时间快照的唯一计算者：

```csharp
float localScale = abilitySystem.TryGetCurrentValue(timeScaleId, out float value)
    ? value
    : 1f;

float entityDeltaTime = gameDeltaTime * localScale;

abilitySystem.Tick(entityDeltaTime);
movement.Tick(entityDeltaTime);
animation.SetLocalTimeScale(localScale);
```

ASC 的冷却、GameplayEffect 持续时间、周期、AbilityTask 和读条后续全部只使用传入的 `deltaTime`。

### 10.2 每帧单一时间快照

- Actor 每帧开始时只读取一次 `TimeScale` Attribute。
- 同一个 `entityDeltaTime` 分发给 ASC、移动和其他战斗组件。
- Animancer 使用同一局部倍率控制动画速度。
- ASC Tick 内发生的 TimeScale 修改从下一帧开始生效。
- 不允许移动、动画、Cooldown 等组件在本帧各自重新读取 TimeScale。

这样可以避免某个 Effect 在 ASC Tick 中修改倍率后，同一帧后续组件获得不同时间尺度。

### 10.3 暂停语义

- `deltaTime == 0` 合法。
- ASC 保留 Execution、Task、Effect 和 Cooldown 状态，但不推进计时。
- 完全暂停由上层冻结战斗 delta 并禁用 Gameplay 输入，不调用 `Shutdown` 或取消当前技能。
- UI 使用 `unscaledDeltaTime` 或自己的时钟，不经过 ASC 实体时间。
- 恢复后 Actor 继续向同一个 ASC 传入有效 delta，当前技能从原进度继续。

### 10.4 非法 deltaTime

以下值无效：

```text
deltaTime < 0
NaN
PositiveInfinity
NegativeInfinity
```

ASC 对无效值输出开发期诊断并将本次 Tick 视为无害空操作，不能让非法数值进入冷却、Effect 或 Task 状态。GAS Core 不为此直接依赖 TEngine 日志。

## 11. 线程与重入边界

- ASC 仅在 Unity 主线程创建、查询、Tick、执行命令和关闭。
- 第一版不保证线程安全，不添加锁。
- 同一个 ASC 不允许重入 `Tick`。
- S1-C 没有运行时 Effect 或 Execution 遍历，因此暂不实现命令缓冲区。
- 后续 Effect、Task 和事件回调接入时，必须统一设计 Tick 遍历中的新增、移除和取消结算。
- 子系统不能各自修改正在遍历的集合或各自实现一套延迟队列。
- 当前不实现 Job System、多线程 Effect 计算或异步修改 ASC。

## 12. Result 与错误边界

### 12.1 不使用统一泛型 Result

不引入：

```csharp
Result<T>
GasError
```

只有确实需要同时携带多个关联输出的操作才使用独立结构；简单 Ability API 使用直接值、异常或 Try + 错误枚举。例如：

```text
AbilitySpecHandle GrantAbility(...)
ExecuteAbilityError TryExecuteAbility(..., out AbilityExecutionId)
ApplyGameplayEffectResult
RemoveGameplayEffectResult
```

保留的 Result 只暴露该操作确实需要组合返回的输出和错误信息；不为单一返回值机械创建包装，也不引入不断增长的全局错误枚举。

### 12.2 普通失败不抛异常

以下情况属于可预期失败：

- Handle 无效。
- Handle Owner 不匹配。
- 记录已经不存在。
- ASC 已关闭。
- Definition 配置无效。
- ID 或 LocalValue 溢出。

这些情况通过对应 Result/Error 或只读查询的 `false` 返回。异常或断言只用于内部不变量被破坏的开发错误。

## 13. 接口草案

以下签名用于约束职责，具体文件拆分可以在实现时按现有代码风格调整：

```csharp
internal sealed partial class AbilitySystemComponent
{
    internal long Id { get; }

    internal bool IsActive { get; }

    internal static AbilitySystemComponent Create(
        GameplayTagRegistry tagRegistry,
        IReadOnlyList<IAttributeDefinition> attributeDefinitions);

    internal bool TryGetBaseValue(
        GameplayAttributeId attributeId,
        out float value);

    internal bool TryGetCurrentValue(
        GameplayAttributeId attributeId,
        out float value);

    internal bool HasTagExact(GameplayTagId tagId);

    internal bool HasTag(GameplayTagId tagId);

    internal bool HasAny(IReadOnlyList<GameplayTagId> tagIds);

    internal bool HasAll(IReadOnlyList<GameplayTagId> tagIds);

    internal bool TryGetDirectTagCount(
        GameplayTagId tagId,
        out int count);

    internal bool TryGetMatchTagCount(
        GameplayTagId tagId,
        out int count);

    internal void Tick(float deltaTime);

    internal void Shutdown();
}
```

构造函数不向外开放。任何可用 ASC 都必须来自 `Create(...)` 成功结果。

## 14. 目录规划

计划新增：

```text
Assets/GameScripts/HotFix/GameLogic/Combat/GASLite/
  AbilitySystemComponent.cs                # Entity 生命周期、属性/标签查询
  AbilitySystemComponent.Ability.cs        # Ability Spec/Execution 与 Commit
  AbilitySystemComponent.Effects.cs        # GameplayEffect 应用、结算与通知
  Handles/
    AbilitySpecHandle.cs
    AbilityExecutionId.cs
    ActiveGameplayEffectId.cs

Assets/Tests/EditMode/Combat/
  AbilitySystem/
    GasExternalHandleTests.cs
    AbilitySystemComponentCreationTests.cs
    AbilitySystemComponentQueryTests.cs
    AbilitySystemComponentLifecycleTests.cs
```

规则：

- 继续使用现有 `GameLogic` 热更程序集。
- 继续使用现有 `GameLogic.Combat.EditModeTests` 测试程序集。
- 不新增热更 DLL 或测试 DLL。
- `AbilitySystemComponent` 使用 `partial`，按核心生命周期、Ability、GameplayEffect 三个职责拆分文件；运行时仍是同一个组件类型。
- 文件夹可以细分，但生产代码统一使用 `GameLogic.Combat.GAS` 命名空间。
- 不增加 `.Handles` 或 `.AbilitySystem` 子命名空间。

## 15. 测试矩阵

### 15.1 ASC 身份 ID

| 用例 | 期望 |
|---|---|
| `0` 或负数 | 无效 |
| 连续创建两个 ASC | ID 均有效且不相等 |
| 创建失败夹在两次成功创建之间 | 失败不消耗 ASC ID |
| Shutdown 后创建新 ASC | 新 ASC 不复用旧 ID |
| 比较和哈希 | 相同值相等，不同值不等 |
| 日志输出 | 包含可定位的类型和值 |
| 测试顺序变化 | 不依赖 ASC ID 从 `1` 开始 |

### 15.2 外部 Handle

| 用例 | 期望 |
|---|---|
| 默认 Handle | `IsValid == false` |
| Owner 有效但 LocalValue 为 `0` | 无效 |
| Owner 无效但 LocalValue 非零 | 无效 |
| Owner 和 LocalValue 都有效 | 结构有效 |
| 同 Owner、同 LocalValue、同类型 | 相等且哈希一致 |
| LocalValue 相同但 Owner 不同 | 不相等 |
| Owner 相同但 LocalValue 不同 | 不相等 |
| 不同 Handle 类型 | 无隐式转换，不能误传 |
| 记录删除后 | `IsValid` 仍只表示结构有效 |

### 15.3 创建工厂

| 用例 | 期望 |
|---|---|
| `tagRegistry == null` | `NullTagRegistry`，无 Component、无 ID 消耗 |
| Registry 未 Seal | `TagRegistryNotSealed` |
| `attributeDefinitions == null` | `NullAttributeDefinitions` |
| 空 Attribute 集合 | 创建成功 |
| 有效 Attribute 集合 | 全部注册并可查询默认 Base/CurrentValue |
| 重复 AttributeId | `AttributeRegistrationFailed`，保留具体 `AttributeError` 和失败 Id |
| 非法 Attribute Definition | 原子失败，不返回部分 ASC |
| 多个 ASC 使用同一 Sealed Registry | 创建成功，运行时容器互相隔离 |

### 15.4 只读查询

| 用例 | 期望 |
|---|---|
| 查询已注册 Attribute | 返回正确 Base 和 CurrentValue |
| 查询未注册 Attribute | `false` 和默认输出值 |
| 查询有效 Tag 但尚未授予 | `false` |
| Active ASC 执行 `HasAny(empty)` | `false` |
| Active ASC 执行 `HasAll(empty)` | `true` |
| Shutdown 后执行任意 Attribute 查询 | 安全返回 `false` |
| Shutdown 后执行任意 Tag 查询 | 安全返回 `false` |
| 外部尝试获得容器 | 无公开可变容器 API |

### 15.5 生命周期和 Tick

| 用例 | 期望 |
|---|---|
| 创建成功 | `IsActive == true` |
| 首次 Shutdown | 按顺序清理并进入 Shutdown |
| 重复 Shutdown | 不抛异常、不重复清理 |
| Shutdown 后 Tick | 无害空操作 |
| `Tick(0)` | 状态保留，时间不推进 |
| `Tick(负数/NaN/Infinity)` | 开发期诊断，本帧不推进且状态不污染 |
| 同一个 ASC 重入 Tick | 开发期诊断并拒绝重入 |
| Shutdown 后旧 Handle 命令 | 对应业务结果为 `ComponentShutdown` |

### 15.6 ASC 所有权契约

| 用例 | 期望 |
|---|---|
| Actor 创建 | 同步创建并持有唯一 ASC |
| Actor 销毁 | 由 Actor 所有权流程关闭 ASC |
| 跨 Actor 目标失效 | 上层目标逻辑直接拒绝，不进入 ASC |
| ASC Shutdown 后旧引用 | 所有查询和命令按关闭状态处理 |

## 16. 验收标准

- 项目编译通过，新增 EditMode 测试通过。
- ASC 是纯 C# 对象，不继承 `MonoBehaviour`，不注册为 TEngine Module。
- ASC 只能通过原子 `Create(...)` 获得可用实例。
- 创建失败不返回部分实例、不消耗 ASC ID。
- ASC ID 默认无效、运行期唯一、不复用且不公开 Reset。
- 三种外部 Handle 是独立 `readonly struct`，均使用 `OwnerId + LocalValue`。
- Handle `IsValid` 不冒充存活性查询。
- ASC 不提供静态全局查找表。
- ASC 独占 AttributeSet 和 GameplayTagContainer，不暴露可变容器。
- Attribute 和 Tag 只读查询通过 ASC 正确转发。
- ASC 只使用 Actor 传入的 `deltaTime`，不读取 Unity 或 TEngine 全局时间。
- `Tick(0)` 保留状态；非法 delta 不污染运行时数据。
- `Shutdown()` 幂等，关闭后查询、Tick 和旧 Handle 操作均安全失败。
- 不新增统一泛型 Result、全局 GasError、IDisposable、对象池或多线程机制。
- 生产代码仍位于 `Module/CombatModule`，命名空间保持 `GameLogic.Combat.GAS`。

## 17. 已确认规则汇总

1. 每种外部 Handle 使用独立 `readonly struct`，不使用统一泛型 Handle。
2. 外部 Handle 统一由 `OwnerId + LocalValue` 构成，OwnerId 为正数 `long`。
3. ASC 直接使用 Entity 的 `long InstanceId`，外部只能读取 `asc.Id`。
4. ASC ID 的 `0` 和负数无效，不进入存档，也不作为跨启动稳定身份。
5. 初期只定义 `AbilitySpecHandle`、`AbilityExecutionId` 和 `ActiveGameplayEffectId`，暂不定义 Cue、动画、Hotbar 或 Actor Handle。
6. 每种 Handle 在所属 ASC 内使用独立 LocalValue 计数器，数值不回收、不复用。
7. `IsValid` 只表示 OwnerId 和 LocalValue 结构有效，不表示对象仍存活。
8. Handle Owner 不匹配返回对应操作的 `WrongOwner`，记录不存在返回对应 `NotFound`。
9. Handle 不能单独分配，只随对应业务对象成功创建结果返回。
10. 每种操作使用独立 Result/Error，不使用泛型 `Result<T>` 或全局 `GasError`。
11. ASC 不提供静态全局查找表；ASC 由 Actor 直接持有，跨 Actor 目标解析属于上层 Targeting/Actor 逻辑。
12. ASC ID 静态逻辑只负责唯一 ID，不负责注册和生命周期。
13. ASC 创建严格执行临时容器构建、完整验证、最后分配 ID 和提交实例的原子流程。
14. ASC 独占 AttributeSet 和 GameplayTagContainer；外部不能取得可变容器。
15. Attribute 和 Tag 后续只能经 ASC、GameplayEffect 或 Ability 生命周期修改。
16. ASC 使用 `Active -> ShuttingDown -> Shutdown`，`Shutdown()` 幂等，不支持重新 Initialize。
17. ASC 是由 Actor 驱动的普通 C# 功能组件，不是 MonoBehaviour 或独立 Module。
18. Actor 每帧读取一次 TimeScale，计算统一实体 delta 后分发给 ASC、移动和动画；Tick 中的倍率变化下一帧生效。
19. S1-C 只开放身份、生命周期行为、Attribute/Tag 只读查询、Tick 和 Shutdown，不暴露内部状态枚举或底层写 API。
20. 工厂要求 Sealed Registry 和非空 AttributeDefinition 集合，允许空集合，不硬编码必需 Attribute。
21. ASC 仅在 Unity 主线程使用，不保证线程安全，不允许 Tick 重入；命令缓冲规则留到 Effect/Task 阶段统一设计。

以上规则已经全部确认并完成 S1-C 代码实现。

## 18. 实现记录

实现日期：`2026-07-29`

- 已将 ASC 身份简化为与 Entity 一致的 `long`，`0` 和负数无效。
- 已实现独立的 `AbilitySpecHandle`、`AbilityExecutionId` 和 `ActiveGameplayEffectId`，均使用 `OwnerId + LocalValue` 值语义。
- 已实现 `AbilitySystemComponent.Create(...)` 原子工厂、独占 AttributeSet/GameplayTagContainer 和直接异常创建失败语义。
- 已实现 Attribute、GameplayTag 只读查询代理，未公开底层可变容器或测试专用写入口。
- 已实现 `Active -> ShuttingDown -> Shutdown` 生命周期、幂等清理、Shutdown 后安全查询和无害 Tick。
- 已实现 `Tick(float deltaTime)` 的零时间、非法时间和重入保护；ASC 不读取 Unity 或 TEngine 全局时间。
- ASC 直接由 Actor 持有，未增加 ASC 静态全局查找表或 Resolver 接口。
- 新增 `28` 个 S1-C NUnit 测试实例；连同现有 Attribute 与 GameplayTag 测试，外部 .NET Framework 4.7.2 验证结果为 `89/89` 通过。
- 外部验证按 `GameLogic` 与 `GameLogic.Combat.EditModeTests` 两个程序集分别编译，确认 `InternalsVisibleTo` 边界有效，编译为 `0` 错误。
- Unity Editor 原生 EditMode Test Runner 尚未取得本阶段执行结果，在该验证完成前不标记为最终验收完成。
