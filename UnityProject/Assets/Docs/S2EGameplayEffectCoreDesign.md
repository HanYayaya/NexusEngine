# S2-E GameplayEffect Core 详细设计

> 文档状态：GameplayEffect 基础流程已实现；Definition、Spec Resolver 与 MMC 已完成解耦，等待 Unity EditMode Test Runner 最终验证
>
> 上级设计：[首个垂直切片详细设计](FirstVerticalSliceDetailedDesign.md)
>
> 前置任务：[S1-A Attribute/Modifier](S1AAttributeModifierDesign.md)、[S1-B GameplayTag](S1BGameplayTagDesign.md)、[S1-C AbilitySystemComponent](S1CAbilitySystemComponentDesign.md)、[S2-D AbilityTask](S2DAbilityTaskDesign.md)
>
> 本文档建立 GameplayEffect 的 Definition、Spec、Execution、原子应用、持续时间、Modifier、GrantedTag、Application Requirements、查询、移除和通知队列。本文档不实现 Periodic、Stack、Ongoing Requirements、GameplayEffectExecution、GameplayCue、Commit 或配置表。

## 1. 任务目标

当前 GAS-Lite 已经具备 Attribute、GameplayTag、ASC、AbilityDefinition、AbilitySpec、AbilityExecution 和 AbilityTask，但技能仍不能通过统一入口修改目标状态。

S2-E 需要打通以下基础链路：

```text
AbilityExecution / EquipmentSystem / CombatSystem
  -> GameplayEffectDefinition
  -> GameplayEffectSpecResolver
       -> IModifierMagnitudeCalculator
  -> immutable GameplayEffectSpec
  -> Target ASC 原子应用
       -> Instant: 修改 Attribute BaseValue
       -> Duration/Infinite: 创建 ActiveGameplayEffect
            -> Attribute Modifier Handles
            -> GameplayTag Grant Handles
```

本阶段需要解决：

1. Effect 静态定义、结算快照和运行实例如何分层。
2. Source、Target、Level 和 Ability 来源元数据如何保存。
3. MMC 如何读取 Source/Target 数值但不能修改 ASC。
4. Instant、Duration 和 Infinite 如何使用统一入口应用。
5. Instant 如何原子修改多个 Attribute BaseValue。
6. Duration/Infinite 如何持有并清理 Modifier 和 Tag Handle。
7. 冷却、装备属性和 TimeScale 如何复用同一套 Effect 生命周期。
8. Application Requirements 如何在写入前检查 Source/Target Tag。
9. Effect 如何查询、主动移除、到期和随 ASC Shutdown 清理。
10. Effect 与 Ability 的 Tick 顺序如何保持确定性。
11. Attribute 和 Effect 生命周期变化如何在事务提交后通知 Actor/UI Bridge。
12. 如何在不提前实现 Stack、Periodic 和 GameplayCue 的前提下保留扩展空间。

## 2. 本阶段范围

### 2.1 包含

- `GameplayEffectId`。
- `GameplayEffectDurationPolicy`：Instant、Duration、Infinite。
- `GameplayEffectDefinition`。
- `IModifierMagnitudeCalculator` 和强类型 CalculationContext。
- ASC Attribute/GameplayTag 查询入口。
- 不可变 `GameplayEffectSpec`。
- `GameplayEffectModifierSpec`。
- `GameplayTagRequirements`。
- `ActiveGameplayEffectId`。
- 封闭的 `ActiveGameplayEffect` 生命周期记录。
- ASC 的 Effect Dictionary 和有序 ID List。
- Apply、Query、Remove 的强类型 Result/Error。
- Instant BaseValue 原子结算。
- Duration/Infinite Modifier 和 GrantedTag 应用。
- Application Requirements。
- Duration Tick、Expired、Removed 和 OwnerShutdown。
- AttributeChange 和 EffectLifecycleChange 两类通知队列。
- Handle 逆序回滚与尽力清理。
- EditMode 测试和现有 220 项回归测试。

### 2.2 不包含

- Periodic。
- Stack、层数、刷新、延长和覆盖策略。
- Ongoing Requirements 和 Inhibited 状态。
- RemoveWithTags。
- 独立 Immunity 系统。
- 自定义 Application Requirement 回调。
- GameplayEffectExecution。
- GameplayCue。
- SetByCaller、`object Payload` 或字符串参数字典。
- 按 Definition、Source 或 Tag 批量移除。
- Ability Cost、Cooldown 和 Commit 编排。
- EquipmentSystem。
- Luban、序列化、网络同步和对象池。
- TEngine `GameEvent` 适配层。

## 3. 核心模型

GameplayEffect 使用三层模型：

```text
GameplayEffectDefinition
    全局只读模板
    描述身份、持续策略、应用条件和 Spec 创建方式

GameplayEffectSpec
    某次应用前已经算好的不可变快照
    保存 Source、Target、Level、Duration、Modifier、GrantedTag 和来源元数据

ActiveGameplayEffect
    目标 ASC 上某个持久 Effect 的运行实例
    保存时间、状态和实际创建的底层 Handle
```

三者关系示例：

```text
GE_Cooldown_Fireball Definition
  -> 第一次释放创建 Spec A
  -> 目标 ASC 创建 Execution A

同一 Definition 再次应用
  -> 创建 Spec B
  -> 目标 ASC 创建独立 Execution B
```

Definition 相同不表示运行实例相同。本阶段不做自动合并或叠层。

## 4. 命名与身份

### 4.1 GameplayEffectId

`GameplayEffectId` 表示静态 Definition 身份，采用值语义并要求非默认值有效。它不表示目标身上的一次应用。

### 4.2 ActiveGameplayEffectId

持久 Effect 使用独立 ID：

```csharp
internal readonly struct ActiveGameplayEffectId
    : IEquatable<ActiveGameplayEffectId>
{
    internal long OwnerId { get; }
    internal ulong LocalValue { get; }

    internal bool IsValid => OwnerId.IsValid && LocalValue != 0;
}
```

规则：

- `OwnerId` 是目标 ASC，而不是 Source ASC。
- 每个目标 ASC 独立分配单调递增的 `LocalValue`。
- `0` 永远表示无效值。
- ID 只在持久 Effect 完整应用成功时提交消耗。
- MMC 解析失败、Requirements 失败、校验失败或回滚不消耗 ID。
- Instant 不创建 ID。
- 现有 `ActiveGameplayEffectHandle` 在本阶段正式重命名为 `ActiveGameplayEffectId`，不保留兼容别名。

## 5. GameplayEffectDefinition

建议结构：

```csharp
internal sealed class GameplayEffectDefinition
{
    internal GameplayEffectId Id { get; }
    internal string DebugName { get; }
    internal GameplayEffectDurationPolicy DurationPolicy { get; }
    internal float Duration { get; }
    internal IReadOnlyList<GameplayEffectModifierDefinition> Modifiers { get; }
    internal IReadOnlyList<GameplayTagId> GrantedTags { get; }
    internal GameplayTagRequirements SourceRequirements { get; }
    internal GameplayTagRequirements TargetRequirements { get; }
}
```

Definition 规则：

- Definition 是共享的不可变引用对象。
- `Id` 必须有效。
- `DebugName` 只用于调试，不参与身份或逻辑判断。
- DurationPolicy 必须是 Instant、Duration 或 Infinite。
- Modifier 定义和 Granted Tags 属于静态配置，不保存运行时 Source、Target 或结算结果。
- Requirements 在构造时复制并验证，不能引用外部可变 List。
- Definition 保存静态 Duration 配置，不保存 Source、Target、实际 Magnitude 或运行状态。
- Definition 不创建 ActiveGameplayEffect。

## 6. Duration Policy

```csharp
internal enum GameplayEffectDurationPolicy
{
    Instant = 0,
    Duration = 1,
    Infinite = 2,
}
```

规则：

| Policy | Duration | Execution | 行为 |
|---|---:|---|---|
| Instant | 必须为 0 | 不创建 | 原子修改 BaseValue 后结束 |
| Duration | 有限且大于 0 | 创建 | 使用目标实体 deltaTime，到期移除 |
| Infinite | 必须为 0 | 创建 | 仅主动 Remove 或 OwnerShutdown 结束 |

Periodic 与 DurationPolicy 正交，本阶段不增加 Periodic 枚举值或占位字段。

## 7. ASC 读取约束

Resolver 中的运行时计算策略和 Requirements 直接接收 `AbilitySystemComponent` 的 Source/Target：

规则：

- Effect/MMC 只调用 ASC 的 Attribute/Tag 查询方法，不调用写入和生命周期命令。
- 上下文不暴露底层 AttributeSet 或 GameplayTagContainer。
- 运行时计算策略不通过 Resolver 或静态全局表再次查找 ASC。
- Source 可以为空，表示环境 Effect。
- Target 必须是当前执行 Apply 的 ASC。

## 8. Spec Resolver 与运行时计算策略

`GameplayEffectDefinition` 只保存静态配置。`GameplayEffectSpecResolver` 负责把 Definition、运行时上下文和独立的 MMC 计算策略组合成 Spec。Modifier 的静态 `IModifierMagnitudeDefinition` 只描述数据，`IModifierMagnitudeCalculator` 负责结合 Source、Target 和 EffectLevel 计算最终 Magnitude。

### 8.1 接口

MMC 接口：

```csharp
internal interface IModifierMagnitudeCalculator
{
    bool TryCalculate(
        IModifierMagnitudeDefinition definition,
        in ModifierMagnitudeCalculationContext context,
        out float magnitude);
}
```

CreationContext 包含：

```text
Definition
EffectLevel
SourceReadOnly（可空）
TargetReadOnly（必有）
可选 AbilitySpecHandle
可选 AbilityExecutionId
```

### 8.2 MMC 职责

MMC 可以：

- 读取 Source/Target BaseValue 和 CurrentValue。
- 读取 Source/Target GameplayTag。
- 根据 EffectLevel 和属性计算最终 Magnitude。
- 决定最终 Duration。
- 创建完整且不可变的 GameplayEffectSpec。

MMC 不可以：

- 修改 Source 或 Target ASC。
- Apply 或 Remove 其他 Effect。
- 修改 Attribute 或 GameplayTag。
- 分配 ActiveGameplayEffectId。
- 启动 Ability、Task、动画或 GameplayCue。
- 返回任意 Payload 或字符串参数字典。

MMC 的 `false` 表示当前 Magnitude 无法解析，Resolver 返回 Spec 创建失败。编程错误异常不伪装成业务失败。

## 9. GameplayEffectSpec

建议字段：

```text
Definition
SourceId
TargetId
EffectLevel
Duration
Modifiers
GrantedTags
可选 AbilitySpecHandle
可选 AbilityExecutionId
```

Spec 规则：

- Spec 是某一次应用的不可变结算快照。
- Magnitude 在 MMC 中完全计算完成；ASC 不解释 Level 或业务公式。
- Duration/Infinite 应用成功后，Source 属性变化不会重算已有 Spec。
- Source 可以无效，表示环境来源。
- TargetId 必须有效。
- Ability Handle 只作为来源元数据，可以指向已经结束的 Ability。
- Spec 构造时复制 Modifier 和 Tag 集合，不继续引用 MMC 的可变 List。

### 9.1 元数据一致性

- `EffectLevel > 0`。
- Definition、SourceId、TargetId、EffectLevel 和 CreationContext 必须一致。
- TargetId 必须等于当前 Apply 的 ASC Id。
- Source 存在时 SourceId 必须有效且一致。
- `AbilityExecutionId` 有效时，`AbilitySpecHandle` 也必须有效。
- 两个 Ability Handle 的 OwnerId 必须等于 SourceId。
- Source 不存在时两个 Ability Handle 必须无效。
- 不查询 Ability Handle 当前是否仍存在。

## 10. GameplayEffectModifierSpec

建议结构：

```csharp
internal readonly struct GameplayEffectModifierSpec
{
    internal GameplayAttributeId AttributeId { get; }
    internal ModifierOperation Operation { get; }
    internal float Magnitude { get; }
    internal int Priority { get; }
}
```

规则：

- AttributeId 必须存在于目标 ASC。
- Operation 只允许 Add、Multiply、Override。
- Magnitude 必须是有限数值。
- Priority 只决定 Override 选择。
- 同一个 Spec 可以包含多个指向同一 Attribute 的 Modifier。
- ModifierSpec 不保存 AttributeModifierHandle；Handle 由目标 AttributeSet 应用时创建。

## 11. Granted Tags

规则：

- 只有 Duration/Infinite Effect 可以授予 Tag。
- 每个 ActiveGameplayEffect 保存自己创建的全部 `GameplayTagGrantHandle`。
- 多个 Execution 授予同一个 Tag 时，分别增加引用计数。
- 一个 Execution 结束时只移除自己的 GrantHandle。
- 同一 Spec 内重复 GrantedTag 视为无效配置。
- GrantedTag 必须在已 Seal 的 Registry 中存在。
- Instant 携带 GrantedTag 时 Spec 无效。

冷却使用只有 GrantedTag 的 Duration Effect：

```text
GE_Cooldown_Fireball
  Duration = 3.0
  Modifiers = empty
  GrantedTags = [Cooldown.Ability.Fireball]
```

Ability 是否可激活由 Ability 层查询 Cooldown Tag；GameplayEffect Core 不推断某个 Tag 是冷却，也不自动禁止重复应用。

## 12. Application Requirements

`GameplayTagRequirements` 包含：

```text
RequiredTags
BlockedTags
```

Definition 分别持有 SourceRequirements 和 TargetRequirements。

匹配规则：

- RequiredTags 必须全部满足。
- BlockedTags 命中任意一个即失败。
- 使用 GameplayTagContainer 已有的层级匹配语义。
- Source 为空时，非空 Source Required 无法满足，Source Blocked 视为没有命中。
- Requirements 在 Spec 创建后、任何写入和 ID 提交前检查。
- Requirements 对 Instant、Duration、Infinite 一致生效。
- 失败返回 `ApplicationRequirementsNotMet`，不修改任何状态。
- Requirements 只在应用时检查一次；后续 Tag 变化不自动抑制或移除 Effect。
- Requirements 中无效或未注册 Tag 属于 `InvalidDefinition`，不是条件不满足。

示例：

```text
GE_Poison.TargetBlockedTags = [State.Immune.Poison]
```

目标已有免疫 Tag 时应用失败。

## 13. Spec 内容完整性

| Policy | Modifier | GrantedTag | 是否有效 |
|---|---|---|---|
| Instant | 至少一个 | 必须为空 | 是 |
| Instant | 空 | 任意 | 否 |
| Duration | Modifier/Tag 至少一项 | 可空 | 是 |
| Infinite | Modifier/Tag 至少一项 | 可空 | 是 |

本阶段不允许没有 Modifier 和 GrantedTag 的空 Execution。以后出现“只有 GameplayCue”的持久 Effect 时再放宽，不提前加入占位字段。

## 14. ActiveGameplayEffect

### 14.1 职责

`ActiveGameplayEffect` 是目标 ASC 持有的封闭生命周期记录，不是可派生的业务执行对象。

它保存：

```text
Id
GameplayEffectId
SourceId
TargetId
EffectLevel
DurationPolicy
Duration
ElapsedTime
State
EndReason
ModifierHandles
GameplayTagGrantHandles
Ability 来源元数据
```

Execution 在创建时从 Spec 复制这些运行数据；之后不持有 Definition 或 Spec 引用。

它不提供：

- OnStart、OnTick 或 OnEnd 业务回调。
- Execution Factory。
- 伤害、治疗或周期逻辑。
- Task、动画或 GameplayCue 驱动。

AbilityExecution 通过派生类和 Task 组织技能流程；ActiveGameplayEffect 只管理目标上的持久状态，两者不能混用。

### 14.2 生命周期

```text
Created
  -> Running
  -> Ending
  -> Ended
```

结束原因：

```csharp
internal enum GameplayEffectEndReason
{
    None = 0,
    Expired = 1,
    Removed = 2,
    OwnerShutdown = 3,
}
```

- 创建并登记完成后进入 Running。
- Duration 到期以 Expired 结束。
- 外部按 ID 移除以 Removed 结束。
- 目标 ASC Shutdown 以 OwnerShutdown 清理。
- Source 销毁不自动移除目标上的 Effect。
- 结束完成后从 ASC 正式容器删除。

## 15. ASC Effect 容器

ASC 增加：

```csharp
private readonly Dictionary<ActiveGameplayEffectId, ActiveGameplayEffect>
    _gameplayEffectExecutions;

private readonly List<ActiveGameplayEffectId>
    _gameplayEffectExecutionOrder;
```

规则：

- Dictionary 用于按 ID 查询和移除。
- List 保证稳定创建顺序和 Tick 顺序。
- Tick 中到期移除留下临时占位，遍历结束后压缩。
- 新增 Effect 追加到 List 末尾。
- Shutdown 按创建顺序的逆序结束全部 Effect。
- 本阶段不增加按 Definition、Source 或 Tag 的次级索引。

## 16. Apply API

目标 ASC 是统一应用入口：

```csharp
internal readonly struct GameplayEffectApplicationContext
{
    internal AbilitySystemComponent Source { get; }
    internal int EffectLevel { get; }
    internal AbilitySpecHandle AbilitySpecHandle { get; }
    internal AbilityExecutionId AbilityExecutionId { get; }
}

internal ApplyGameplayEffectResult ApplyGameplayEffect(
    GameplayEffectDefinition definition,
    in GameplayEffectApplicationContext context);
```

`GameplayEffectApplicationContext` 是已经存在真实字段的强类型命令参数，不包含 Trigger 枚举、`object Payload` 或字符串字典。

```text
Caller
  -> TargetASC.ApplyGameplayEffect(...)
       -> 调用 Resolver 和 MMC 创建 Spec
       -> 校验 Spec 和 Requirements
       -> 原子应用
       -> 返回 ApplyGameplayEffectResult
```

调用方提供：

- Definition。
- SourceReadOnly，可空。
- EffectLevel。
- 可选 AbilitySpecHandle。
- 可选 AbilityExecutionId。

Target 不作为可替换参数传入，因为当前 ASC 本身就是 Target。

### 16.1 Apply 顺序

```text
1. 校验目标 ASC Active
2. 校验 Definition 和 Application Context
3. Resolver 调用 MMC 创建 Spec
4. 校验 Spec 快照一致性
5. 校验 DurationPolicy 和内容完整性
6. 校验全部 Attribute、Operation、Magnitude 和 Tag
7. 检查 Source/Target Application Requirements
8. 预检持久 Effect ExecutionId 是否可用
9. 执行 Instant 或 Persistent 原子写入
10. 提交 ExecutionId 和容器登记（仅 Persistent）
11. 生成已提交通知
12. 返回 Result
```

任何步骤失败时不得留下部分 Attribute、Modifier、Tag、Execution 或通知。

## 17. Instant 数值结算

Instant Effect 修改 Attribute BaseValue，不创建长期 ModifierHandle。

单个操作语义：

```text
Add      NewBase = OldBase + Magnitude
Multiply NewBase = OldBase * Magnitude
Override NewBase = Magnitude
```

同一 Effect 内同一 Attribute 的多个 Modifier 使用统一聚合：

```text
NewBase = OldBase * Product(Multiply) + Sum(Add)
```

存在 Override 时：

- 最高 Priority 的 Override 成为最终 BaseValue。
- Priority 相同时，Spec 列表中靠后的 Override 生效。
- Override 忽略该 Attribute 的 Base、Multiply 和 Add。

原子步骤：

```text
1. 按 AttributeId 分组
2. 快照所有受影响 Attribute 的 OldBase/OldCurrent
3. 使用应用前 BaseValue 计算每个最终 NewBase
4. 验证所有结果
5. 逐项 SetBaseValue
6. 任意写入失败则把已写项恢复为 OldBase
7. 全部成功后生成合并通知
```

不同 Attribute 之间不依赖 Spec 列表顺序。AttributeSet 继续负责 Min/Max Clamp。

示例：

```text
Attack Base = 100
Multiply = 1.2
Add = 10

NewBase = 100 * 1.2 + 10 = 130
```

## 18. Duration/Infinite 应用事务

持久 Effect 应用顺序：

```text
1. 快照全部受影响 Attribute
2. 按 Spec 顺序创建 AttributeModifierHandle
3. 按 Spec 顺序创建 GameplayTagGrantHandle
4. 创建 ActiveGameplayEffect
5. 加入 Dictionary 和有序 List
6. 提交 ExecutionId 计数器
7. 生成 AttributeChange 和 Applied 通知
```

失败回滚顺序：

```text
1. 逆序移除已创建的 GameplayTagGrantHandle
2. 逆序移除已创建的 AttributeModifierHandle
3. 不登记 Execution
4. 不提交 ExecutionId
5. 不生成通知
```

Modifier 的 CurrentValue 由现有 AttributeSet 聚合：

```text
Current = Base * Product(Multiply) + Sum(Add)
```

Override 继续使用“Priority 高者优先，相同 Priority 后添加者优先”。

## 19. 重复应用与叠层

本阶段不实现 Stack：

- Instant 每次调用都独立结算一次。
- Duration/Infinite 每次成功应用都创建独立 Execution 和 ID。
- 相同 Definition 不自动合并、刷新、延长或替换。
- 多个 Execution 的 ModifierHandle 和 TagGrantHandle 相互独立。
- 移除其中一个 Execution 不影响其他实例。

正式 StackingPolicy 等出现真实需求时单独设计，不在当前类型中保留空字段。

## 20. Query 与 Remove

### 20.1 Query

目标 ASC 提供按 ID 查询的同步接口，返回只读 Snapshot：

```text
Id
GameplayEffectId
SourceId
TargetId
DurationPolicy
Duration
ElapsedTime
State
EndReason
EffectLevel
Ability 来源元数据
```

外部不能通过 Snapshot 修改 Execution、Modifier 或 Tag。

### 20.2 Remove

- 外部只通过 ActiveGameplayEffectId 移除持久 Effect。
- ID OwnerId 必须属于当前 ASC。
- Instant 没有 ID，不能事后撤销。
- 主动移除使用 `Removed` EndReason。
- 已过期、已移除或不存在返回 NotFound。
- 基础阶段不提供按 Definition、Tag 或 Source 批量移除。

## 21. Duration Tick

创建时：

```text
ElapsedTime = 0
```

Duration 每次使用目标实体传入 ASC 的 deltaTime 推进：

```text
ElapsedTime = min(ElapsedTime + deltaTime, Duration)
```

规则：

- deltaTime 必须有限且非负。
- `Tick(0)` 不推进时间。
- `ElapsedTime >= Duration` 时在本次 Effect Tick 中立即 Expire。
- 超过剩余时间的 deltaTime 不结转给其他 Effect。
- Infinite 的 ElapsedTime 固定为 0。
- Duration 使用目标实体时间，不读取 Unity `Time`。
- TimeScale 由 Actor 在 Tick 前读取并计算 entityDeltaTime，再传给 ASC。

## 22. ASC Tick 顺序

ASC Tick 调整为：

```text
AbilitySystemComponent.Tick(entityDeltaTime)
  -> Tick 本轮开始时已有的 ActiveGameplayEffect
  -> 清理 Expired Effect 和 List 占位
  -> Tick 当前 AbilityExecution
       -> Tick 本轮已有 AbilityTask
       -> AbilityExecution.OnTick
```

规则：

- Effect 到期清理发生在 Ability Tick 之前。
- Ability Tick 可以同步 Apply、Query、Remove Effect。
- Ability Tick 新建的 Effect 已加入正式容器，但从当前 ASC 的下一次 Tick 开始计时。
- Ability Tick 移除 Effect 立即清理。
- 同一 Tick 先 Apply 再 Remove 合法，会产生 Applied、Ended 通知，但不会获得时间推进。
- ASC 只禁止 Tick 自身重入，不禁止 Tick 内正常命令。
- 本阶段只保证单个 ASC 内顺序，跨 Actor 命令调度留给目标/命中阶段。

如果 Effect 在本帧修改 TimeScale，Actor 已经完成本帧时间快照，新倍率从下一帧统一影响 GAS、移动和动画。

## 23. 结束与清理

正常结束和回滚都使用逆获取顺序：

```text
1. Execution -> Ending
2. 逆序移除 GameplayTagGrantHandle
3. 逆序移除 AttributeModifierHandle
4. Execution -> Ended
5. 从 Dictionary 和 List 移除
6. 生成合并 AttributeChange
7. 生成 Ended LifecycleChange
```

尽力清理规则：

- 一个 Handle 清理失败不能阻止其他 Handle 清理。
- 无论局部清理是否失败，Execution 都必须 Ended 并离开正式容器。
- Cleanup Error 不改变 Expired、Removed 或 OwnerShutdown EndReason。
- Remove Result 和 Ended 通知携带 `HadCleanupError`。
- Shutdown 中一个 Effect 的错误不能阻断后续 Effect。
- Source 销毁不会自动清理 Target ASC 上的 Effect。

## 24. 通知队列

通知只在事务完整提交后进入队列。GAS Core 不在 Effect 事务中调用外部回调，也不直接发送 TEngine `GameEvent`。

### 24.1 GameplayEffectAttributeChange

同一次 Effect 操作中，同一 Attribute 只生成一条最终变化：

```text
AttributeId
OldBaseValue / NewBaseValue
OldCurrentValue / NewCurrentValue
GameplayEffectId
可选 ActiveGameplayEffectId
SourceId
Reason
```

Reason：

```text
InstantApplied
PersistentApplied
Removed
Expired
```

数值没有实际变化时不产生记录。

### 24.2 GameplayEffectLifecycleChange

只针对 Duration/Infinite：

```text
ActiveGameplayEffectId
GameplayEffectId
SourceId / TargetId
DurationPolicy / Duration
Applied 或 Ended
EndReason
HadCleanupError
```

- 成功登记后产生一次 Applied。
- Expired/Removed 结束后产生一次 Ended。
- Instant 不产生生命周期通知。
- OwnerShutdown 执行清理，但不向即将销毁的 Actor 发布 Ended。

### 24.3 消费规则

- ASC 分别维护两个强类型 FIFO 队列。
- 两个队列各自保证顺序，不承诺两种通知间的交叉顺序。
- Actor 在自身 Tick 结束后取出通知。
- Combat/UI Bridge 再按需转换为低频 TEngine `GameEvent`。
- Duration 和 Cooldown 的逐帧进度不入队；UI 收到 Applied 后通过只读 Query 获取。
- Apply 失败、回滚和无实际变化不产生通知。
- ASC Shutdown 丢弃尚未消费的通知。

## 25. Result 与错误

### 25.1 Apply

```text
ApplyGameplayEffectResult
  Succeeded
  Error
  ActiveGameplayEffectId
```

成功语义：

- Instant：Error 为 None，Succeeded 为 true，ExecutionId 无效。
- Duration/Infinite：Error 为 None，Succeeded 为 true，ExecutionId 有效。

`ApplyGameplayEffectError` 至少包含：

```text
None
ComponentShutdown
InvalidDefinition
InvalidEffectLevel
SpecCreationFailed
InvalidSpec
ApplicationRequirementsNotMet
ExecutionIdOverflow
AttributeValidationFailed
TagValidationFailed
ApplyFailed
RollbackFailed
```

### 25.2 Query 与 Remove

Query 和 Remove 使用独立 Error：

```text
ComponentShutdown
InvalidId
WrongOwner
NotFound
```

Remove Result 额外返回已结束 Snapshot、EndReason 和 HadCleanupError。

### 25.3 错误边界

- 普通业务拒绝使用 Result，不抛异常。
- Result 不携带字符串和任意业务错误码。
- Attribute/Tag 底层错误仅用于测试和内部诊断。
- 编程错误异常不伪装成业务失败。
- 原子回滚保证正常 Result 失败路径，不承诺从内存不足等不可恢复异常中继续运行。

## 26. 典型用例

### 26.1 Instant Damage

```text
GE_TestDamage
  Policy = Instant
  Modifier = Health Add -25

Target Health Base: 100 -> 75
不创建 ActiveGameplayEffect
```

伤害公式可以在 MMC 中读取 Source Attack 和 Target Defense，最终只把已解析 Magnitude 写入 Spec。

### 26.2 Cooldown

```text
GE_Cooldown_TestCast
  Policy = Duration
  Duration = 3.0
  GrantedTag = Cooldown.Ability.TestCast
```

Execution 归目标 ASC；目标 entityDeltaTime 决定冷却速度。Ability 层在激活和 Commit 前检查 Cooldown Tag。

### 26.3 Equipment

```text
Ring Effect
  Policy = Infinite
  Attack Multiply 1.2

Weapon Effect
  Policy = Infinite
  Attack Add 10

Attack Base = 100
Current = 100 * 1.2 + 10 = 130
```

EquipmentSystem 后续保存：

```text
ItemInstanceId -> ActiveGameplayEffectId[]
```

卸下、损坏或禁用装备时逐个 Remove。随机词条和强化数值在 Spec 中快照，EquipmentSystem 不直接修改 AttributeSet。

### 26.4 TimeScale

```text
BulletTime Effect: Infinite, TimeScale Multiply 0.2
AreaSlow Effect:   Infinite, TimeScale Multiply 0.5

TimeScale Current = 1.0 * 0.2 * 0.5 = 0.1
```

两个 Effect 使用独立 ExecutionId；移除范围减速后保留子弹时间倍率。

## 27. 文件规划

生产代码继续位于：

```text
Assets/GameScripts/HotFix/GameLogic/Combat/GASLite/
    AbilitySystemComponent.cs
    AbilitySystemComponent.Ability.cs
    AbilitySystemComponent.Effects.cs
    Handles/
      ActiveGameplayEffectId.cs
    Effects/
      GameplayEffectId.cs
      GameplayEffectDurationPolicy.cs
      GameplayEffectDefinition.cs
      GameplayEffectModifierSpec.cs
      GameplayTagRequirements.cs
      GameplayEffectSpec.cs
      GameplayEffectSpecResolver.cs
      GameplayEffectApplicationContext.cs
      Modifiers/
        GameplayEffectModifierDefinition.cs
        IModifierMagnitudeDefinition.cs
        IModifierMagnitudeCalculator.cs
        ModifierMagnitudeCalculationContext.cs
        FixedMagnitudeDefinition.cs
        FixedMagnitudeCalculator.cs
      ActiveGameplayEffect.cs
      ActiveGameplayEffectSnapshot.cs
      GameplayEffectResult.cs
      GameplayEffectNotification.cs
```

命名空间统一为：

```csharp
namespace GameLogic.Combat.GAS
```

不继续按 Actor、Effect、Attribute 创建更深命名空间。

测试建议位于：

```text
Assets/Tests/EditMode/Combat/Effects/
```

## 28. 测试计划

### 28.1 Definition、Resolver 与 Spec

| 用例 | 期望 |
|---|---|
| Definition 未注册 Resolver 策略 | SpecCreationFailed |
| Invalid EffectId | Definition 无效 |
| EffectLevel <= 0 | Apply InvalidEffectLevel |
| MMC 返回 false | SpecCreationFailed，不消费 ID |
| 环境 Source | 允许 SourceId 无效 |
| 无 Source 但携带 Ability Handle | InvalidSpec |
| Execution Handle 没有 Spec Handle | InvalidSpec |
| Definition 修改原始 List | 已创建 Spec 不变化 |
| 无效 Duration | InvalidSpec |
| 空 Effect | InvalidSpec |

### 28.2 Application Requirements

| 用例 | 期望 |
|---|---|
| Source Required 全满足 | 允许应用 |
| Source Required 缺失 | RequirementsNotMet |
| Target Required 全满足 | 允许应用 |
| Target Blocked 命中子 Tag | RequirementsNotMet |
| Source 为空且 Source Required 非空 | RequirementsNotMet |
| Requirements 含未注册 Tag | InvalidDefinition |
| Requirement 失败 | 无 Attribute/Tag/ID/通知变化 |

### 28.3 Instant

| 用例 | 期望 |
|---|---|
| 单 Attribute Add | 修改 BaseValue |
| 单 Attribute Multiply | 修改 BaseValue |
| 单 Attribute Override | 修改 BaseValue |
| 同 Attribute Add + Multiply | Base * Multiply + Add |
| 多 Override | 高 Priority 生效 |
| 同 Priority Override | Spec 中后者生效 |
| 多 Attribute | 全部成功后提交 |
| 中间写入失败 | 已写 BaseValue 回滚 |
| Clamp | 使用 AttributeDefinition Min/Max |
| Instant GrantedTag | InvalidSpec |
| 成功 | 无 ExecutionId |
| 同 Attribute 多 Modifier | 只生成一条 AttributeChange |

### 28.4 Duration/Infinite

| 用例 | 期望 |
|---|---|
| Duration Modifier | 创建 Execution 和 ModifierHandle |
| Infinite Modifier | 主动移除前持续存在 |
| 只有 GrantedTag | 合法 |
| 只有 Modifier | 合法 |
| 同 Definition 两次应用 | 两个独立 ExecutionId |
| 同 Tag 两个来源 | 引用计数为 2 |
| 移除一个来源 | Tag 仍存在 |
| 同 Attribute 多 Effect | 统一聚合 |
| Source Shutdown | Target Effect 保留 |

### 28.5 Tick 与清理

| 用例 | 期望 |
|---|---|
| Duration Elapsed < Duration | 保持 Running |
| Elapsed == Duration | 当前 Tick Expired |
| 大 deltaTime | Clamp 到 Duration 后 Expired |
| Tick(0) | 不推进 |
| Infinite Tick | Elapsed 始终为 0 |
| Expire 在 Ability 前 | Ability 读取不到冷却 Tag |
| Ability Tick 新建 Effect | 下一次 ASC Tick 才推进 |
| Ability Tick Remove | 立即清理 |
| Apply 后同 Tick Remove | Applied、Ended 各一次 |
| Cleanup 某 Handle 失败 | 继续清理其余 Handle |
| Shutdown 多 Effect | 逆创建顺序全部尝试清理 |

### 28.6 Query、Result 与通知

| 用例 | 期望 |
|---|---|
| Query 有效 ID | 返回只读 Snapshot |
| Query 其他 Owner ID | WrongOwner |
| Remove 无效 ID | InvalidId |
| Remove 已结束 ID | NotFound |
| Apply 回滚 | 无通知 |
| 数值未变化 | 无 AttributeChange |
| Persistent Apply | 一次 Applied 通知 |
| Expire | 一次 Ended/Expired 通知 |
| Remove | 一次 Ended/Removed 通知 |
| Shutdown | 不发布 Ended，清空待消费通知 |
| Duration 逐帧 | 不产生进度通知 |

### 28.7 回归与程序集边界

- 现有 220 项外部测试全部继续通过。
- 新测试加入 GameLogic.Combat.EditModeTests 独立程序集。
- 生产程序集保持 0 warning、0 error。
- 生产代码不引用 UnityEngine、TEngine、Animancer、Input System 或 NUnit。
- Unity EditMode Test Runner 刷新后执行完整测试。

## 29. 验收标准

- GameplayEffect 使用 Definition、Spec、Execution 三层模型。
- Instant 不创建 Execution，Duration/Infinite 由目标 ASC 持有 Execution。
- MMC 只能通过只读接口读取 Source/Target。
- Spec 是完全解析的不可变快照。
- Application Requirements 在写入前检查且失败无副作用。
- Instant 可以原子修改多个 Attribute BaseValue。
- Duration/Infinite 可以持有多个 Modifier 和 GrantedTag Handle。
- 同一 Definition 重复应用产生独立 Execution，不实现 Stack。
- Duration 使用目标 entityDeltaTime，Tick(0) 不推进。
- Effect 先于 Ability Tick，到期清理在 Ability 读取状态前完成。
- Query/Remove 只接受目标 ASC 拥有的 ActiveGameplayEffectId。
- Handle 清理失败不阻断其余清理或 Execution Ended。
- 通知只在完整提交后入队，不在事务中调用外部系统。
- Cooldown、Equipment 和 TimeScale 用例可以由本阶段基础能力表达。
- 不提前实现 Periodic、Ongoing、Stack、Execution、Cue、Commit 或 Luban。

## 30. 已确认规则汇总

1. 不实现统一 AbilityPhase Pipeline；具体技能流程继续由 AbilityExecution 和 AbilityTask 直接组织。
2. 运行中的 Effect 命名为 ActiveGameplayEffect，身份为 ActiveGameplayEffectId。
3. GameplayEffect 使用 Definition、Spec、Execution 三层模型。
4. Definition 通过 GameplayEffectSpecResolver 创建完全解析的不可变 Spec。
5. Resolver 使用的 MMC 可读取 Source/Target 只读属性和 Tag，但不能修改 ASC。
6. DurationPolicy 只有 Instant、Duration、Infinite；Periodic 正交并暂缓。
7. Instant 不创建 Execution；Duration/Infinite Execution 属于目标 ASC。
8. Source 销毁不自动移除目标上的持久 Effect。
9. Duration 使用目标实体 deltaTime，Infinite 不累计 ElapsedTime。
10. Effect Tick 和过期清理先于 AbilityExecution Tick。
11. Instant 修改 BaseValue；Duration/Infinite 创建影响 CurrentValue 的 ModifierHandle。
12. Instant 同 Attribute 多 Modifier 使用 Base * ProductMultiply + SumAdd；Override 直接成为最终值。
13. 装备属性使用 Infinite ActiveGameplayEffect，EquipmentSystem 后续保存 ItemInstanceId 到 ExecutionId 列表。
14. 只有 Duration/Infinite 可以授予 Tag，Execution 独立持有每个 GrantHandle。
15. Cooldown 是只授予 Cooldown Tag 的 Duration Effect。
16. Effect 统一由目标 ASC 应用；Instant 成功不返回 ID，持久 Effect 成功返回 ID。
17. 本阶段不实现 Stack；相同 Definition 的每次持久应用均为独立 Execution。
18. 外部只按 ExecutionId 查询和移除，不提供按 Definition、Tag 或 Source 批量移除。
19. Application Requirements 使用 Source/Target Required/Blocked Tag，并且只在应用时检查一次。
20. Ongoing Requirements 暂缓，不保留占位字段。
21. 同一次 Effect 操作按 Attribute 合并变化，并在事务提交后进入通知队列。
22. 持久 Effect 产生 Applied/Ended 生命周期通知，逐帧进度使用只读查询。
23. ActiveGameplayEffect 是封闭生命周期记录，不提供派生回调或 Execution Factory。
24. Apply、Query、Remove 使用独立强类型 Result/Error。
25. Ability Tick 内允许 Apply/Query/Remove Effect；本帧新 Effect 从该 ASC 下一次 Tick 开始推进。
26. 回滚和结束按逆获取顺序清理；单项失败不阻断剩余清理。
27. Spec 集合必须复制，Ability 来源 Handle 必须与 SourceId 保持 Owner 一致。
28. Instant 至少有一个 Modifier；Duration/Infinite 至少有一个 Modifier 或 GrantedTag。
29. 本阶段不实现 Periodic、Stack、Ongoing、RemoveWithTags、Execution、Cue、SetByCaller、Commit、EquipmentSystem 或 Luban。

以上规则已经全部确认，并已按本设计完成 S2-E 运行时代码和测试实现。

## 31. 实现记录

### 31.1 已实现内容

- 新增 GameplayEffectId、GameplayEffectDurationPolicy、GameplayEffectDefinition、GameplayEffectSpecResolver 和 IModifierMagnitudeCalculator。
- Effect/MMC 上下文直接持有 AbilitySystemComponent，并约束其只调用 Attribute/Tag 查询入口。
- 新增不可变 GameplayEffectSpec、GameplayEffectModifierSpec 和 GameplayTagRequirements。
- `ActiveGameplayEffectHandle` 已正式替换为 ActiveGameplayEffectId，不保留兼容别名。
- 新增封闭的 ActiveGameplayEffect、Snapshot、State 和 EndReason。
- ASC 已接入目标所有权的 Effect Dictionary、有序 List 和 ExecutionId 分配。
- ASC 已实现 Apply、Query、Remove 强类型命令和 Result/Error。
- Instant 已实现按 Attribute 聚合、Override Priority、BaseValue Clamp、原子提交和回滚。
- Duration/Infinite 已实现 ModifierHandle、TagGrantHandle、独立重复应用和逆序清理。
- Source/Target Application Requirements 已实现 Required All、Blocked Any 和层级 Tag 匹配。
- ASC Tick 已调整为先推进并清理 ActiveGameplayEffect，再驱动 AbilityExecution/AbilityTask。
- Duration 使用目标 entityDeltaTime；Infinite 不累计 ElapsedTime；Tick(0) 不推进。
- 新增 AttributeChange 与 EffectLifecycleChange 两个强类型 FIFO 通知队列。
- Shutdown 已接入 Effect 逆创建顺序清理并丢弃未消费通知。
- 生产代码保持纯 C#，未引入 UnityEngine、TEngine、Animancer、Periodic、Stack、Ongoing、Cue 或 Payload。

### 31.2 测试与验证

- 新增 GameplayEffect Definition/Spec、Application、Lifecycle 和 MMC 测试。
- 新增 44 个 NUnit 测试实例，完整回归累计 264 个实例。
- 测试覆盖 Spec 不可变快照、环境 Source、Ability 元数据一致性、Duration 校验、Instant 聚合和 Override。
- 测试覆盖持久 Modifier、GrantedTag 引用计数、Application Requirements、重复应用、查询和主动移除。
- 测试覆盖 Tick(0)、大 deltaTime、Infinite、到期顺序、Ability Tick 新增 Effect 下一帧推进。
- 测试覆盖 Modifier/Tag 中途失败回滚、Cleanup Error 继续清理、通知提交和 Shutdown。
- 使用 Unity 2022.3.62f2 自带 Mono/Roslyn，按 GameLogic 与 GameLogic.Combat.EditModeTests 两个独立程序集严格编译。
- 2026-07-30 外部双程序集结果：Passed: 264、Failed: 0、Total: 264。
- GAS Core 使用 warning-as-error 编译为 0 warnings、0 errors。
- Unity 生成的 GameLogic.csproj 构建为 0 errors；唯一 warning 位于既有 UIModule/UIBase.cs nullable 标注，与 S2-E 无关。
- 当前 Unity Editor 尚未刷新新增 Effect 测试文件到 GameLogic.Combat.EditModeTests.csproj，因此 Unity 原生 EditMode Test Runner 最终验证仍待 Editor Refresh 后完成。
