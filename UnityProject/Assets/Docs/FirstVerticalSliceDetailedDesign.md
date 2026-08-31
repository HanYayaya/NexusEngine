# 首个垂直切片详细设计

> 文档状态：设计已确认，正在分阶段实现；S1-A 至 S2-G、S3-A、S3-B、S4-A 和 S4-B 已实现；S4-B 独立行为验证 43/43 通过，S4-A/S4-B 等待 Unity 原生测试验收
>
> 对应总计划：[输入与战斗系统开发总计划](InputAndCombatSystemPlan.md)
>
> 本文档只定义首个可运行切片，不代表完整 GAS-Lite 的最终功能范围。

## 1. 设计目标

用一个真实可运行的小技能验证以下架构链路成立：

```text
Unity Input System
  -> InputModule
  -> PlayerInputController
  -> HotbarModule
  -> HotbarUseSession（蓄力/抬起语义后续阶段）
  -> AbilitySystemComponent
  -> AbilityExecution / AbilityTask
  -> Animancer Event
  -> GameplayEffect
  -> Attribute
  -> Battle UI
```

该切片必须同时验证正常释放、移动打断、资源提交、冷却、动画旧回调防护和角色销毁清理。它不是只展示动画的 Demo，也不是完整 GAS 的提前实现。

## 2. 当前工程事实

- 当前业务代码集中在 `Assets/GameScripts/HotFix/GameLogic`，由 `GameApp` 启动。
- 当前只有 `GameLogic` 和 `GameProto` 两个热更程序集，没有独立战斗程序集。
- `RootModule` 已通过 `ModuleSystem.Update` 向 `IUpdateModule` 传入 scaled 和 unscaled deltaTime。
- `BattleMainUI` 和对应 Prefab 已存在，但尚无战斗数据逻辑。
- 当前没有角色、移动、输入或战斗代码。
- 当前 `Packages/manifest.json` 尚未声明 Unity Input System。
- 当前已经安装 `com.unity.inputsystem 1.14.2`，`ProjectSettings.activeInputHandler` 为 `Both`。
- 当前工程中尚未发现 Animancer Pro 运行时代码。
- 当前 `GameProto` 尚未生成 GameplayTag、Ability 或 GameplayEffect 配置。

因此，Input System 包和项目输入模式前置条件已经满足；Animancer Pro 接入仍是后续实现前置条件。

## 3. 切片用例

### 3.1 测试技能

首切片测试技能名：`TestCastStrike`。以下数值已经确认为首切片测试数据，不代表正式游戏平衡数值。

| 项目 | 测试值 |
|---|---:|
| 快捷槽位 | `Hotbar01` |
| 默认按键 | 键盘 `1` |
| 激活方式 | 按下开始读条，读条结束自动释放 |
| 读条时间 | `0.5s` |
| Mana 消耗 | `20` |
| 冷却时间 | `2.0s` |
| 伤害 | `25` |
| 玩家初始 Mana | `100` |
| 测试目标初始 Health | `100` |
| 目标模式 | 当前测试目标，按下时快照 |

### 3.2 用户可观察行为

1. 玩家按下 `Hotbar01` 后进入 `Casting`。
2. UI 显示读条，玩家在读条期间不能实际位移。
3. 如果玩家在读条结束前输入移动，技能立即取消且角色在同一帧恢复移动。
4. 提交前取消不消耗 Mana，也不进入 Cooldown。
5. 读条完成后再次校验目标、Mana 和 Cooldown，然后一次性 Commit。
6. Commit 成功后扣除 `20 Mana`，并开始 `2s` Cooldown。
7. 技能进入 `Active`，Animancer 播放攻击动画。
8. 动画 `Hit` 事件到达时，向按下时锁定的测试目标应用 `25` 点 Instant Damage Effect。
9. 动画结束后进入短暂 `Recovery`，结束后 Ability 正常完成。
10. Cooldown 期间再次按下，返回明确失败原因，不创建 Execution。

## 4. 本切片范围

### 4.1 包含

- Unity Input System 的最小接入。
- `Move Vector2`、`Jump` 和 `Hotbar01` 至 `Hotbar16` Gameplay Action；首切片业务只消费 Hotbar01。
- 一个技能槽位及其按下会话。
- 一个玩家和一个测试目标。
- `Health`、`Mana` 两个 Attribute。
- 最小 GameplayTag、强类型 Handle、ASC、Ability Spec 和 Execution。
- 由 AbilityExecution 和 AbilityTask 组织 `Casting`、`Active`、`Recovery` 三段测试流程，不实现固定全局 Phase Pipeline。
- 每个战斗实体独立的时间倍率，并支持多个倍率相乘。
- `Normal`、`Forced`、`Absolute` 三档中断强度的数据结构。
- 移动对 `Casting` 和 `Recovery` 的普通打断。
- Mana Cost、Cooldown 和 Commit。
- Instant Damage GameplayEffect。
- Animancer Pro 播放句柄、Hit Event、End Event 和取消淡出。
- 最小战斗 UI：槽位、Mana、目标 Health、读条、Cooldown 和失败反馈。
- 完全暂停时冻结战斗、保留当前技能并挂起 Gameplay 输入。
- EditMode 核心测试与 PlayMode 集成测试。
- 场景退出、角色销毁和游戏重启的完整清理。

### 4.2 不包含

- 完整 Locomotion FSM。
- 其余 15 个槽位的内容绑定、拖放和槽位持久化。
- 物品实例和库存。
- 按键重绑定及设置界面。
- 蓄力、抬起释放、持续引导和连段。
- 技能输入缓存及技能互相打断。
- 完整目标选择、锁定、碰撞检测和投射物。
- Armor、Critical、抗性等伤害公式。
- Periodic 和 Stacking 的通用实现。
- GameplayCue、VFX、SFX 和对象池。
- Root Motion。
- EX-GAS TimelineAbility 编辑器。
- GAS Runtime Debugger 的完整版本。

Cooldown 会使用一个最小 Duration Effect 验证生命周期和 Granted Tag，但不在本切片内泛化 Periodic 或 Stacking。

## 5. 关键设计决策

### 5.1 先保留单一 GameLogic 程序集

第一切片的 GAS Core、Input Adapter、Animancer Adapter 和 Battle UI Bridge 都放在 `GameLogic` 程序集的不同命名空间和目录中，暂不增加新的热更 DLL。

理由：新增热更程序集会同时影响 HybridCLR 加载清单、AOT 泛型和程序集依赖。首个切片先验证模块边界；边界稳定后再决定是否拆分独立 `GameLogic.Combat` 程序集。

### 5.2 GAS Core 保持纯 C#

GAS Core 不使用 `MonoBehaviour`、`GameObject`、Unity `Time`、Animancer 类型、Input System 类型或 TEngine `GameEvent`。

GAS 不读取任何全局时间，也不持有时间对象。Actor 只把已经计算好的 `float deltaTime` 传给 ASC。其他 Unity 相关能力通过以下适配接口进入：

- `IAbilityTargetProvider`
- `IAbilityAnimationPresenter`
- `IActorView`
- `ICombatReadModel`

### 5.3 使用接口提供配置，不让运行时依赖配置来源

第一切片通过 `ICombatDefinitionProvider` 构建不可变的 Ability、Effect 和 Tag Definition。运行时不知道 Definition 来自测试 Fixture、临时代码还是 Luban。

首切片可以使用代码定义的 `VerticalSliceDefinitionProvider`，后续接入 Luban 时只替换 Provider，不修改 ASC、Execution 或 GameplayEffect 执行逻辑。

### 5.4 每个战斗实体使用统一时间倍率

该规则已经确认。

`RootModule.GameSpeed` 负责全局游戏速度和完全暂停。`RootModule` 调用 `ModuleSystem.Update` 时，传入的 `elapseSeconds` 已经受到 `GameSpeed` 影响，`realElapseSeconds` 不受影响。

实体局部倍率使用 ASC 中的 `TimeScale` Attribute：

```text
TimeScale BaseValue = 1.0
TimeScale CurrentValue = 所有 Multiply Modifier 的聚合结果
```

子弹时间和范围减速通过 GameplayEffect 修改 `TimeScale`，多个来源相乘：

```text
GE_BulletTime  : TimeScale Multiply 0.2
GE_AreaSlow   : TimeScale Multiply 0.5

TimeScale CurrentValue = 1.0 * 0.2 * 0.5 = 0.1
```

外部系统通过 ActiveGameplayEffectId 移除对应倍率，不增加独立的 EntityTime 或 TimeScaleHandle。时间倍率 Effect 第一版使用 Infinite，由子弹时间能力、范围能力或 CombatSystem 持有并移除 ExecutionId，避免减速 Effect 使用自身减速后的时间计算到期。

`ActorModule.Update(elapseSeconds, realElapseSeconds)` 不读取 Attribute，只把 TEngine 时间传给每个 Actor：

```text
for each actor:
    actor.Tick(elapseSeconds)
```

Actor 在 Tick 开始时读取一次 ASC 的 `TimeScale`，形成该实体本帧唯一时间快照，再分发给子组件：

```text
localScale = actor.AbilitySystem.GetAttribute(TimeScale)
entityDeltaTime = elapseSeconds * localScale

actor.AbilitySystem.Tick(entityDeltaTime)
actor.CharacterMotor.Tick(entityDeltaTime)
actor.AnimancerPresenter.SetTimeScale(localScale)
```

如果 GameplayEffect 在 ASC Tick 中改变了 `TimeScale`，新倍率从下一帧开始同时影响 GAS、移动和动画，避免同一帧内各组件读取不同倍率。

同一实体的以下功能必须使用同一个 `entityDeltaTime`：

- CharacterMotor 移动。
- Ability 的 Casting、Charging、Active 和 Recovery。
- Cooldown。
- GameplayEffect Duration 和 Period。
- AI 和角色持有的其他逐帧战斗逻辑。

Animancer 已经受到全局 `GameSpeed` 影响，因此 AnimancerPresenter 只设置 ASC 的局部 `TimeScale`。业务代码不得分别维护“移动速度倍率”“动画速度倍率”或“Cooldown 速度倍率”。

子弹时间和局部减速不修改 `RootModule.GameSpeed`。闪避子弹时间向所有受影响实体的 ASC 应用 TimeScale Effect，但不向玩家 ASC 应用，因此玩家保持局部 `1.0`。

完全暂停使用 `GameModule.Base.PauseGame()`：

- `RootModule.GameSpeed` 和 TEngine `elapseSeconds` 变为 `0`。
- 所有 Actor 计算出的 `entityDeltaTime` 为 `0`。
- Unity 动画和 Animancer 自动停止。
- 当前 AbilityExecution、AbilityTask、Effect 和 Cooldown 原地保留；未来引入的 HotbarUseSession 同样不得因暂停取消。
- Gameplay Action Map 进入 Suspend，不把 Disable 产生的 Canceled 转发给技能。
- UI 继续使用 `realElapseSeconds` 或 Unity unscaled time。
- 恢复后当前技能从原进度继续。

EditMode 测试直接向 Actor 或 ASC 手动传入 deltaTime，不依赖 Unity 场景时间。

### 5.5 Input System 暂时使用 Both 模式

工程仍可能有 TEngine 或调试功能使用旧输入 API。首切片接入 Input System 时，建议把 `activeInputHandler` 从旧输入切换为 `Both`，避免尚未审计的框架功能失效。

### 5.6 测试角色使用 CharacterController

首切片建议使用 `CharacterController` 适配器完成平面移动，不启用 Rigidbody 驱动力和 Root Motion。GAS 只依赖 `ICharacterMotor`，后续替换运动方案时不修改技能执行逻辑。

### 5.7 Commit 位于 Casting 结束、Active 开始之前

该规则已经确认。

```text
Casting Complete
  -> 重新校验 Target / Mana / Cooldown
  -> 原子 Commit Cost + Cooldown
  -> Active
  -> Play Animation
```

- Commit 前取消：不扣 Mana，不进入 Cooldown。
- Commit 后取消或未命中：不退款，Cooldown 保留。
- 目标在 Commit 前失效：Commit 失败，不扣资源。
- 目标在 Commit 后、Hit 前失效：本次攻击未命中，不退款。

### 5.8 输入和计时同帧冲突时，输入优先

每帧逻辑顺序固定为：

```text
1. 收集并冻结本帧输入快照
2. 路由 Press / Release / MoveIntent
3. 处理 InterruptRequest
4. 更新 CharacterMotor 可移动约束
5. Tick ActiveGameplayEffect 和 AbilityExecution/AbilityTask
6. 发布低频 UI 变化通知
```

当移动输入和 `Casting` 完成恰好发生在同一帧时，先处理移动打断，因此不会 Commit。

## 6. 模块与目录规划

计划目录只表示代码归属，尚未创建：

```text
Assets/GameScripts/HotFix/GameLogic/
  Module/
    CombatModule/
      ActorModule/
        IActorModule.cs
        ActorModule.cs
        Actor.cs
        ActorId.cs
        Components/
          IActorComponent.cs
          GASLite/
            AbilitySystemComponent.cs
            AbilitySystemComponent.Ability.cs
            AbilitySystemComponent.Effects.cs
            Tags/
            Handles/
            Attributes/
            Abilities/
            Effects/
            Tasks/
          Movement/
            MoveComponent.cs
            CharacterControllerAdapter.cs
          Animation/
            AnimancerPresenter.cs
            AbilityTaskPlayAnimancer.cs
          Targeting/
            TargetComponent.cs
      InputModule/
        InputModule.cs
      HotbarModule/
        IHotbarModule.cs
        IHotbarLayoutProvider.cs
        HotbarModule.cs
      Targeting/
        IAbilityTargetProvider.cs
        TestTargetProvider.cs
      UI/
        BattleCombatUIBridge.cs
      VerticalSlice/
        VerticalSliceBootstrap.cs
        VerticalSliceDefinitionProvider.cs
  Combat/
    Input/
      PlayerInputController.cs
      PlayerInputControllerResult.cs
    Hotbar/
      HotbarSlotId.cs
      HotbarEntry.cs
      HotbarLayout.cs
      CodeHotbarLayoutProvider.cs
```

物理目录允许继续细分，但命名空间固定在三层：

| 功能 | 命名空间 |
|---|---|
| Actor 和 ActorModule | `GameLogic.Combat.Actor` |
| GAS-Lite 全部代码 | `GameLogic.Combat.GAS` |
| Movement | `GameLogic.Combat.Movement` |
| Animation | `GameLogic.Combat.Animation` |
| Targeting | `GameLogic.Combat.Targeting` |
| Input | `GameLogic.Combat.Input` |
| Hotbar | `GameLogic.Combat.Hotbar` |
| UI | `GameLogic.Combat.UI` |

例如 `GASLite/Attributes/AttributeSet.cs` 仍使用 `GameLogic.Combat.GAS`，不增加 `.Attributes` 子命名空间。

测试计划目录：

```text
Assets/Tests/
  EditMode/Combat/
  PlayMode/Combat/
```

## 7. 核心数据模型

### 7.1 强类型标识

| 类型 | 用途 |
|---|---|
| `GameplayTagId` | 稳定的 Tag 整数标识 |
| `AbilitySpecHandle` | 某个 ASC 持有的技能实例 |
| `AbilityExecutionId` | 某一次技能执行 |
| `ActiveGameplayEffectId` | 目标 ASC 上某个持久 GameplayEffect 实例 |
| `HotbarUseSessionId` | 某次槽位按下会话 |
| `ActorId` | Actor 的稳定运行时身份 |

所有 Handle 必须满足：默认值无效、只读值语义、同类型比较、日志可读、释放后查询安全失败。不同 Handle 之间禁止隐式转换。

### 7.2 AbilityDefinition

首切片所需字段：

```text
AbilityId
DebugName
MaxLevel
ExecutionFactory
CostEffectDefinition（可选）
CooldownEffectDefinition（可选）
```

Definition 是全局只读数据，不保存角色等级、Cooldown 状态、当前目标或当前阶段。

### 7.3 AbilitySpec

```text
Handle
DefinitionId
OwnerAsc
Level
RuntimeSource
```

Spec 表示角色持有技能。首切片只授予一个 `TestCastStrike` Spec，不允许把单次 Task 或阶段状态存入 Spec。

### 7.4 AbilityExecution

```text
AbilityExecutionId
AbilitySpecHandle
OwnerAsc
TargetSnapshot
HasCommitted
CooldownEffectId
ActiveTasks
EndReason
```

Execution 是单次释放的唯一逻辑权威。动画、输入会话和 UI 只能持有它的 ID，不得自行判断技能仍然有效。

### 7.5 HotbarUseSession（后续阶段）

S4-B 的按下立即激活不创建 HotbarUseSession。以下会话模型只作为蓄力、抬起释放和取消路由的后续设计方向，需在对应阶段重新逐项确认：

```text
SessionId
SlotId
PressedEntrySnapshot
AbilityExecutionId
InputState
```

- Press 时创建并锁定槽位内容。
- 对自动释放技能，Execution 结束后立即关闭 Session，即使按键仍处于按住状态。
- 后续 Release 对已经关闭的 Session 是安全空操作。
- 失焦、Action Map Disable、角色解绑和场景退出统一执行 `CancelAllSessions`。

## 8. 核心接口草案

以下签名表达职责，不是已经确认的最终 C# API。Actor 负责读取一次 TimeScale 并统一分发，ASC 只接收计算结果。

```csharp
// AbilitySystemComponent 的更新时间入口。
public void Tick(float deltaTime);

// Actor 的更新时间入口。
public void Tick(float elapseSeconds)
{
    float localScale = AbilitySystem.GetAttribute(TimeScaleAttributeId);
    float deltaTime = elapseSeconds * localScale;

    AbilitySystem.Tick(deltaTime);
    CharacterMotor.Tick(deltaTime);
    AnimancerPresenter.SetTimeScale(localScale);
}

public interface IAbilityTargetProvider
{
    bool TryAcquireTarget(ActorId owner, out AbilityTarget target);
    bool IsTargetValid(in AbilityTarget target);
}

public interface ICharacterMotor
{
    Vector2 MoveIntent { get; }
    bool IsMovementBlocked { get; }
    void SetMovementBlocked(object source, bool blocked);
    void Tick(float deltaTime);
}

public interface IAbilityAnimationPresenter
{
    AnimationPlayResult Play(in AbilityAnimationRequest request);
    void Stop(AnimationPlaybackHandle handle, float fadeDuration);
}
```

关键命令和结果：

```csharp
ExecuteAbilityError TryExecuteAbility(
    AbilitySpecHandle specHandle,
    out AbilityExecutionId executionId);

InterruptResult TryInterrupt(
    AbilityExecutionId executionId,
    in InterruptRequest request);

ApplyGameplayEffectResult ApplyGameplayEffect(
    GameplayEffectDefinition definition,
    in GameplayEffectApplicationContext context);

// AbilityExecution 内部通过受保护入口请求 Owner ASC 执行事务。
AbilityCommitError TryCommitAbility();
```

创建、查询和修改类 API 直接返回值或 `void`，调用契约错误抛异常；冷却、资源不足、技能互斥等普通玩法拒绝由 `Try` API 的错误枚举表达，不依赖 `bool + Log`。

## 9. Execution 流程与打断设计

### 9.1 Execution 生命周期

```text
Created -> Running -> Ending -> Ended
```

Validating 和 Committing 是同步操作，不是持久 Phase。Casting、Active 和 Recovery 是 `TestCastStrike` 的业务流程名称，由具体 AbilityExecution 与 AbilityTask 推进，不进入 ASC 的固定阶段枚举。以后只有在 UI、调试或共用行为出现真实需求时，才增加只读 Phase 信息。

任何非 `Ended` 状态都可以被 `Absolute` 终止。结束操作必须幂等，同一 Execution 只发布一次结束通知。

### 9.2 首切片打断矩阵

| 当前业务步骤 | Move/Normal | Ability/Normal | Forced | Absolute |
|---|---|---|---|---|
| Validating | 拒绝 | 拒绝 | 接受 | 接受 |
| Casting | 接受 | 本切片不处理 | 接受 | 接受 |
| Committing | 拒绝 | 拒绝 | Commit 返回后处理 | Commit 返回后立即处理 |
| Active | 拒绝 | 本切片不处理 | 接受 | 接受 |
| Recovery | 接受 | 本切片不处理 | 接受 | 接受 |

`Committing` 是同步、不可重入的短操作，不是可驻留的 AbilityPhase。任何中断都不能插入事务中间；Forced/Absolute 请求在 Commit 返回后处理，从而保证不会留下只应用一半的 Cost/Cooldown。

### 9.3 Movement Lock

- `Casting`、`Active` 阶段添加当前 Execution 所拥有的 Movement Lock。
- `Recovery` 默认不锁移动，但第一次非零 MoveIntent 会结束 Recovery。
- Lock 按来源记录，不使用一个全局布尔值，防止某个技能解除其他系统施加的锁。
- Execution 的所有结束路径都必须移除自己拥有的 Lock。

## 10. 正常流程

```text
Hotbar01 Performed
  -> InputModule 产生 Pressed
  -> PlayerInputController 映射 Slot01
  -> HotbarModule 读取 AbilityId
  -> 当前 Actor ASC 解析唯一 AbilitySpecHandle
  -> TargetProvider 快照当前测试目标
  -> ASC.TryExecuteAbility
  -> 校验 Spec、Target、Tags、Mana、Cooldown、排他组
  -> 创建 AbilityExecution
  -> 进入 Casting，添加 Movement Lock
  -> UI Bridge 发布 Casting Started
  -> 时钟推进 0.5s
  -> Commit 前重新校验 Target、Mana、Cooldown
  -> 应用 Mana Cost Effect
  -> 应用 Cooldown Duration Effect 和 Cooldown Tag
  -> 进入 Active
  -> AbilityTaskPlayAnimancer 播放攻击动画
  -> Animancer Hit Callback(AbilityExecutionId, PlaybackHandle)
  -> Task 校验 AbilityExecutionId、PlaybackHandle、Marker 是否已消费
  -> 构造 Damage Effect Spec(Source, Target, Context)
  -> Target ASC 应用 Instant Damage Effect
  -> Health 100 -> 75
  -> Animancer End Callback
  -> 进入 Recovery
  -> Recovery 完成
  -> End(Completed)
  -> 清理 Task、Movement Lock 和动画句柄
```

## 11. 失败、中断与清理

### 11.1 激活前失败

| 失败原因 | 行为 |
|---|---|
| Slot 为空 | 不调用 ASC，返回 `EmptySlot` |
| Spec 失效 | 返回 `AbilityNotGranted` 或 ASC 的结构化失败 |
| 已有排他技能 | 返回 `ExclusiveAbilityActive` |
| Mana 不足 | 返回 `InsufficientResource` |
| Cooldown 生效 | 返回 `CooldownActive` |
| 目标无效 | 返回 `InvalidTarget` |
| 动画资源未就绪 | 返回 `PresentationNotReady` |

激活前失败不创建 Execution，不产生 Cost、Cooldown、Task 或 Movement Lock。

### 11.2 Casting 期间移动打断

```text
Move 从零变为非零
  -> InputRouter 记录 MoveIntent
  -> InterruptRequest(Move, Normal)
  -> Casting 接受
  -> End(InterruptedByMove)
  -> 取消 Task
  -> 移除 Movement Lock
  -> CharacterMotor 在同一帧消费仍然有效的 MoveIntent
```

不会扣 Mana，不会进入 Cooldown，也不会触发 Hit。

### 11.3 Commit 失败

Commit 必须先构造并验证全部 Cost/Cooldown 操作，再进入不可重入的应用阶段。

- Mana 在读条期间变得不足：`End(CommitFailed)`，不应用 Cost 和 Cooldown。
- 目标在读条期间失效：`End(InvalidTarget)`，不应用 Cost 和 Cooldown。
- Cooldown 在读条期间被其他来源添加：`End(CommitFailed)`。
- 内部异常：记录 Error，执行 `End(InternalError)` 并清理；不得静默继续 Active。

### 11.4 动画和 Hit 异常

- 动画无法播放：技能以 `TaskFailed` 结束，已 Commit 的 Cost 和 Cooldown 不退款。
- 动画被外部停止：Presenter 报告取消，Execution 根据当前状态结束。
- 取消后收到旧 Hit：AbilityExecutionId 或 PlaybackHandle 校验失败，忽略。
- 同一个 Hit Marker 重复回调：Task 只消费一次，不重复伤害。
- 目标在 Hit 前销毁：Effect 返回 `InvalidTarget`，技能继续进入 Recovery，不退款。
- 未收到 End Event：使用播放状态结束回调或最大持续时间作为兜底，不能永久卡在 Active。

### 11.5 Absolute 终止

以下情况统一调用 `End(OwnerDestroyed/SceneExit/GameRestart)`：

- Player Combat Facade `OnDisable/OnDestroy`。
- 场景退出。
- `GameApp.Release` 主动清理 ActorModule 中的 Actor。
- `ModuleSystem.Shutdown` 调用 ActorModule Shutdown。

清理顺序：停止接收输入、取消 Session、终止 Execution、停止动画、移除由本角色创建的 Effect/Tag/Lock、注销 UI Bridge、释放 YooAsset 资源、注销 Actor。

## 12. Animancer Pro 适配边界

### 12.1 资源准备

- 攻击 AnimationClip 通过 YooAsset 异步预加载。
- 能力未完成预加载前不能进入可输入状态。
- 加载和卸载必须成对，角色或战斗上下文销毁时释放资源。
- GAS Definition 只保存资源 Location，不保存运行时 `AnimationClip` 引用。

### 12.2 回调所有权

每次播放创建唯一 `AnimationPlaybackHandle`，回调至少携带：

```text
AbilityExecutionId
AnimationPlaybackHandle
MarkerId
```

Presenter 只报告 `Hit`、`End` 或播放失败。AbilityTask 校验所有权后再转为 GAS 内部 GameplayEvent。Presenter 不获取 ASC，也不应用 GameplayEffect。

### 12.3 取消策略

- Casting 被移动打断时，如果尚未播放攻击动画，无需处理攻击层。
- Active 被 Forced/Absolute 终止时，动作层按配置时间淡出。
- Recovery 被移动打断时立即结束 Execution，不回放旧动画事件。
- Presenter 销毁前先使所有 PlaybackHandle 失效，再释放 AnimationClip。

## 13. 输入与 Hotbar 约定

### 13.1 Input Actions

首切片创建 `Gameplay` Action Map：

| Action | 类型 | 默认绑定 | 消费方式 |
|---|---|---|---|
| `Move` | Value/Vector2 | WASD 2D Composite | 每帧快照 |
| `Jump` | Button | Keyboard `Space` | Pressed 边沿 |
| `Hotbar01..Hotbar16` | Button | 1、2、3、4、5、Q、E、R、T、F、G、Z、X、C、V、B | Pressed、Released、Canceled |

输入回调只写入帧输入缓冲，不直接修改 ASC 或 CharacterMotor。

### 13.2 Cancel 与 Suspend 规则

以下情况必须产生统一 Cancel，而不是等待 Released：

- 应用失焦。
- 非暂停原因导致 Gameplay Action Map 被 Disable。
- InputModule Release。
- 玩家角色解绑。
- 场景退出或游戏重启。

完全暂停使用 Suspend，不使用 Cancel：

- 暂停前已经存在的 AbilityExecution 保留；未来 HotbarUseSession 也必须遵循该规则。
- Disable Action Map 产生的 Canceled 不转发给 Ability。
- 暂停期间的新 Gameplay 输入不生效。
- 恢复时重新读取物理按键；暂停期间已经松开的旧按键补发 Released，暂停期间新按下的技能键不补发 Pressed。

### 13.3 重复输入

- S4-B 对每个 Pressed 分别同步尝试，不合并或去重。
- 是否允许第二次激活由 ASC 当前状态决定。
- Released 和 Canceled 在 S4-B 是无害空操作。
- 本切片不实现输入缓存，因此 Cooldown 或排他阻塞时不会排队释放。

## 14. Attribute、Effect 与 Commit

### 14.1 Attribute

```text
Player: Mana  Base=100 Current=100 Min=0 Max=100
Target: Health Base=100 Current=100 Min=0 Max=100
```

所有 Attribute 变化统一通过 GameplayEffect Modifier，初始化除外。变化后进行边界 Clamp，再发布一次结构化变化通知。

### 14.2 Effect

| Effect | Policy | Modifier | Granted Tag |
|---|---|---|---|
| `GE_Cost_TestCastStrike` | Instant | Mana Add `-20` | 无 |
| `GE_Cooldown_TestCastStrike` | Duration `2s` | 无 | `Cooldown.Ability.TestCastStrike` |
| `GE_Damage_TestCastStrike` | Instant | Health Add `-25` | 无 |
| `GE_BulletTime_Test` | Infinite | TimeScale Multiply `0.2` | 无 |
| `GE_AreaSlow_Test` | Infinite | TimeScale Multiply `0.5` | 无 |

Damage Effect Spec 携带 Source、Target、AbilitySpecHandle 和 AbilityExecutionId。Hit Marker 由当前 AbilityTask 自己校验和消费；本阶段不向 Effect Spec 增加空泛 Context 或任意 Payload。

TimeScale Effect 由外部能力或 CombatSystem 持有 ActiveGameplayEffectId，并在子弹时间结束、离开范围或来源销毁时主动移除。

### 14.3 Commit 原子性

在单线程客户端内，原子性定义为：

1. 完整验证所有 Commit 条件。
2. 验证期间不触发外部回调。
3. 同步应用 Cost 和 Cooldown。
4. 应用全部完成后统一发布 Attribute/Effect/UI 通知。
5. 任何观察者不能看到“已扣 Mana 但尚未进入 Cooldown”的中间状态。

## 15. TEngine 集成

### 15.1 启动与更新

- `ActorModule` 计划继承 TEngine `Module`，并实现 `IActorModule` 和 `IUpdateModule`。
- `GameModule.Actor` 作为热更层统一访问入口。
- `GameApp.StartGameLogic` 在战斗 UI 打开前创建并初始化 ActorModule。
- `ModuleSystem.Update` 直接向 ActorModule 传入 `elapseSeconds` 和 `realElapseSeconds`。
- ActorModule 负责 Actor 的创建、注册、查询、遍历和销毁，并调用 `actor.Tick(elapseSeconds)`。
- 每个 Actor 持有自己的 ASC、CharacterMotor、AnimancerPresenter 和其他 ActorComponent。
- Actor 每帧先从自己的 ASC 读取一次 TimeScale，再把相同的 `deltaTime` 传给 ASC 和 CharacterMotor，并把局部倍率传给 AnimancerPresenter。
- GAS Core 和 ASC 不注册为 TEngine Module，也不自行遍历其他 ASC。
- ASC 使用传入的 `deltaTime` 推进 ActiveGameplayEffect、AbilityExecution 和 AbilityTask；Cooldown Effect 因此自然跟随拥有者的实体时间。
- 应用在目标 ASC 上的 Duration/Periodic Effect 使用目标实体传入该 ASC 的 `deltaTime`。
- 完全暂停时仍可调用 `ASC.Tick(0)`，保留固定更新结构且不推进任何战斗时间。
- Actor 销毁时先终止 ASC 的 Execution、Task 和 Effect，再释放其他组件并从 ActorModule 注销。
- `GameApp.Release` 清理 ActorModule 中的 Actor；框架最终退出时由 `ModuleSystem.Shutdown` 关闭 ActorModule。

### 15.2 UI 通知

GAS 内部不使用 TEngine `GameEvent`。由 `BattleCombatUIBridge` 把以下低频事件转发给 UI：

- Attribute Changed
- Ability 流程状态变化（由具体 Ability Bridge 提供）
- Ability Ended / Failed
- Cooldown Added / Removed
- Hotbar Entry Changed

读条和 Cooldown 的逐帧进度不走全局事件总线。UI 在收到开始/结束通知后，通过只读 `ICombatReadModel` 查询当前归一化进度。

### 15.3 资源

- AnimationClip 使用 `GameModule.Resource.LoadAssetAsync<AnimationClip>`。
- 对应 Location 在战斗上下文销毁时调用 `UnloadAsset`。
- 不使用 `Resources.Load`、Coroutine 或直接 `Instantiate`。

## 16. 测试设计

### 16.1 EditMode 核心测试

| 用例 | 期望 |
|---|---|
| 有效激活并推进 `0.5s` | 成功 Commit 并进入 Active |
| Casting 在 `0.49s` 被移动打断 | 无 Cost、无 Cooldown、无 Damage |
| Move 与 Casting 完成同帧 | Move 优先，无 Commit |
| 激活时 Mana 不足 | 不创建 Execution |
| 激活时 Cooldown 存在 | 不创建 Execution |
| Casting 中 Mana 变为不足 | Commit 失败，无部分应用 |
| Casting 中目标失效 | Commit 失败，无 Cost、无 Cooldown |
| Commit 成功 | Mana 只扣一次，Cooldown Tag 存在 `2s` |
| Hit 一次 | Target Health 从 `100` 变为 `75` |
| Hit Marker 重复 | 仍然只造成 `25` 伤害 |
| 取消后旧 Hit 回调 | 不造成伤害 |
| Cooldown 到期 | Tag 和 ActiveEffect 同时移除 |
| Execution 重复 End | 只清理和通知一次 |
| Owner Absolute 终止 | Task、Lock、Session 全部清空 |
| ASC 应用 `0.2` 和 `0.5` 的 TimeScale Effect | TimeScale CurrentValue 为 `0.1` |
| 移除 `0.5` EffectHandle | TimeScale CurrentValue 恢复为 `0.2` |
| Actor 本帧读取 TimeScale `0.5` | 移动、Casting、Cooldown、Effect 和动画均以半速推进 |
| ASC Tick 中移除 TimeScale Effect | 新倍率从下一帧同时影响所有子组件 |
| ASC 分四次传入 `0.25s` | Ability 和 Cooldown 只推进累计的 `1.0s` |
| 完全暂停 | EntityDeltaTime 为零，所有战斗进度保持不变 |
| 解除完全暂停 | Ability 从暂停前进度继续 |

### 16.2 PlayMode 集成测试

| 用例 | 期望 |
|---|---|
| 键盘 `1` 完整释放 | UI、动画、Mana、Health、Cooldown 一致 |
| 读条时按 WASD | 技能取消且角色开始移动 |
| 动画播放后触发 Hit | 只在有效 Execution 上应用 Effect |
| Active 时销毁玩家 | 无旧回调、无异常、无残留输入监听 |
| 切换场景 | 所有 Actor、资源句柄和 Session 被释放 |
| UI 关闭后战斗继续 | GAS 不依赖 UI 存活 |
| 子弹时间只应用于目标 | 目标整体减速，玩家移动、动画和技能保持正常 |
| 暂停后恢复 | UI 始终响应，Gameplay 输入暂停，当前技能不被取消 |

### 16.3 调试可观测性

首切片至少提供结构化日志，包含：

```text
ActorId / AbilitySpecHandle / AbilityExecutionId / Phase
CommitError / InterruptReason / EndReason
EffectHandle / Source / Target / Attribute Delta
AnimationPlaybackHandle / MarkerId
```

发布版本不应在每帧打印进度日志。

## 17. 验收标准

- 从真实键盘输入到目标 Health 变化的链路完整可运行。
- UI、GAS、动画和 Attribute 显示的数据一致。
- 移动可以在 Casting 期间取消技能并在同一帧恢复移动。
- Commit 前取消不消耗 Mana、不进入 Cooldown。
- Commit 后未命中不退款。
- Cooldown 到期后技能可再次释放。
- 同一玩家不会出现两个排他 Execution。
- Damage 只能通过 GameplayEffect 修改 Health。
- 动画事件不会直接操作 ASC 或 Attribute。
- 旧动画回调和重复 Hit 不会造成额外伤害。
- UI 关闭不影响战斗运行。
- Actor 每帧只读取一次 ASC TimeScale，并向所有子组件分发同一份时间快照。
- 同一实体的移动、动画、技能阶段、Effect 和 Cooldown 使用同一个局部倍率。
- 多个 TimeScale GameplayEffect 按 Multiply 聚合，移除一个 EffectHandle 不会影响其他来源。
- 子弹时间可以减慢目标实体而保持玩家实体正常速度。
- 完全暂停期间 UI 正常运行，Gameplay 输入禁用，当前技能在恢复后继续。
- 场景退出和角色销毁后无输入、Task、Effect、Tag、动画或资源残留。
- 核心逻辑在不加载 Unity 场景和 Animancer 的情况下通过 EditMode 测试。

## 18. 实现批次

本文档已经确认，并按以下批次逐项讨论、设计和实现：

| 批次 | 内容 | 完成标志 |
|---|---|---|
| S0 | 接入 Input System、Animancer Pro，确认程序集引用和测试程序集 | 工程可编译，插件 API 可访问 |
| S1 | Pause、Result、Handle、Tag、Attribute 和 TimeScale 基础 | 纯 C# 基础测试通过 |
| S2 | ASC、Definition、Spec、Execution、Task | 手动传入 deltaTime 可跑完空技能 |
| S3 | Instant/Duration Effect、Cost、Cooldown、Commit | 资源与 CD 测试通过 |
| S4 | Input、HotbarUseSession、Move Interrupt、CharacterController Adapter | 无动画也可完成激活/取消 |
| S5 | Animancer Presenter、Hit/End Event、Damage Effect、资源生命周期 | 目标可被动画事件扣血 |
| S6 | Battle UI Bridge、读条/CD 展示、PlayMode 测试和清理验证 | 满足全部验收标准 |

S1 的第一个实现子任务见：[S1-A Attribute 与 Modifier 设计](S1AAttributeModifierDesign.md)。该子任务代码已经实现，等待 Unity EditMode Test Runner 最终验证。

S1 的第二个实现子任务见：[S1-B GameplayTag Core 详细设计](S1BGameplayTagDesign.md)。该子任务代码已经实现，等待 Unity EditMode Test Runner 最终验证。

S1 的第三个实现子任务见：[S1-C GAS 运行时身份与最小 ASC 容器详细设计](S1CAbilitySystemComponentDesign.md)。该子任务代码已经实现，等待 Unity EditMode Test Runner 最终验证。

S2 的第一个实现子任务见：[S2-A AbilityDefinition 与 AbilitySpec 详细设计](S2AAbilityDefinitionSpecDesign.md)。该子任务代码已经实现，外部双程序集测试累计 133/133 通过，等待 Unity EditMode Test Runner 最终验证。

S2 的第二个实现子任务见：[S2-B AbilityExecution 生命周期核心详细设计](S2BAbilityExecutionDesign.md)。该子任务代码已经实现，外部双程序集测试累计 160/160 通过，等待 Unity EditMode Test Runner 最终验证。

S2 的第三个实现子任务见：[S2-C AbilityExecution 执行层详细设计](S2CAbilityExecutionExecutionDesign.md)。该子任务代码已经实现，外部双程序集测试累计 185/185 通过，等待 Unity EditMode Test Runner 最终验证。AbilityTask 顺延为 S2-D。

S2 的第四个实现子任务见：[S2-D AbilityTask 生命周期核心详细设计](S2DAbilityTaskDesign.md)。该子任务代码已经实现，外部双程序集测试累计 220/220 通过，等待 Unity EditMode Test Runner 最终验证。本阶段只建立 Task 生命周期核心，不实现正式业务 Task。

S2 的第五个实现子任务见：[S2-E GameplayEffect Core 详细设计](S2EGameplayEffectCoreDesign.md)。该子任务代码已经实现，外部双程序集测试累计 264/264 通过，等待 Unity EditMode Test Runner 最终验证。

S2 的第六个实现子任务见：[S2-F Ability Commit Core 详细设计](S2FAbilityCommitCoreDesign.md)。该子任务已完成激活预检、资源模型、Cooldown Tag、原子事务和强类型错误枚举实现，独立双程序集测试累计 288/288 通过，等待 Unity EditMode Test Runner 最终验证。

S2 的第七个实现子任务见：[S2-G Ability Target Effect 与 Fixed Damage Core 详细设计](S2GAbilityTargetEffectAndFixedDamageDesign.md)。该子任务已完成目标 ID 快照、受限跨 ASC Effect 应用、固定伤害、无敌阻挡、Hit 幂等和通知来源实现，独立双程序集测试累计 317/317 通过，等待 Unity EditMode Test Runner 最终验证。

S3 的第一个运行时接入子任务见：[S3-A Actor Runtime Core 与统一 Entity Tick 详细设计](S3AActorRuntimeCoreAndEntityTickDesign.md)。该子任务已经实现 ActorModule、Actor/ASC 生命周期、ASC Resolver、内置 TimeScale 和统一 Entity Tick，独立回归累计 372/372 通过，等待 Unity 原生 EditMode Test Runner 最终验证。

S3 的第二个运行时接入子任务见：[S3-B Actor View 与 Movement Runtime Core 详细设计](S3BActorViewAndMovementRuntimeDesign.md)。该子任务已经实现可替换 Actor View、MovementComponent、Movement Lock 和 CharacterController Adapter；独立 EditMode 回归累计 427/427 通过，相关严格构建均为 0 warning、0 error，等待 Unity 原生 EditMode / PlayMode Test Runner 最终验证。

S4 的第一个输入接入子任务见：[S4-A Input Action 与 Input Runtime Core 详细设计](S4AInputActionAndRuntimeCoreDesign.md)。该子任务已经实现键盘 Gameplay Action Map、InputModule、暂停协调、GameplayInputRouter 和相机相对移动转换；新增测试已完成编译，等待 Unity 原生 EditMode Test Runner 验收。

S4 的第二个输入接入子任务见：[S4-B Hotbar Runtime 与 Ability Input Bridge 详细设计](S4BHotbarRuntimeAndAbilityInputBridgeDesign.md)。该子任务已经实现 HotbarModule、最小 Ability Entry、PlayerInputController 和 `Pressed -> 当前 Actor ASC.TryExecuteAbility` 链路，新增独立行为验证 43/43 通过；HotbarUseSession、Released/Canceled 业务路由、物品和存档后续再设计，等待 Unity 原生 EditMode Test Runner 完整验收。

每个批次实现前仍需检查上一批次的接口是否满足下一批次，不以一次提交完成整个切片。

## 19. 已确认项

1. `TestCastStrike` 使用 `0.5s` 读条、`20 Mana`、`2s Cooldown` 和 `25 Damage` 作为首切片测试数据。
2. 首切片使用 `CharacterController` 且不启用 Root Motion，后续可以替换 `ICharacterMotor` 实现。
3. 首切片使用“当前测试目标”，正式目标系统只预留 `IAbilityTargetProvider` 接口。
4. Commit 位于 Casting 结束、Active 开始之前；Commit 前取消不结算，Commit 后的正常战斗失败不退款。
5. Input System 初期使用 `Both` 模式兼容现有旧输入。
6. 首切片暂不拆分新的热更程序集。
7. 首切片由代码 Provider 提供 Definition，Luban 或其他配置方案后续再讨论。
8. TimeScale 是 ASC Attribute，BaseValue 为 `1.0`，多个 GameplayEffect Multiply Modifier 相乘。
9. ActorModule 是 TEngine Module，负责驱动 Actor；GAS Core 和 ASC 只是由 Actor 持有的纯 C# 功能组件。
10. Actor 每帧读取一次 ASC TimeScale，计算实体 deltaTime 并分发给 ASC、CharacterMotor 和 AnimancerPresenter。
11. 子弹时间只向受影响实体的 ASC 应用 TimeScale Effect，不修改 `RootModule.GameSpeed`，因此可以排除玩家。
12. 背包和普通设置不暂停战斗；完全暂停冻结所有实体战斗时间、挂起 Gameplay 输入并保留当前技能，UI 不受影响。
13. GAS Core 不读取 Unity 时间；ASC 只通过 `Tick(float deltaTime)` 推进 Ability、Cooldown 和 ActiveGameplayEffect。
14. 时间倍率 Effect 第一版使用 Infinite，并由来源通过 ActiveGameplayEffectId 主动移除。
15. 当前不实现固定 AbilityPhase Pipeline；具体技能流程由 AbilityExecution 和 AbilityTask 直接组织，Phase 信息等真实消费者出现后再设计。

在收到明确的实现指令前，不开始运行时代码实现。
