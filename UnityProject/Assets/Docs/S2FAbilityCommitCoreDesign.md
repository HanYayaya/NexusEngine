# S2-F Ability Commit Core 详细设计

> 文档状态：设计与代码已完成，独立测试 288/288 通过，等待 Unity EditMode 最终验证
>
> 前置设计：[S2-E GameplayEffect Core 详细设计](S2EGameplayEffectCoreDesign.md)
>
> 本阶段只实现 Ability Cost、Cooldown 和同步 Commit 核心，不实现输入、动画、伤害、物品消耗或固定 AbilityPhase Pipeline。

## 1. 设计目标

S2-F 在现有 AbilityExecution 和 GameplayEffect Core 之间建立一条可验证的提交链路：

```text
AbilityExecution
  -> 请求 Commit
  -> Owner ASC 重新构建并校验 Cost/Cooldown Spec
  -> 原子应用 Cost + Cooldown
  -> Execution 记录 HasCommitted
```

本阶段解决以下问题：

1. 激活前如何无副作用地检查资源和冷却。
2. 读条结束 Commit 时如何使用最新状态重新校验。
3. Cost 与 Cooldown 如何作为一个不可分割的事务结算。
4. Commit 前后取消、打断和失败分别产生什么结果。
5. Cooldown Effect 如何独立于 AbilityExecution 继续运行。

## 2. 前置事实

- 每个 Actor 持有一个 AbilitySystemComponent，ASC 不是 TEngine Module。
- 同一 ASC 当前只允许一个排他 AbilityExecution 运行。
- AbilityDefinition 是技能模板，AbilitySpec 是角色持有记录，AbilityExecution 是单次释放实例。
- AbilityExecution 由 ASC 驱动，并通过受限 owner 路径请求结束和启动 AbilityTask。
- GameplayEffect 已支持 Instant、Duration、Infinite、Application Requirements、Granted Tags 和原子单 Effect 应用。
- Instant Effect 修改 Attribute BaseValue；Duration/Infinite Effect 通过 ModifierHandle 影响 CurrentValue。
- Cooldown 已可由“只授予 Tag 的 Duration GameplayEffect”表达。
- Actor 把 entityDeltaTime 传入 ASC，因此 Cooldown 自动跟随目标实体的局部时间倍率。
- GAS Core 不调用 TEngine GameEvent，不读取 Unity Time，也不依赖 MonoBehaviour。

## 3. 本阶段范围

### 3.1 包含

- AbilityDefinition 的可选 Cost/Cooldown Effect 引用。
- 激活前 Cost/Cooldown 预检。
- Commit 时重新创建 Spec 和重新校验。
- Attribute Cost 的资源充足性检查。
- Cooldown GrantedTag 检查。
- Cost 与 Cooldown 的跨 Effect 原子事务。
- AbilityExecution 的 HasCommitted 和 Cooldown Effect ID 快照。
- 强类型 AbilityCommitError。
- Commit 前后取消、失败和重入规则。
- EditMode 单元测试和现有 GAS Core 回归。

### 3.2 不包含

- 周期性或持续扣费。
- 蓄力期间分段扣费。
- 一次 Commit 多组 Cost 或 Cooldown。
- 技能充能次数。
- Stack、冷却刷新或冷却覆盖策略。
- 自动退款。
- 物品数量、金币等非 Attribute Cost。
- 自定义 Cost 接口。
- SetByCaller 和 Execution Request Payload。
- 网络预测、复制和网络回滚。
- GameplayCue。
- Mana 与 MaxMana 的动态上限联动 Clamp。
- 输入、动画、伤害和具体技能流程。
- 固定 AbilityPhase Pipeline。

## 4. 核心职责

### 4.1 AbilityDefinition

AbilityDefinition 增加两个可选引用：

```text
CostEffectDefinition
CooldownEffectDefinition
```

规则：

- Cost 数值和目标 Attribute 只存在于 Cost Effect Definition 与 MMC。
- Cooldown 时长和 GrantedTag 只存在于 Cooldown Effect Definition。
- AbilityDefinition 不重复保存 ManaCost、CooldownSeconds 或 CooldownTag。
- 两个引用都为空是合法配置。
- 首版每个 Ability 最多一个 Cost Effect 和一个 Cooldown Effect。

### 4.2 AbilityExecution

AbilityExecution 决定业务流程中的 Commit 时机，并提供受保护的请求入口：

```text
TryCommitAbility()
```

AbilityExecution 不直接修改 Attribute、添加 Tag 或调用两次公开 ApplyGameplayEffect。它只向自己的 Owner ASC 发起请求并同步接收 `AbilityCommitError`。

AbilityTask 只能报告完成、取消或失败，不能直接 Commit。具体 AbilityExecution 可以在 Task 完成回调中决定是否请求 Commit。

### 4.3 AbilitySystemComponent

ASC 是 Commit 的验证和事务执行者：

- 校验请求 Execution 确实是当前 ASC 正在运行的实例。
- 创建 Cost/Cooldown Spec。
- 检查 Effect 配置、Application Requirements、资源和冷却 Tag。
- 原子应用 Cost 和 Cooldown。
- 只有整体成功后才修改 Execution Commit 记录和发布 Effect 通知。

## 5. Commit 不是 AbilityPhase

AbilityExecution 生命周期保持：

```text
Created -> Running -> Ending -> Ended
```

Commit 是 Running 中的一次同步操作，不增加 Committing 或 Committed 生命周期状态。AbilityExecution 独立记录：

```text
HasCommitted
CooldownEffectId
```

典型组合：

```text
Running + HasCommitted=false   前摇、读条或蓄力中
Running + HasCommitted=true    已结算，仍在执行主动段或后摇
Ended   + HasCommitted=true    Commit 后正常完成或被打断
```

## 6. Commit 所有权与次数

- Commit 由 AbilityExecution 主动请求。
- ASC 只接受当前由自己持有且处于 Running 的 Execution。
- 一次 AbilityExecution 最多成功 Commit 一次。
- 第二次请求返回 AlreadyCommitted，不重复扣费或刷新冷却。
- 失败的 Commit 不设置 HasCommitted，业务失败后可由具体技能决定结束或稍后重试。
- Commit 前取消不产生 Cost 和 Cooldown。
- Commit 后取消、打断、未命中或动画失败不退款。
- Channel、多次付款和分段 Commit 后续单独设计。

## 7. Cost Effect 规则

Cost Effect 必须满足：

```text
DurationPolicy = Instant
Modifier Operation = Add
Modifier Magnitude <= 0
```

补充规则：

- Cost 可以同时扣除多个 Attribute。
- 同一 Attribute 的多个 Cost Modifier 先合并求和。
- Cost 不授予 Tag；Instant Effect 原有规则继续生效。
- Multiply、Override 和正数 Add 不能作为本阶段 Cost。
- Cost Application Requirements 继续有效，并在预检和 Commit 时检查。

示例：

```text
Mana Add -30
Stamina Add -10
```

任意一种资源不足时，整个 Cost 失败，其他资源也不扣除。

## 8. 可消费资源模型

当前资源和资源上限必须使用不同 Attribute：

```text
Mana       当前实际剩余 MP
MaxMana    MP 容量
```

约束：

- Mana BaseValue 是可消费资源的权威剩余量。
- Mana 不接受 Duration/Infinite Modifier。
- Mana 恢复和一次性增加使用 Instant Effect 修改 BaseValue。
- 装备、Buff 等持续加成修饰 MaxMana，而不是 Mana。
- 装备是否同步补充当前 Mana，由装备规则额外应用一次 Instant Effect 决定。
- CostReduction、ManaCostMultiplier 等属性由 Cost MMC 读取并折算成最终 Cost Magnitude。
- Mana 与动态 MaxMana 的 Clamp 联动不属于 S2-F。

示例：

```text
初始：Mana Base=10，MaxMana Base=10
装备：MaxMana Infinite Add +20，MaxMana Current=30
装备规则额外补充 Mana：Mana Instant Add +20，Mana Base=30
Commit Cost：Mana Instant Add -25，Mana Base=5
```

卸下装备只移除 MaxMana 的 Infinite Modifier，不会撤销已经实际获得或花费的 Mana。

## 9. Cost 资源充足性

Cost 校验是纯计算，不调用 SetBaseValue，也不依赖 Clamp 后的结果。

对每个受影响 Attribute：

```text
RawNewBase = CurrentBase + SumCostAdd
```

只有全部满足以下条件才算资源充足：

```text
RawNewBase >= Attribute.MinValue
```

示例：

```text
Mana Base = 20
Mana Min  = 0
Cost      = -30
RawNewBase = -10
```

普通 Instant Effect 可能把结果 Clamp 到 0，但 Cost 必须返回 InsufficientResources，不能把“只扣完现有资源”当成成功。

预检和 Commit 重校验复用同一套纯计算规则。校验不生成 AttributeChange、Effect 通知或 Handle。

## 10. Cooldown Effect 规则

Cooldown Effect 必须满足：

```text
DurationPolicy = Duration
Duration > 0
GrantedTags.Count >= 1
Modifiers.Count = 0
```

Cooldown Effect 只表达时间和阻塞 Tag，不混入 Buff 或其他属性变化。释放技能后需要附加的其他 Effect 由 Ability 在 Commit 成功后单独应用。

Cooldown Reduction 后续可由 Duration Calculator 读取只读 Attribute，并直接生成最终 Duration，不需要在 AbilityDefinition 重复保存数值。

## 11. Cooldown 校验

Cooldown Tag 完全从本次生成的 Cooldown Spec 的 GrantedTags 推导。

```text
for each GrantedTag in CooldownSpec:
    if OwnerASC.HasTag(GrantedTag):
        return CooldownActive
```

规则：

- 任意一个 GrantedTag 命中就拒绝。
- 使用现有 GameplayTag 层级匹配语义。
- AbilityDefinition 和 AbilitySpec 不重复保存 CooldownTag。
- 多个 GrantedTag 可以同时表达技能独立冷却和共享冷却组。
- Commit 前必须再次检查，读条期间由其他技能添加的共享冷却会使 Commit 失败。

示例：

```text
Cooldown.Ability.Fireball
Cooldown.Group.FireMagic
```

角色拥有任意一个 Tag 时，火球术都处于冷却阻塞状态。

## 12. 激活前预检

TryExecuteAbility 在创建 AbilityExecution 前执行预检：

```text
1. 完成原有 Spec、Disabled 和排他 Ability 检查
2. 使用 AbilitySpec 当前 Level 构建临时 Cost Spec
3. 校验 Cost 配置、Requirements 和资源
4. 构建临时 Cooldown Spec
5. 校验 Cooldown 配置、Requirements 和 GrantedTag
6. 全部通过后才分配并创建 AbilityExecution
```

预检上下文携带 AbilitySpecHandle，但尚无 AbilityExecutionId。失败规则：

- 不创建 AbilityExecution。
- 不消费 AbilityExecutionId。
- 不创建 ActiveGameplayEffectId。
- 不修改 Attribute 或 Tag。
- 不产生通知。
- 临时 Spec 立即丢弃，不存入 AbilityExecution。

## 13. Commit 时重新创建与校验

Commit 不复用激活预检生成的 Spec：

```text
1. 使用 Execution 快照的 AbilityLevel 重新创建 Cost Spec
2. 使用实际 AbilitySpecHandle 和 AbilityExecutionId 填充来源元数据
3. 按当前 Attribute/Tag 状态重新校验 Cost
4. 重新创建并校验 Cooldown Spec
5. 全部通过后进入原子应用
```

这样允许 Resolver/MMC 读取最新的 CostReduction、资源和 Tag。读条期间 Mana 被其他逻辑消耗或共享冷却被添加时，Commit 会返回业务失败。

## 14. Source、Target 与 Level

Cost 和 Cooldown 都应用于技能 Owner ASC：

```text
Source = Owner ASC
Target = Owner ASC
EffectLevel = Execution.AbilityLevel
AbilitySpecHandle = Execution.SpecHandle
AbilityExecutionId = Execution.Id
```

AbilityLevel 在 Execution 创建时已经快照。Spec 后续升级或替换不改变正在运行的 Execution 本次 Commit 使用的等级。

## 15. 原子事务

Cost 和 Cooldown 必须作为一个 ASC 内部事务执行：

```text
1. 创建全部 Spec
2. 完成全部只读校验
3. 验证 Cooldown ActiveGameplayEffectId 可分配
4. 快照 Cost 涉及的 Attribute BaseValue
5. 应用 Cost
6. 应用并登记 Cooldown
7. 设置 Execution.HasCommitted
8. 记录 CooldownEffectId
9. 提交 ID 计数器
10. 统一加入 Attribute 和 Effect 通知
```

不允许 AbilityExecution 连续调用两次公开 ApplyGameplayEffect，因为第一个 Effect 会提前提交状态和通知，第二个失败后无法做到无痕回滚。

## 16. 失败与回滚

如果 Cost 应用后 Cooldown 应用失败：

```text
1. 逆序清理尚未正式提交的 Cooldown Tag Handle
2. 恢复 Cost 涉及的全部 Attribute BaseValue
3. 不登记 Cooldown Execution
4. 不设置 HasCommitted
5. 不提交 ActiveGameplayEffectId
6. 丢弃事务内通知
```

回滚成功返回 ApplyFailed。底层 Attribute 或 Tag 无法恢复时返回 RollbackFailed；这是严重内部错误，不能伪装成资源不足。

事务失败不消费 ActiveGameplayEffectId。内部 Attribute/Tag Handle 计数器是否跳号不属于外部可观察契约。

## 17. 通知提交

- Commit 事务中不调用外部回调。
- Cost AttributeChange 和 Cooldown LifecycleChange 先保存在事务内。
- 只有 Cost、Cooldown 和 Execution Commit 记录全部成功后才加入 ASC 现有 FIFO 通知队列。
- 回滚路径不产生 AttributeChange、Applied 或 Ended 通知。
- 本阶段不新增全局 Commit Event；上层可以通过 `AbilityCommitError` 和 Execution Snapshot 获取状态。

## 18. Commit 返回错误

```text
AbilityCommitError
```

`AbilityCommitError`：

```text
None
ComponentShutdown
ExecutionNotRunning
WrongOwner
AlreadyCommitted
CommitInProgress
CostSpecCreationFailed
InvalidCostSpec
CostRequirementsNotMet
InsufficientResources
CooldownSpecCreationFailed
InvalidCooldownSpec
CooldownRequirementsNotMet
CooldownActive
ExecutionIdOverflow
ApplyFailed
RollbackFailed
```

返回规则：

- `TryCommitAbility` 直接返回 `AbilityCommitError`。
- `None` 表示事务成功，其他枚举值表示具体业务拒绝或内部失败。
- 有 Cooldown 时，其 ID 记录在 AbilityExecutionSnapshot.CooldownEffectId。
- 无 Cooldown 或 Commit 失败时，Snapshot 中的 CooldownEffectId 无效。
- Cost 是 Instant Effect，不创建 ExecutionId。
- 错误枚举不携带任意字符串或业务 Payload。

## 19. ExecuteAbility 预检错误

`TryExecuteAbility` 继续以 `ExecuteAbilityError` 表达“尚未创建 Execution”的失败，并增加可区分的预检错误，包括：

```text
CostSpecCreationFailed
InvalidCostSpec
CostRequirementsNotMet
InsufficientResources
CooldownSpecCreationFailed
InvalidCooldownSpec
CooldownRequirementsNotMet
CooldownActive
```

输入、UI 或 AI 调用者因此可以区分资源不足、冷却阻塞和配置错误，不需要解析日志字符串。

## 20. 失败后的 Execution 状态

### 20.1 业务拒绝

以下错误不自动结束 Execution：

```text
CostRequirementsNotMet
InsufficientResources
CooldownRequirementsNotMet
CooldownActive
```

Execution 保持 Running 和 HasCommitted=false。具体技能可以结束、播放失败表现，或在状态恢复后重试 Commit。

### 20.2 内部错误

Spec 创建失败、非法 Spec、ApplyFailed 和 RollbackFailed 属于内部错误。Commit 临界区退出后，当前 Execution 以 InternalError 结束并执行现有 Task 清理。

AlreadyCommitted 不改变当前状态；Execution 仍保持 HasCommitted=true。

## 21. Cooldown ID 所有权

Cooldown ActiveGameplayEffect 归 Owner ASC 所有。AbilityExecution 只保存其 ID 作为历史关联：

- AbilityExecution 结束不会移除 Cooldown。
- Commit 后被打断不会移除 Cooldown。
- AbilitySpec 被移除不会移除已经提交的 Cooldown。
- Cooldown 到期后由 ASC 正常结束。
- ASC Shutdown 时按普通持久 Effect 清理。
- 已结束的 AbilityExecutionSnapshot 可以继续保存旧 ID；Cooldown 到期后 Query 返回 NotFound。

Cooldown Spec 自身携带 AbilitySpecHandle 和 AbilityExecutionId，因此 Effect 可以追溯来源，不反向持有 AbilityExecution 对象。

## 22. Execution Snapshot

AbilityExecutionSnapshot 增加：

```text
HasCommitted
CooldownEffectId
```

快照只表达历史事实。通过旧 Cooldown ID 查询不到 Execution，不代表原 AbilityExecution 的 Commit 记录失效。

## 23. 同步与重入

Commit 是 Actor 主线程上的同步临界区：

```text
设置 IsCommitting
  -> 创建/校验 Spec
  -> 原子应用
  -> 更新 Commit 记录
finally 清除 IsCommitting
```

规则：

- Commit 中不 Tick、不 yield、不派发通知、不调用外部回调。
- 同一 Execution 的嵌套 Commit 返回 CommitInProgress。
- ASC 拒绝事务期间结束、移除当前 Execution 等破坏事务的重入命令。
- MMC 只调用 ASC 的 Attribute/Tag 查询入口；直接绕过查询入口修改 ASC 状态属于编程错误。
- 本阶段不支持多线程调用 ASC。

## 24. 取消与打断时序

```text
打断先发生
  -> Execution 已结束
  -> Commit 返回 ExecutionNotRunning
  -> 无 Cost/Cooldown

Commit 先完整成功
  -> HasCommitted=true
  -> 随后的打断结束 Ability
  -> Cost/Cooldown 保留
```

同一帧内以 Actor 实际调用顺序为准。正常支持路径中不存在能观察到一半 Commit 的中间时点。

## 25. 典型流程

### 25.1 TestCastStrike

```text
TryExecuteAbility
  -> Preview Cost: Mana -20，可支付
  -> Preview Cooldown: Tag 未命中
  -> 创建 Execution
  -> 读条 0.5s
  -> Execution.TryCommitAbility
  -> 重新创建 Cost/Cooldown Spec
  -> Mana 100 -> 80
  -> 创建 2s Cooldown Execution
  -> 授予 Cooldown.Ability.TestCastStrike
  -> HasCommitted=true
  -> 技能继续主动段和后摇
```

### 25.2 读条期间资源变化

```text
激活预检：Mana=20，Cost=20，通过
读条期间：其他逻辑消耗 10，Mana=10
Commit 重校验：RawNewBase=-10
返回 InsufficientResources
不扣 Mana，不创建 Cooldown
Execution 保持 Running，由 TestCastStrike 决定结束
```

### 25.3 共享冷却

```text
Fireball Cooldown GrantedTags:
  Cooldown.Ability.Fireball
  Cooldown.Group.FireMagic

FlameWave Cooldown GrantedTags:
  Cooldown.Ability.FlameWave
  Cooldown.Group.FireMagic
```

Fireball Commit 后，FlameWave 的预检命中 Cooldown.Group.FireMagic，因此不创建 Execution。

## 26. 文件规划

生产代码继续位于：

```text
Assets/GameScripts/HotFix/GameLogic/Combat/GASLite/
    AbilitySystemComponent.cs
    AbilitySystemComponent.Ability.cs
    AbilitySystemComponent.Effects.cs
    Abilities/
      AbilityDefinition.cs
      AbilityExecution.cs
      AbilityExecutionSnapshot.cs
      ExecuteAbilityError.cs
      AbilityCommitError.cs
```

测试建议位于：

```text
Assets/Tests/EditMode/Combat/Abilities/
  AbilityCommitDefinitionTests.cs
  AbilityCommitPrecheckTests.cs
  AbilityCommitTransactionTests.cs
  AbilityCommitLifecycleTests.cs
```

命名空间保持：

```csharp
namespace GameLogic.Combat.GAS
```

## 27. 测试计划

### 27.1 配置与 Spec

| 用例 | 期望 |
|---|---|
| Cost/Cooldown 都为空 | Commit 成功，只设置 HasCommitted |
| Cost 不是 Instant | InvalidCostSpec |
| Cost 含 Multiply/Override/正 Add | InvalidCostSpec |
| Cooldown 不是 Duration | InvalidCooldownSpec |
| Cooldown Duration 非正 | InvalidCooldownSpec |
| Cooldown 无 GrantedTag | InvalidCooldownSpec |
| Cooldown 含 Modifier | InvalidCooldownSpec |
| MMC 返回 false | 对应 SpecCreationFailed |
| MMC 使用 Level | 使用 Execution 快照 Level |
| Source/Target/Ability 元数据 | 全部指向 Owner 和当前 Execution |

### 27.2 激活预检

| 用例 | 期望 |
|---|---|
| 资源充足且无冷却 | 创建 Execution |
| 资源不足 | 不创建 Execution，不消费 ID |
| Cooldown Tag 命中 | 不创建 Execution，不消费 ID |
| Cost/Cooldown Requirement 失败 | 返回对应错误，无副作用 |
| 动态 MMC | 预检和 Commit 各创建一次 Spec |
| 预检后状态变化 | Commit 使用新 Spec 和最新状态 |

### 27.3 Cost

| 用例 | 期望 |
|---|---|
| 单资源 Cost | 正确扣除 BaseValue |
| 多资源 Cost | 全部一起扣除 |
| 同 Attribute 多 Cost | 合并求和 |
| 扣至 MinValue | 成功 |
| 低于 MinValue | InsufficientResources |
| 一种资源不足 | 其他资源不扣除 |
| 成功通知 | 同 Attribute 只有一条最终 AttributeChange |

### 27.4 Cooldown

| 用例 | 期望 |
|---|---|
| Commit 成功 | 返回有效 CooldownEffectId |
| 多 GrantedTag 任一命中 | CooldownActive |
| 共享 Group Tag | 其他技能被阻塞 |
| Cooldown 到期 | Tag 移除，可再次激活 |
| Ability 结束 | Cooldown 保留 |
| AbilitySpec 移除 | Cooldown 保留 |
| 无 Cooldown 配置 | 成功且 Effect ID 无效 |

### 27.5 原子事务与状态

| 用例 | 期望 |
|---|---|
| Cost+Cooldown 成功 | HasCommitted=true |
| Cooldown 应用失败 | Cost 完整回滚 |
| 回滚成功 | 无 Attribute/Effect 通知 |
| 重复 Commit | AlreadyCommitted，不重复结算 |
| 业务失败 | Running、HasCommitted=false，可重试 |
| 内部失败 | InternalError 结束 |
| Commit 前取消 | 无 Cost/Cooldown |
| Commit 后取消 | 不退款，Cooldown 保留 |
| 嵌套 Commit | CommitInProgress |
| 失败 ID | 不消费 ActiveGameplayEffectId |

### 27.6 回归与边界

- 现有 264 项外部测试全部继续通过。
- 新测试加入 GameLogic.Combat.EditModeTests。
- GAS Core 严格编译保持 0 warning、0 error。
- 生产代码不引用 UnityEngine、TEngine、Animancer、Input System 或 NUnit。
- Unity Editor 刷新程序集后执行完整 EditMode Test Runner。

## 28. 验收标准

- AbilityDefinition 只引用 Cost/Cooldown Effect，不重复保存数值和 Tag。
- 激活预检失败不创建 Execution、不消费 ID、无任何副作用。
- Commit 使用 Execution Level 和最新 ASC 状态重新生成 Spec。
- Cost 只能按已确认的非正 Add 规则修改可消费资源 BaseValue。
- Mana 与 MaxMana 职责分离，装备 Modifier 不直接修饰 Mana。
- Cooldown 完全从 Spec GrantedTags 判断，并支持共享冷却组。
- Cost 与 Cooldown 要么全部成功，要么全部不生效。
- Commit 成功后 HasCommitted 和 CooldownEffectId 可查询。
- Ability 结束或 Spec 移除不影响已经创建的 Cooldown。
- Commit 前取消无成本，Commit 后取消不退款。
- 业务拒绝和内部错误具有明确的强类型错误枚举。
- Commit 不引入固定 AbilityPhase，也不破坏现有 Task 生命周期。
- 所有现有 GAS Core 测试继续通过。

## 29. 已确认规则汇总

1. Commit 是 AbilityExecution 发起、ASC 执行的同步事务，不是 AbilityPhase。
2. AbilityTask 不直接 Commit，只向 AbilityExecution 报告结果。
3. 每个 Execution 最多成功 Commit 一次；失败后是否重试由具体技能决定。
4. AbilityDefinition 只保存可选 CostEffectDefinition 和 CooldownEffectDefinition。
5. Cost/Cooldown 都使用 Execution 快照的 AbilityLevel，并以 Owner ASC 为 Source 和 Target。
6. 激活前创建临时 Spec 做无副作用预检，失败不创建或消费 ExecutionId。
7. Commit 重新创建 Spec，不复用激活预览结果。
8. Cost 只允许 Instant、非正 Add Modifier，并按未 Clamp 的 RawNewBase 判断资源充足性。
9. Mana 保存实际剩余量，MaxMana 接受装备和 Buff 的持续 Modifier。
10. Cooldown 必须是只授予一个或多个 Tag 的正时长 Duration Effect。
11. Cooldown 阻塞 Tag 从生成的 Spec 推导，任一 Tag 命中即拒绝。
12. Cost 与 Cooldown 是一个原子事务，整体成功后才发布通知。
13. AbilityExecution 使用 HasCommitted，不增加 Committed 生命周期状态。
14. Commit 成功后的 CooldownEffectId 通过 Execution Snapshot 查询；Cost 不产生 ExecutionId。
15. Cooldown 归 ASC 所有，Ability 结束、取消或 Spec 移除都不自动删除它。
16. 业务 Commit 失败保持 Execution Running；内部错误以 InternalError 结束。
17. Commit 是不可重入的主线程同步临界区，不存在可观察的半完成状态。
18. Commit 前取消不结算，Commit 后取消、未命中或表现失败不退款。
19. 本阶段不实现周期扣费、充能、退款、物品 Cost、自定义 Cost、Stack、Cue 或网络能力。

以上规则已经全部确认，并已按本设计完成 S2-F 运行时代码和测试实现。

## 30. 实现记录

### 30.1 已实现内容

- AbilityDefinition 已增加可选 CostEffectDefinition 和 CooldownEffectDefinition。
- AbilityExecution 已增加受保护 TryCommitAbility、HasCommitted 和 CooldownEffectId。
- AbilityExecutionSnapshot 已包含 Commit 状态和 Cooldown 历史关联。
- 新增 AbilityCommitError、ExecuteAbilityError 及激活预检错误映射，不再包装 Ability Result。
- TryExecuteAbility 已在创建 ExecutionId 前完成无副作用 Cost/Cooldown 预检。
- Commit 已使用 Execution 快照 Level 和实际 AbilityExecutionId 重新构建 Spec。
- Cost 已限制为 Instant、非正 Add，并按未 Clamp 的 RawNewBase 校验资源。
- Cooldown 已限制为只授予 Tag 的正时长 Duration Effect。
- Cooldown 阻塞检查已从 Spec GrantedTags 推导并使用层级 Tag 语义。
- ASC 已实现 Cost 与 Cooldown 的内部原子事务、延迟通知和失败回滚。
- Commit 事务失败不会消费 ActiveGameplayEffectId。
- Ability 结束和 AbilitySpec 移除不会清除已经提交的 Cooldown。
- Commit 期间嵌套 Commit、EndAbility 和 RemoveAbility 会被结构化拒绝。
- 业务失败保持 Execution Running；配置和应用内部错误以 InternalError 结束。
- GAS Core 继续保持纯 C#，未引入 UnityEngine、TEngine、Animancer 或 Input System。

### 30.2 测试与验证

- 新增 AbilityCommitTests，共增加 24 个 NUnit 测试实例。
- 完整独立回归累计 Passed: 288、Failed: 0、Total: 288。
- 测试覆盖空 Commit、重复 Commit、激活预检、Spec 重建和 AbilityLevel 快照。
- 测试覆盖多资源 Cost、精确扣至 MinValue、非法 Modifier 和资源变化后重试。
- 测试覆盖 Cooldown 阻塞、读条期间新增冷却、独立生命周期和正常到期。
- 测试覆盖 Cost/Cooldown 原子提交、Tag 失败回滚、ID 不消费和延迟通知。
- 测试覆盖 Commit 前后取消、事务重入拒绝、Requirement 变化和内部错误结束。
- 测试覆盖 Mana BaseValue 与装备 MaxMana Infinite Modifier 的职责分离。
- GAS Core 和完整测试程序集均在 warning-as-error 下 0 warning、0 error。
- Unity 生成的 GameLogic.csproj 构建为 0 errors；唯一 warning 仍位于既有 UIModule/UIBase.cs。
- 当前 Unity Editor 尚未刷新 AbilityCommitTests 到 GameLogic.Combat.EditModeTests.csproj，原生 EditMode Test Runner 最终验证待刷新后执行。
