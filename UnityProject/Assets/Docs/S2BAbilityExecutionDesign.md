# S2-B AbilityExecution 生命周期核心详细设计

> 文档状态：代码已实现，等待 Unity EditMode Test Runner 最终验证
>
> 上级设计：[首个垂直切片详细设计](FirstVerticalSliceDetailedDesign.md)
>
> 前置任务：[S2-A AbilityDefinition 与 AbilitySpec 详细设计](S2AAbilityDefinitionSpecDesign.md)
>
> 本文档只实现单次技能释放实例的创建、查询和结束，不实现技能阶段、AbilityTask、输入、目标、Commit、GameplayEffect 或动画。

## 1. 任务目标

在 AbilityDefinition 和 AbilitySpec 持有层之上，建立 ASC 独占的单次技能释放记录，使 ASC 可以：

1. 从有效且 Enabled 的 AbilitySpec 创建一次 AbilityExecution。
2. 为每次成功释放分配稳定、不可复用的 AbilityExecutionId。
3. 快照本次释放使用的 Definition 和 AbilityLevel。
4. 保证同一个 ASC 同时最多执行一个角色技能动作。
5. 查询当前或指定 Execution 的只读数据。
6. 使用结构化原因确定性结束 Execution。
7. 在移除 Spec 或关闭 ASC 时先终止关联 Execution。
8. 为后续 Phase、Task、Interrupt、Commit 和表现层提供稳定生命周期边界。

最小流程：

```text
ASC.GrantAbility
  -> AbilitySpec
  -> ASC.TryExecuteAbility(specHandle)
  -> AbilityExecution
  -> AbilityExecutionId
  -> ASC.GetAbilityExecution
  -> ASC.EndAbility
  -> AbilityExecution 被清理
  -> AbilitySpec 继续存在
```

## 2. 本任务范围

### 2.1 包含

- `AbilityExecution` 内部运行记录。
- `AbilityExecutionState`。
- `AbilityEndReason`。
- `AbilityExecutionSnapshot`。
- Activate 的错误枚举、直接 Snapshot 查询和 End 返回值。
- ExecutionId 的失败原子分配。
- ASC 单一当前 Execution 存储。
- `TryExecuteAbility`。
- `GetAbilityExecution`。
- `TryGetCurrentAbilityExecution`。
- `HasActiveAbility`。
- `EndAbility`。
- RemoveAbility 与当前 Execution 的联动。
- Shutdown 与当前 Execution 的联动。
- 对应 EditMode 测试。

### 2.2 不包含

- `AbilityExecutionRequest` 和 Trigger 类型。
- 输入、HotbarUseSession、物品或 GameplayEvent 上下文。
- 目标数据和 TargetProvider。
- Casting、Committing、Active、Recovery 阶段。
- Ability 行为类、行为工厂和 AbilityTask。
- 自动计时、自动结束和阶段推进。
- Cost、Cooldown、Commit 和 GameplayEffect。
- 打断优先级、阶段打断矩阵和技能替换。
- Observer、公共事件和 UI Bridge。
- Animancer、动画、飞行物、AOE 和命中实现。
- Execution 历史记录和对象池。

## 3. Definition、Spec 与 Execution

三者表示不同生命周期的数据：

```text
AbilityDefinition
    全局共享且不可变的技能定义

AbilitySpec
    某个 ASC 长期持有的一份技能

AbilityExecution
    某份 AbilitySpec 发起的一次具体释放
```

以火球术为例：

```text
Fireball Definition / AbilityId 100
  -> Player Spec / Handle PlayerASC:7 / Level 3
      -> 第一次释放 / Execution PlayerASC:21 / Level Snapshot 3
      -> 第二次释放 / Execution PlayerASC:22 / Level Snapshot 4
```

规则：

- 一份 Definition 可以被多个 ASC 的多个 Spec 共享。
- 一份 Spec 可以先后创建多次 Execution。
- 一次 Execution 只能来自一份确定的 Spec。
- Execution 结束后删除，Spec 继续存在。
- Casting、Active 和 Recovery 是同一次 Execution 将来经历的阶段，不是不同 Execution。

## 4. Execution 与技能产物的生命周期边界

AbilityExecution 只表示角色从开始释放到角色动作完成的过程，不表示技能产生的全部对象都必须结束。

火球术示例：

```text
0.0s  创建 Execution A1
0.5s  Commit 并生成 Projectile P1
0.8s  Recovery 完成，Execution A1 结束
1.0s  Cooldown 结束，可以创建 Execution A2
2.0s  Projectile P1 命中并结算
```

在 A1 结束后，P1 仍然可以继续飞行。已经脱离角色动作的对象由其他系统管理：

```text
飞行物                 Projectile/CombatWorld
地面持续 AOE           CombatWorld 或独立战斗实体
延迟爆炸               Delayed Combat Action
目标身上的持续效果     目标 ASC 的 ActiveGameplayEffect
```

这些对象创建时必须复制后续结算需要的数据，不能依赖原 Execution 持续存在。可以保留 AbilityExecutionId 用于日志和归属，但不能把“Execution 已结束”解释为产物失效。

ASC Shutdown 只清理仍归 ASC 或 Execution 所有的运行内容，不追溯删除已经提交并转交给其他系统管理的飞行物、AOE、陷阱或目标身上的持续 Effect。

未来独立对象可以按实际需求定义 `Independent`、`EndWithSource` 或 `EndWithExecution` 等生命周期策略；本阶段不实现这些对象和策略类型。

## 5. AbilityExecutionId

### 5.1 身份结构

继续使用 S1-C 已实现的独立 Handle：

```text
AbilityExecutionId
    OwnerId
    LocalValue
```

规则：

- OwnerId 是创建 Execution 的 ASC Id。
- LocalValue 是该 ASC 内单调递增值。
- 默认值无效。
- OwnerId 无效或 LocalValue 为 0 时 ID 无效。
- 外部模块不能自行分配有效 ExecutionId。

### 5.2 分配规则

ExecutionId 只在全部激活校验通过后分配：

```text
校验 ASC
  -> 校验 SpecHandle
  -> 校验 Spec
  -> 校验 Enabled
  -> 校验当前无 Execution
  -> 校验计数器未溢出
  -> 分配 ExecutionId
  -> 创建并登记 Execution
```

失败规则：

- 任意激活失败都不消耗 LocalValue。
- 创建成功后，即使立刻结束也不回退计数器。
- 已结束 ExecutionId 永不复用。
- 计数器溢出后拒绝创建新 Execution，不回绕到旧值。

## 6. AbilityExecution 内部模型

```csharp
internal sealed class AbilityExecution
{
    internal AbilityExecutionId Id { get; }
    internal AbilitySpecHandle SpecHandle { get; }
    internal AbilityDefinition Definition { get; }
    internal int AbilityLevel { get; }
    internal AbilityExecutionState State { get; private set; }
    internal AbilityEndReason EndReason { get; private set; }
}
```

创建时数据来源：

```text
Id               ASC 本次成功分配的 ExecutionId
SpecHandle       发起本次释放的 Spec Handle
Definition       Spec 持有的不可变 Definition 引用
AbilityLevel     Spec 当前 Level 的值快照
State            Running
EndReason        None
```

规则：

- Execution 保存 Definition 引用，不复制 Definition 数据。
- Definition 不可变，因此多个 Spec 和 Execution 可以安全共享。
- AbilityLevel 必须复制，不能在执行中持续读取 Spec.Level。
- 激活后升级 Spec 只影响下一次 Execution。
- Execution 不保存内部 AbilitySpec 引用。
- 不快照 Enabled；Enabled 只在创建前校验。
- 激活后禁用 Spec 不终止当前 Execution。
- 本阶段不保存目标、输入、物品、来源对象和时间数据。

## 7. Request 延后设计

S2-B 接口使用：

```csharp
TryExecuteAbility(AbilitySpecHandle specHandle);
```

本阶段不创建空的 `AbilityExecutionRequest`，也不增加只为占位的 Trigger 枚举。

未来出现真实需求时，再引入类型化 Request，例如已经确定的目标快照、HotbarUseSessionId、ItemInstanceId 或蓄力参数。不同业务命令应在进入 ASC 前转换为 GAS 能理解的少量标准数据，不使用：

```text
object SourceObject
Dictionary<string, object>
任意参数数组
每个 Ability 一个 ASC 激活重载
```

## 8. Execution 生命周期状态

```csharp
internal enum AbilityExecutionState
{
    Running = 0,
    Ending = 1,
    Ended = 2,
}
```

流程：

```text
创建并登记
  -> Running
  -> 收到结束请求
  -> Ending
  -> 完成清理
  -> Ended
  -> 从 ASC 删除
```

规则：

- 前置验证完成后才创建 Execution，不需要公开 Created 或 Validating。
- Running 表示本次释放仍在执行。
- Ending 是同步清理期间的重入保护状态。
- Ended 后立即从 ASC 活动记录中移除。
- 不保留长期历史对象。
- 同一次 Execution 的结束清理最多执行一次。

未来技能阶段使用独立 `AbilityPhase` 表达：

```text
ExecutionState = Running / AbilityPhase = Casting
ExecutionState = Running / AbilityPhase = Active
ExecutionState = Running / AbilityPhase = Recovery
```

S2-B 不实现 AbilityPhase。

## 9. ASC 单一 Execution 存储

当前需求明确同一个角色不允许同时执行多个蓄力或技能动作，因此第一版使用：

```csharp
private AbilityExecution _currentExecution;
```

不提前建立 Execution Dictionary 或激活组。

规则：

- null 表示当前没有角色技能动作。
- Running 和 Ending 都占用当前 Execution 位置。
- 当前 Execution 未结束时，不创建第二个 Execution。
- TryExecuteAbility 不自动取消或替换旧 Execution。
- 后续阶段系统根据打断规则先结束旧 Execution，再重新尝试激活。
- 被动能力和长期 Buff 不通过永久 Execution 表达。
- 飞行物、AOE 和持续 Effect 不占用 `_currentExecution`。
- 未来确认真正并行能力需求后，再升级为 Dictionary 和激活组。

## 10. TryExecuteAbility

### 10.1 接口

```csharp
internal ExecuteAbilityError TryExecuteAbility(
    AbilitySpecHandle specHandle,
    out AbilityExecutionId executionId);
```

### 10.2 校验顺序

```text
ASC 是否 Active
  -> SpecHandle 是否结构有效
  -> SpecHandle.OwnerId 是否等于 ASC.Id
  -> Spec 是否存在
  -> Spec 是否 Enabled
  -> 当前是否已有 Execution
  -> ExecutionId 是否可分配
  -> 创建并登记 Execution
  -> 返回成功
```

### 10.3 返回错误与 ExecutionId

```csharp
internal enum ExecuteAbilityError
{
    None = 0,
    ComponentShutdown,
    InvalidSpecHandle,
    WrongOwner,
    SpecNotFound,
    AbilityDisabled,
    AnotherAbilityActive,
    ExecutionIdOverflow,
}
```

规则：

- ComponentShutdown 优先于其他错误。
- Spec 在 Grant 时已经验证 Definition，激活时不重复验证 Definition 结构。
- 成功返回 `ExecuteAbilityError.None`，并通过 `out` 返回 ExecutionId；不返回可变 Execution。
- 成功返回前 `_currentExecution` 必须已经登记完成。
- 失败直接返回具体错误枚举，`executionId` 保持无效。
- AnotherAbilityActive 只拒绝，不自动打断旧技能。
- 后续 Cost、Cooldown、Tag、目标和阶段校验插入 ID 分配之前。

## 11. Execution Snapshot 与查询

### 11.1 Snapshot

```csharp
internal readonly struct AbilityExecutionSnapshot
{
    internal AbilityExecutionId ExecutionId { get; }
    internal AbilitySpecHandle SpecHandle { get; }
    internal AbilityDefinition Definition { get; }
    internal long AbilityId { get; }
    internal int AbilityLevel { get; }
    internal AbilityExecutionState State { get; }
    internal AbilityEndReason EndReason { get; }
}
```

规则：

- ASC 不向外返回内部 AbilityExecution 引用。
- Definition 不可变，可以安全保存引用。
- AbilityId 必须等于 Definition.Id。
- Snapshot 是查询时值，不随后续状态改变。
- Running 时 EndReason 为 None。
- Ending 或 Ended 时 EndReason 是第一次有效结束原因。
- 默认 Snapshot 的 ExecutionId 无效。

### 11.2 按 ID 查询

```csharp
internal AbilityExecutionSnapshot GetAbilityExecution(
    AbilityExecutionId executionId);
```

契约错误：

```text
ComponentShutdown
InvalidExecutionId
WrongOwner
ExecutionNotFound
```

校验顺序：

```text
ASC Active
  -> ExecutionId 有效
  -> OwnerId 匹配
  -> 当前 ExecutionId 匹配
  -> 返回 Snapshot
```

### 11.3 当前查询

```csharp
internal bool TryGetCurrentAbilityExecution(
    out AbilityExecutionSnapshot execution);
internal bool HasActiveAbility { get; }
```

- 没有当前 Execution 时返回 false，输出默认 Snapshot。
- Running 和 Ending 时 HasActiveAbility 为 true。
- Ended 并移除后为 false。
- 查询不创建临时集合。

## 12. EndAbility

### 12.1 结束原因

```csharp
internal enum AbilityEndReason
{
    None = 0,
    Completed,
    Cancelled,
    Interrupted,
    AbilityRemoved,
    OwnerShutdown,
    InternalError,
}
```

详细打断来源后续扩展，本阶段不增加移动或技能优先级。

### 12.2 接口和契约错误

```csharp
internal AbilityExecutionSnapshot EndAbility(
    AbilityExecutionId executionId,
    AbilityEndReason reason);
```

```text
ComponentShutdown
InvalidExecutionId
WrongOwner
ExecutionNotFound
InvalidEndReason
```

成功直接返回最终 `AbilityExecutionSnapshot`。参数、所有权、生命周期或查询失败通过对应异常表达。

### 12.3 结束流程

```text
校验 ASC、ExecutionId 和 EndReason
  -> 找到当前 Execution
  -> State = Ending
  -> 保存第一次 EndReason
  -> 执行统一清理
  -> State = Ended
  -> 创建最终 Snapshot
  -> 清除 _currentExecution
  -> 直接返回最终 Snapshot
```

规则：

- None 不是有效结束原因。
- 第一次有效 EndReason 生效，清理重入不能覆盖。
- 清理和未来结束通知最多执行一次。
- 清理完成后重复 End 抛出 `KeyNotFoundException`。
- ExecutionNotFound 是调用方持有过期 ID 的契约错误，不产生额外副作用。
- S2-B 尚无 Task、动画和锁，只建立统一清理位置。

## 13. RemoveAbility 联动

RemoveAbility 保持 S2-A 已确认的立即移除语义：

```text
校验 SpecHandle
  -> 当前 Execution 是否来自该 Spec
  -> 是：以 AbilityRemoved 强制结束 Execution
  -> 完成 Execution 清理
  -> 删除 AbilitySpec
```

规则：

- 不等待当前技能自然完成。
- 不增加 PendingRemoval 或延迟删除。
- 当前 Execution 来自其他 Spec 时不受影响。
- SetAbilityEnabled(false) 不结束当前 Execution。
- Execution 清理期间 Spec 和 Definition 仍然有效。
- 未来通知顺序固定为 Execution Ended 在 AbilitySpec Removed 之前。
- 已经脱离 Execution 的 Projectile、AOE 和持续 Effect 不被追溯删除。

## 14. Shutdown 联动

确定性顺序：

```text
ASC State = ShuttingDown
  -> 当前 Execution 以 OwnerShutdown 强制结束
  -> 逆序清除全部 AbilitySpec
  -> 清除 GameplayTag
  -> 清除 Attribute
  -> ASC State = Shutdown
```

规则：

- 必须先结束 Execution，再删除 Spec。
- Shutdown 使用私有清理入口，不能被公共 EndAbility 的 IsActive 校验阻止。
- Shutdown 是绝对终止，不受普通打断规则影响。
- Shutdown 后不保留任何 Execution。
- Handle 计数器不回退、不复用。
- 重复 Shutdown 安全无副作用。
- Shutdown 不追溯删除已经转交给其他系统管理的技能产物。

## 15. Tick 与时间

S2-B 不增加 AbilityExecution.Tick、ElapsedTime 或默认持续时间。

```text
TryExecuteAbility
  -> Running
  -> 显式 EndAbility
  -> Ended
```

规则：

- ASC.Tick(deltaTime) 入口继续保留。
- 本阶段 Execution 不消费 deltaTime。
- Tick(0) 或有效正数不会自动推进或结束 Execution。
- 不在下一帧自动完成空技能。
- 后续 Phase 实现后才由 ASC Tick 当前 Execution。
- 后续只使用 Actor 传入的实体 deltaTime，不读取 UnityEngine.Time 或 GameTime。
- 完全暂停传入 0 时不得推进技能阶段。

## 16. Observer 与事件

S2-B 不增加 ExecutionStarted、PhaseChanged、ExecutionEnded 事件或公共 Observer。

当前观察方式：

- 激活调用方读取 `ExecuteAbilityError`，并在成功时使用输出的 ExecutionId。
- 主动结束调用方直接读取最终 `AbilityExecutionSnapshot`。
- 其他代码通过只读查询读取当前 Execution。

未来出现 Hotbar Session、动画和 UI Bridge 等真实消费者后，再设计统一 Observer。GAS Core 不发送 TEngine GameEvent；TEngine 事件转换仍由外层 Bridge 负责。逐帧进度不通过事件广播。

## 17. 线程与重入约束

- 所有 Execution API 都是同步调用。
- S2-B 不保证线程安全，不加锁。
- Ending 状态用于同步清理期间的重入保护。
- 激活和结束过程中不允许修改 `_currentExecution` 为第二个实例。
- 未来增加回调后，必须保持第一次 EndReason 和一次清理语义。
- 冷却、资源不足、技能互斥等普通玩法拒绝使用 `ExecuteAbilityError`，不以异常表达；查询和生命周期契约错误直接抛异常。

## 18. 测试设计

### 18.1 创建与快照

| 用例 | 期望 |
|---|---|
| 有效 Spec 激活 | 创建 Running Execution |
| 成功 ExecutionId | OwnerId 等于 ASC.Id |
| Spec Level=3 | Execution 快照 Level=3 |
| 激活后 Spec 升级 | 当前 Execution Level 不变 |
| Definition | 与 Spec Definition 为同一不可变引用 |
| 默认 Snapshot | ExecutionId 无效 |

### 18.2 激活失败

| 用例 | 期望 |
|---|---|
| ASC Shutdown | ComponentShutdown |
| 默认 SpecHandle | InvalidSpecHandle |
| 其他 ASC Handle | WrongOwner |
| 已移除 Spec | SpecNotFound |
| Disabled Spec | AbilityDisabled |
| 已有 Execution | AnotherAbilityActive |
| ExecutionId 溢出 | ExecutionIdOverflow |
| 任意失败 | 不消耗 LocalValue |

### 18.3 查询

| 用例 | 期望 |
|---|---|
| 有效 ID | 返回只读 Snapshot |
| 当前查询 | 返回同一 Execution |
| 默认 ID | InvalidExecutionId |
| 其他 ASC ID | WrongOwner |
| 已结束 ID | ExecutionNotFound |
| 无当前 Execution | ExecutionNotFound |
| Running/Ending | HasActiveAbility=true |
| 结束完成 | HasActiveAbility=false |

### 18.4 结束

| 用例 | 期望 |
|---|---|
| Completed | 返回 Ended Snapshot |
| None | InvalidEndReason，Execution 保留 |
| 错误 ID | 不影响当前 Execution |
| 重复结束 | ExecutionNotFound |
| 正常结束 | Spec 仍存在 |
| 再次激活 | 新 ID，不复用旧值 |
| 最终 Snapshot | 保留第一次有效 EndReason |

### 18.5 Spec 和 Shutdown 联动

| 用例 | 期望 |
|---|---|
| Disable 活动 Spec | Execution 不结束 |
| Remove 活动 Spec | 以 AbilityRemoved 强制结束 |
| Remove 其他 Spec | 当前 Execution 不受影响 |
| Remove 完成 | Spec 和 Execution 均不存在 |
| Shutdown | 以 OwnerShutdown 结束当前 Execution |
| Shutdown 顺序 | 先 Execution，后 Spec |
| 重复 Shutdown | 安全无副作用 |
| Shutdown 后 API | ComponentShutdown 或 false |

### 18.6 Tick

| 用例 | 期望 |
|---|---|
| Tick(0) | Execution 不变化 |
| Tick(正常 deltaTime) | Execution 不自动结束 |
| Tick 后查询 | 快照核心数据保持不变 |

## 19. 验收标准

- ASC 可以从有效 Enabled Spec 创建一次 Execution。
- 每次成功创建获得唯一且不复用的 AbilityExecutionId。
- 失败激活不消耗 ExecutionId LocalValue。
- Execution 保存不可变 Definition 引用和 AbilityLevel 快照。
- Spec 升级不改变已经运行的 Execution Level。
- 同一个 ASC 同时最多存在一个角色动作 Execution。
- 技能产物可以脱离 Execution 独立运行。
- 外部只能获得 Snapshot，不能获得可变 Execution。
- EndReason、最终 Snapshot 和错误结果正确。
- RemoveAbility 立即强制结束对应 Execution 后再删除 Spec。
- Shutdown 先结束 Execution，再清理 Spec、Tag 和 Attribute。
- Tick 不读取 Unity 时间，也不提前实现阶段计时。
- 不引入 Request、Trigger、Phase、Task、Observer、Effect 或动画依赖。
- 新旧全部 EditMode 测试通过。
- 生产代码位于 Module/CombatModule，命名空间保持 `GameLogic.Combat.GAS`。

## 20. 已确认规则汇总

1. Execution 是某份 AbilitySpec 发起的一次技能释放实例。
2. 一份 Spec 可以先后创建多次 Execution，一次 Execution 只能来自一份 Spec。
3. Execution 保存 Definition 不可变引用，并快照创建时 AbilityLevel。
4. S2-B 暂不实现 AbilityExecutionRequest 或 Trigger，等真实参数出现后再设计。
5. ExecutionState 与未来 AbilityPhase 分离，本阶段只实现 Running、Ending、Ended。
6. 同一个 ASC 同时最多有一个角色动作 Execution。
7. 飞行物、AOE、陷阱和持续 Effect 可以脱离 Execution 独立运行。
8. ASC 使用单个 `_currentExecution`，不提前建立并发 Dictionary。
9. TryExecuteAbility 完成全部校验后才分配 ExecutionId，失败不消耗 ID。
10. 激活成功只返回 ExecutionId，外部查询使用不可变 Snapshot。
11. EndAbility 使用结构化 EndReason，第一次有效原因生效，清理最多执行一次。
12. RemoveAbility 立即以 AbilityRemoved 强制结束对应 Execution，不等待自然完成。
13. SetAbilityEnabled(false) 不终止已经存在的 Execution。
14. Shutdown 以 OwnerShutdown 结束当前 Execution，再逆序清理 Spec。
15. ASC Shutdown 不追溯删除已经转交给其他系统管理的技能产物。
16. S2-B Execution 不 Tick、不累计时间、不自动结束。
17. S2-B 不发布公共事件，Observer 在出现真实消费者后设计。
18. GAS Core 保持纯 C#，不依赖 UnityEngine、TEngine、输入、动画或 GameplayEffect。

以上规则已经全部确认，并已按本设计完成 S2-B 运行时代码和测试实现。

## 21. 实现记录

### 21.1 已实现内容

- 新增 AbilityExecution、AbilityExecutionState 和 AbilityEndReason。
- 新增不可变 AbilityExecutionSnapshot。
- 新增 ExecuteAbilityError；Query 和 End 直接返回 Snapshot，当前查询使用 Try + out。
- ASC 已接入激活、按 ID 查询、当前查询、显式结束和 HasActiveAbility。
- 激活成功快照 Definition 引用与 AbilityLevel，失败不消耗 ExecutionId。
- 同一个 ASC 同时只持有一个角色动作 Execution。
- SetAbilityEnabled(false) 不终止当前 Execution。
- RemoveAbility 已接入 AbilityRemoved 强制终止，再删除 Spec。
- Shutdown 已接入 OwnerShutdown 强制终止，再清理 Spec、Tag 和 Attribute。
- Tick 保持不推进 S2-B Execution，不增加 Request、Phase、Task 或事件依赖。

### 21.2 测试与验证

- 新增 1 个 AbilityExecution EditMode 测试文件，共 27 个 NUnit 测试实例。
- 使用与 Unity 一致边界的 GameLogic 和 GameLogic.Combat.EditModeTests 两个独立程序集编译并运行测试。
- 2026-07-30 外部验证结果：Passed: 160、Failed: 0、Total: 160。
- 生产程序集外部编译结果为 0 个警告、0 个错误。
- 当前运行中的 Unity Editor 尚未刷新生成工程和 ScriptAssemblies，因此 Unity EditMode Test Runner 最终验证仍待完成。
