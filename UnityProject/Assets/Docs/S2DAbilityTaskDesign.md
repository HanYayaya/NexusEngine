# S2-D AbilityTask 生命周期核心详细设计

> 文档状态：代码已实现，等待 Unity EditMode Test Runner 最终验证
>
> 上级设计：[首个垂直切片详细设计](FirstVerticalSliceDetailedDesign.md)
>
> 前置任务：[S2-C AbilityExecution 执行层详细设计](S2CAbilityExecutionExecutionDesign.md)
>
> 本文档建立由 AbilityExecution 创建、持有、驱动和清理的 AbilityTask 生命周期核心。本文档不实现正式业务 Task、AbilityPhase、GameplayEvent、输入、GameplayEffect 或动画适配。

## 1. 任务目标

S2-C 已经让 AbilityExecution 成为一次技能释放的实际执行实例，并由 ASC 驱动 Start、Tick 和 End。当前 Execution 只能把全部持续逻辑直接写在 OnTick 中，尚不能表达“等待时间”“等待输入”“等待动画事件”等可组合的子操作。

S2-D 需要解决：

1. AbilityTask 的职责边界和唯一 Owner。
2. Task 如何获得稳定身份并抵御过期回调。
3. Task 如何启动、Tick、完成、取消、失败和清理。
4. 一个 Execution 如何安全持有多个并行 Task。
5. Task 如何向 Execution 报告结束，但不决定 Ability 的业务流程。
6. Tick 中新增、结束和取消 Task 时如何避免跳过或重复驱动。
7. Execution 结束时如何逆序清理全部 Task。
8. 普通 Task 失败、实现异常和清理异常如何区分。
9. 如何为后续 Wait、Input、Animancer 和 GameplayEvent Task 提供稳定基础。

执行链保持为：

```text
Actor
  -> AbilitySystemComponent.Tick(deltaTime)
       -> AbilityExecution.Tick(deltaTime)
            -> AbilityTask.Tick(deltaTime)
```

## 2. 本任务范围

### 2.1 包含

- 独立的 AbilityTaskId。
- AbilityTaskState 和 AbilityTaskEndReason。
- AbilityTaskEndContext 和 AbilityTaskEndedContext。
- AbilityTask 抽象执行基类。
- Start、Tick 和 End 模板方法。
- OnStart、OnTick 和 OnEnd 扩展点。
- Task 私有 Owner Execution 绑定和解除。
- Task 受限的 Complete、Cancel 和 Fail 请求。
- Execution 的 Task LocalValue 分配。
- Execution 的活动 Task List。
- Execution.StartTask 和 Execution.TryCancelTask。
- Execution.OnTaskEnded 通知入口。
- 多 Task 顺序 Tick 和遍历期间修改规则。
- Execution 结束时的逆序 Task 清理。
- Start、Tick、End 和通知异常处理。
- Start 的直接 TaskId、Cancel 的 Try + out，以及 End 的直接 Context 返回值。
- 对应 EditMode 测试和 S2-C 回归测试。

### 2.2 不包含

- WaitDurationTask、WaitInputTask 或 WaitGameplayEventTask。
- AbilityTaskPlayAnimancer。
- AbilityPhase 和阶段流水线。
- GameplayEvent 和任意通用事件载荷。
- AbilityExecutionRequest、输入和 HotbarUseSession。
- TargetData 和 TargetProvider。
- GameplayEffect、Cost、Cooldown 和 Commit。
- Animancer、Projectile 和 AOE。
- Coroutine、UniTask、C# async 或异步 Dispose。
- Task Factory、Task Graph、WhenAny 或 WhenAll。
- Task 对象池。
- ASC 全局 Task 查询接口。
- UI Observer 和 TEngine GameEvent。

## 3. 职责与所有权

三层职责为：

```text
AbilitySystemComponent
    驱动当前 AbilityExecution

AbilityExecution
    一次技能释放及其业务流程
    创建、持有、驱动和协调 AbilityTask

AbilityTask
    本次释放内部的一项可等待子操作
```

AbilityTask 可以表达：

```text
等待一段实体时间
等待按键抬起
等待最大蓄力时间
等待动画结束
等待动画命中事件
```

AbilityTask 不表示：

```text
技能 Definition
角色持有的 AbilitySpec
一次完整 AbilityExecution
Casting / Active / Recovery 等 AbilityPhase
已经转交世界系统的 Projectile / AOE / Trap
```

所有权规则：

- 每个 Task 必须且只能属于一个 AbilityExecution。
- Task 只能由所属 Execution 登记、驱动和清理。
- ASC 不创建、不查询、不直接驱动 Task。
- Task 不持有或公开 ASC。
- Task 的 Owner Execution 引用只保存在基类 private 字段中。
- 具体 Task 不能取得完整 Execution，只能使用基类提供的受限结束请求。
- Task 不能脱离 Execution 继续运行。
- Execution 结束时全部未结束 Task 必须同步清理。
- Projectile、AOE、陷阱和持续 Effect 使用独立生命周期，不作为 Task 保留。

## 4. AbilityTaskId

### 4.1 结构

```csharp
internal readonly struct AbilityTaskId
{
    internal AbilityExecutionId ExecutionId { get; }
    internal ulong LocalValue { get; }

    internal bool IsValid =>
        ExecutionId.IsValid &&
        LocalValue != 0;
}
```

使用独立 struct，不使用统一泛型 Handle。

### 4.2 身份规则

- ExecutionId 标识 Task 所属的唯一释放实例。
- LocalValue 只要求在同一个 Execution 内唯一。
- TaskId 通过 ExecutionId 可以继续追溯 ASC Owner。
- 每个 Execution 的 LocalValue 从 1 开始单调递增。
- 已分配的 LocalValue 在该 Execution 生命周期内不复用。
- 不要求不同 Execution 的 Task LocalValue 全局唯一。
- Task 构造时 ID 无效，成功绑定并登记时一次性赋值。
- 登记前失败不消耗候选 LocalValue。
- 登记成功后即使 Start 失败，LocalValue 也已经消耗。
- Ended Task 保留最终 ID，但不能再操作活动容器。
- Equality、GetHashCode 和 ToString 同时包含 ExecutionId 与 LocalValue。
- LocalValue 溢出到 0 后拒绝创建新 Task，不回绕复用旧 ID。

TaskId 用于抵御同一 Execution 内的过期回调：

```text
Task 1 播放 Attack_A
  -> Task 1 被取消
  -> Task 2 再次播放 Attack_A
  -> Task 1 的旧结束回调到达
  -> TaskId 不匹配，拒绝影响 Task 2
```

## 5. Task 生命周期

```csharp
internal enum AbilityTaskState
{
    Created = 0,
    Running = 1,
    Ending = 2,
    Ended = 3,
}
```

流程：

```text
构造
  -> Created

Execution 绑定并登记后 Start
  -> Running
  -> OnStart

Execution Tick 或外部适配器回调
  -> OnTick / concrete callback

完成、取消、失败或 Owner 结束
  -> Ending
  -> OnEnd
  -> Ended
```

规则：

- Created 表示尚未绑定和登记。
- Running 才能 Tick 或接受有效的结束请求。
- Ending 用于执行清理并拒绝重入。
- Ended 是不可恢复的最终状态。
- Task 只能启动一次，不能重置或复用。
- OnStart 可以同步完成、取消或失败。
- 只有 Running Task 接收 Tick。
- State 表示生命周期位置，EndReason 单独表示结束原因。
- 不为 Completed、Cancelled 和 Failed 分别增加状态。
- OnEnd 抛异常时仍必须在 finally 中进入 Ended。

## 6. Task 结束原因与上下文

### 6.1 AbilityTaskEndReason

```csharp
internal enum AbilityTaskEndReason
{
    None = 0,
    Completed = 1,
    Cancelled = 2,
    Failed = 3,
    OwnerEnded = 4,
}
```

语义：

- Completed：等待条件正常满足。
- Cancelled：该子操作不再需要或其外部操作被取消。
- Failed：Task 预期内无法完成职责。
- OwnerEnded：所属 Execution 正在结束，Task 被统一清理。

### 6.2 AbilityTaskEndContext

Task.OnEnd 接收：

```csharp
internal readonly struct AbilityTaskEndContext
{
    internal AbilityTaskEndReason EndReason { get; }
    internal AbilityEndReason OwnerEndReason { get; }
}
```

规则：

- EndReason 为 OwnerEnded 时，OwnerEndReason 必须是有效 AbilityEndReason。
- 其他 Task EndReason 下 OwnerEndReason 必须为 None。
- Task 可以根据 OwnerEndReason 区分正常完成、打断、AbilityRemoved 和 OwnerShutdown。
- 第一次有效 Task EndReason 生效，后续结束请求不能覆盖。

### 6.3 AbilityTaskEndedContext

Execution.OnTaskEnded 接收最终通用信息：

```text
AbilityTaskId
AbilityTaskEndReason
Owner AbilityEndReason
HadCleanupError
```

Context 不携带 object Result、通用 Payload 或字典。具体 Task 的结果由具体类型使用强类型属性或强类型回调表达；具体 Execution 可以保留自己创建的 Task 引用并读取结果。

## 7. AbilityTask 执行基类

建议核心形态：

```csharp
internal abstract class AbilityTask
{
    private AbilityExecution _owner;

    internal AbilityTaskId Id { get; private set; }
    internal AbilityTaskState State { get; private set; }
    internal AbilityTaskEndReason EndReason { get; private set; }
    internal bool HasOwner { get; }

    internal bool Start();
    internal void Tick(float deltaTime);
    internal AbilityTaskEndedContext End(
        in AbilityTaskEndContext context);

    protected abstract void OnStart();
    protected virtual void OnTick(float deltaTime);
    protected virtual void OnEnd(
        in AbilityTaskEndContext context);

    protected bool TryCompleteTask();
    protected bool TryCancelTask();
    protected bool TryFailTask();
}
```

模板方法不能被具体 Task 覆盖。具体 Task 只覆盖 protected Hook。

构造完成时：

```text
Id = invalid
State = Created
EndReason = None
Owner = null
```

Task 不提供 protected Owner 属性，也不提供访问 AbilityExecution 或 ASC 的方法。

## 8. Owner 绑定和受限反向调用

### 8.1 绑定

Execution 在登记 Task 时一次性绑定：

```text
Owner Execution
AbilityTaskId
```

绑定校验：

```text
Owner 非 null
Task State == Created
Task Id 无效
Task 尚未绑定 Owner
TaskId.ExecutionId == Owner.Id
TaskId.LocalValue != 0
```

绑定失败不消耗候选 ID。

### 8.2 Task 请求结束

具体 Task 只能调用：

```csharp
protected bool TryCompleteTask();
protected bool TryCancelTask();
protected bool TryFailTask();
```

这些方法反向调用 Owner Execution 的内部入口。Execution 必须校验：

```text
ReferenceEquals(活动容器中的 Task, 请求对象)
TaskId 完全匹配
Task.State == Running
Execution.State == Running
```

规则：

- Task 不直接结束 Ability。
- Task 不控制其他 Task。
- 请求成功后具体 Task 应立即 return。
- Ending、Ended 或 Detach 后请求返回 false。
- 旧 Task 实例和旧 TaskId 不能结束后创建的新 Task。
- Task 最终结束后解除 Owner 引用，但保留 TaskId 和最终原因。

## 9. Execution.StartTask

具体 Execution 直接构造具体 Task：

```csharp
protected override void OnStart()
{
    var task = new ConcreteTestTask(taskSpecificArguments);
    AbilityTaskId taskId = StartTask(task);
}
```

Execution 提供：

```csharp
protected AbilityTaskId StartTask(AbilityTask task);
```

完整流程：

```text
校验 Execution == Running
  -> 校验 Task 非 null
  -> 校验 Task == Created、无 Owner、Id 无效
  -> 校验 Task LocalValue 未溢出
  -> 构造候选 AbilityTaskId
  -> 绑定 Owner 和 TaskId
  -> 追加到活动 Task List
  -> 正式递增 LocalValue
  -> Task.Start
  -> 直接返回 AbilityTaskId
```

规则：

- 不增加 IAbilityTaskFactory。
- 不使用反射、Activator.CreateInstance 或字符串类型名。
- Task 构造函数只接收自身业务参数。
- Task 不能自行启动或选择 Owner。
- 必须先登记再调用 OnStart，使 OnStart 可以立即结束 Task。
- OnStart 瞬时正常结束仍视为成功启动，并返回有效 TaskId。
- 返回成功时 Task 可能已经不在活动容器中。
- 登记前失败不消耗 ID。
- 登记后 Start 失败抛出 `InvalidOperationException`，Task 自身保留已分配 ID，ID 不回退。
- Execution Ending 或 Ended 时拒绝 StartTask。
- StartTask 抛出异常或同步结束 Execution 后，具体 Execution 代码应立即 return。

## 10. 多 Task 容器

AbilityExecution 内部维护：

```csharp
private readonly List<AbilityTask> _activeTasks;
```

第一版不增加 Dictionary：

- 单次释放的 Task 数量通常很少。
- 通过 TaskId 查询时使用线性查找。
- List 保存稳定启动顺序和逆序清理顺序。
- 不提前承担 List 与 Dictionary 双容器一致性成本。

并行规则：

- 一个 Execution 可以同时运行多个 Task。
- 可以同时存在多个相同具体类型的 Task。
- 每个 Task 都有独立 TaskId。
- Task 之间不直接持有或控制彼此。
- Task 的竞争、组合和取消由 Execution 协调。
- 本阶段不实现自动 WhenAny、WhenAll 或 Task Graph。

典型蓄力组合：

```text
Task A：等待按键抬起
Task B：等待最大蓄力时间
Task C：播放蓄力动画

任一条件满足
  -> Execution 收到 Task 结束通知
  -> 取消不再需要的 Task
  -> 进入下一业务步骤
```

## 11. Tick 顺序

AbilityExecution.Tick 调整为：

```text
1. 捕获本帧开始时已经存在的 Task 数量
2. 按启动顺序 Tick 这些 Task
3. 清理本轮已经 Ended 的 Task 占位
4. Execution 仍为 Running 时调用 Execution.OnTick
```

结构：

```text
ASC.Tick
  -> Execution.Tick
       -> Task 1.Tick
       -> Task 2.Tick
       -> Remove Ended Tasks
       -> Execution.OnTick
```

规则：

- 本帧开始后新增的 Task 不参与当前 Task Tick。
- Execution.OnTick 中新增的 Task 从下一帧开始 Tick。
- 每个 Task 每帧最多 Tick 一次。
- Tick(0) 仍传给已有 Running Task。
- 依赖时间的具体 Task 在 deltaTime 为 0 时不得推进进度。
- Task 不读取 UnityEngine.Time、GameTime 或全局 TimeScale。
- Task 使用 Actor 已经计算并传入 ASC 的实体 deltaTime。
- Task Tick 导致 Execution 结束时立即停止后续 Task Tick，并且不调用 Execution.OnTick。
- Task Tick 结束另一个尚未 Tick 的 Task 时，后者本帧不会再收到 Tick。
- Execution Task Tick 不允许重入。

## 12. 遍历期间修改

Task Tick 期间结束 Task 时，不立即从 List 中移动元素：

```text
Task -> Ended
  -> Detach Owner
  -> 暂时保留为 List 中的 Ended 占位
  -> 当前遍历结束后统一移除
```

规则：

- 遍历期间不移动已有元素。
- 新 Task 只追加到 List 尾部。
- Tick 遍历按本轮初始数量设定上限。
- 遇到 Ended 占位时跳过。
- 非 Tick 期间结束的 Task 可以立即从 List 移除。
- OnTaskEnded 可以同步新增 Task、取消其他 Task或结束 Execution。
- OnTaskEnded 新增的 Task 不参与当前轮 Tick。
- OnTaskEnded 取消的后续 Task 保留占位，遍历到它时跳过。
- OnTaskEnded 结束 Execution 时，Execution 直接清理剩余 Running Task并清空 List；当前循环检测状态后停止。

## 13. Task 结束和业务通知

### 13.1 普通结束流程

```text
Task TryComplete / TryCancel / TryFail
  -> Execution 校验当前实例
  -> Task.State = Ending
  -> 保存第一次 EndReason
  -> Task.OnEnd
  -> Task.State = Ended
  -> Detach Owner
  -> 立即移除或保留 Ended 占位
  -> Execution.OnTaskEnded
```

Execution 提供：

```csharp
protected virtual void OnTaskEnded(
    in AbilityTaskEndedContext context);
```

规则：

- Completed 不自动结束 Ability。
- Cancelled 不自动结束 Ability。
- 显式 TryFailTask 也不自动结束 Ability。
- Execution 根据业务决定启动下一 Task、取消其他 Task或结束自身。
- OnTaskEnded 只在 Execution 仍为 Running 时作为业务通知调用。
- Task 的强类型结果不塞入通用 Context。
- 同一个 Task 最多发送一次业务结束通知。

### 13.2 Execution 主动取消

Execution 提供：

```csharp
protected bool TryCancelTask(
    AbilityTaskId taskId,
    out AbilityTaskEndedContext endedTask);
```

取消流程与 Task 自己 TryCancelTask 使用相同 End 管线。返回 true 时 `endedTask` 是最终上下文并产生 Cancelled 业务通知；返回 false 时输出默认值。Execution Ending 期间的统一清理不使用 TryCancelTask，而使用 OwnerEnded 清理管线。

## 14. Execution 结束时的逆序清理

AbilityExecution.End 调整为：

```text
Execution.State = Ending
  -> 保存 AbilityEndReason
  -> Task N.End(OwnerEnded, AbilityEndReason)
  -> Task N-1.End(OwnerEnded, AbilityEndReason)
  -> ...
  -> 清空活动 Task List
  -> Execution.OnEnd(AbilityEndReason)
  -> Execution.State = Ended
```

规则：

- Task 按启动顺序的反向顺序清理。
- 后创建的 Task 可以先解除对早期 Task 所建立资源的依赖。
- Running Task 使用 OwnerEnded。
- 已经 Ended 的占位不重复执行 OnEnd。
- OwnerEnded Task 不触发业务级 OnTaskEnded。
- 单个 Task 清理异常不能阻止其他 Task 清理。
- 每个 Task 清理后解除 Owner 引用。
- 全部 Task 处理后必须清空 List。
- Execution.OnEnd 执行时活动 Task 数量必须为零。
- Execution 已处于 Ending，Task 清理和 Execution.OnEnd 中 StartTask 必须失败。
- Task CleanupError 累计到 Execution 内部清理错误标志并写入调试日志。
- Task CleanupError 不覆盖 AbilityEndReason。
- RemoveAbility、Shutdown、外部打断和正常完成全部使用同一清理顺序。

第一版全部清理保持同步，不引入延迟清理队列或异步 Dispose。

## 15. 普通失败与代码异常

必须区分：

```text
TryFailTask
    预期内无法完成
    属于普通 Task 结果
    由 Execution 决定业务后续

OnStart / OnTick 抛异常
    Task 实现存在未处理错误
    属于框架异常
    Task 清理后以 InternalError 结束 Execution
```

示例：

```text
动画资源未准备好
  -> 具体 Task 记录强类型错误
  -> TryFailTask
  -> Execution 决定是否以 TaskFailed 结束

NullReferenceException
  -> 框架捕获
  -> Task 以 Failed 清理
  -> Execution 以 InternalError 结束
```

## 16. 异常处理

### 16.1 OnStart 异常

- TaskId 已经消耗。
- 如果 Task 仍为 Running，则以 Failed 清理。
- 不额外发送普通业务 OnTaskEnded。
- StartTask 抛出 `InvalidOperationException`；TaskId 已经消耗并保留在 Task 上。
- Execution 仍为 Running 时以 InternalError 结束。
- Task 已先正常结束再抛异常时保留第一次 Task EndReason，但仍按实现异常处理 Execution。

### 16.2 OnTick 异常

- 当前 Task 以 Failed 清理。
- 不额外发送普通业务 OnTaskEnded。
- 停止本轮后续 Task Tick。
- 捕获对象仍属于当前 Running Execution 时，以 InternalError 结束 Execution。
- 已经同步结束旧 Execution 后再抛出的异常不能影响未来 Execution。

### 16.3 OnEnd 异常

- Task 仍必须进入 Ended。
- 第一次 Task EndReason 不改变。
- 返回的 AbilityTaskEndedContext 标记 HadCleanupError。
- 普通结束时通过 AbilityTaskEndedContext 交给 Execution。
- OwnerEnded 清理时累计到 Execution CleanupError。

### 16.4 OnTaskEnded 异常

- 框架捕获并记录结构化调试信息。
- Execution 仍为 Running 时以 InternalError 结束。
- 回调已经先结束 Execution 时保留第一次 AbilityEndReason。
- 异常不向 ASC.Tick 或外部适配器继续抛出。

## 17. 重入规则

允许：

- Task.OnStart 中立即完成、取消或失败。
- OnTaskEnded 启动下一 Task。
- OnTaskEnded 取消其他 Task。
- OnTaskEnded 请求结束当前 Execution。

拒绝：

- 同一个 Task 重复 Start。
- 同一个 Task 重复绑定 Owner 或 TaskId。
- Ending/Ended Task 再次结束。
- Task.Tick 重入。
- Execution Task 容器 Tick 重入。
- Execution Ending 期间启动或业务取消 Task。
- 已解除 Owner 的 Task 请求完成、取消或失败。
- 旧 Task 回调操作后来创建的新 Task。
- Task 直接创建、启动或结束其他 Task。

## 18. 返回值与失败边界

### 18.1 StartTask

以下情况属于 Execution/Task 生命周期或调用契约错误，直接抛出对应异常：

```text
ExecutionNotRunning
InvalidTask
TaskAlreadyOwned
InvalidTaskState
TaskIdOverflow
TaskStartFailed
```

成功直接返回：

```text
AbilityTaskId
```

语义：

```text
登记前失败
  -> 抛出参数或状态异常
  -> 不消耗 LocalValue

登记后 Start 异常
  -> 抛出 InvalidOperationException
  -> Task 自身持有有效 TaskId
  -> LocalValue 已消耗

OnStart 瞬时正常结束
  -> 返回有效 TaskId
  -> 返回时 Task 可以已经 Ended
```

### 18.2 TryCancelTask

以下情况直接返回 false，并输出默认 `AbilityTaskEndedContext`：

```text
ExecutionNotRunning
InvalidTaskId
WrongExecution
TaskNotFound
TaskNotRunning
```

成功返回 true，并通过 `out` 携带最终 AbilityTaskEndedContext，不返回可变 Task。

### 18.3 AbilityTask.End

内部 End 成功时直接返回：

```text
最终 AbilityTaskEndedContext
其中包含 HadCleanupError
```

StartTask 的参数和生命周期错误属于契约错误并抛异常；TryCancelTask 以及 Task 自身的 protected TryComplete/TryCancel/TryFail 返回 bool，因为失败只表示生命周期请求已失效，不需要额外错误包装。

## 19. 与时间系统的关系

- ASC 不读取 Unity 时间。
- Actor 每帧读取一次 ASC TimeScale Attribute。
- Actor 计算 EntityDeltaTime 后传给 ASC。
- ASC 把同一个 deltaTime 传给当前 Execution。
- Execution 把同一个 deltaTime 传给本帧已有 Task。
- Task 不再次读取 TimeScale Attribute，也不自行乘倍率。
- 完全暂停时 ASC.Tick(0)，Task 保持 Running 但不推进时间。
- 恢复后 Task 从暂停前状态继续。
- 事件驱动 Task 在完全暂停期间是否接受外部事件，由后续 Input/Animation Adapter 的 Suspend 规则决定，不在 S2-D 引入全局暂停依赖。

## 20. 具体流程示例

### 20.1 瞬时完成

```text
Execution.OnStart
  -> new ImmediateTask
  -> StartTask
       -> 登记 TaskId 1
       -> Task.OnStart
       -> TryCompleteTask
       -> Task Ended
       -> Execution.OnTaskEnded(TaskId 1, Completed)
  -> StartTask 返回 Success(TaskId 1)
```

### 20.2 多 Task 竞争

```text
Execution 启动 ReleaseTask(TaskId 1)
Execution 启动 TimeoutTask(TaskId 2)

ReleaseTask 先完成
  -> OnTaskEnded(TaskId 1, Completed)
  -> CancelTask(TaskId 2)
  -> OnTaskEnded(TaskId 2, Cancelled)
  -> Execution 进入释放逻辑
```

### 20.3 移动打断 Execution

```text
ASC.EndAbility(Interrupted)
  -> Execution Ending
  -> 最新 Task OwnerEnded(Interrupted)
  -> 更早 Task OwnerEnded(Interrupted)
  -> Task List 清空
  -> Execution.OnEnd(Interrupted)
  -> Execution Ended
```

## 21. 测试设计

### 21.1 TaskId

| 用例 | 期望 |
|---|---|
| 默认 TaskId | 无效 |
| 有效 ExecutionId + LocalValue | 有效 |
| 相同值 | Equality 和 HashCode 相同 |
| 不同 ExecutionId | 不相等 |
| 不同 LocalValue | 不相等 |
| 登记前失败 | 不消耗 ID |
| Start 异常 | ID 有效且已消耗 |
| 连续 Task | LocalValue 单调递增 |
| 旧 TaskId | 不能操作新 Task |

### 21.2 绑定与启动

| 用例 | 期望 |
|---|---|
| Execution 非 Running | ExecutionNotRunning |
| Task 为空 | InvalidTask |
| 非 Created Task | InvalidTaskState |
| 已绑定 Task | TaskAlreadyOwned |
| 正常启动 | 先登记再 OnStart |
| 重复启动同一对象 | 拒绝 |
| OnStart 立即完成 | Start 成功且 ID 有效 |
| OnStart 立即取消 | Start 成功且原因正确 |
| OnStart 显式失败 | Start 成功，产生 Failed 通知 |
| OnStart 抛异常 | TaskStartFailed，Execution InternalError |

### 21.3 Tick 与容器修改

| 用例 | 期望 |
|---|---|
| 多 Task | 按启动顺序 Tick |
| Tick(0) | 每个已有 Task 收到 0 |
| Task 中途完成 | 后续 Task 不被跳过 |
| 完成其他 Task | 被结束 Task 本帧不 Tick |
| OnTaskEnded 新增 Task | 下一帧才 Tick |
| Execution.OnTick 新增 Task | 下一帧才 Tick |
| Task 结束 Execution | 停止后续 Task 和 Execution.OnTick |
| Task Tick 重入 | 拒绝 |
| 无活动 Task | 只调用 Execution.OnTick |

### 21.4 通知与取消

| 用例 | 期望 |
|---|---|
| Completed | 一次 Completed 通知 |
| Cancelled | 一次 Cancelled 通知 |
| 显式 Failed | 一次 Failed 通知，不自动结束 Ability |
| CancelTask 错误 ID | 不影响其他 Task |
| CancelTask 错误 Execution | WrongExecution |
| 重复 Cancel | TaskNotFound 或 TaskNotRunning |
| 通知中启动 Task | 成功 |
| 通知中取消 Task | 成功 |
| 通知中结束 Execution | 正常清理剩余 Task |
| OwnerEnded | 不产生业务通知 |

### 21.5 清理和异常

| 用例 | 期望 |
|---|---|
| Execution 正常结束 | Task 逆序清理 |
| RemoveAbility | Task 收到 OwnerEnded/AbilityRemoved |
| Shutdown | Task 收到 OwnerEnded/OwnerShutdown |
| Task OnEnd 异常 | 仍 Ended，记录 CleanupError |
| 中间 Task 清理异常 | 其他 Task 继续清理 |
| Execution.OnEnd | 执行时 Task Count 为 0 |
| Task OnTick 异常 | Task Failed，Execution InternalError |
| OnTaskEnded 异常 | Execution InternalError |
| Ended Task 请求结束 | false |
| Execution 结束完成 | 所有 Task Owner 已解除 |

### 21.6 回归与边界

| 用例 | 期望 |
|---|---|
| 现有 S1/S2 测试 | 全部继续通过 |
| ASC 无 Execution | 不存在 Task 驱动 |
| Factory 创建失败 | 不产生 Task |
| Execution StartFailed | 已创建 Task 仍被清理 |
| 完全暂停 Tick(0) | Task 时间不推进 |
| 生产程序集 | 不依赖 UnityEngine、TEngine 或 Animancer |

测试只使用 RecordingTask、ThrowingTask 等测试实现，不向生产代码加入无真实业务价值的默认 Task。

## 22. 验收标准

- Task 只能由一个 AbilityExecution 拥有。
- ASC 不创建、不查询、不直接驱动 Task。
- AbilityTaskId 可以区分同一 Execution 中的多次 Task 运行。
- 登记前失败不消耗 ID，登记后 Start 异常保留有效 ID。
- Task 先登记后 OnStart，并支持 OnStart 瞬时结束。
- 一个 Execution 可以同时持有多个 Task。
- 本帧新增 Task 不在当前轮 Tick。
- 遍历中结束 Task 不会跳过或重复驱动其他 Task。
- Task 只报告自己的结果，Ability 的业务流程由 Execution 决定。
- Execution 结束时全部 Task 按逆启动顺序清理。
- OwnerEnded 不触发业务级 OnTaskEnded。
- Task、通知和清理异常不会留下 Running Task 或 Owner 引用。
- 完全暂停使用 Tick(0) 时 Task 不推进依赖时间的内容。
- 不提前实现正式 Task、Phase、GameplayEvent、Effect、输入或动画。
- 生产代码保持纯 C# 和 GameLogic.Combat.GAS 命名空间。
- 新旧外部双程序集测试全部通过，并如实记录 Unity 原生验证状态。

## 23. 已确认规则汇总

1. AbilityTask 是一次 Execution 内部的可等待子操作，不是技能、阶段或世界产物。
2. Task 由 Execution 创建、持有、驱动和清理，ASC 只驱动 Execution。
3. 使用独立 AbilityTaskId，由 ExecutionId 和 LocalValue 构成。
4. Task 构造时没有 ID，成功绑定并登记时一次性分配。
5. 生命周期采用 Created、Running、Ending、Ended，结束原因独立保存。
6. Execution 直接构造 Task，不增加 IAbilityTaskFactory。
7. Task 必须先登记，再执行 OnStart。
8. 一个 Execution 支持多个并行 Task，第一版使用单个有序 List。
9. Task 按启动顺序 Tick，之后才执行 Execution.OnTick。
10. 本帧新增 Task 从下一帧开始 Tick。
11. Task 只报告 Completed、Cancelled 或 Failed，Execution 决定业务后续。
12. Task 不持有完整 Execution 或 ASC，只能请求结束自身。
13. Execution 结束时 Task 按逆启动顺序以 OwnerEnded 清理。
14. OwnerEnded 清理不触发业务 OnTaskEnded。
15. 显式 TryFailTask 是普通结果；未处理代码异常使 Execution 以 InternalError 结束。
16. Task OnEnd 异常不能阻止 Ended 和其余 Task 清理。
17. Task 的具体结果使用强类型属性或回调，不加入 object Payload。
18. S2-D 不实现正式业务 Task；后续任务出现真实需求时再分别设计。

以上规则已经全部确认，并已按本设计完成 S2-D 运行时代码和测试实现。

## 24. 实现记录

### 24.1 已实现内容

- 新增独立 AbilityTaskId，由 AbilityExecutionId 和 LocalValue 构成。
- 新增 AbilityTaskState、AbilityTaskEndReason、AbilityTaskEndContext 和 AbilityTaskEndedContext。
- StartTask 直接返回 AbilityTaskId，TryCancelTask 使用 bool + out EndedContext，内部 End 直接返回 AbilityTaskEndedContext。
- 新增 AbilityTask 抽象执行基类，提供不可覆盖的 Start、Tick、End 模板以及受限 Complete、Cancel、Fail 请求。
- AbilityTask 私有持有 Owner Execution，结束后保留身份并解除 Owner 引用。
- AbilityExecution 已接入候选 TaskId、有序 Task List、StartTask、TryCancelTask 和 OnTaskEnded。
- Execution Tick 已调整为先驱动本帧已有 Task，再驱动 Execution.OnTick。
- Tick 期间结束的 Task 使用 Ended 占位，避免移动元素导致跳过或重复驱动。
- 本帧新增 Task 从下一帧开始 Tick；通知可以同步启动、取消 Task或结束 Execution。
- Execution End 已接入 Task 逆启动顺序 OwnerEnded 清理，再执行 Execution.OnEnd。
- 显式 Task Failed 保持普通业务通知；Task Start/Tick 或 OnTaskEnded 未处理异常会以 InternalError 结束 Execution。
- ASC 未增加 Task API，本阶段未引入正式业务 Task、Phase、GameplayEvent、Unity、TEngine 或 Animancer 依赖。

### 24.2 测试与验证

- 新增 1 个 AbilityTask EditMode 测试文件，共 35 个 NUnit 测试实例。
- 测试覆盖 TaskId、同步结束、顺序 Tick、本帧新增、遍历中取消、返回值与异常边界、通知重入、异常隔离、逆序清理、RemoveAbility 和 Shutdown。
- 使用与 Unity 一致边界的 GameLogic 和 GameLogic.Combat.EditModeTests 两个独立程序集编译并运行测试。
- 2026-07-30 外部验证结果：Passed: 220、Failed: 0、Total: 220。
- 生产程序集外部编译结果为 0 个警告、0 个错误。
- 当前 Unity 生成工程和 ScriptAssemblies 尚未包含 AbilityTask 与 S2-D 测试类型，因此 Unity EditMode Test Runner 最终验证仍待编辑器刷新后完成。
