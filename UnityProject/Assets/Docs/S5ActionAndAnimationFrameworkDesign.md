# S5 动作与动画框架设计

> 文档状态：设计基线
>
> 适用范围：输入、移动、技能动作、动画表现之间的运行时协作
>
> 依赖：S3-B Actor View 与 Movement Runtime、S4-A Input Runtime、S4-B Hotbar 与 Ability Bridge、GAS-Lite、Animancer Pro

## 1. 目标与核心结论

本框架解决四个问题：

1. 输入如何变成可验证的动作请求。
2. 技能、移动、受击和死亡如何共存并处理优先级、锁定和打断。
3. 动作逻辑如何与动画时间点同步，而不让动画决定战斗结果。
4. 外部输入、AI、脚本和网络回放（未来）如何使用同一套动作入口。

核心结论如下：

- **需要状态机，但不能只有一台角色总状态机。** 使用按职责拆分的并行状态通道。
- **状态转换由状态机/动作调度器拥有。** 外部系统只能提交请求或终止请求，不能直接把角色设置成任意状态。
- **AbilityExecution 是技能动作的逻辑权威。** 技能的阶段、消耗、命中、取消和结束由 AbilityExecution/AbilityTask 决定。
- **AnimancerPresenter 是表现层。** 它播放和混合动画，并通过带 ExecutionId 的事件回报时间点；它不扣血、不提交 GameplayEffect，也不决定技能是否成功。
- **移动和动作分离。** 移动使用 Locomotion FSM；技能使用 AbilityExecution 生命周期；两者通过 MovementLock、InterruptPolicy 和意图协调。

## 2. 术语

| 概念 | 含义 | 是否拥有战斗权威 |
|---|---|---:|
| InputSnapshot | 某帧采样到的按键、轴和设备状态 | 否 |
| ActionRequest | 输入、AI 或脚本提交的动作请求 | 否 |
| ActionDefinition | 动作的静态配置（技能、动画、锁定和打断规则） | 否 |
| ActionExecution | 一次具体动作的运行时实例 | 是（动作流程） |
| AbilityExecution | ActionExecution 在 GAS 中的技能实现 | 是（技能结果） |
| LocomotionState | Idle/Move/Jump/Fall 等移动状态 | 是（移动模式） |
| AnimationHandle | Animancer 本次播放返回的表现句柄 | 否 |
| GameplayEvent | 命中、投射物、动作窗口等类型化事件 | 否，需由逻辑消费 |

“动作”是语义和执行层概念；“动画”是动作的可视化表现。同一动作可以没有动画（隐形触发器），同一动画也不应反向承担技能逻辑。

## 3. 总体分层

```text
Input / AI / Script / Replay
              |
              v
      ActionRequestSource
              |
              v
      ActionController / Scheduler
       |          |             |
       |          |             +--> Interrupt / Priority / Buffer
       |          v
       |     AbilitySystemComponent
       |          |
       |          v
       |     AbilityExecution + AbilityTask
       |          |
       |          +--> GameplayEffect / GameplayCue / GameplayEvent
       |
       +--> LocomotionController -> CharacterMotor
       |
       +--> AnimancerPresenter (Base / Action / Reaction / Additive layers)
```

建议每帧按以下顺序运行：

1. InputModule 采样并生成有序 `InputSnapshot`。
2. PlayerInputController 将 Snapshot 转换为 `MoveIntent`、`JumpRequest` 和 `ActionRequest`。
3. ActionController 按优先级、排他组和当前动作的 InterruptPolicy 处理请求。
4. ASC/AbilityExecution 推进技能逻辑和 AbilityTask。
5. LocomotionController 根据持续移动意图和动作锁定推进 Locomotion FSM。
6. CharacterMotor 应用本帧位移。
7. AnimancerPresenter 根据逻辑快照更新各动画层，并发送到点事件。
8. 本帧产生的 GameplayEvent 在对应 Execution 校验后被消费。

逻辑 Tick 与动画回调的顺序必须固定；动画回调不能在旧 Execution 已取消后继续生效。

## 4. 状态机拆分

### 4.1 Locomotion FSM（必须有）

Locomotion FSM 只描述移动模式，不描述“正在释放火球”这类技能语义。第一版建议使用层级状态：

```text
Locomotion
├── Grounded
│   ├── Idle
│   └── Move
└── Airborne
    ├── JumpRise
    └── Falling
Land（可作为 Grounded 的进入动作，而非长期状态）
```

状态输入是 `MoveIntent`、地面检测、跳跃请求、重力和 `MovementLock`；输出是速度、朝向和动画参数。技能只通过锁定/允许移动来影响它，不直接切换 LocomotionState。

### 4.2 Action/Ability 生命周期（不做角色平面 FSM）

每次技能释放创建一个 AbilityExecution。Execution 采用最小公共生命周期，具体阶段由 AbilityTask 组合：

```text
Created -> Started -> Running -> Completed
                    └-------> Cancelled
                    └-------> Interrupted
                    └-------> Terminated
```

`Charging`、`Casting`、`Active`、`Recovery` 不是全局角色状态，而是具体技能自己的 Task/阶段数据。只有出现跨技能 UI 或调试需求时，才暴露只读的 `AbilityPhase`。

建议每个 Execution 对外提供：

- `ExecutionId`、AbilitySpecHandle、Source/Target 快照。
- `MovementPolicy`：允许、减速或锁定移动。
- `InterruptPolicy`：可取消、可被新技能替换、仅强控可打断、绝对终止。
- `AnimationPolicy`：层、AvatarMask、优先级、淡入淡出和取消行为。
- `OnInputReleased`、`RequestCancel`、`RequestInterrupt` 等受控入口。

### 4.3 反应/控制通道（建议独立）

受击、硬直、击飞、死亡属于 Reaction/Control 通道，不塞入 Locomotion 或每个技能的状态树。它们通过 GameplayTag、MovementLock 和 InterruptRequest 影响其他通道：

- 普通受击：可只播放 Reaction 层动画，不终止技能。
- 硬直：终止或暂停允许被打断的 Execution，并锁定移动。
- 死亡/销毁：执行 `AbsoluteTerminate`，清理全部 Execution 和动画句柄。

### 4.4 仅移动与跳跃的最小 FSM

在暂时没有技能、受击和动画的情况下，只保留一台 `Locomotion FSM` 即可。不要为“按下移动键”“按下跳跃键”分别创建状态；这些是输入事件或上下文数据，不是稳定状态。

```text
GroundedIdle <----> GroundedMove
      |                  |
      +------ Jump ------+
             |
          JumpRise
             |
       velocityY <= 0
             v
          Falling
             |
        grounded=true
             v
   GroundedIdle / GroundedMove
```

状态与转换条件：

| 当前状态 | 条件 | 下一状态 | 处理 |
|---|---|---|---|
| GroundedIdle | `MoveIntent` 大于阈值 | GroundedMove | 开始水平移动 |
| GroundedMove | `MoveIntent` 小于阈值 | GroundedIdle | 水平速度归零或减速 |
| GroundedIdle/Move | 接受 `JumpRequest` | JumpRise | 设置 `VerticalVelocity = JumpSpeed`，消费请求 |
| GroundedIdle/Move | 本帧失去地面 | Falling | 开始受重力影响 |
| JumpRise | `VerticalVelocity <= 0` | Falling | 进入下落 |
| JumpRise/Falling | `IsGrounded` | GroundedIdle/Move | 先处理落地，再按当前意图选择目标状态 |

其中：

- `MoveIntent` 是持续数据，按每帧快照更新；它不触发“移动状态命令”。
- `JumpRequest` 是边沿请求，进入 `Grounded` 时才有资格被消费；空中请求首版直接拒绝或清除。
- `IsGrounded` 和碰撞结果来自 Motor Driver 的事实反馈，FSM 不自行猜测碰撞。
- `GroundedIdle/Move` 的切换应使用一个很小的输入阈值（必要时使用进入/退出两个阈值），避免模拟摇杆抖动。
- 落地不是必须的长期状态；如果需要落地硬直或事件，再增加短暂的 `Landing` 状态，而不是让所有角色都承担它。

推荐 Tick 顺序：

```text
1. 读取上一帧 MotorResult（Grounded、碰撞）
2. 接收本帧 MoveIntent 和 JumpRequest
3. FSM 根据事实和请求决定 Transition
4. Entry/Exit 动作更新 VerticalVelocity、水平速度策略和请求消费
5. MovementComponent 调用 Motor.Move
6. 保存本帧 MotorResult，供下一帧 FSM 使用
```

这样可以避免在同一帧同时维护两套 `Grounded` 权威，也避免由 `CharacterController.isGrounded` 的旧值直接驱动错误跳跃。

## 5. 输入、请求与状态转换权

### 5.1 输入不直接驱动状态

输入层只产生意图和请求：

```text
Move Vector2       -> MoveIntent（持续值）
Jump Pressed       -> JumpRequest（瞬时请求）
Hotbar Pressed     -> ActionRequest.Start
Hotbar Released    -> ActionRequest.Release
Hotbar Canceled    -> ActionRequest.Cancel
```

同一请求入口也供 AI、剧情脚本和回放使用，避免出现“玩家路径”和“AI 路径”两套规则。

### 5.2 外部控制规则

外部系统**可以**：

- 提交 ActionRequest、MoveIntent 和带原因的 InterruptRequest。
- 请求取消当前动作。
- 在生命周期边界执行 Death/Despawn/AbsoluteTerminate。
- 读取只读状态快照和失败原因。

外部系统**不可以**：

- 直接写入当前 FSM State。
- 直接调用 Animator.Play 作为技能逻辑。
- 绕过 Scheduler 修改 MovementLock、排他组或 AbilityExecution 生命周期。

状态机/调度器在收到请求后执行 `CanExit`、`CanEnter`、优先级和打断策略检查，再原子地完成状态变更。这样可以保证输入、AI、脚本使用同一套合法性规则。

唯一的直接终止例外是角色销毁、场景退出和死亡等绝对生命周期事件；这些事件仍应通过统一的 `AbsoluteTerminate` 入口执行，而不是散落的 `SetState(Dead)`。

## 6. 动作与动画的连接

### 6.1 动画层

`AnimancerPresenter` 至少包含以下逻辑层：

1. **Base 层**：Locomotion Mixer，驱动 Idle/Move/Jump/Fall。
2. **Action 层**：技能、攻击、交互；允许使用上半身 AvatarMask。
3. **Reaction 层**：受击、硬直、死亡；优先级高于 Action。
4. **Additive/Aim 层（可选）**：瞄准、呼吸、武器偏移等叠加表现。

每个层由逻辑系统提交 `AnimationCommand`，Presenter 返回 `AnimationHandle`。句柄必须记录 `ExecutionId`（如果来自技能）和取消策略。

### 6.2 技能动画时间线

第一版不创建通用 Timeline 编辑器，使用 `AbilityTask_PlayAnimancer` 加 Animancer Event：

```text
AbilityExecution.Start
  -> PlayAnimancer（Startup）
  -> Event: Commit/窗口开启（由 Task 校验后执行）
  -> Event: Hit / Projectile / Motion（生成 GameplayEvent）
  -> Event: ComboWindow（向 Execution 报告）
  -> 动画结束回调
  -> AbilityTask 完成 -> Execution.Completed
```

动画事件只携带 `ExecutionId + EventType + Payload` 返回 Task。Task 验证 Execution 仍为当前、未取消且事件尚未消费后，才调用目标逻辑。重复回调、旧动画回调和取消后的回调必须被丢弃。

### 6.3 取消和动画清理

取消顺序固定为：

1. Execution 标记为 Cancelled/Interrupted/Terminated。
2. 取消其全部 AbilityTask。
3. 通过句柄停止或淡出 Action 层动画。
4. 释放 MovementLock、输入会话和临时 GameplayCue。
5. 回到 Locomotion/Reaction 的正常表现。

不能只停止动画而留下逻辑 Execution，也不能只取消 Execution 而让旧动画继续发送事件。

## 7. 优先级、锁定与打断

### 7.1 通道优先级

建议初始优先级：

```text
AbsoluteTerminate > Death/HardControl > Reaction > ExclusiveAction > Locomotion > Additive
```

这是表现和调度的默认顺序；是否真的打断技能仍由该 Execution 的 InterruptPolicy 决定。

### 7.2 MovementLock 不来自动画

移动锁定必须由动作逻辑声明，例如：

- `Free`：可正常移动。
- `Limited`：允许移动但速度降低。
- `Locked`：忽略 MoveIntent。

动画时长只能作为 Task 的一个完成条件，不能因为动画播放到某帧就自动获得“不可打断”权限。

### 7.3 打断请求

统一使用带原因和强度的请求：

```text
InterruptReason: Move | NewAbility | Hit | Stun | Death | Despawn
ForceLevel: Normal | Forced | Absolute
```

Execution 返回 `Accepted`、`Buffered` 或 `Rejected`。移动打断、技能互相打断和受击打断均走同一入口。

## 8. 推荐基础 API（概念）

```csharp
public readonly struct ActionRequest
{
    public ActionRequestKind Kind;       // Start / Release / Cancel
    public AbilitySpecHandle Ability;
    public InputActionId Source;
    public Vector3 AimPoint;
    public Vector3 AimDirection;
}

public sealed class ActionController
{
    ActionRequestResult Submit(in ActionRequest request);
    InterruptResult RequestInterrupt(InterruptRequest request);
    ActionStateSnapshot GetSnapshot();
}

public sealed class LocomotionController
{
    void SetMoveIntent(Vector2 value, MovementBasis basis);
    void RequestJump();
    LocomotionSnapshot GetSnapshot();
}

public sealed class AnimationPresenter
{
    AnimationHandle Play(in AnimationCommand command);
    void Stop(AnimationHandle handle, AnimationStopReason reason);
}
```

这些类型表达“提交请求”和“读取快照”，不暴露 `SetState`。具体签名可按实现阶段的实际依赖继续收敛。

## 9. 典型流程

### 9.1 移动

```text
Input Move
 -> PlayerInputController.SetMoveIntent
 -> LocomotionController 检查 MovementLock
 -> Locomotion FSM 转换 Grounded.Idle <-> Grounded.Move
 -> CharacterMotor 移动
 -> Presenter 更新 Base Mixer
```

### 9.2 即时攻击

```text
Hotbar Pressed
 -> ActionRequest.Start
 -> Scheduler 检查排他组/GCD/Cost/目标
 -> ASC 创建 AbilityExecution
 -> AbilityTask_PlayAnimancer 播放 Action 层
 -> Execution 立即 Commit 并应用 GameplayEffect
 -> 动画事件只报告窗口，Task 生成命中 GameplayEvent
 -> 动画完成，Execution 完成，Action 层淡出
```

### 9.3 读条被移动取消

```text
MoveIntent 从零变为非零
 -> RequestInterrupt(Move, Normal)
 -> Execution 根据 InterruptPolicy 返回 Accepted/Rejected
 -> Accepted：取消 Tasks、淡出 Action 动画、释放锁定
 -> Locomotion FSM 开始移动
```

### 9.4 死亡

```text
死亡 GameplayEvent/Attribute 变化
 -> IActionController.AbsoluteTerminate(Death)
 -> 终止所有 Execution 和 Task
 -> 停止 Action/Reaction 旧句柄
 -> 播放死亡动画
 -> 锁定移动并清理输入会话
```

## 10. 第一阶段实现范围

建议按以下垂直切片推进：

### S5-A：运行时契约与快照

- `ActionRequest`、`InterruptRequest`、`ActionStateSnapshot`。
- ActionController 与 LocomotionController 的最小 API。
- 明确 Tick 顺序、错误结果和 Dispose 规则。

### S5-B：Locomotion FSM

- Grounded.Idle、Grounded.Move、JumpRise、Falling。
- 与现有 CharacterMotor、MovementLock 和相机相对输入接通。
- 不接入技能动画，只验证 Base Mixer 参数。

### S5-C：AnimancerPresenter

- Base/Action/Reaction 三层。
- 播放句柄、淡入淡出、AvatarMask、TimeScale。
- 角色销毁和场景退出时幂等清理。

### S5-D：AbilityTask_PlayAnimancer

- ExecutionId 校验。
- 动画开始、事件回报、自然结束、取消和旧回调丢弃。
- 先实现一个即时攻击和一个可取消读条技能。

### S5-E：打断与输入缓存

- Move/NewAbility/Hit 三类 Normal/Forced 请求。
- Accepted/Buffered/Rejected 结果。
- 仅在真实技能需要时加入输入缓存窗口。

## 11. 测试验收标准

- 输入、AI 和脚本提交相同 `ActionRequest` 时得到相同结果。
- 外部代码无法绕过 Controller 直接改变状态。
- MovementLock 能阻止移动，但不会改变 AbilityExecution 的逻辑阶段。
- 取消技能后，所有关联动画句柄和 Task 都被清理。
- 旧 Execution 的动画事件不会命中当前或新 Execution。
- 动画事件重复触发时，GameplayEvent 最多被消费一次。
- 死亡、销毁和场景退出能绝对终止所有动作，且清理操作幂等。
- 同帧多个请求按固定顺序处理，优先级和打断结果可测试、可复现。

## 12. 暂不实现的内容

- 用一台巨大 FSM 同时管理移动、技能、受击和动画。
- 让 Animator Controller 参数直接驱动 GAS 或扣血。
- 为每种技能阶段建立全局角色状态。
- EX-GAS TimelineAbility 编辑器。
- 网络预测、回滚和服务器权威同步。
- 没有真实技能需求支撑的通用连段图、复杂蒙太奇系统或全量动画图编辑器。

## 13. 防止状态转移变成蜘蛛网

### 13.1 不使用一张平面总状态图

以下设计会快速失控：

```text
Idle -> Run -> Jump -> Fall -> Attack -> Stun -> Knockback -> ...
```

尤其不要创建组合状态，例如：

```text
RunningWithSwordAndMovingAfterHit
JumpingWhileChargingAndFacingLocked
```

这些名称说明多个独立维度被错误地压进了一台 FSM。

### 13.2 使用层级状态机（HFSM）

移动状态可以按父子层级组织：

```text
Locomotion
├── Grounded
│   ├── Idle
│   └── Move
└── Airborne
    ├── JumpRise
    └── Falling
```

父状态处理共用规则，子状态只处理局部差异。例如 `Grounded` 统一处理落地事实和跳跃资格，`Idle/Move` 只处理水平意图。这样新增 `Crouch` 时，只需决定它属于 Grounded 的子状态，或另开一个姿态通道，不需要连接到所有已有状态。

### 13.3 使用并行状态通道，而不是组合状态

“是否在空中”“是否被硬直”“是否正在瞄准”不是同一个维度：

```text
Locomotion：Grounded / Airborne
Control：Normal / Stunned / Dead
Posture：Stand / Crouch
Action：None / AbilityExecution
```

它们并行运行，通过锁定和优先级协作。`Stunned` 不需要从每个 Locomotion 状态画一条边，只需由 Control 通道获得高优先级，并施加 `MovementLock`、终止或暂停当前 Action。

### 13.4 优先使用“事实分类”，少写任意状态边

Locomotion 的状态本质上可以由事实分类得到：

```text
if !HasGroundSample      -> Initializing
else if IsGrounded:
    MoveIntent > threshold ? GroundedMove : GroundedIdle
else:
    VerticalVelocity > 0 ? JumpRise : Falling
```

这是一棵局部决策树，而不是维护几十条任意边。只有需要进入/退出副作用时，才把分类结果包装成显式 Transition。

### 13.5 全局规则使用门控和策略，不复制到每条边

以下规则不应复制到每个状态的转换代码中：

- MovementLock：统一阻止平移、跳跃或朝向。
- InterruptPolicy：统一处理普通取消、强制打断和绝对终止。
- GameplayTag：统一表达死亡、沉默、眩晕等资格条件。
- Priority/ExclusiveGroup：统一处理动作替换和排他。

状态只声明自己支持哪些操作，公共调度器负责先做门控检查。

### 13.6 什么时候说明 FSM 设计出了问题

出现以下信号时，应拆分状态维度或改用规则表：

- 新增一个状态需要修改十几个既有状态。
- 状态名称开始组合多个互相独立的条件。
- 大量转换只是重复检查同一组锁定/标签。
- 状态类之间互相持有并调用，难以单独测试。
- 动画状态名和逻辑状态名被强制一一对应。

FSM 适合表达“有限且局部的模式”；全局资格、优先级和临时控制应由独立策略处理。

### 13.7 它和 Unity Animator 的区别

两者都可以使用状态机形式，但职责不同：

| 方面 | Locomotion/Action 逻辑 | Unity Animator/Animancer |
|---|---|---|
| 目的 | 决定角色当前允许做什么、如何移动 | 播放、混合和过渡动画 |
| 输入 | 逻辑事实、请求、锁定、标签 | 参数、播放命令、动画事件 |
| 权威 | 决定跳跃是否成立、是否可取消 | 不决定伤害、资源和技能结果 |
| 时间 | 使用实体 Tick，可暂停、可测试 | 使用动画播放时间和混合时间 |
| 失败处理 | 返回拒绝、取消、打断原因 | 停止、淡出或切换表现 |

因此不应把逻辑状态复制成一套 Animator 状态，也不应让 Animator 的 `Any State` 代替逻辑层的全局打断策略。动画层可以根据逻辑快照选择表现，但逻辑层不依赖具体动画图的连线。

## 14. 是否新增状态模块

### 14.1 当前不新增全局 TEngine StateModule

不建议在 `GameModule` 中增加一个全局 `StateModule`：

- TEngine Module 适合管理全局服务、生命周期和共享资源。
- Locomotion 状态属于某个 Actor 的运行时数据，不是全局服务。
- 不同 Actor 可能有不同的移动规则、状态集合和配置。
- 全局 StateModule 容易变成所有系统互相注册状态的中转站，反而扩大耦合。

### 14.2 首版放在 Actor 的 Movement/Locomotion 功能组

建议的物理组织是：

```text
GameLogic.Combat.Movement
  MovementComponent.cs       // 意图、速度、重力、Motor
  LocomotionState.cs         // 状态标识
  LocomotionSnapshot.cs      // 只读状态快照
  LocomotionController.cs    // 状态判断和转换
```

`Actor` 创建并持有这一功能组，沿用现有 Actor Tick；`LocomotionController` 不注册为 TEngine Module，也不自行订阅 Unity Update。

第一版甚至可以先把 `LocomotionController` 内嵌在现有 `MoveComponent` 中，等状态转换和测试稳定后再拆文件。拆分的目的是职责清晰，不是为了提前建立通用 FSM 框架。

### 14.3 技能状态不接入 Locomotion FSM

技能的运行时状态继续由现有 GAS 结构承载：

```text
AbilitySpec
  -> AbilityExecution
      -> AbilityTask / AbilityPhase
```

如果未来需要统一调度技能、交互和普通攻击，可以增加 Actor 级的 `ActionController`，但它仍然是 Actor 功能组件，不是全局 TEngine Module，也不应把技能阶段复制到 Locomotion 状态中。

### 14.4 何时才值得抽出通用 State Runtime

只有当以下需求真实出现时，才考虑抽出纯 C# 的通用状态运行库：

- 多个独立系统都需要相同的进入/退出/Transition 生命周期。
- NPC、玩家、载具等多个领域都复用同一套状态运行机制。
- 需要统一调试、回放或状态序列化。

即使抽出，也应是无 Unity 依赖的 `StateRuntime` 工具库；具体的 Locomotion、Control 和 Action 仍由各自领域拥有状态定义和转换规则。

## 15. 统一 Unit 控制入口

### 17.1 推荐统一入口，但不合并所有内部语义

输入、受击、技能控制和脚本命令可以统一进入一个 Actor 级组件，例如：

```text
UnitControlComponent
```

它负责接收 Stimulus、排序、仲裁和分发；内部仍保留独立的子运行时：

```text
UnitControlComponent
├── StimulusInbox             // 玩家输入、AI、受击、脚本
├── LocomotionController      // Grounded/JumpRise/Falling
├── ControlStateMachine       // Normal/Stunned/Rigid/Dead
├── PostureController         // Stand/Crouch 等（需要时启用）
├── ConstraintRegistry        // Move/Jump/Facing Lock
└── MotionOverrideRegistry    // Dash/Knockback/Forced Move
```

这些子运行时可以是普通 C# 对象，不必再分别注册为 Actor Component。这样对外只有一个控制入口，对内仍按领域隔离，避免形成一张总状态图。

### 17.2 统一的是 Stimulus 入口，不是所有请求的语义

玩家按键和受到攻击都可以进入同一个输入管线，但必须保留来源和类型：

```text
PlayerInput   -> Intent / Request
AI             -> Intent / Request
GameplayEvent  -> Fact / ControlRequest
GameplayEffect -> Constraint / Tag
Script          -> Command
```

建议使用 `ActorStimulus` 作为统一载荷，至少包含 `Kind`、`Source`、`Priority`、`Timestamp` 和类型化 Payload。移动轴是持续值，应覆盖旧值；跳跃、受击和技能按键是离散事件，应按固定顺序排队。

### 17.3 约束和强制运动使用可叠加句柄

不要在组件中维护一组互相覆盖的布尔值：

```text
IsMoveLocked = true/false
```

改为按来源申请和释放：

```text
Ability A -> MoveLockHandle 1
Stun       -> MoveLockHandle 2
```

只有所有者释放自己的 Handle 后，对应约束才消失。强制位移也使用独立的 `MotionOverrideHandle`，按照优先级和剩余时间仲裁；结束后自动恢复此前的 MoveIntent。

### 17.4 推荐的统一处理顺序

```text
1. 收集本帧 Stimulus
2. 先处理 AbsoluteTerminate / Death
3. 更新 ControlStateMachine（Stun、Rigid、Control Lock）
4. 处理 Action/Ability 的取消、替换和新请求
5. 更新 PostureController
6. LocomotionController 根据 MovementSnapshot 和 MoveIntent 判定状态
7. 合并 Lock、Forced Move 和普通移动，生成 MovementCommand
8. MovementComponent 调用 Motor 并返回事实快照
```

所有来源都经过同一顺序，玩家输入、AI 和受击不会因为调用入口不同而产生不同规则。

### 17.5 组件的职责边界

`UnitControlComponent` 可以统一控制，但不应接管以下实现细节：

- 不实现 CharacterController 的物理移动。
- 不实现 AbilityExecution 的技能阶段和 GameplayEffect。
- 不播放动画。
- 不把所有状态压成一个 `CurrentState` 枚举。

它的职责是统一入口、优先级、约束和跨领域协调；各子运行时仍拥有自己的状态和生命周期。

## 16. UnitControlComponent 与分层状态机的关系

### 18.1 两者解决的问题不同

```text
UnitControlComponent + 多个内部控制对象
    = 组件所有权、统一入口和跨领域仲裁

HFSM（分层状态机）
    = 单个状态维度内部的层级组织和局部转换复用
```

因此它们不是二选一。推荐的组合方式是：

```text
UnitControlComponent
├── LocomotionController（内部使用 HFSM）
├── ControlStateMachine（可使用 HFSM 或优先级模式）
├── PostureController（简单 FSM 或规则）
└── Arbiter
```

### 18.2 HFSM 解决“父子状态复用”

Locomotion 可以使用：

```text
Locomotion
├── Grounded
│   ├── Idle
│   └── Move
└── Airborne
    ├── JumpRise
    └── Falling
```

`Grounded` 统一处理跳跃资格和落地规则，`Idle/Move` 只处理水平移动。这是同一个维度内的层级关系。

### 18.3 多 Runtime 解决“独立维度并存”

以下状态不是父子关系，而是可以同时存在：

```text
Locomotion = Grounded.Move
Control    = Stunned
Posture    = Crouch
```

如果把它们塞进单一 HFSM，就必须使用正交区域，或者最终产生组合状态。拆成多个控制对象后，每个维度拥有自己的状态定义和测试，`UnitControlComponent` 只负责统一仲裁。

### 18.4 实际架构建议

- `LocomotionController`：使用 HFSM，管理 Grounded/Airborne 及其子状态。
- `ControlStateMachine`：可以先使用优先级控制模式；状态较多时再使用 HFSM。
- `PostureController`：只有在蹲伏、攀爬等规则变复杂后才增加独立 FSM。
- `UnitControlComponent`：不拥有所有子状态的转换细节，只负责 Stimulus 分发、优先级、约束和跨控制对象协调。

如果某个 Runtime 的内部状态图开始跨越另一个 Runtime 的状态，就说明两个维度被错误耦合，应改为协议、锁定或优先级，而不是继续增加层级。

## 17. Locomotion 的归属

### 17.1 建议：由 UnitControlComponent 持有 LocomotionController

对于当前移动/跳跃范围，建议不再额外创建 `LocomotionComponent`，而是由 `UnitControlComponent` 持有内部的 `LocomotionController`：

```text
Unit
├── UnitControlComponent  // 统一入口，内部持有 LocomotionController
└── MoveComponent          // 速度、重力、碰撞和实际位移
```

这里的组件是 Actor 持有的普通逻辑组件，不是 TEngine Module，也不是挂在 GameObject 上的 MonoBehaviour。

独立拆分的理由：

- `MovementComponent` 专注于“怎么执行移动”。
- `LocomotionController` 专注于“当前处于什么移动模式、是否允许转换”。
- 状态转换可以在没有 Unity、CharacterController 或动画的测试中独立验证。
- 将来 AI、玩家输入和回放都可以向 Locomotion 提交同样的意图和请求。
- 不会让 MovementComponent 逐渐变成同时处理输入、状态、技能和表现的 God Component。

### 17.2 UnitControlComponent 与 MoveComponent 的边界

`UnitControlComponent` 内部持有：

- `LocomotionState`。
- `MoveIntent` 和 `JumpRequest` 的接收/消费规则。
- 状态转换条件和 Entry/Exit 处理。
- 对 MovementLock、Control 状态的查询。
- 当前实现直接暴露 `State`、`MoveIntent` 和 `HasPendingJump` 只读属性；只有当跨帧记录、回放或调试确实需要时再引入 `LocomotionSnapshot`。

`MoveComponent` 持有：

- 水平/垂直速度和重力计算。
- Motor Driver、碰撞结果和 Ground Sample。
- 实际位移、朝向和 MovementLock Handle。
- 面向 Locomotion 的只读 `MovementSnapshot`。

`MoveComponent` 不反向持有 `UnitControlComponent`，也不根据输入自行决定 `GroundedIdle` 或 `JumpRise`。

### 17.3 推荐 Tick 关系

为避免循环依赖，使用单向控制：

```text
Input / AI
   -> UnitControlComponent.LocomotionController
       -> MovementCommand
           -> MovementComponent
               -> Motor Driver
                   -> MovementSnapshot
                       -> 下一 Tick 的 UnitControlComponent
```

`LocomotionController` 可以在本帧读取上一帧的 `MovementSnapshot`，决定本帧状态和命令；`MoveComponent` 执行命令并产生新的事实。首版接受这种一帧事实采样延迟，以保持唯一的 Motor/Grounded 权威。

### 17.4 不创建通用 StateComponent

不建议命名或实现一个让所有系统共用的：

```text
StateComponent<TState>
```

原因是不同领域的状态语义不同：

- Locomotion 是持续运动模式。
- AbilityExecution 是一次技能生命周期。
- Control 是优先级和打断来源。
- Animation 是表现播放句柄。

它们不应被迫实现同一套状态接口。可以共享少量无 Unity 的状态生命周期工具，但具体控制对象必须使用领域名称：`LocomotionController`、未来的 `ActionController` 或 `ControlStateMachine`。

## 18. 后续状态和技能动作的扩展规则

### 16.1 先判断“状态属于哪个维度”

新增需求先按以下表格归类，再决定修改哪个 Component：

| 新需求 | 所属维度 | 推荐归属 |
|---|---|---|
| 走、跑、跳、下落、游泳 | 持续移动模式 | UnitControlComponent.LocomotionController |
| 冲刺、翻滚、攻击、施法、交互 | 有开始/结束/取消的瞬时动作 | ActionController / AbilityExecution |
| 眩晕、击飞、死亡、沉默 | 控制或资格条件 | UnitControlComponent.ControlStateMachine 或 GameplayTag/InterruptPolicy |
| 站立、蹲伏、攀爬姿态 | 持续姿态且影响规则 | UnitControlComponent.PostureController（需求出现后再增加） |
| 瞄准、锁定目标、武器姿态 | 瞄准/装备维度 | Aim/Equipment 组件（需求出现后再增加） |
| Idle、Run、Attack 动画 | 表现播放状态 | AnimationPresenter |

判断原则：如果它有独立的生命周期、输入、约束和测试，就拥有自己的领域组件；如果只是一个参数或资格条件，就不要新建状态组件。

### 16.2 技能动作使用 ActionController，不扩张 Locomotion FSM

普通攻击、技能、翻滚和冲刺都可以统一成 Action：

```text
ActionController
  -> ActionRequest
  -> ActionExecution
      -> Startup / Active / Recovery / Cancelled
      -> MovementCommand（可选）
      -> AnimationCommand（可选）
```

`AbilityExecution` 是技能类 Action 的现有实现；普通攻击或交互可以复用同一套 Action 生命周期，但不必伪装成 Locomotion 状态。

例如冲刺：

```text
Locomotion：GroundedMove
Action：DashExecution
Movement：短时间接受 Dash 位移命令
```

而不是新增：

```text
GroundedDash
JumpingDash
StunnedDash
```

### 16.3 跨组件影响只通过协议发生

组件之间不直接修改对方的内部状态，使用以下协议：

- `MoveIntent` / `MovementCommand`：提交移动意图或动作位移。
- `MovementLockHandle`：限制平移、跳跃或朝向。
- `InterruptRequest`：请求取消、强制打断或绝对终止。
- `GameplayTag`：表达 Stunned、Dead、Silenced 等资格条件。
- `GameplayEvent`：通知命中、落地、动作窗口等事实。
- 只读 Snapshot：查询当前状态，不写入对方状态。

例如技能锁定移动时：

```text
AbilityExecution.AcquireMovementLock
    -> MovementComponent.EffectiveLockFlags
    -> LocomotionComponent 仍保持自己的状态
    -> MoveIntent 不产生普通水平位移
```

技能不直接把 Locomotion 改成某个状态；Locomotion 也不直接结束 AbilityExecution。

### 16.4 使用优先级解决竞争，不增加组合状态

当多个来源同时影响角色时，使用固定的仲裁顺序：

```text
AbsoluteTerminate
  > Control/Reaction
  > ActionExecution
  > LocomotionIntent
  > AdditiveInfluence
```

例如：

- `Stun` 可以终止当前 Action，并锁定 Locomotion。
- `Dash` 可以暂时覆盖普通 Locomotion 位移，但不改变 Grounded/Airborne 的语义。
- `Knockback` 可以作为外部位移影响，与普通 MoveIntent 分开结算。

只有当优先级和协议无法表达新需求时，才增加新的状态维度或新的组件。

### 16.5 对外提供聚合快照，不提供单一 CurrentState

随着组件增加，不要再定义一个包含所有组合的 `ActorState`。改为聚合各通道的只读快照：

```csharp
public readonly struct ActorStateSnapshot
{
    public LocomotionSnapshot Locomotion;
    public ControlSnapshot Control;
    public ActionSnapshot Action;
    public PostureSnapshot Posture;
}
```

调试、UI 和回放读取聚合快照；具体系统只读取自己关心的通道。这样新增 `Posture` 或 `Aim` 不会破坏原有移动和技能状态。

## 19. 命名建议

### 19.1 推荐命名

统一入口组件建议命名为：

```text
UnitControlComponent
```

它表达的是“Actor 控制入口和仲裁者”，而不是某一台具体的状态机。

内部对象建议使用以下名称：

```text
LocomotionController   // Grounded/Move/Jump/Fall 的转换决策
ControlStateMachine    // Normal/Stunned/Rigid/Dead 的控制状态
PostureController      // Stand/Crouch 等姿态转换
ConstraintRegistry     // Lock Handle 和有效约束集合
MotionOverrideRegistry // Dash/Knockback/Forced Move 来源集合
```

对应的数据类型使用：

```text
LocomotionState
ControlState
PostureState
LocomotionSnapshot
ControlSnapshot
PostureSnapshot
```

### 19.2 为什么不全部命名为 StateMachine

`LocomotionController` 和 `PostureController` 不一定需要显式的状态图；它们可能只是事实分类和规则判断。只有确实拥有进入/退出生命周期和层级状态时，才命名为 `StateMachine`。

### 19.3 为什么不使用 Manager、System 或 Runtime

- `Manager` 通常表示全局管理者，不适合 Actor 内部的领域对象。
- `System` 在项目中更接近跨实体或全局处理系统。
- `Runtime` 只描述运行时存在，不能表达对象真正负责的业务职责。

对外只暴露 `Unit` 的必要输入命令和只读状态，不暴露允许外部直接切换状态的 `SetState` API。

### 19.4 目录组织

控制相关代码直接归入 `Combat/Unit`；`LocomotionController` 是 `Unit` 拥有的普通对象，不是额外的 Entity Component：

```text
Combat/Unit/
  Unit.cs
  LocomotionController.cs
  LocomotionState.cs
```

目录只负责物理组织；Locomotion 类型当前使用 `GameLogic` 命名空间，与 `Unit` 保持一致。

## 当前最小实现范围（2026-08）

当前实现已进一步收敛：不再保留单薄的 `UnitControlComponent` 和通用 `UnitStimulus` 队列，`Unit` 直接拥有 `LocomotionController` 普通成员。`Unit.Update` 驱动 FSM、生成 `MovementCommand` 的完整 Tick 闭环作为下一步实现目标。

```text
Unit
├── LocomotionController（移动状态和转换决策）
├── MoveComponent（执行 MovementCommand，提供 MovementFacts）
├── AbilitySystemComponent（技能逻辑）
└── AnimationPresenter（表现层，后续接入）
```

输入通过 `Unit.SetMoveIntent`、`Unit.RequestJump` 等受控入口提交；移动执行通过 `Unit.GetMoveIntent` 等语义接口读取，外部不能直接访问 Locomotion 内部属性或设置 `LocomotionState`。目标 Tick 顺序是由 `Unit.Update` 生成本帧 `MovementCommand`，再由 `MoveComponent` 读取并执行。眩晕、僵直和锁定继续由 GAS GameplayEffect/GameplayTag 提供权限结果，不新增平行的控制状态机。

当前暂不实现 `Control`、`Posture`、`Constraints`、`MotionOverride` 等扩展域，也不为每个小对象增加接口、优先级枚举或 Snapshot。等出现真实需求时，再按领域增量加入。
