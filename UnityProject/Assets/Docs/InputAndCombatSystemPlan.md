# 输入与战斗系统开发总计划

> 文档状态：需求讨论基线
>
> 当前阶段：S1-A 至 S2-G、S3-A、[S3-B Actor View 与 Movement Runtime Core](S3BActorViewAndMovementRuntimeDesign.md)、[S4-A Input Action 与 Input Runtime Core](S4AInputActionAndRuntimeCoreDesign.md)、[S4-B Hotbar Runtime 与 Ability Input Bridge](S4BHotbarRuntimeAndAbilityInputBridgeDesign.md) 及 [S4-C CameraModule 与第三人称镜头](S4CCameraModuleAndThirdPersonCameraDesign.md) 已实现；等待 Unity 原生 Test Runner 完整验收。
>
> 参考项目：[EX-GAS-1.5](https://github.com/No78Vino/gameplay-ability-system-for-unity/tree/EX-GAS-1.5)

## 1. 文档目的

本文档用于记录从玩家输入到技能或物品最终生效的完整开发范围，并作为后续任务选择、详细设计、实现和验收的统一入口。

本文档当前只回答以下问题：

1. 整体系统需要解决什么问题。
2. 各模块的职责和依赖关系是什么。
3. 主要任务如何拆分以及应按什么顺序推进。
4. 整体功能完成后应满足哪些验收条件。

选中具体任务后，需要先补充该任务的详细需求、数据结构、生命周期、异常路径和测试方案，再进入代码实现。

## 2. 已确认需求

### 2.1 项目约束

- 游戏为纯客户端单机游戏，不实现服务器权威、网络预测、复制或回滚。
- 项目基于 TEngine，业务代码位于 `GameScripts/HotFix/GameLogic` 热更层。
- 使用 YooAsset 管理运行时资源。
- 使用 HybridCLR 管理热更新程序集。
- 使用 Luban 管理 GameplayTag、技能、GameplayEffect 等静态配置。
- 使用 Unity Input System 作为物理输入和重绑定基础。
- 使用 Animancer Pro 作为角色动画播放、混合、分层和动画事件基础。
- 战斗系统采用自研 GAS-Lite，不直接引入现有 GAS 插件。
- EX-GAS-1.5 仅作为概念、功能范围和实现经验参考，不复制其运行时结构。

### 2.2 输入需求

- 提供四方向移动输入，逻辑上组合为一个 `Move Vector2` 动作。
- 提供跳跃输入。
- 提供固定 16 个快捷槽位输入，命名使用 `Hotbar01` 至 `Hotbar16`，不使用 `Skill01`。
- 支持键盘按键重新绑定。
- 输入绑定与槽位内容必须独立保存。
- 打开背包或普通设置界面时，战斗输入继续生效。
- 进入按键重绑定监听状态时，临时阻止 Gameplay Action Map，避免捕获按键同时触发战斗行为。
- 需要处理失焦、切换场景、角色销毁和输入上下文关闭时的输入取消。

### 2.3 快捷槽位需求

- 每个槽位可以为空，也可以放入技能或具体物品实例。
- 技能槽保存技能或 AbilitySpec 的稳定标识。
- 物品槽保存具体 `ItemInstanceId`，不能只保存物品配置 ID。
- 按下槽位时解析并锁定本次使用对象。
- 抬起时必须继续操作按下时创建的会话，不能重新解析槽位内容。
- 按住期间如果槽位内容被替换，当前会话仍然对应原技能或原物品实例。
- 物品实例失效、被删除或数量不足时，必须安全拒绝或取消本次使用。

### 2.4 技能激活需求

需要支持以下输入和释放模式：

- 按下立即释放。
- 按下准备，抬起释放。
- 按下开始蓄力，抬起后按当前蓄力值释放。
- 达到最大蓄力时间后自动释放。
- 按下开始读条，读条结束后自动释放。
- 后续可以组合为蓄力结束后进入读条，再执行技能。
- 后续可以扩展按住持续引导、切换开关、连段窗口等模式。

同一角色同一时间只允许一个排他技能处于激活状态。被动能力和非排他系统行为不计入此限制。

### 2.5 状态和打断需求

- 移动、跳跃和技能执行不能放入同一台平面角色状态机。
- 角色移动使用独立 Locomotion FSM。
- 技能状态由 GAS AbilityExecution 管理，不为每个技能创建角色 FSM State。
- 当前不实现固定的全局 AbilityPhase Pipeline，也不要求所有技能经过同一阶段图。
- Charging、Windup/Casting、Active、Recovery 暂时是具体 AbilityExecution 与 AbilityTask 组织的业务步骤，不作为 ASC 强制状态。
- 移动开始可以打断允许移动取消的读条流程。
- 新技能可以根据当前 AbilityExecution 暴露的打断规则打断当前技能。
- 需要区分普通取消、强制打断和绝对终止。
- 死亡、角色销毁和场景退出属于绝对终止，不能被技能免疫。
- 前摇不可打断、执行中只允许强控、后摇可被移动或技能取消等规则先由具体 Ability 流程表达；出现 UI、调试或共用规则需求后，再考虑增加只读 Phase 信息。

### 2.6 动画需求

- AnimancerPresenter 负责角色所有动画表现。
- 基础层播放 Locomotion Mixer。
- Ability 动画在动作层播放。
- 允许移动的技能可使用上半身 AvatarMask。
- 锁定移动的技能使用全身覆盖层。
- AbilityExecution 是技能逻辑权威，AnimancerState 是本次播放的表现句柄。
- 动画事件不能直接扣血、修改 Attribute 或操作 ASC。
- 动画事件必须先返回当前 AbilityTask，校验 AbilityExecutionId 后生成 GameplayEvent。
- Ability 取消时必须同步结束、淡出或打断对应动画。
- 第一版不实现 EX-GAS TimelineAbility 编辑器。
- 第一版采用 Luban 阶段配置、AbilityTask 和 Animancer Event 组合技能时间线。

### 2.7 GAS-Lite 范围

第一阶段计划支持：

- GameplayTag 和层级查询。
- AbilitySystemComponent。
- AbilityDefinition、AbilitySpec、AbilityExecution。
- AbilityTask 生命周期。
- Attribute 和 AttributeSet。
- GameplayEffect 的 Instant、Duration、Infinite、Periodic。
- Modifier 的 Add、Multiply、Override。
- GameplayEffect Granted Tags、Application Requirements 和 Ongoing Requirements。
- 简化的 Effect Stacking。
- SetByCaller 数值。
- Ability Cost、Cooldown 和 Commit。
- GameplayCue 的 Execute、Add、Remove。
- Ability 和 GameplayEffect 的 Source、Target、Context。

第一阶段明确不实现：

- 网络预测、复制和回滚。
- RPC 或服务器校验。
- 完整复刻 Unreal GAS 的所有 Instancing Policy。
- 完整的属性捕获聚合器和复杂计算表达式。
- EX-GAS TimelineAbility 编辑器。
- 依赖 Odin 的配置工作流。

## 3. 总体架构

```text
Unity Input System
        |
        v
InputModule -----------------------> InputBindingStore
        |
        v
PlayerInputController
        | Move / Jump
        +--------------------------> CharacterMotor + Locomotion FSM
        |
        | Hotbar01..Hotbar16
        v
HotbarModule ----------------------> current HotbarLayout
        |
        +---- Skill / Pressed -----> current Actor.AbilitySystemComponent
        |                                  |
        +---- ItemInstance --------> ItemUseAbility
                                           |
                                           v
                             AbilitySpec -> AbilityExecution
                                           |
                   +-----------------------+-----------------------+
                   |                       |                       |
                   v                       v                       v
             AbilityTask            GameplayEffect         GameplayCue
                   |                       |                       |
                   v                       v                       v
          AnimancerPresenter       Attribute / Tags       VFX / SFX / UI
```

蓄力、抬起释放和物品输入在后续阶段于 PlayerInputController 与执行目标之间增加 HotbarUseSession；S4-B 的按下立即激活链路不创建 Session。

Actor 和 GAS 的帧更新链独立于输入调用链：

```text
RootModule
  -> ModuleSystem.Update(elapseSeconds, realElapseSeconds)
  -> ActorModule.Update
  -> Actor.Tick(elapseSeconds)
  -> 读取 Actor.ASC.TimeScale
  -> 计算 entityDeltaTime
  -> ASC.Tick(entityDeltaTime)
  -> CharacterMotor.Tick(entityDeltaTime)
  -> AnimancerPresenter.SetTimeScale(localScale)
```

## 4. 核心架构决策

### 4.1 Definition、Spec 和 Execution 分离

```text
AbilityDefinition   全局静态配置，由 Luban 生成
AbilitySpec         某个 ASC 持有的技能、等级和运行时 Handle
AbilityExecution   某一次具体释放的目标、阶段、Task 和 Commit 状态
```

不允许 AbilitySpec 同时承担长期持有状态和单次执行状态。

### 4.2 ASC 使用纯 C# 对象

- ASC 不继承 MonoBehaviour。
- GAS Core 是纯 C# 功能库，不注册为 TEngine Module。
- `ActorModule` 通过 TEngine `IUpdateModule` 接收 scaled/unscaled delta，并驱动所有 Actor。
- 每个 Actor 持有自己的 ASC、CharacterMotor 和 AnimancerPresenter 等功能组件。
- Actor 每帧从自己的 ASC 读取一次 `TimeScale` Attribute，计算实体 deltaTime 后统一分发给 ASC、CharacterMotor 和 AnimancerPresenter。
- ASC 由 Actor 创建、持有和释放，但不反向依赖具体 Actor 或 ActorModule 类型。
- 不创建隐藏 GasHost GameObject。

### 4.3 GameplayTag 使用稳定 ID

- Luban 为 Tag 生成稳定整数 ID。
- 运行时不使用 `string.GetHashCode()` 作为唯一身份。
- Tag Container 按来源 Handle 进行引用计数。
- 字符串路径仅用于编辑、日志和调试显示。

### 4.4 GAS 内部不依赖 TEngine GameEvent

- GAS 内部命令、生命周期和结果使用直接类型调用或 GAS 自有 GameplayEvent。
- TEngine `GameEvent` 只负责跨到 UI 的低频通知。
- 高频 Tick、动画进度和内部阶段切换不经过全局事件总线。

### 4.5 Animancer 不决定战斗结果

- AbilityExecution 决定技能是否仍然有效。
- Animancer Event 只向当前 Execution 报告时间点。
- GameplayEffect 才能修改 Attribute。
- GameplayCue 只负责表现，不能修改战斗数值。

### 4.6 输入绑定和内容绑定正交

```text
Keyboard.K -> Hotbar05       输入绑定
Hotbar05   -> AbilitySpec    槽位内容绑定
```

两类绑定使用不同数据结构、存储位置和修改界面。

### 4.7 目录和命名空间

- 战斗功能的物理根目录使用 `GameLogic/Module/CombatModule`。
- Actor 管理和 ActorComponent 位于 `Module/CombatModule/ActorModule`。
- GAS-Lite 作为 ActorComponent 功能组，位于 `ActorModule/Components/GASLite`。
- Movement、Animation、Targeting 等其他 ActorComponent 与 GASLite 并列存放。
- 文件夹可以继续按 Attributes、Effects、Abilities 等细分，但 C# 命名空间最多三层。
- 统一使用 `GameLogic.Combat.GAS`、`GameLogic.Combat.Actor`、`GameLogic.Combat.Movement`、`GameLogic.Combat.Animation` 等命名空间，不继续增加子命名空间。

## 5. 核心运行流程

### 5.1 技能按下与抬起

```text
Hotbar05 Pressed
  -> 读取 Hotbar05 当前内容
  -> 创建 HotbarUseSession
  -> 解析 AbilitySpecHandle
  -> ASC.TryExecuteAbility
  -> 创建 AbilityExecution
  -> 根据 ExecutionPolicy 进入 Press/Charge/Release/Cast 流程

Hotbar05 Released
  -> 找到按下时创建的 HotbarUseSession
  -> 把 Released 发送给对应 AbilityExecution
  -> 不重新读取 Hotbar05 当前内容
```

### 5.2 移动打断读条

```text
Move 从零变为非零
  -> 记录持续 MoveIntent
  -> 向 ASC 提交 InterruptRequest(Move)
  -> 当前阶段允许：取消 Ability，移除锁定标签，角色开始移动
  -> 当前阶段拒绝：继续保留 MoveIntent，阶段结束后开始移动
```

### 5.3 新技能打断当前技能

```text
TryExecuteAbility(B)
  -> ASC 发现排他 Ability A 正在激活
  -> A.EvaluateInterrupt(NewAbility)
  -> Accepted：结束 A，再开始 B
  -> Buffered：缓存 B，等待取消窗口
  -> Rejected：拒绝 B 并返回失败原因
```

### 5.4 具体物品使用

```text
Hotbar Slot -> ItemInstanceId
  -> InventorySystem 解析具体实例
  -> 激活 ItemUseAbility，SourceObject = ItemInstanceHandle
  -> Commit 前再次校验实例和数量
  -> Commit 成功后扣除具体实例数量
  -> 实例无效时取消并返回失败原因
```

## 6. 主要任务目录

状态说明：`待细化` 表示只确定任务边界，尚未完成详细设计。

### M0. 工程基础与边界

| ID | 任务 | 主要产出 | 依赖 | 状态 |
|---|---|---|---|---|
| M0-01 | 接入 Unity Input System | Package、Input Action Asset、输入模式和程序集引用 | 无 | S4-A 已实现，待 Unity 验收 |
| M0-02 | 接入 Animancer Pro | Runtime/Editor 引用、角色 Animancer 基础组件 | 无 | 待细化 |
| M0-03 | 确认热更程序集边界 | GAS、Input、Animancer Adapter、Luban 代码的程序集依赖图 | M0-01、M0-02 | 待细化 |
| M0-04 | [定义统一更新时间源](S3AActorRuntimeCoreAndEntityTickDesign.md) | ActorModule elapseSeconds、ASC TimeScale、Actor Tick 分发和暂停策略 | 无 | S3-A 已实现，独立回归 372/372，待 Unity 原生验证 |
| M0-05 | 定义核心编码与生命周期规范 | Handle、Dispose、对象池、错误结果、日志约定 | 无 | 待细化 |

### M1. GAS-Lite 核心

| ID | 任务 | 主要产出 | 依赖 | 状态 |
|---|---|---|---|---|
| M1-01 | [GameplayTag](S1BGameplayTagDesign.md) | 稳定 TagId、层级查询、TagSet、引用计数容器 | M0-05 | 代码已实现，待 Unity 验证 |
| M1-02 | [GAS 运行时身份](S1CAbilitySystemComponentDesign.md) | ASC Id、AbilitySpec、AbilityExecution、ActiveGameplayEffectId | M0-05 | 代码已实现，Effect Handle 已在 S2-E 完成重命名，待 Unity 验证 |
| M1-03 | [AbilitySystemComponent](S1CAbilitySystemComponentDesign.md) | Actor 持有的能力、标签、属性和效果组件 | M1-01、M1-02 | 最小容器已实现，待 Unity 验证 |
| M1-04 | [Ability Definition/Spec](S2AAbilityDefinitionSpecDesign.md) | 静态定义、角色持有实例、授予、查询、等级和移除 | M1-02、M1-03 | 已实现，待 Unity EditMode 最终验证 |
| M1-05 | [AbilityExecution Core](S2BAbilityExecutionDesign.md)、[Execution](S2CAbilityExecutionExecutionDesign.md) | 单次释放实例、身份、生命周期、Factory 和执行驱动 | M1-04 | S2-B、S2-C 已实现，外部测试 185/185，待 Unity 验证 |
| M1-06 | [AbilityTask](S2DAbilityTaskDesign.md) | Start、Tick、Cancel、Complete、Execution 归属 | M1-05、M0-04 | S2-D 已实现，外部测试 220/220，待 Unity 验证 |
| M1-07 | GameplayEvent | 输入、动画、命中、移动和中断的类型化载荷 | M1-02、M1-05 | 待细化 |
| M1-08 | 排他激活组 | 单一活动技能、替换、阻塞和缓存策略 | M1-05 | 待细化 |

### M2. Attribute 与 GameplayEffect

| ID | 任务 | 主要产出 | 依赖 | 状态 |
|---|---|---|---|---|
| M2-01 | [Attribute/AttributeSet](S1AAttributeModifierDesign.md) | Base/Current Value、边界和变化记录 | M0-05 | 代码已实现，待 Unity 验证 |
| M2-02 | [GameplayEffect Definition/Spec](S2EGameplayEffectCoreDesign.md) | Source、Target、Level、Factory 和不可变 Spec | M1-01、M1-02、M2-01 | S2-E 已实现，外部测试 264/264，待 Unity 验证 |
| M2-03 | [ActiveGameplayEffect](S2EGameplayEffectCoreDesign.md) | Instant、Duration、Infinite 生命周期 | M2-02、M0-04 | S2-E 已实现，待 Unity 验证；Periodic 后续细化 |
| M2-04 | [Modifier](S2EGameplayEffectCoreDesign.md) | Add、Multiply、Override、原子应用和计算顺序 | M2-02 | S2-E 已实现，待 Unity 验证 |
| M2-05 | [GE Tag Requirements](S2EGameplayEffectCoreDesign.md) | Granted 和 Application Requirements | M1-01、M2-03 | S2-E 已实现，待 Unity 验证；Ongoing/RemoveWithTags 后续细化 |
| M2-06 | Stacking | 层数、持续时间刷新、周期重置和溢出规则 | M2-03 | 待细化 |
| M2-07 | [Cost/Cooldown/Commit](S2FAbilityCommitCoreDesign.md) | 激活预检、原子结算、失败回滚和 Cooldown Effect | M1-05、M2-03 | S2-F 已实现，独立测试 288/288，待 Unity 验证 |
| M2-08 | [Ability Target Effect / Fixed Damage](S2GAbilityTargetEffectAndFixedDamageDesign.md) | 目标 ID 快照、受限 Effect 应用、固定伤害和来源通知 | M2-04、M1-05 | S2-G 已实现，独立测试 317/317，待 Unity 验证；Heal/Execution 后续细化 |

### M3. 输入、重绑定与快捷槽位

| ID | 任务 | 主要产出 | 依赖 | 状态 |
|---|---|---|---|---|
| M3-01 | [Input Action 设计](S4AInputActionAndRuntimeCoreDesign.md) | Gameplay Action Map、自动生成 Wrapper 和 16 个默认键盘槽位 | M0-01 | S4-A 已实现，待 Unity 验收 |
| M3-02 | [InputModule](S4AInputActionAndRuntimeCoreDesign.md) | Move、Jump、16 槽位事件、暂停协调、Sink 和 PlayerInputComponent | M3-01 | InputModule 已瘦身，PlayerInputComponent 已接入相机相对移动，待 Unity 验收 |
| M3-03 | 输入上下文 | UI、Rebinding 的并行和阻塞规则 | M3-02 | Gameplay Suspend 已进入 S4-A，其余待细化 |
| M3-04 | 重绑定服务 | Interactive Rebind、冲突处理、恢复默认 | M3-02 | 待细化 |
| M3-05 | 输入绑定持久化 | Binding Override JSON、版本和迁移策略 | M3-04 | 待细化 |
| M3-06 | [Hotbar 数据模型](S4BHotbarRuntimeAndAbilityInputBridgeDesign.md) | 首版 16 槽位、Empty、AbilityId、Provider 与 HotbarModule；Item 后续扩展 | M1-02 | HotbarModule 已移除 Result 与生命周期状态，待 Unity 验收 |
| M3-07 | HotbarUseSession | 按下锁定对象、抬起路由、统一取消 | M3-02、M3-06 | 待细化 |
| M3-08 | [Hotbar 与 ASC 连接](S4BHotbarRuntimeAndAbilityInputBridgeDesign.md) | Pressed 输入经当前 Actor 将 AbilityId 解析为唯一 AbilitySpecHandle 并激活；Release/Cancel 后续接 Session | M1-05、M3-02、M3-06 | S4-B 已实现，独立验证通过，待 Unity 验收 |
| M3-09 | [第三人称镜头](S4CCameraModuleAndThirdPersonCameraDesign.md) | Cinemachine FreeLook、左右键拖动、Actor 朝向同步、缩放和鼠标清理 | M3-02、S3-B | S4-C 已实现，待 Unity 验收 |

### M4. 角色移动、技能阶段与打断

| ID | 任务 | 主要产出 | 依赖 | 状态 |
|---|---|---|---|---|
| M4-01 | [Actor View 与 CharacterMotor 边界](S3BActorViewAndMovementRuntimeDesign.md) | View 绑定、位移、重力、落地、跳跃、Movement Lock 和 CharacterController Adapter | M0-04 | S3-B 已实现，等待 Unity 原生测试 |
| M4-02 | Locomotion FSM | Grounded、JumpRise、Falling | M4-01 | 待细化 |
| M4-03 | Ability 流程与可选 Phase 信息 | AbilityExecution/Task 组织 Charge、Cast、Recovery；按真实需求增加只读 Phase | M1-05、M1-06 | 固定 Phase Pipeline 已暂缓 |
| M4-04 | ExecutionPolicy | Press、Release、Charge、Cast、Channel 扩展点 | M4-03、M3-07 | 待细化 |
| M4-05 | InterruptPolicy | 原因、ForceLevel、阶段允许规则和结果 | M1-07、M4-03 | 待细化 |
| M4-06 | 移动打断 | MoveIntent 与 Ability 取消的协调流程 | M4-02、M4-05 | 待细化 |
| M4-07 | 技能互相打断 | 新技能替换、阻塞、缓存和失败反馈 | M1-08、M4-05 | 待细化 |
| M4-08 | 输入缓存 | Jump/NewAbility 缓存窗口和过期策略 | M4-05 | 待细化 |
| M4-09 | 强控与死亡 | Forced/Absolute 终止和不可免疫清理 | M4-05、M2-05 | 待细化 |

### M5. Animancer Pro 集成

| ID | 任务 | 主要产出 | 依赖 | 状态 |
|---|---|---|---|---|
| M5-01 | AnimancerPresenter | 基础层、动作层、AvatarMask 和播放句柄 | M0-02 | 待细化 |
| M5-02 | Locomotion Mixer | Idle/Move/Jump/Fall 表现和参数驱动 | M4-02、M5-01 | 待细化 |
| M5-03 | AbilityTask_PlayAnimancer | 播放、结束、取消、淡出和 AbilityExecutionId 校验 | M1-06、M5-01 | 待细化 |
| M5-04 | 动画 GameplayEvent | Hit、Projectile、Motion、Combo Window | M1-07、M5-03 | 待细化 |
| M5-05 | 技能阶段动画同步 | 阶段进入、播放速度、完成和异常兜底 | M4-03、M5-03 | 待细化 |
| M5-06 | Ability Motion | 普通位移、技能驱动位移和 Root Motion 权威 | M4-01、M5-03 | 待细化 |
| M5-07 | 动画资源生命周期 | YooAsset 加载、缓存、引用和卸载 | M5-01 | 待细化 |

### M6. 物品和库存连接

| ID | 任务 | 主要产出 | 依赖 | 状态 |
|---|---|---|---|---|
| M6-01 | ItemInstance Handle | 具体实例身份、数量和失效检测 | M1-02 | 待细化 |
| M6-02 | Hotbar 物品解析 | Slot 到具体 ItemInstance 的安全解析 | M3-06、M6-01 | 待细化 |
| M6-03 | ItemUseAbility | 物品使用统一进入 AbilityExecution | M1-05、M6-02 | 待细化 |
| M6-04 | Item Cost | Commit 时扣除具体实例数量 | M2-07、M6-03 | 待细化 |
| M6-05 | 物品失效处理 | 持有期间删除、耗尽、替换和取消 | M3-07、M6-04 | 待细化 |

### M7. GameplayCue、UI 与设置

| ID | 任务 | 主要产出 | 依赖 | 状态 |
|---|---|---|---|---|
| M7-01 | GameplayCue 核心 | Execute、Add、Remove 和 CueHandle | M1-02、M2-03 | 待细化 |
| M7-02 | Cue 资源适配 | YooAsset、对象池、VFX、SFX | M7-01 | 待细化 |
| M7-03 | GAS 到 UI 事件 | Attribute、Ability、Effect、CD 和失败原因 | M1-03、M2-03 | 待细化 |
| M7-04 | BattleMainUI 槽位 | 16 槽位显示、拖放、按键文本和状态刷新 | M3-06、M7-03 | 待细化 |
| M7-05 | 技能过程 UI | 蓄力、读条、CD、不可用和数量显示 | M4-03、M7-03 | 待细化 |
| M7-06 | 全局按键设置 UI | 重绑定、冲突提示、恢复默认和保存 | M3-04、M3-05 | 待细化 |
| M7-07 | 背包并行输入 | 背包开启时拖放和战斗输入同时工作 | M3-03、M7-04 | 待细化 |

### M8. Luban、资源与存档

| ID | 任务 | 主要产出 | 依赖 | 状态 |
|---|---|---|---|---|
| M8-01 | GameplayTag 配置表 | TagId、路径、父级和生成访问代码 | M1-01 | 待细化 |
| M8-02 | Ability 配置表 | 激活策略、阶段、标签、资源和效果引用 | M1-04、M4-03 | 待细化 |
| M8-03 | GameplayEffect 配置表 | 持续、周期、Modifier、Tag 和叠层 | M2-02 | 待细化 |
| M8-04 | Attribute 配置 | 初始值、上下限和 AttributeSet 归属 | M2-01 | 待细化 |
| M8-05 | 动画资源映射 | Location、Layer、Mask、Fade 和事件 | M5-03 | 待细化 |
| M8-06 | 玩家设置存档 | 输入绑定、槽位布局和版本迁移 | M3-05、M3-06 | 待细化 |
| M8-07 | 资源预加载与卸载 | 战斗必要资源集合和生命周期 | M5-07、M7-02 | 待细化 |

### M9. 测试、调试与性能

| ID | 任务 | 主要产出 | 依赖 | 状态 |
|---|---|---|---|---|
| M9-01 | GAS Core 单元测试 | Tag、Handle、Execution、Task、Effect 测试 | M1、M2 | 待细化 |
| M9-02 | 打断矩阵测试 | 每阶段、每原因、每 ForceLevel 的结果 | M4-05 | 待细化 |
| M9-03 | 输入会话测试 | 按住换槽、失焦、解绑、重复按下和取消 | M3-07 | 待细化 |
| M9-04 | 动画集成测试 | 正常结束、淡出、中断、旧回调和资源释放 | M5-03 | 待细化 |
| M9-05 | 物品一致性测试 | 具体实例失效、耗尽、替换和 Commit | M6 | 待细化 |
| M9-06 | GAS Runtime Debugger | ASC、Tag、Attribute、Effect、Ability 查看器 | M1、M2 | 待细化 |
| M9-07 | GC 与性能检查 | 高频路径分配、容器容量、对象池和事件成本 | 所有核心模块 | 待细化 |
| M9-08 | 生命周期清理测试 | 场景退出、角色销毁、重启和热更释放 | 所有核心模块 | 待细化 |

## 7. 推荐的首个垂直切片

详细设计见：[首个垂直切片详细设计](FirstVerticalSliceDetailedDesign.md)。该设计已经确认，等待明确的实现指令。

不建议先完整实现所有 GAS 功能。首个可运行切片应只覆盖一条端到端路径：

```text
键盘按下 Hotbar01
  -> InputModule
  -> HotbarUseSession
  -> AbilitySpecHandle
  -> ASC.TryExecuteAbility
  -> AbilityExecution
  -> AbilityTask_PlayAnimancer
  -> Animancer Hit Event
  -> GameplayEffect 修改目标 HP
  -> Commit 扣除 Mana
  -> 应用 Cooldown
  -> UI 显示结果
  -> Ability 正常结束或被移动打断
```

该切片建议只实现：

- 一个玩家角色和一个测试目标。
- `Health`、`Mana` 两个 Attribute。
- 一个瞬发或短读条技能。
- 一个技能槽位。
- 一个 Animancer 动画和一个 Hit 事件。
- 一个 Instant Damage Effect。
- 一个 Mana Cost 和一个 Cooldown Effect。
- 移动开始打断读条。
- 最小化的槽位、读条和 CD 显示。

首个切片完成后，再按以下顺序扩展：

1. 蓄力并在抬起或蓄满时释放。
2. 技能阶段打断矩阵和技能互相取消。
3. 完整 16 槽位和拖放。
4. 具体物品实例使用。
5. Duration/Periodic/Stacking GameplayEffect。
6. GameplayCue 和更多动画层策略。
7. 完整重绑定与设置界面。

## 8. 整体验收标准

完成全部计划后，系统至少满足以下条件：

- 玩家可以通过四方向输入稳定移动并执行跳跃。
- 16 个槽位均可配置独立按键并恢复默认设置。
- 输入按键与槽位内容互不影响。
- 技能和具体物品实例可以拖入槽位并正确显示。
- 按下、抬起、取消和失焦不会产生卡住的输入会话。
- 支持瞬发、抬起释放、蓄力、蓄满自动释放和读条释放。
- 同一角色不会同时激活多个排他技能。
- 阶段打断规则、移动打断和技能互相打断符合配置。
- Ability 结束后所有 Task、Tag、动画和资源引用都被正确清理。
- Animancer 动画结束和中断不会触发旧 Execution 的回调。
- GameplayEffect 是 Attribute 修改的唯一标准入口。
- 具体物品只在 Commit 成功时扣除，并且不会误扣其他实例。
- 打开背包或普通设置时战斗仍然继续。
- 重绑定监听期间不会误触发战斗动作。
- 场景退出、角色销毁和游戏重启后没有残留 ASC、Effect、Task 或输入监听。
- 核心 GAS 逻辑可以脱离 Unity 场景执行单元测试。

## 9. 后续仍需讨论的设计项

以下问题不阻塞总计划，但必须在对应任务实施前确认：

- CharacterMotor 使用 CharacterController、Rigidbody 还是自定义运动方案。
- 是否使用 Root Motion，以及哪些技能允许使用。
- 输入按键冲突时采用拒绝、交换还是允许重复。
- 技能输入缓存的默认时长和不同技能是否可覆盖。
- 非 Attribute Cost、技能充能和周期扣费的扩展规则。
- Damage、Armor、Critical 等第一版伤害公式。
- GameplayEffect 的叠层、持续时间刷新和周期重置规则。
- GameplayCue 的资源池和并发上限。
- 目标选择、锁定、范围检测和投射物属于哪一阶段实现。
- 玩家槽位布局是仅本地保存还是跟随角色存档。
- GAS Runtime Debugger 第一版需要展示哪些数据。

## 10. 任务推进规则

后续从本文档选择任务时，按以下流程推进：

1. 明确任务 ID 和边界。
2. 阅读相关现有代码和依赖插件 API。
3. 讨论并确认详细需求、接口、数据模型和生命周期。
4. 定义正常路径、失败路径、中断路径和清理路径。
5. 定义测试和验收标准。
6. 用户明确确认后开始实现。
7. 实现完成后更新本文档中的任务状态和实际决策。

在用户确认具体任务前，不开始对应代码实现。
