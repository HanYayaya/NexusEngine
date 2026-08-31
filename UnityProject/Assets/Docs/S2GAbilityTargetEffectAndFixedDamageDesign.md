# S2-G Ability Target Effect 与 Fixed Damage Core 详细设计

> 文档状态：设计与代码已完成，独立测试 317/317 通过，等待 Unity EditMode 最终验证
>
> 前置设计：[S2-F Ability Commit Core 详细设计](S2FAbilityCommitCoreDesign.md)
>
> 本阶段只建立 Ability 向目标应用 GameplayEffect 的受限通道、固定目标接口和固定伤害 Factory，不实现正式技能、动画命中、死亡或复杂伤害公式。

## 1. 设计目标

S2-G 把已经完成的 Ability Commit 链路推进到目标 Attribute 变化：

```text
AbilityExecution
  -> TargetProvider 获取仍有效的 Target ASC
  -> Owner ASC 校验 Execution 来源
  -> Target ASC 应用 Instant Damage Effect
  -> Health BaseValue 下降
  -> AttributeChange 记录实际变化和技能来源
```

本阶段解决：

1. Ability 如何在不持有目标 Actor/ASC 长期引用的情况下锁定目标。
2. Ability 如何通过 Owner ASC 的受限入口向其他 ASC 应用 Effect。
3. 固定最终伤害如何生成普通 Instant GameplayEffectSpec。
4. 目标失效、无敌、重复 Hit 和旧 Execution 分别如何处理。
5. 实际伤害如何从已提交的 AttributeChange 事实中获得。

## 2. 前置事实

- AbilityDefinition、AbilitySpec、AbilityExecution 和 AbilityTask 生命周期已经实现。
- Ability Commit 已支持 Cost/Cooldown 预检、原子提交和 HasCommitted。
- GameplayEffect 已支持 Instant、Duration、Infinite、Application Requirements 和通知队列。
- IGameplayEffectSpecFactory 可以只读访问 Source/Target Attribute 和 GameplayTag。
- Instant Effect 修改 Attribute BaseValue，并由 AttributeSet 统一 Clamp。
- GameplayEffectSpec 已携带 EffectLevel、AbilitySpecHandle 和 AbilityExecutionId。
- ASC 直接由 Actor 持有，目标流程不依赖全局 Resolver 或 ASC 查找字典。
- 当前不使用 ExecutionRequest/Payload，也没有正式 TargetingSystem。

## 3. 本阶段范围

### 3.1 包含

- IAbilityTargetProvider 最小接口。
- FixedAbilityTargetProvider 不可变实现。
- AbilityEndReason.InvalidTarget。
- AbilityExecution 的受保护目标 Effect 应用入口。
- Owner ASC 对 Execution 来源和目标状态的校验。
- ApplyGameplayEffectError 的目标/来源生命周期错误。
- FixedDamageEffectSpecFactory。
- 普通 Instant GameplayEffect 表达 Damage。
- State.Invulnerable `TargetRequirements.BlockedTags` 用例。
- GameplayEffectAttributeChange 的技能来源元数据。
- 单 Hit 具体技能幂等规则的测试表达。
- EditMode 单元测试和全部 GAS Core 回归。

### 3.2 不包含

- Attack、Defense、Critical、Armor、Resistance 或随机浮动。
- DamageType、元素、阵营和友伤规则。
- 护盾、削韧、吸血、反伤和伤害拆分。
- FixedHealEffectSpecFactory。
- GameplayEffectExecution 或共享 Calculator。
- DeathSystem、State.Dead 生命周期和死亡表现。
- HitResult、DamageResult 或计算明细。
- HitPoint、方向、法线和任意 Payload。
- 投射物、AOE、碰撞检测和持续区域。
- Animancer Event 和 AnimationPlaybackHandle。
- 正式目标选择和输入选点。
- 正式 TestCastStrikeExecution 流程。
- 通用 HitMarkerId 或 ASC 全局 Hit 系统。

## 4. Damage 继续使用普通 Instant GameplayEffect

伤害不是新的 Effect 子类型：

```text
GE_Damage_TestCastStrike
  DurationPolicy = Instant
  Modifier = Health Add -25
```

规则：

- 不创建 DamageGameplayEffect 或 DamageActiveGameplayEffect。
- Instant Damage 不创建 ActiveGameplayEffectId。
- Source 是攻击者 ASC，Target 是受击者 ASC。
- Ability 来源 Handle 继续保存在 GameplayEffectSpec。
- Health Clamp 继续由 AttributeSet 负责。
- Damage Effect 仍然可以使用 Source/Target Application Requirements。

本阶段不新增 GameplayEffectExecution。当前 IGameplayEffectSpecFactory 已经是读取 Source/Target 并生成完全解析 Spec 的计算边界。

## 5. Damage 与 Heal 数值约定

业务数值始终使用正数：

```text
DamageAmount = 25
ModifierMagnitude = -25

HealAmount = 20
ModifierMagnitude = +20
```

规则：

- DamageAmount 必须有限且不小于 0。
- Damage Factory 把正数转换为 Health 负 Add。
- DamageAmount=0 合法，Effect 可以成功但不产生 AttributeChange。
- Heal 只确定符号约定，本阶段不提供运行时 Factory。
- 本阶段固定伤害不读取 Attack、Defense 或 AbilityLevel 计算数值。
- AbilityLevel 仍原样写入 Spec 和通知，供后续公式使用。

## 6. Health 资源模型

Health 和 MaxHealth 职责分离：

```text
Health       当前实际生命
MaxHealth    生命容量
```

- Health BaseValue 是当前可消耗生命的权威剩余量。
- Damage/Heal 通过 Instant Effect 修改 Health BaseValue。
- Duration/Infinite Effect 不直接修饰当前 Health。
- 装备和 Buff 持续修饰 MaxHealth。
- 增加 MaxHealth 时是否同步补充 Health，由装备或 Buff 规则额外应用 Instant Effect 决定。
- Health 最低 Clamp 到 0。
- 动态 MaxHealth Clamp 联动不属于本阶段。

## 7. 固定伤害 Factory

新增：

```text
FixedDamageEffectSpecFactory
```

构造参数：

```text
HealthAttributeId
DamageAmount
```

对象创建后字段只读，不持有 Source、Target、AbilityExecution 或 GameplayEffectDefinition。

TryCreate 流程：

```text
1. 校验 HealthAttributeId 有效
2. 校验 DamageAmount 有限且 >= 0
3. 校验 context.Target 存在且 Active
4. 校验 Target 包含 Health Attribute
5. 创建 Health Add -DamageAmount Modifier
6. 使用 context 中的 Definition、Source、Target、Level 和 Ability Handle 创建 Spec
```

Target 缺少 Health 时 Factory 返回 false，最终 ApplyGameplayEffectResult 为 SpecCreationFailed。Environment Source 仍然合法，SourceId 和 Ability Handle 可以全部无效。

## 8. TargetProvider 接口

```csharp
internal interface IAbilityTargetProvider
{
    bool TryAcquireTarget(
        long sourceId,
        out long targetId);
}
```

规则：

- SourceId 无效时返回 false。
- 成功结果必须是有效 TargetId。
- Self Target 合法。
- Provider 只选择 ID，不判断目标是否仍 Active。
- Provider 不返回 ASC、Actor、GameObject 或任意业务对象。
- 不传 Definition、Level、方向、鼠标位置或通用 Context。
- 正式目标系统出现真实参数需求后再扩展接口。

## 9. FixedAbilityTargetProvider

```text
FixedAbilityTargetProvider
  readonly TargetId
```

- 构造时传入 TargetId，之后不可修改。
- TargetId 无效时 TryAcquireTarget 返回 false。
- 有效 SourceId 和 TargetId 时始终返回同一个 TargetId。
- 多次调用结果稳定。
- Self Target 不被拒绝。
- Provider 不缓存跨场景目标，也不维护全局 ASC 字典。

该实现用于首切片固定测试目标，不代表正式 TargetingSystem。

## 10. TargetId 快照

具体 AbilityExecution 在 OnStart 获取一次目标：

```text
FixedTargetProvider.TryAcquireTarget
  -> 保存 TargetId
```

Execution 生命周期内不再次调用 Provider。以后即使 Provider 的实现选择了其他目标，本次 Execution 仍使用最初的 TargetId。

每次真正使用目标时，由上层 Actor/Targeting 逻辑确认目标 ASC 仍处于 Active。Execution 不长期保存已失效的目标引用。

## 11. 目标失效时序

### 11.1 OnStart 获取失败

- Execution 立即 End(InvalidTarget)。
- 不 Commit，不产生 Cost/Cooldown。
- TryExecuteAbility 仍返回 Execution 已创建，因为它已经进入过 OnStart。
- 该行为与现有 OnStart 可以立即 Complete/Cancel 的规则一致。

### 11.2 Commit 前失效

```text
读条完成
  -> 目标 Actor/ASC 已失效
  -> 不请求 Commit
  -> End(InvalidTarget)
```

不扣资源，不进入冷却。

### 11.3 Commit 后、Hit 前失效

```text
Hit 已消费
  -> 目标 Actor/ASC 已失效
  -> 不应用 Damage Effect
  -> 不退款
  -> 按原技能流程进入 Recovery/Completed
```

本阶段不重新选目标，也不等待目标重新出现。

## 12. AbilityEndReason.InvalidTarget

AbilityEndReason 增加 InvalidTarget，用于：

- OnStart 无法获得目标。
- Commit 前目标已经失效。

Commit 后 Hit 阶段目标失效不改为 InvalidTarget，因为技能已经完成不可逆结算，只是本次攻击没有有效命中对象。

## 13. AbilityExecution 受保护入口

新增受保护方法：

```text
ApplyGameplayEffectToTarget(
    AbilitySystemComponent target,
    GameplayEffectDefinition definition)
```

AbilityExecution 不自行构造 GameplayEffectApplicationContext，而是委托 Owner ASC：

```text
OwnerASC.ApplyGameplayEffectFromExecution(
    currentExecution,
    target,
    definition)
```

这样具体技能不能伪造 SourceId、EffectLevel、SpecHandle 或 ExecutionId。

## 14. Owner ASC 校验

Owner ASC 在目标应用前校验：

- ASC 仍然 Active。
- 请求对象就是当前 ASC 持有的 AbilityExecution。
- Execution 仍为 Running。
- ExecutionId 和 SpecHandle 的 OwnerId 等于当前 ASC Id。
- Target 不为空。
- Target ASC 仍然 Active。
- 当前没有正在执行 Ability Commit 事务。

通过后构造：

```text
Source = Owner ASC
EffectLevel = Execution.AbilityLevel
AbilitySpecHandle = Execution.SpecHandle
AbilityExecutionId = Execution.Id
```

Self Target 合法。通用入口不强制 HasCommitted，因为未来可能存在 Commit 前准备 Effect；TestCastStrike 自己保证 Damage 只能在 Commit 成功后应用。

## 15. ApplyGameplayEffect Error 扩展

ApplyGameplayEffectError 追加：

```text
SourceExecutionNotRunning
InvalidTarget
```

语义：

- 旧的或已结束的 AbilityExecution：SourceExecutionNotRunning。
- Target 为 null：InvalidTarget。
- Target 已 Shutdown：ComponentShutdown。
- 目标 Actor/ASC 失效时不调用入口，由具体 Ability 处理。
- Definition、Factory、Requirements、Attribute 和回滚错误继续沿用现有枚举。

## 16. 三层结果语义

伤害流程分为：

```text
1. Target Resolve
2. GameplayEffect Apply
3. Attribute 实际变化
```

### 16.1 Target Resolve

目标 Actor/ASC 失效是正常目标失效，不属于 GAS 内部错误。不会调用 Apply，也不会退款已 Commit 的 Cost/Cooldown。

### 16.2 Effect Apply

ApplyGameplayEffectResult.Succeeded 只表示 Effect 事务完整提交。ApplicationRequirementsNotMet 表示目标存在但被 Tag 阻挡，是正常战斗结果。

Definition、Factory、Attribute 或回滚错误属于内部错误，具体 Ability 以 InternalError 结束；已经 Commit 的 Cost/Cooldown 不退款。

### 16.3 Attribute 实际变化

实际伤害由 AttributeChange 计算：

```text
ActualDamage = OldBaseValue - NewBaseValue
```

示例：

```text
Health = 10
DamageAmount = 25
Health -> 0
ActualDamage = 10
```

UI 和统计不重复执行 Damage Factory 公式。

## 17. GameplayEffectAttributeChange 元数据

通知补充：

```text
GameplayEffectId
ActiveGameplayEffectId
SourceId
EffectLevel
AbilitySpecHandle
AbilityExecutionId
```

当前含糊的 ExecutionId 属性重命名为 ActiveGameplayEffectId。

规则：

- Instant Damage 的 ActiveGameplayEffectId 无效。
- Ability 来源的 Damage 携带有效 AbilitySpecHandle 和 AbilityExecutionId。
- 环境伤害允许两个 Ability Handle 无效。
- Cost Effect 的 AttributeChange 同样自然获得 Ability 来源元数据。
- Duration/Infinite 通知继续携带自己的 ActiveGameplayEffectId。
- 通知仍然只在 Effect 事务提交后进入目标 ASC FIFO。
- 不增加 Payload、DamageType、HitPoint 或暴击字段。

## 18. State.Invulnerable

首版 Damage Definition 使用 `TargetRequirements.BlockedTags`：

```text
State.Invulnerable
```

- Tag 必须在 GameplayTagRegistry 注册。
- 目标拥有该 Tag或匹配子 Tag时返回 ApplicationRequirementsNotMet。
- 不修改 Health，不产生 AttributeChange。
- Hit 已消费，不会在无敌解除后重试。
- Ability 继续 Recovery，不以 InternalError 结束。
- Cost/Cooldown 不退款。
- State.Dead 暂不加入 Damage Requirements。

## 19. Hit 幂等所有权

ASC 不增加全局 Hit 系统。具体技能或 AbilityTask 负责 Hit 消费。

TestCastStrike 的概念状态：

```text
HasConsumedDamageHit
```

处理顺序：

```text
1. Execution 必须 Running
2. 必须 HasCommitted
3. Hit 尚未消费
4. 立即设置 HasConsumedDamageHit=true
5. 解析 TargetId
6. 应用 Damage Effect
```

先消费再解析和应用，因此目标失效、无敌或内部失败都不会允许同一 Hit 重试。Commit 前意外 Hit 被拒绝且不消费；正式 Commit 后的 Hit 仍可执行。

本阶段测试该规则，但不在生产 ASC 中加入 HasConsumedDamageHit。正式 Animancer 阶段由具体 AbilityTask 使用 AbilityExecutionId、AnimationPlaybackHandle 和 MarkerId 扩展多 Marker 校验。

## 20. Health 归零与 Death 边界

S2-G 只提交 Health 数值变化：

```text
Damage Effect
  -> Health Clamp 到 0
  -> AttributeChange 入队
```

AttributeSet 和 Damage Factory 不执行：

- Ability Absolute 终止。
- State.Dead 授予。
- 移动、动画或碰撞切换。
- 输入清理、掉落和结算。

后续 Actor Death 流程在事务外消费 Health 从大于 0 变为 0 的通知，再统一处理死亡。Health 已为 0 时继续应用 Damage 可以成功，但没有实际变化和 AttributeChange。

## 21. Damage Definition 所有权

通用 AbilityDefinition 不增加 DamageEffectDefinition、HealEffectDefinition 或任意 Effect 数组。

具体装配关系：

```text
AbilityDefinition
  ExecutionFactory = TestCastStrikeExecutionFactory
  CostEffectDefinition
  CooldownEffectDefinition

TestCastStrikeExecutionFactory
  FixedTargetProvider
  TargetActor/TargetASC
  DamageEffectDefinition
```

Cost/Cooldown 是通用 Commit 契约；Damage 是具体技能执行内容。具体 Factory 负责把具名 Effect 和依赖注入 Execution。

后续 Luban 装配层解析配置并创建 Factory/Definition，运行时 Execution 不自行查表。

## 22. Source 生命周期与独立攻击对象

本阶段只支持当前 Running AbilityExecution 直接应用 Damage。Ability 结束后，受限入口拒绝旧回调。

投射物、持续 AOE 等需要在 Ability 结束后继续存在的攻击对象，后续应快照 SourceId、Ability Handle 和 Level，并由自己的生命周期应用 Effect；它们不依赖原 AbilityExecution 保持 Running，也不使用本阶段的 Execution 受限入口。

## 23. 不新增 DamageResult

本阶段不创建 HitResult、DamageResult 或 DamageCalculationResult：

- 目标引用和 Active 状态表达目标是否仍存在。
- ApplyGameplayEffectResult 表达事务是否成功。
- GameplayEffectAttributeChange 表达实际数值变化。

等吸血、护盾吸收、暴击提示或同步伤害分项出现真实消费者后，再设计计算明细结果。

## 24. 生产文件规划

```text
Assets/GameScripts/HotFix/GameLogic/Combat/GASLite/
    AbilitySystemComponent.cs
    AbilitySystemComponent.Ability.cs
    AbilitySystemComponent.Effects.cs
    Abilities/
      AbilityExecution.cs
      AbilityExecutionState.cs
    Effects/
      GameplayEffectNotification.cs
      GameplayEffectResult.cs
      FixedDamageEffectSpecFactory.cs
    Targeting/
      IAbilityTargetProvider.cs
      FixedAbilityTargetProvider.cs
```

命名空间继续统一为：

```csharp
namespace GameLogic.Combat.GAS
```

文件夹只用于物理组织，不增加第四层命名空间。

## 25. 测试文件规划

```text
Assets/Tests/EditMode/Combat/
  Abilities/
    AbilityTargetEffectTests.cs
  Effects/
    FixedDamageEffectSpecFactoryTests.cs
    GameplayEffectDamageTests.cs
```

测试使用内存目标上下文和测试 AbilityExecution 表达目标快照与单 Hit 幂等，不提前创建正式 TestCastStrike 生产类。

## 26. 测试计划

### 26.1 FixedTargetProvider

| 用例 | 期望 |
|---|---|
| SourceId 无效 | 返回 false |
| TargetId 无效 | 返回 false |
| Source/Target 有效 | 返回固定 TargetId |
| Self Target | 允许 |
| 重复调用 | 结果稳定 |

### 26.2 FixedDamageEffectSpecFactory

| 用例 | 期望 |
|---|---|
| Damage=25 | Health Add -25 |
| Damage=0 | 合法 Spec |
| Damage<0 | Factory 返回 false |
| Damage=NaN/Infinity | Factory 返回 false |
| HealthAttributeId 无效 | Factory 返回 false |
| Target 缺少 Health | SpecCreationFailed |
| Ability Source | Source/Target/Level/Handle 元数据正确 |
| Environment Source | SourceId 和 Ability Handle 可无效 |

### 26.3 受限目标应用

| 用例 | 期望 |
|---|---|
| 当前 Running Execution | 可向其他 Target 应用 Effect |
| Self Target | 合法 |
| 已结束 Execution | SourceExecutionNotRunning |
| null Target | InvalidTarget |
| Shutdown Target | ComponentShutdown |
| 错误 Owner Execution | 拒绝，无副作用 |
| Commit 事务中重入 | 拒绝，无副作用 |
| AbilityLevel 后续变化 | 使用 Execution 快照 Level |

### 26.4 Damage 结算

| 用例 | 期望 |
|---|---|
| Health 100，Damage 25 | Health 75 |
| Health 10，Damage 25 | Health 0，实际 Delta 10 |
| Health 0，Damage 25 | 成功但无 AttributeChange |
| Damage 0 | 成功但无 AttributeChange |
| State.Invulnerable | RequirementsNotMet，无变化 |
| 目标 Hit 前失效 | 不应用，不退款 |
| 内部 Effect 错误 | Ability InternalError，不退款 |

### 26.5 Hit 幂等

| 用例 | 期望 |
|---|---|
| Commit 前 Hit | 拒绝且不消费 |
| Commit 后首次 Hit | 消费并尝试一次 Damage |
| 重复 Hit | 不再次应用 |
| 首次 Hit 目标失效 | 已消费，重复仍拒绝 |
| 首次 Hit 无敌 | 已消费，解除无敌后不重试 |
| Execution 已结束旧回调 | 不应用 Damage |

### 26.6 AttributeChange 元数据

| 用例 | 期望 |
|---|---|
| Instant Damage | ActiveGameplayEffectId 无效 |
| Ability Damage | AbilitySpecHandle/AbilityExecutionId 有效 |
| Environment Damage | Ability Handle 无效 |
| Cost 通知 | 保留 Commit Ability 来源 |
| Persistent Apply/Remove | ActiveGameplayEffectId 保持正确 |
| 旧 ExecutionId 属性 | 完成重命名，不保留含糊别名 |

### 26.7 回归与程序集边界

- 现有 288 项外部测试全部继续通过。
- 新测试加入 GameLogic.Combat.EditModeTests。
- GAS Core 严格编译保持 0 warning、0 error。
- 生产代码不引用 UnityEngine、TEngine、Animancer、Input System 或 NUnit。
- Unity Editor 刷新程序集后执行完整 EditMode Test Runner。

## 27. 验收标准

- Damage 继续由普通 Instant GameplayEffect 表达，不新增 Effect 子类或 Execution。
- FixedDamageEffectSpecFactory 可以生成固定 Health 负 Add Spec。
- Health 和 MaxHealth 职责分离，当前 Health 使用 BaseValue。
- TargetProvider 只返回稳定 ASC Id，不持有运行时目标引用。
- AbilityExecution 通过上层目标上下文获取目标 ASC。
- Owner ASC 受限入口自动补齐 Source、Level 和 Ability Handle。
- 旧或已结束 Execution 不能继续应用 Damage。
- Commit 前目标失效无 Cost/Cooldown，Commit 后失效不退款。
- State.Invulnerable 可以通过 `TargetRequirements.BlockedTags` 阻挡伤害。
- 同一具体 Hit 无论成功、阻挡或目标失效都最多尝试一次。
- AttributeChange 可以追溯 Effect、Source 和具体 AbilityExecution。
- 过量伤害的实际值来自 OldBaseValue 与 NewBaseValue。
- Health 归零不在 Effect 事务中触发 Death 流程。
- 不引入 DamageResult、Payload、DamageType、投射物或 Animancer 依赖。
- 所有现有 GAS Core 测试继续通过。

## 28. 已确认规则汇总

1. Damage/Heal 继续使用普通 Instant GameplayEffect，不增加子类型或 GameplayEffectExecution。
2. 首版只实现固定最终伤害，DamageAmount 正数转换为 Health 负 Add。
3. Health 保存实际生命，MaxHealth 接受装备和 Buff 的持续 Modifier。
4. Target 由 Actor/Targeting 上下文直接提供有效 ASC，不建立全局 ASC Resolver。
5. ASC Core 不负责选目标，具体 Execution 使用 IAbilityTargetProvider。
6. 暂不恢复 ExecutionRequest/Payload。
7. Owner ASC 提供受限目标 Effect 应用入口并自动填充 Ability 来源元数据。
8. Self Target 合法，旧 Execution 和无效目标被结构化拒绝。
9. Target Resolve、Effect Apply 和 Attribute 实际变化是三个独立结果层次。
10. 实际伤害等于 AttributeChange 的 OldBaseValue-NewBaseValue。
11. Health 归零只产生 AttributeChange，Death 由后续 Actor 流程处理。
12. AttributeChange 增加 EffectLevel、AbilitySpecHandle 和 AbilityExecutionId。
13. AttributeChange.ExecutionId 重命名为 ActiveGameplayEffectId。
14. State.Invulnerable 使用 Damage Effect 的 `TargetRequirements.BlockedTags` 表达。
15. 单 Hit 幂等由具体 Ability/Task 管理，ASC 不增加全局 Hit 系统。
16. Hit 在目标解析和 Effect 应用前消费，失败后也不重试。
17. Damage Effect Definition 由具体 ExecutionFactory 注入，不加入通用 AbilityDefinition。
18. 首版提供 FixedDamageEffectSpecFactory，治疗 Factory 暂缓。
19. FixedAbilityTargetProvider 是不可变测试实现，正式目标选择留到 Actor/Targeting 模块。
20. 本阶段使用测试 Execution 验证，不实现正式 TestCastStrike、Animancer、投射物或复杂伤害系统。

以上规则已经全部确认，并已按本设计完成 S2-G 运行时代码和测试实现。

## 29. 实现记录

### 29.1 已实现内容

- 新增 IAbilityTargetProvider 和不可变 FixedAbilityTargetProvider。
- 新增 FixedDamageEffectSpecFactory，以正数 DamageAmount 生成 Health 负 Add Instant Spec。
- AbilityEndReason 已增加 InvalidTarget，并接入 ASC 合法结束原因校验。
- ApplyGameplayEffectError 已增加 SourceExecutionNotRunning 和 InvalidTarget。
- AbilityExecution 已增加受保护 ApplyGameplayEffectToTarget 入口。
- ASC 已增加受限 ApplyGameplayEffectFromExecution 通道，校验当前 Running Execution、Owner、Target 和 Commit 重入。
- 受限通道统一填写 Source ASC、AbilityLevel 快照、AbilitySpecHandle 和 AbilityExecutionId。
- GameplayEffectAttributeChange.ExecutionId 已重命名为 ActiveGameplayEffectId，不保留旧别名。
- GameplayEffectAttributeChange 已增加 EffectLevel、AbilitySpecHandle 和 AbilityExecutionId。
- 固定伤害继续使用普通 Instant GameplayEffect，没有增加 Damage Effect 子类型或 Execution。
- Health Clamp、过量伤害实际值、环境伤害和 State.Invulnerable 阻挡均沿用现有 Effect/Attribute/Tag 事务。
- 单 Hit 消费、目标上下文和目标失效时序已由测试 Execution 表达，未侵入通用 ASC。
- GAS Core 继续保持纯 C#，未引入 UnityEngine、TEngine、Animancer、Input System 或 NUnit。

### 29.2 测试与验证

- 新增 FixedDamageEffectSpecFactoryTests、GameplayEffectDamageTests 和 AbilityTargetEffectTests。
- 共增加 29 个 NUnit 测试实例，完整独立回归累计 Passed: 317、Failed: 0、Total: 317。
- 测试覆盖固定目标有效性、Self Target、目标快照稳定性和 OnStart 获取失败。
- 测试覆盖 Commit 前目标失效不扣 Cost、Commit 后目标失效不退款及 Hit 不重试。
- 测试覆盖 Running/Ended/Wrong Owner Execution、null/Shutdown Target 和 Commit 重入拒绝。
- 测试覆盖 AbilityLevel 快照、Source/Target/Spec/Execution 元数据和 Cost 通知来源。
- 测试覆盖固定伤害输入边界、Health Clamp、过量伤害、零伤害和零生命无变化。
- 测试覆盖 State.Invulnerable、环境伤害、Persistent Apply/Remove 通知字段和单 Hit 幂等。
- GAS Core 与完整测试程序集在 warning-as-error 下均为 0 warning、0 error。
- Unity 生成的 GameLogic.csproj 构建为 0 warning、0 error。
- 当前 Unity Editor 尚未把本阶段新增生产和测试文件刷新进两个生成 csproj；原生 EditMode Test Runner 最终验证待 Editor Refresh 后执行。
