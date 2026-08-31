# S2-C AbilityExecution 执行层详细设计

> 文档状态：代码已实现，等待 Unity EditMode Test Runner 最终验证
>
> 上级设计：[首个垂直切片详细设计](FirstVerticalSliceDetailedDesign.md)
>
> 前置任务：[S2-B AbilityExecution 生命周期核心详细设计](S2BAbilityExecutionDesign.md)
>
> 本文档让 AbilityDefinition 可以创建具体 AbilityExecution，并由 ASC 驱动其 Start、Tick 和 End。本文档不实现 AbilityTask、技能阶段、输入、目标、GameplayEffect 或动画。

## 1. 任务目标

S2-B 已经建立 Execution 的身份、快照、查询和结束生命周期，但当前 Execution 只是被 ASC 手动创建和结束的运行记录，没有代码负责执行具体技能。

S2-C 需要解决：

1. Definition 如何绑定对应的 Execution 创建方式。
2. ASC 如何创建正确的具体 Execution 类型。
3. Execution 如何同时承担“一次释放记录”和“本次技能执行实例”。
4. 具体 Execution 如何实现 OnStart、OnTick 和 OnEnd。
5. Execution 如何在不公开完整 ASC 的前提下请求结束自身。
6. Factory 创建失败和 Start 失败如何保持身份分配边界。
7. 技能代码异常时如何保证 Execution 最终清理。
8. 为下一阶段 AbilityTask 提供明确的真正所有者。

执行链：

```text
AbilityDefinition
  -> IAbilityExecutionFactory
  -> concrete AbilityExecution
  -> ASC.Start / ASC.Tick / ASC.End
  -> future AbilityTask
```

## 2. 本任务范围

### 2.1 包含

- `IAbilityExecutionFactory`。
- `AbilityExecutionCreationContext`。
- AbilityDefinition 的不可变 Factory 引用。
- AbilityDefinition 对 Factory 的有效性验证。
- AbilityExecution 从 sealed 运行记录改为 abstract 执行基类。
- AbilityExecution 的 Created、Running、Ending、Ended 状态。
- Start、Tick、End 模板方法。
- OnStart、OnTick、OnEnd 扩展点。
- Execution 私有 Owner ASC 绑定和解除。
- 具体 Execution 受限的 TryEndAbility。
- ASC 的 Factory 创建、候选 ID、登记和 Start 流程。
- ASC.Tick 对当前 Execution 的驱动。
- Factory、Start、Tick、End 异常处理。
- ExecuteAbilityError 与输出 ExecutionId 的创建前/创建后失败语义。
- 对应 EditMode 测试和旧测试迁移。

### 2.2 不包含

- 独立 `IAbilityExecution` 运行对象。
- AbilityTask 和 AbilityTaskId。
- AbilityPhase 和阶段流水线。
- AbilityExecutionRequest。
- 输入、HotbarUseSession 和物品上下文。
- TargetData 和 TargetProvider。
- Cost、Cooldown、Commit 和 GameplayEffect。
- GameplayEvent 和外部回调转发。
- Animancer、飞行物和 AOE。
- 公共 Observer、UI Bridge 和 TEngine GameEvent。
- Factory 全局注册表、ExecutionTypeId 和 Luban 配置。
- 对象池和并行 Execution。

## 3. 三层模型保持不变

S2-C 不增加第四个与 Execution 一一对应的 Ability 运行对象：

```text
AbilityDefinition
    技能模板和固定配置

AbilitySpec
    某个角色持有的一份技能

AbilityExecution
    某份 Spec 发起的一次具体释放
    同时执行这一次技能的代码
```

不采用：

```text
AbilityExecution -> IAbilityExecution
```

原因是二者生命周期完全相同且永远一一对应。拆分会增加一次运行对象、委托转发和清理关系，却不能减少当前核心复杂度。

具体技能通过 AbilityExecution 子类表达：

```text
FireballExecution
DashExecution
TestCastStrikeExecution
```

通用数据驱动技能后续可以共享同一个通用 Execution 子类，不要求每个 Definition 都有独立类。

## 4. Definition 与 Factory

### 4.1 Factory 接口

```csharp
internal interface IAbilityExecutionFactory
{
    bool TryCreate(
        in AbilityExecutionCreationContext context,
        out AbilityExecution execution);
}
```

Factory 是共享且无状态的创建器，不是一次释放实例。

### 4.2 CreationContext

```csharp
internal readonly struct AbilityExecutionCreationContext
{
    internal AbilityExecutionId ExecutionId { get; }
    internal AbilitySpecHandle SpecHandle { get; }
    internal AbilityDefinition Definition { get; }
    internal int AbilityLevel { get; }
}
```

CreationContext 只携带构造 Execution 所需的稳定数据，不包含：

```text
AbilitySystemComponent 引用
输入
目标
物品
动画
任意 object 上下文
```

### 4.3 Definition 扩展

```csharp
internal sealed class AbilityDefinition
{
    long Id { get; }
    internal string DebugName { get; }
    internal int MaxLevel { get; }
    internal IAbilityExecutionFactory ExecutionFactory { get; }
}
```

Definition 有效性增加：

```text
ExecutionFactory != null
```

Factory 仍是不可变引用。多个 Definition 可以共享同一个 Factory。

### 4.4 Factory 规则

- 每次成功调用必须返回新的 Execution。
- Factory 只构造，不启动、不登记 Execution。
- Factory 不能访问 ASC。
- Factory 不能分配 ExecutionId。
- Factory 返回 false 表示创建失败。
- 返回 true 但 Execution 为 null 仍然是创建失败。
- Factory 抛出异常由 ASC 捕获并转换为结构化错误。
- ASC 不使用反射、字符串类型名或 Activator.CreateInstance。
- 第一版代码 Provider 直接向 Definition 注入 Factory。
- 后续 Luban 可以保存稳定 ExecutionTypeId，由 Provider 解析成 Factory 后再构造 Definition。
- GAS Core 不建立静态 AbilityId 到具体 Execution 类型的硬编码 switch。

## 5. AbilityExecution 执行基类

### 5.1 核心结构

```csharp
internal abstract class AbilityExecution
{
    private AbilitySystemComponent _owner;

    internal AbilityExecutionId Id { get; }
    internal AbilitySpecHandle SpecHandle { get; }
    internal AbilityDefinition Definition { get; }
    internal int AbilityLevel { get; }
    internal AbilityExecutionState State { get; private set; }
    internal AbilityEndReason EndReason { get; private set; }

    internal bool Start();
    internal void Tick(float deltaTime);
    internal AbilityExecutionSnapshot End(AbilityEndReason reason);

    protected abstract void OnStart();
    protected virtual void OnTick(float deltaTime);
    protected virtual void OnEnd(AbilityEndReason reason);

    protected bool TryEndAbility(AbilityEndReason reason);
}
```

基类模板方法不能被具体技能覆盖。具体技能只覆盖 protected Hook。

### 5.2 构造

具体 Execution 通过 CreationContext 调用基类构造：

```csharp
protected AbilityExecution(
    in AbilityExecutionCreationContext context);
```

基类复制：

```text
ExecutionId
SpecHandle
Definition
AbilityLevel
```

构造完成时：

```text
State = Created
EndReason = None
Owner = null
```

## 6. Execution 状态

S2-B 状态扩展为：

```csharp
internal enum AbilityExecutionState
{
    Created = 0,
    Running = 1,
    Ending = 2,
    Ended = 3,
}
```

流程：

```text
Factory 构造
  -> Created

ASC 绑定并登记后 Start
  -> Running
  -> OnStart

ASC Tick
  -> OnTick

结束
  -> Ending
  -> future Task cleanup
  -> OnEnd
  -> Ended
```

规则：

- Factory 返回对象必须处于 Created。
- Start 先切换 Running，再调用 OnStart。
- OnStart 可以立即结束技能。
- 重复 Start 不再次执行 OnStart。
- 只有 Running 接收 Tick。
- Ending 和 Ended 不接收 Tick。
- Created Snapshot 只用于内部构造验证，正常外部查询不会观察到。

## 7. Owner ASC 绑定

### 7.1 绑定方式

Execution 基类私有保存所属 ASC：

```csharp
private AbilitySystemComponent _owner;
```

ASC 在 Factory 创建并验证 Execution 后执行内部绑定。具体子类不能读取 `_owner`，也不能取得完整 ASC。

绑定校验：

```text
Owner 非 null
当前尚未绑定 Owner
Owner.Id == ExecutionId.OwnerId
Owner.Id == SpecHandle.OwnerId
State == Created
```

### 7.2 受限反向调用

当前只提供：

```csharp
protected bool TryEndAbility(AbilityEndReason reason);
```

它调用 ASC 的内部入口：

```csharp
TryEndAbilityFromExecution(
    AbilityExecution execution,
    AbilityEndReason reason);
```

ASC 必须校验：

```text
ReferenceEquals(_currentExecution, execution)
ExecutionId 匹配
Execution.State == Running
EndReason 有效
```

规则：

- Owner 引用不向具体技能公开。
- Factory 创建期间没有 Owner。
- Execution 只能绑定一次。
- OnStart、OnTick 和未来 Task 回调可以请求结束自身。
- TryEndAbility 成功后具体技能应立即 return。
- Ended 后所有受限运行操作都拒绝。
- 全部清理完成后 ASC 解除 Owner。
- Detach 后 TryEndAbility 返回 false。
- 旧 Execution 不能结束新 Execution。
- 后续 Attribute、Effect 等能力出现真实需求后，再增加明确的 protected 操作；不公开 ASC。

## 8. 候选 ExecutionId 与 Factory 创建

当前立即递增的 Reserve 流程调整为候选 ID 流程：

```text
读取 nextAbilityExecutionLocalValue
  -> 构造候选 ExecutionId
  -> Factory 创建
  -> 校验 Execution
  -> 绑定 Owner
  -> 登记当前 Execution
  -> 递增 LocalValue
  -> Start
```

Factory 返回对象必须与 Context 一致：

```text
Execution.Id == Context.ExecutionId
Execution.SpecHandle == Context.SpecHandle
ReferenceEquals(Execution.Definition, Context.Definition)
Execution.AbilityLevel == Context.AbilityLevel
Execution.State == Created
Execution.EndReason == None
Execution 尚未绑定 Owner
```

任一不一致统一视为 ExecutionCreationFailed，不消耗候选 ID。

## 9. TryExecuteAbility 完整流程

```text
校验 ASC Active
  -> 校验 SpecHandle
  -> 校验 Owner
  -> 查找 Spec
  -> 校验 Enabled
  -> 校验当前无 Execution
  -> 校验 Definition 和 Factory
  -> 校验 ExecutionId 未溢出
  -> 构造候选 ID 和 CreationContext
  -> Factory.TryCreate
  -> 校验返回 Execution
  -> 绑定 Owner
  -> 登记 _currentExecution
  -> 正式递增 ExecutionId LocalValue
  -> Execution.Start
  -> 返回结果
```

Cost、Cooldown、Tag、目标等未来校验仍必须位于候选 ID 和 Factory 创建之前。

## 10. ExecuteAbilityError 语义

错误增加：

```text
ExecutionCreationFailed
ExecutionStartFailed
```

`TryExecuteAbility` 直接返回错误枚举，并仅在成功时通过 `out AbilityExecutionId` 输出有效 ID。

### 10.1 创建前失败

包括：

```text
Spec 校验失败
并发阻塞
Factory 返回失败/null
Factory 异常
Execution 与 Context 不匹配
Owner 绑定失败
```

返回：

```text
对应 ExecuteAbilityError
ExecutionId 无效
LocalValue 不消耗
```

### 10.2 Start 失败

Execution 已登记后 OnStart 抛出异常：

```text
ASC 捕获异常
  -> 如果仍是当前 Running Execution
  -> 以 InternalError 强制结束
  -> 返回 ExecutionStartFailed
```

返回：

```text
ExecuteAbilityError.ExecutionStartFailed
输出 ExecutionId 无效
LocalValue 已消耗
```

### 10.3 瞬时正常结束

OnStart 主动 Completed 或 Cancelled：

```text
ExecuteAbilityError.None
输出 ExecutionId 有效
返回时当前 Execution 可能已经不存在
```

这次释放真实创建并执行过，因此不是 StartFailed。

## 11. Start

ASC 必须先绑定 Owner 和登记当前 Execution，再调用 Start。这样 OnStart 内 TryEndAbility 可以通过 ASC 的当前实例校验。

```text
Created
  -> Running
  -> OnStart
```

规则：

- Start 只允许执行一次。
- OnStart 是具体技能必须实现的入口。
- OnStart 可以立即请求结束。
- OnStart 可以在 S2-D 创建 Task。
- Start 返回后 State 可以是 Running 或 Ended。
- OnStart 抛出异常由 ASC 转换为 ExecutionStartFailed。
- OnStart 已经执行后 ID 不能回退。

## 12. Tick

ASC 保留现有 IsActive、deltaTime 和 `_isTicking` 校验，然后驱动当前 Running Execution：

```text
捕获 _currentExecution 引用
  -> 确认 State == Running
  -> Execution.Tick(deltaTime)
  -> OnTick(deltaTime)
```

规则：

- 每帧只捕获一次当前 Execution 引用。
- OnTick 可以同步 TryEndAbility。
- TryEndAbility 成功后具体代码应立即 return。
- ASC 在异常处理前重新校验捕获对象仍是当前 Running Execution。
- OnTick 抛出异常时以 InternalError 结束。
- 已经自我结束后再抛出的异常不能影响后续 Execution。
- Tick(0) 仍可以调用 OnTick，保持固定驱动结构。
- 技能不得在 deltaTime 为 0 时推进依赖时间的内容。
- 不读取 UnityEngine.Time、GameTime 或全局 TimeScale。
- S2-D 再确认 OnTick 与 AbilityTask.Tick 的顺序。

## 13. End 与清理

结束流程：

```text
ASC 校验当前 Execution
  -> Execution.State = Ending
  -> 保存第一次 EndReason
  -> future 逆序取消 Running Task
  -> OnEnd(reason)
  -> Execution.State = Ended
  -> 创建最终 Snapshot
  -> DetachOwner
  -> ASC._currentExecution = null
```

规则：

- 第一次有效 EndReason 生效。
- Running 才能进入 Ending。
- 重复 End 不重复执行 OnEnd。
- 清理期间 ASC 仍持有 `_currentExecution`，阻止新技能启动。
- Owner 在 OnEnd 期间仍然绑定。
- Ending 状态拒绝 TryEndAbility、Start 和未来 StartTask。
- OnEnd 抛出异常不能阻止进入 Ended。
- OnEnd 异常不覆盖第一次 EndReason。
- 只要最终到达 Ended，`End` 仍直接返回最终 Snapshot。
- 清理异常记录日志，不让角色卡在 Ending。
- S2-D 接入 Task 后先取消 Task，再执行 OnEnd。
- 全部基础清理后才解除 Owner 和清除 ASC 当前引用。

清理异常记录到调试日志，不改变最终 Snapshot 的 EndReason，也不再额外包装内部 End Result。

## 14. Remove 与 Shutdown

既有规则保持不变，但结束动作改为调用 Execution 模板：

```text
RemoveAbility
  -> 当前 Execution 来自该 Spec
  -> Execution.End(AbilityRemoved)
  -> DetachOwner
  -> 删除 Spec
```

```text
Shutdown
  -> State = ShuttingDown
  -> Execution.End(OwnerShutdown)
  -> DetachOwner
  -> 逆序清理 Spec
  -> 清理 Tag 和 Attribute
  -> State = Shutdown
```

具体 Execution 的 OnEnd 分别收到 AbilityRemoved 或 OwnerShutdown。

已转交给 CombatWorld 的独立 Projectile、AOE 和持续 Effect 仍不被追溯删除。

## 15. 具体技能示例

```csharp
internal sealed class TestCastStrikeExecution : AbilityExecution
{
    internal TestCastStrikeExecution(
        in AbilityExecutionCreationContext context)
        : base(context)
    {
    }

    protected override void OnStart()
    {
        // S2-D 在这里创建读条 Task。
    }

    protected override void OnTick(float deltaTime)
    {
        // S2-D/S2-E 根据 Task 和 Phase 推进。
    }

    protected override void OnEnd(AbilityEndReason reason)
    {
        // 只清理这次释放仍拥有的具体内容。
    }
}
```

Factory：

```csharp
internal sealed class TestCastStrikeExecutionFactory
    : IAbilityExecutionFactory
{
    public bool TryCreate(
        in AbilityExecutionCreationContext context,
        out AbilityExecution execution)
    {
        execution = new TestCastStrikeExecution(context);
        return true;
    }
}
```

本阶段正式代码只需要 Core 接口和基类。测试使用测试 Factory/Execution，不添加无行为的默认 Factory。

## 16. 测试设计

### 16.1 Definition 与 Factory

| 用例 | 期望 |
|---|---|
| Factory 为空 | Definition 无效，Grant 为 InvalidDefinition |
| 有效 Factory | Definition 保留同一引用 |
| 多 Definition 共享 Factory | 各自创建独立 Execution |
| CreationContext | Id、Spec、Definition、Level 正确 |

### 16.2 Factory 失败

| 用例 | 期望 |
|---|---|
| 返回 false | ExecutionCreationFailed |
| 返回 true 但 null | ExecutionCreationFailed |
| 抛出异常 | 捕获并返回 ExecutionCreationFailed |
| Id 不匹配 | ExecutionCreationFailed |
| SpecHandle 不匹配 | ExecutionCreationFailed |
| Definition/Level 不匹配 | ExecutionCreationFailed |
| State 非 Created | ExecutionCreationFailed |
| 已绑定 Owner | ExecutionCreationFailed |
| 任意 CreationFailed | 不消耗 ID、不登记 Execution |

### 16.3 Start

| 用例 | 期望 |
|---|---|
| 正常 Start | Created -> Running，OnStart 一次 |
| OnStart 检查 | 已经绑定并登记 |
| OnStart 立即 Completed | 激活成功，返回时无当前 Execution |
| OnStart 立即 Cancelled | 激活成功，最终原因正确 |
| OnStart 抛异常 | ExecutionStartFailed |
| StartFailed | ID 有效且已消耗 |
| StartFailed 清理 | Ended / InternalError / Owner 解除 |
| 重复 Start | 不重复执行 Hook |

### 16.4 Tick

| 用例 | 期望 |
|---|---|
| Tick(0) | OnTick 收到 0 |
| Tick(0.25) | OnTick 收到相同值 |
| 无 Execution | 不调用技能代码 |
| 已结束 | 不再 Tick |
| OnTick Completed | 同帧结束并清除 |
| OnTick 异常 | InternalError 结束 |
| 先结束后异常 | 不影响后续 Execution |
| ASC Tick 重入 | 保持原拒绝规则 |

### 16.5 End 与 Owner

| 用例 | 期望 |
|---|---|
| 外部 End | OnEnd 收到相同原因 |
| Remove | OnEnd 收到 AbilityRemoved |
| Shutdown | OnEnd 收到 OwnerShutdown |
| OnEnd 异常 | 仍 Ended 并从 ASC 清除 |
| 重复 End | OnEnd 一次 |
| 清理期间 | State Ending，ASC 仍持有当前实例 |
| 结束完成 | Owner 解除 |
| Detach 后 TryEnd | false |
| 旧 Execution 请求 | 不能结束新 Execution |

### 16.6 返回错误与回归

| 用例 | 期望 |
|---|---|
| CreationFailed | 返回 ExecutionCreationFailed / 输出 ID 无效 / 不消耗 ID |
| StartFailed | 返回 ExecutionStartFailed / 输出 ID 无效 / 已消耗内部 ID |
| 正常或瞬时完成 | 返回 None / 输出 ID 有效 |
| Level 修改 | 当前 Execution 快照不变 |
| Disable Spec | 当前 Execution 不结束 |
| 现有测试 | 全部继续通过 |

## 17. 验收标准

- Definition 可以稳定绑定具体 Execution 创建方式。
- AbilityExecution 本身是一次技能执行实例，不增加独立 IAbilityExecution。
- ASC 不使用反射、字符串类型名或 Activator.CreateInstance。
- Factory 创建失败不消耗 ExecutionId。
- Execution 登记并消耗 ID 后才执行 OnStart。
- StartFailed 保留有效且不可复用的 ExecutionId。
- ASC 正确驱动 OnStart、OnTick 和 OnEnd。
- Execution 只能通过基类受限入口请求所属 ASC 结束自身。
- 具体子类不能取得完整 ASC。
- Start、Tick 和 End 异常不会残留 Execution 或 Owner 引用。
- Remove 和 Shutdown 的 EndReason 与清理顺序保持不变。
- 不提前实现 Task、Phase、Effect、输入或动画。
- 生产代码保持纯 C# 和 `GameLogic.Combat.GAS` 命名空间。
- 新旧外部双程序集测试全部通过，并如实记录 Unity 原生验证状态。

## 18. 已确认规则汇总

1. AbilityExecution 既是一次释放记录，也是本次技能执行实例。
2. 不增加与 Execution 一一对应的 IAbilityExecution 对象。
3. AbilityDefinition 保存共享、无状态的 IAbilityExecutionFactory。
4. Factory 使用 CreationContext 创建具体 Execution，不访问 ASC、不负责启动和登记。
5. Definition Factory 为空时 Definition 无效。
6. Execution 增加 Created，并通过不可覆盖的 Start、Tick、End 模板驱动 Hook。
7. ASC 必须先绑定 Owner、登记 Execution、消耗 ID，再调用 OnStart。
8. Execution 基类 private 持有 Owner ASC，具体子类只能使用受限 protected 操作。
9. 不采用 DriveResult 或通用命令返回管线。
10. ASC 校验对象引用、ExecutionId 和状态后才接受 Execution 的结束请求。
11. Factory 创建失败不消耗 ID，Start 失败已经消耗 ID。
12. OnStart 瞬时正常结束仍视为激活成功。
13. ASC 只 Tick 当前 Running Execution，并在异常前重新校验捕获实例。
14. OnEnd 异常不能阻止 Ended、Owner 解除和 ASC 当前引用清除。
15. Remove 和 Shutdown 继续分别使用 AbilityRemoved 与 OwnerShutdown。
16. S2-C 不实现 AbilityTask；AbilityTask 顺延为 S2-D，并由 Execution 创建和驱动。

以上规则已经全部确认，并已按本设计完成 S2-C 运行时代码和测试实现。

## 19. 实现记录

### 19.1 已实现内容

- 新增 `IAbilityExecutionFactory` 和不可变 `AbilityExecutionCreationContext`。
- AbilityDefinition 已持有不可变 Factory 引用，并将 Factory 纳入 Definition 有效性校验。
- AbilityExecution 已改为抽象执行基类，提供 Created、Running、Ending、Ended 生命周期和不可覆盖的 Start、Tick、End 模板方法。
- Execution 私有持有 Owner ASC，具体技能只能通过受限的 `TryEndAbility` 请求结束自身。
- ASC 已接入候选 ExecutionId、Factory 创建、CreationContext 一致性校验、Owner 绑定、登记、Start 和 Tick 驱动。
- Factory 创建失败不会消耗 ExecutionId；Start 失败保留有效 ID，并返回 `ExecutionStartFailed`。
- OnStart 可同步完成或取消；Start、Tick 和 End 异常均不会残留当前 Execution 或 Owner 引用。
- RemoveAbility 和 Shutdown 分别通过 `AbilityRemoved`、`OwnerShutdown` 进入统一 End 流程。
- 本阶段未引入 AbilityTask、Phase、Effect、输入、动画或 Unity/TEngine 依赖。

### 19.2 测试与验证

- 新增 S2-C AbilityExecution 执行层测试，共 26 个 NUnit 测试实例。
- 迁移既有 AbilityDefinition 测试构造方式，并移除 1 个依赖旧生命周期内部 API 的过时测试。
- 使用与 Unity 一致边界的 GameLogic 和 GameLogic.Combat.EditModeTests 两个独立程序集编译并运行测试。
- 2026-07-30 外部验证结果：Passed: 185、Failed: 0、Total: 185。
- 生产程序集外部编译结果为 0 个警告、0 个错误。
- 当前 Unity 生成工程和 ScriptAssemblies 尚未包含新增 Factory 与 S2-C 测试类型，因此 Unity EditMode Test Runner 最终验证仍待编辑器刷新后完成。
