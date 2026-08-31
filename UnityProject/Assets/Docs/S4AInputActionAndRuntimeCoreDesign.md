# S4-A Input Action 与 Input Runtime Core 详细设计

> 文档状态：代码已实现，等待 Unity 原生 EditMode Test Runner 验收
>
> 前置设计：[S3-B Actor View 与 Movement Runtime Core 详细设计](S3BActorViewAndMovementRuntimeDesign.md)
>
> 本阶段建立键盘 Input Action、TEngine InputModule、GameplayInputSnapshot、GameplayInputRouter 和相机相对移动转换，使外部完成 Actor/View/Camera 组装后可以直接控制角色移动和跳跃；不实现 UI、Rebinding、Hotbar 内容或技能/物品执行。

## 1. 设计目标

S3-B 已经建立从 Actor 统一 Tick 到 CharacterController 的移动链路：

```text
ActorModule.Update(worldDeltaTime)
  -> Actor.Tick(worldDeltaTime)
       -> ASC.Tick(entityDeltaTime)
       -> MovementComponent.Tick(entityDeltaTime)
            -> ICharacterMotorDriver
                 -> CharacterController.Move
```

S4-A 在其上游建立输入链路：

```text
Unity Input System
  -> InputModule
       -> GameplayInputSnapshot
       -> IGameplayInputSink
            -> GameplayInputRouter
                 -> MovementComponent.SetMoveIntent
                 -> MovementComponent.RequestJump
  -> ActorModule.Update
       -> ASC.Tick
       -> Movement.Tick
```

本阶段解决：

1. 键盘 Move、Jump 和 16 个 Hotbar Action 如何形成稳定输入资产。
2. Unity Input System 回调如何转换为不泄漏 CallbackContext 的领域输入数据。
3. 持续 MoveValue 与有序 ButtonEvents 如何在同一帧可靠分发。
4. InputModule 与 GameplayInputRouter 如何在不让 InputModule 依赖 Actor 的前提下协作。
5. 全局暂停如何挂起 Gameplay 输入，同时保留暂停前已存在的技能使用会话。
6. 受控 Actor、ActorView 热替换和相机方向如何保持独立生命周期。
7. InputModule 如何稳定先于 ActorModule 更新，使输入在当前帧生效。

## 2. 前置事实

- 项目已经安装 `com.unity.inputsystem 1.14.2`。
- `ProjectSettings.activeInputHandler` 已设置为 `Both`。
- S4-A 运行时代码只使用新 Input System，旧 Input Manager 仅作为项目兼容模式保留。
- 当前 GameLogic.asmdef 尚未引用 Unity.InputSystem，代码实现时需要加入。
- ActorModule Priority 当前为 0。
- Actor 可以固定持有 MovementComponent，并可以独立绑定、解绑或替换 ActorView。
- MovementComponent 已提供 SetMoveIntent、RequestJump 和 Tick(0) 暂停语义。
- 角色可能在受控关系不变的情况下暂时失去 View 或 Movement Driver。
- 游戏为单机游戏，本阶段只支持一个本地玩家输入消费者。
- 当前没有正式玩家 Spawn、相机、场景组装、Hotbar 或 Rebinding 运行时代码。

## 3. 本阶段范围

### 3.1 包含

- 一个 `.inputactions` 资产。
- Unity 自动生成的 C# Wrapper。
- 单一 `Gameplay` Action Map。
- WASD Move、Space Jump。
- Hotbar01 至 Hotbar16 键盘 Action。
- InputModule TEngine Module。
- InputModule 生命周期、Action 回调和有序事件缓冲。
- GameplayInputSnapshot。
- GameplayButtonAction、GameplayButtonPhase 和 GameplayButtonEvent。
- IGameplayInputSink 单消费者边界。
- GameplayInputSinkBindingHandle 和结构化绑定 Result。
- Gameplay 输入 Suspend/Resume。
- 失焦、解绑、受控 Actor 切换和 Shutdown 的 Cancel 语义。
- GameplayInputRouter。
- Router 对受控 Actor 的绑定、解绑和生命周期。
- IMovementBasisProvider。
- CameraMovementBasisProvider。
- 相机相对 Move Vector2 到世界空间 MoveIntent 的转换。
- MoveIntent 和 JumpRequest 到 MovementComponent 的接入。
- Input System 官方 InputTestFixture EditMode 测试。

### 3.2 不包含

- UI Action Map。
- Rebinding Action Map。
- Interactive Rebind、冲突检测或恢复默认按键。
- Binding Override JSON 和输入持久化。
- 手柄、触摸、鼠标按键或多设备 Control Scheme。
- PlayerInput MonoBehaviour。
- 多个本地玩家、分屏或多套键盘。
- Hotbar 数据模型、槽位内容、拖放或持久化。
- HotbarUseSession。
- AbilitySpecHandle 或 ItemInstanceId 解析。
- 技能或物品激活。
- 移动打断、技能互相打断或输入缓存。
- Jump Buffer、土狼时间、长按跳跃或二段跳。
- Locomotion FSM。
- Animancer。
- 临时测试角色、测试地面、测试相机或自动 Bootstrap。
- 对 main.unity、GameApp 启动流程或现有场景对象的自动修改。
- 新的热更新程序集。

## 4. 总体所有权

所有权和依赖关系固定为：

```text
InputModule : TEngine Module
  owns GameplayInputActions wrapper
  owns current physical input state
  owns ordered button event buffer
  binds optional IGameplayInputSink

GameplayInputRouter : plain C# object, IGameplayInputSink
  references IInputModule
  references IActorModule
  references IMovementBasisProvider
  owns optional ControlledActorId
  owns optional GameplayInputSinkBindingHandle

ActorModule
  owns Actor
    owns MovementComponent
      binds optional CharacterController Driver
```

规则：

- InputModule 不知道 Actor、ASC、Movement、Ability、Item 或 Camera。
- GameplayInputRouter 是唯一同时连接 InputModule、ActorModule 和 MovementBasisProvider 的对象。
- Router 不是第二个 TEngine Module。
- InputModule 不创建 Router、Actor、View、Camera 或场景 GameObject。
- ActorModule 不读取 Unity Input System。
- MovementComponent 不读取原始 Vector2 或 Camera。
- 外部正式流程负责创建 Actor、绑定 View、构造 BasisProvider 和 Router。

## 5. Input System 与项目设置

项目配置要求：

```text
Package: com.unity.inputsystem 1.14.2
Active Input Handling: Both
Input Update Mode: Process Events In Dynamic Update
```

规则：

- CharacterController 继续在普通 Update 链路中推进，不切到 FixedUpdate。
- InputModule 不在运行时覆盖全局 InputSystem.settings.updateMode。
- 如果项目被改为 Fixed Update 输入模式，应视为项目配置错误并在验证阶段发现。
- GameLogic.asmdef 增加对 Unity.InputSystem 程序集的显式引用。
- Combat EditModeTests 增加 Unity.InputSystem 和 Unity.InputSystem.TestFramework 引用。
- 不修改 TEngine 已删除的旧 InputModule Extension，不恢复其代码或 Action Asset。

## 6. GameplayInputActions 资产

生产资产：

```text
GameplayInputActions.inputactions
GameplayInputActions.cs
```

规则：

- `.inputactions` 是输入定义权威。
- `GameplayInputActions.cs` 由 Unity Input System Importer 自动生成。
- 生成类使用 `GameLogic.Combat.Input` 命名空间。
- 自动生成文件不手动编辑。
- Action 和 Binding 使用资产生成的稳定 GUID。
- InputModule 通过生成 Wrapper 创建 InputActionAsset，不通过 ResourceModule 加载 `.inputactions`。
- 当前不定义 UI Map、Rebinding Map 或 Control Scheme。
- 后续新增 Rebinding 时复用现有 Action 和 Binding GUID。

## 7. Gameplay Action Map

资产只包含一个 Action Map：

```text
Gameplay
```

Action 列表：

```text
Move
Jump
Hotbar01
Hotbar02
Hotbar03
Hotbar04
Hotbar05
Hotbar06
Hotbar07
Hotbar08
Hotbar09
Hotbar10
Hotbar11
Hotbar12
Hotbar13
Hotbar14
Hotbar15
Hotbar16
```

规则：

- Move 使用 `Value / Vector2`。
- Move 使用 WASD `2DVector` Composite。
- Jump 和 Hotbar01 至 Hotbar16 使用 `Button`。
- Button 使用默认按下阈值，不增加 Hold、Tap、SlowTap 或 MultiTap Interaction。
- Ability 的瞬发、蓄力、抬起释放和读条策略不能编码到 Input Action Interaction 中。
- 按住时长由 AbilityExecution 或 AbilityTask 使用 entityDeltaTime 推进。

## 8. 默认键盘绑定

默认绑定固定为：

| Action | 绑定 |
|---|---|
| Move/Up | `<Keyboard>/w` |
| Move/Down | `<Keyboard>/s` |
| Move/Left | `<Keyboard>/a` |
| Move/Right | `<Keyboard>/d` |
| Jump | `<Keyboard>/space` |
| Hotbar01 | `<Keyboard>/1` |
| Hotbar02 | `<Keyboard>/2` |
| Hotbar03 | `<Keyboard>/3` |
| Hotbar04 | `<Keyboard>/4` |
| Hotbar05 | `<Keyboard>/5` |
| Hotbar06 | `<Keyboard>/q` |
| Hotbar07 | `<Keyboard>/e` |
| Hotbar08 | `<Keyboard>/r` |
| Hotbar09 | `<Keyboard>/t` |
| Hotbar10 | `<Keyboard>/f` |
| Hotbar11 | `<Keyboard>/g` |
| Hotbar12 | `<Keyboard>/z` |
| Hotbar13 | `<Keyboard>/x` |
| Hotbar14 | `<Keyboard>/c` |
| Hotbar15 | `<Keyboard>/v` |
| Hotbar16 | `<Keyboard>/b` |

规则：

- 数字键绑定主键盘数字行，不绑定 Numpad。
- 首版不提供第二套默认键。
- 键位只决定输入 Action，不决定槽位中的技能或物品。
- 未来 Rebinding 修改 Binding Override，不修改 Action 名或 Hotbar 槽位身份。

## 9. Unity 回调到领域阶段

Unity Input System 回调只更新 InputModule 内部状态：

```text
Move.performed -> 更新当前 MoveValue
Move.canceled  -> MoveValue = Vector2.zero

Button.performed -> 记录物理按下
Button.canceled  -> 记录物理松开或系统取消
```

领域阶段：

```text
Pressed
Released
Canceled
```

语义：

- Pressed：物理按键从未按下跨过按下阈值。
- Released：Gameplay 正常启用时，玩家物理松开已经分发过 Pressed 的按键。
- Canceled：输入会话被系统终止，不代表玩家正常松开。
- Action Map Disable、Sink Unbind、受控 Actor 切换、应用失焦和 Module Shutdown 都可能产生 Canceled。
- 全局暂停使用 Suspend，不把暂停转换为 Canceled。
- InputModule 在主动 Disable Action Map 时必须抑制 Unity 自动产生的 canceled 回调，避免重复领域事件。
- Unity CallbackContext、InputControl、Key 和 InputAction 不得离开 InputModule。

## 10. Move 输入模型

Move 是持续状态，不加入 ButtonEvents：

```text
GameplayInputSnapshot.MoveValue : Vector2
```

规则：

- InputModule 保存当前原始 Vector2。
- WASD 对角输入可以产生 `(1,1)`，InputModule 不在回调中归一化。
- Router 在相机基准转换前将 Vector2 长度 Clamp 到 0 到 1。
- MovementComponent 继续执行水平投影和最终 Clamp，形成防御性边界。
- InputModule 每次正常分发都包含当前 MoveValue，即使值为零。
- 松开全部移动键后 MoveValue 必须归零。
- Move 不产生 Pressed、Released 或 Canceled 领域事件。

## 11. Jump 输入模型

Jump 首版只产生：

```text
GameplayButtonAction.Jump
GameplayButtonPhase.Pressed
```

规则：

- 按下 Space 产生一次 Jump Pressed。
- 持续按住不重复产生。
- 松开 Space 不产生 Released。
- 系统取消 Jump 不产生 Canceled。
- 暂停期间的 Jump Pressed 直接丢弃，恢复时不补发。
- InputModule 不实现跳跃缓存、长按跳跃或 Grounded 判断。
- Router 将 Jump Pressed 转换为 MovementComponent.RequestJump。

## 12. Hotbar 输入模型

每个 Hotbar Action 都可以产生：

```text
Pressed
Released
Canceled
```

这组事实支持后续业务：

```text
按下立即释放         -> Pressed
按下开始准备或蓄力   -> Pressed
玩家正常松开         -> Released
达到最大蓄力自动释放 -> Ability 自己计时
输入生命周期被终止   -> Canceled
```

规则：

- InputModule 不计算 HeldDuration。
- InputModule 不每帧发送 Held。
- InputModule 不判断槽位是否为空。
- InputModule 不解析 AbilitySpecHandle 或 ItemInstanceId。
- 同时按下多个 Hotbar 键时，按 Input System 回调顺序全部记录。
- 是否允许多个 Session 或排他技能由后续 Hotbar/GAS 层决定。

## 13. GameplayButtonAction

固定枚举包含：

```text
Jump
Hotbar01 ... Hotbar16
```

规则：

- Move 不放入该枚举。
- 枚举表示领域 Action，不表示键盘 Key。
- 后续 Rebinding 不改变枚举值。
- 未知 Action 值属于输入缓冲内部不变量错误。
- 本阶段不增加泛化字符串 ActionId。

## 14. GameplayButtonEvent

概念结构：

```csharp
internal readonly struct GameplayButtonEvent
{
    GameplayButtonAction Action { get; }
    GameplayButtonPhase Phase { get; }
}
```

规则：

- Event 是不可变值类型。
- 不包含时间戳、帧号、按住时长或 Unity CallbackContext。
- 不包含 ActorId、AbilitySpecHandle、ItemInstanceId 或请求上下文。
- List 中的位置就是本帧事件顺序，不额外保存 Sequence。
- Action/Phase 非法组合属于不变量错误，例如 Jump Released。

## 15. GameplayInputSnapshot

概念结构：

```csharp
internal readonly struct GameplayInputSnapshot
{
    Vector2 MoveValue { get; }
    IReadOnlyList<GameplayButtonEvent> ButtonEvents { get; }
}
```

规则：

- Snapshot 只在当前 Sink 分发期间有效。
- ButtonEvents 可以引用 InputModule 的复用缓冲区。
- Sink 不得保存 ButtonEvents 引用供后续帧访问。
- InputModule 不为每帧 Snapshot 分配新 List 或数组。
- 分发结束后清空 ButtonEvents，保留当前物理 MoveValue。
- 没有 Sink 时离散事件在本帧结束时丢弃，不等待未来 Sink。

## 16. 有序事件缓冲

Button 事件必须使用有序缓冲，不使用每个 Action 一个布尔位替代事件队列。

原因：

```text
同一帧 Pressed -> Released
同一帧 Hotbar01 Pressed -> Hotbar02 Pressed
同一帧多个系统取消
```

都需要保持原始顺序。

规则：

- Unity 回调只 Append 领域事件或更新物理状态。
- InputModule.Update 是唯一向 Sink 分发的位置。
- 分发期间不允许回调直接操作 Actor、Movement 或 ASC。
- Sink 分发异常直接向上暴露。
- ButtonEvents 必须在 finally 中清空，避免下一帧重放。
- 缓冲区可以保留 Capacity，避免每帧 GC。

## 17. IInputModule 边界

概念接口：

```text
IsActive
IsGameplaySuspended
Priority

BindGameplaySink(sink)
UnbindGameplaySink(handle)

SuspendGameplayInput()
ResumeGameplayInput()
```

规则：

- 外部通过 GameModule.Input 获取 IInputModule。
- 外部不能获得 GameplayInputActions Wrapper 或 InputActionAsset。
- IInputModule 不暴露 Unity InputAction。
- Suspend/Resume 首版只支持一个正式全局暂停协调来源，不做多来源引用计数。
- 重复 Suspend 或重复 Resume 是幂等操作。
- InputModule 不提供按键重绑定 API。

## 18. InputModule 生命周期

InputModule 生命周期：

```text
Constructed
  -> OnInit
       -> Active
  -> Shutdown
```

OnInit：

```text
1. 创建 GameplayInputActions Wrapper
2. 注册 Move、Jump 和 Hotbar01-16 回调
3. 注册应用失焦所需回调
4. 启用 Gameplay Action Map
5. 发布 Active
```

Shutdown：

```text
1. 停止接受新 Sink 和控制命令
2. 向当前 Sink 分发零 Move 和 Hotbar Canceled
3. 解除 Sink Binding
4. 抑制 Unity canceled 转换并 Disable Gameplay Map
5. 解除全部 Action 和焦点回调
6. Dispose Wrapper
7. 清空缓冲和物理状态
8. 进入 Shutdown
```

规则：

- Shutdown 保持幂等。
- OnInit 失败必须逆序解除已经完成的注册和资源。
- 初始化失败后 Module 不可再次 OnInit。
- 不使用静态 Wrapper、静态 InputAction 或静态 Sink。
- Domain Reload 后不能留下旧回调。

## 19. Module 更新顺序

TEngine Priority 越高越先执行：

```text
InputModule.Priority = 100
ActorModule.Priority = 0
```

完整帧顺序：

```text
Unity Input System Dynamic Update
  -> Action 回调写入 InputModule

ModuleSystem.Update
  -> InputModule.Update
       -> Snapshot
       -> GameplayInputRouter
            -> SetMoveIntent / RequestJump
  -> ActorModule.Update
       -> ASC.Tick
       -> Movement.Tick
```

规则：

- 本帧输入在本帧 Actor Tick 生效。
- 不依赖 InputModule 与 ActorModule 的创建顺序。
- InputModule 不使用 elapseSeconds 计算输入或技能时间。
- InputModule 不使用 realElapseSeconds 计算按住时长。
- 即使 elapseSeconds 为 0，InputModule 仍维护物理键盘状态。
- 全局暂停是否挂起 Gameplay 输入由显式 Suspend API 决定，不通过 deltaTime 自动推断。

## 20. IGameplayInputSink

InputModule 同时最多绑定一个 Sink：

```text
IGameplayInputSink
  -> Consume(GameplayInputSnapshot)
```

规则：

- InputModule 通过显式 Sink 调用分发，不使用公共 C# event。
- Sink 回调只发生在 InputModule.Update 或显式生命周期清理流程中。
- InputModule 不检查 Sink 的具体类型。
- GameplayInputRouter 是当前正式 Sink 实现。
- 测试可以使用 Fake Sink 记录 Snapshot。
- 没有 Sink 时仍读取键盘，但丢弃离散事件。

## 21. GameplayInputSinkBindingHandle

每次成功 Sink Binding 使用独立 Handle：

```text
GameplayInputSinkBindingHandle
  LocalValue
```

规则：

- InputModule 是全局唯一模块，因此 Handle 不增加 OwnerId。
- 使用独立结构体，不复用 ActorView、MovementLock 或 GAS Handle。
- default Handle 无效。
- LocalValue 从 1 开始单调递增。
- 绑定成功发布后才消耗候选 LocalValue。
- 已释放 LocalValue 永不复用。
- 溢出返回结构化失败。
- 旧 Handle 不能解绑后续新 Sink。

## 22. Sink Bind

BindGameplaySink 流程：

```text
1. 校验 Module Active
2. 校验 Sink 非空
3. 校验当前没有 Sink
4. 校验 Handle 未溢出
5. 构造候选 Handle
6. 清除尚未分发的旧离散事件
7. 将当前已按住按键标记为需松开后才能重新 Pressed
8. 发布 Sink 和 Handle
9. 消耗 LocalValue
```

规则：

- 普通 Bind 不隐式替换当前 Sink。
- 绑定时已经按住的 Jump 或 Hotbar 不补发 Pressed。
- Move 在下一次正常分发时使用当前物理状态。
- 失败不消耗 Handle。
- 本阶段不增加 ReplaceGameplaySink。

## 23. Sink Unbind

UnbindGameplaySink 流程：

```text
1. 校验 Module Active
2. 校验 Handle 有效且等于当前 Handle
3. 构造清理 Snapshot
     MoveValue = zero
     已分发仍按住的 Hotbar -> Canceled
4. 向旧 Sink 分发清理 Snapshot
5. 清除 Sink 和 Handle
6. 清除离散事件
7. 当前按住键进入抑制状态，松开后才允许新 Pressed
```

规则：

- Unbind 即使发生在 Suspended 状态也必须完成取消清理。
- Jump 不生成 Canceled。
- 清理 Snapshot 必须在 Sink 关系仍有效时分发。
- Sink 抛出异常时，InputModule 仍在 finally 中清除 Binding，然后重新抛出。
- 旧 Handle 返回 BindingHandleMismatch，不影响当前 Sink。

## 24. Sink Result

预期错误至少区分：

```text
ModuleNotActive
InvalidSink
SinkAlreadyBound
InvalidBindingHandle
BindingNotFound
BindingHandleMismatch
BindingHandleOverflow
```

规则：

- 可预期拒绝使用 Result，不使用异常。
- 成功 Bind Result 返回有效 Handle。
- 成功 Unbind Result 不保留已释放 Sink。
- 内部 Handle 计数重复或 Binding 状态自相矛盾属于不变量错误。

## 25. Gameplay Suspend

全局暂停使用：

```text
SuspendGameplayInput()
ResumeGameplayInput()
```

Suspend 后：

- Action Map 保持 Enable。
- InputModule 继续更新物理 MoveValue 和 Button Held 状态。
- 不向 GameplayInputRouter 发送普通 Snapshot。
- 不发送新的 Move、JumpPressed 或 HotbarPressed。
- 不把已存在 Hotbar 会话转换为 Canceled。
- 暂停前已经提交到 Movement 的 JumpRequest 由 Movement.Tick(0) 原地保留。

规则：

- Suspend 调用时尚未分发的普通离散事件直接丢弃。
- 暂停不通过 Gameplay Action Map Disable 实现。
- 暂停不通过 elapseSeconds 等于零自动推断。
- 打开背包或普通设置不调用 Suspend，战斗输入继续生效。

## 26. Resume 协调

Resume 后第一帧：

- Move 使用当前物理键盘状态。
- 暂停期间按下的 Jump 不补发。
- 暂停期间新按下并仍按住的 Hotbar 不补发 Pressed，必须先松开再重新按下。
- 暂停前已分发 Pressed 且恢复时仍按住的 Hotbar 不产生新事件，原会话继续。
- 暂停前已分发 Pressed、暂停期间已经松开的 Hotbar，在恢复时补发一次 Released。
- 暂停期间完整发生 Pressed 和 Released 的新 Hotbar 输入全部丢弃。

目的：

```text
暂停不能取消当前技能
恢复不能触发暂停期间新按下的技能
暂停期间松开的旧蓄力键不能让 Session 永久卡住
```

## 27. Cancel 与应用失焦

以下情况使用 Canceled，不使用 Suspend：

- Sink Unbind。
- 受控 Actor 切换。
- InputModule Shutdown。
- Gameplay Map 因非暂停原因被 Disable。
- Keyboard 设备移除或 Input System 重置输入状态。
- 应用失去焦点。

规则：

- Cancel Snapshot 包含零 MoveValue。
- 只取消已经向当前 Sink 分发过 Pressed 且尚未 Released/Canceled 的 Hotbar。
- 未向 Sink 分发的物理按键不产生 Canceled。
- 焦点恢复时当前仍按住的键不能补发 Pressed，必须松开后重新按下。
- Jump 不建立长期会话，因此不生成 Canceled。

## 28. GameplayInputRouter 职责

GameplayInputRouter 负责：

- 实现 IGameplayInputSink。
- 管理一个可选 ControlledActorId。
- 管理自己在 InputModule 中的 SinkBindingHandle。
- 每帧解析 Active Actor。
- 将 Move Vector2 转为世界空间 MoveIntent。
- 将 Jump Pressed 转为 RequestJump。
- 处理 Actor/View/Driver 暂时失效。
- Unbind 时向旧 Actor 写入零 MoveIntent。

不负责：

- 创建或销毁 Actor。
- 加载或绑定 ActorView。
- 读取 Camera.main。
- 读取 InputAction。
- 计算 Ability 蓄力或读条时间。
- 解析 Hotbar 内容。
- 激活 Ability 或使用 Item。
- 判断 Movement Lock、Grounded 或跳跃合法性。

## 29. Router 创建与生命周期

概念创建依赖：

```text
IInputModule
IActorModule
IMovementBasisProvider
```

生命周期：

```text
Active, no controlled actor
  -> BindControlledActor
       -> Active, bound
  -> UnbindControlledActor
       -> Active, no controlled actor
  -> Shutdown
```

规则：

- Router 是普通 C# 对象，不继承 MonoBehaviour 或 TEngine Module。
- 创建时依赖都必须非空。
- Router 保存 InputModule 返回的 SinkBindingHandle。
- Shutdown 时如果仍有 Sink Binding，先执行 Unbind。
- Shutdown 保持幂等。
- Shutdown 后不能重新绑定 Actor。

## 30. Controlled Actor Bind

BindControlledActor(actorId) 要求：

- Router Active。
- ActorId 有效。
- Actor 存在且 Active。
- Actor 固定拥有 MovementComponent。
- Router 当前没有 ControlledActor。
- Router 当前没有遗留 Sink Binding。

不要求：

- Actor 当前存在 View。
- Movement Driver 当前有效。
- Actor 当前 Grounded。

成功流程：

```text
1. 验证 Actor 和 Movement
2. 发布 ControlledActorId
3. 将 Router 绑定为 InputModule Sink
4. 保存 SinkBindingHandle
```

绑定 Sink 失败时必须回滚 ControlledActorId。

## 31. Controlled Actor Unbind

UnbindControlledActor 流程：

```text
1. 保留旧 ControlledActorId
2. InputModule.UnbindGameplaySink(handle)
3. InputModule 清理 Snapshot 仍由 Router 路由到旧 Actor
4. 清除 SinkBindingHandle
5. 清除 ControlledActorId
```

规则：

- 必须先取消 Input Sink，再清除 ActorId。
- 普通角色切换使用显式 Unbind 后再 Bind，不提供隐式 Replace。
- 正式 DestroyActor 前先 UnbindControlledActor。
- 如果 Actor 已被外部意外销毁，仍允许 Unbind 清除 Input Sink。
- 当前按住键在新 Actor 绑定后不会自动继承。

## 32. Actor 与 View 生命周期

Router 绑定 ActorId，不绑定 ActorView：

```text
ActorView Replace
  -> ActorId 不变
  -> Router 不变
  -> 下一帧继续控制新 Driver

ActorView Destroy / Unbind
  -> ActorId 不变
  -> Router 保留控制关系
  -> Movement 命令返回 DriverNotBound
  -> 新 View 绑定后恢复
```

规则：

- View 暂时缺失不取消 Hotbar 输入事实。
- Router 不主动重新绑定 View。
- 如果 ControlledActor 查询失败，Router 清除 ControlledActorId 并丢弃当前 Snapshot。
- 意外失去 Actor 后 Sink Binding 保留到显式 Unbind 或 Router Shutdown，以便完成输入模块清理。
- 绑定新 Actor 前必须先清除旧 Sink Binding。

## 33. IMovementBasisProvider

概念接口：

```text
TryGetBasis(out Vector3 forward, out Vector3 right)
```

规则：

- Provider 只提供方向，不提供 Camera、Transform 或 GameObject 给 Router。
- 返回 false 表示基准暂时不可用，是可预期场景状态。
- 返回 true 时 Forward 和 Right 必须为有限值。
- Router 不保存上一次有效 Basis 作为兜底。
- 正式相机系统以后可以替换 Provider，而不修改 InputModule 或 Movement。

## 34. CameraMovementBasisProvider

首版适配器：

```text
CameraMovementBasisProvider
  -> references Transform
  -> TryGetBasis(transform.forward, transform.right)
```

规则：

- Provider 是普通 C# 适配器，不额外挂 MonoBehaviour。
- 外部手动传入 Camera Transform。
- 不调用 Camera.main。
- Transform 被销毁时返回 false。
- Provider 不投影、归一化或转换输入，数学处理属于 Router。
- Provider 不控制 Camera 位置或旋转。

## 35. 相机相对移动转换

输入：

```text
MoveValue = (x, y)
Basis Forward / Right
World Up = Vector3.up
```

转换：

```text
1. Clamp MoveValue magnitude to 1
2. Project Forward onto horizontal plane
3. Project Right onto horizontal plane
4. Rebuild an orthonormal horizontal basis
5. worldIntent = right * x + forward * y
6. Clamp worldIntent magnitude to 1
7. Movement.SetMoveIntent(worldIntent)
```

规则：

- 相机 Pitch 不改变移动速度。
- 相机 Roll 不倾斜角色移动平面。
- 正常情况下使用水平 Forward 推导正交 Right。
- Camera 垂直向下导致 Forward 退化时，使用水平 Right 推导 Forward。
- Forward 和 Right 都退化时 Provider Basis 不可用，本帧写入零 MoveIntent。
- Provider 返回 false 时写入零 MoveIntent。
- Provider 返回 true 但包含 NaN/Infinity 属于不变量错误。
- Router 不直接旋转 ActorView，MovementComponent 根据世界 MoveIntent 处理默认朝向。

## 36. Snapshot 路由顺序

Router 每次 Consume 固定执行：

```text
1. 查询 ControlledActor
2. 计算并写入 MoveIntent
3. 按 ButtonEvents 顺序处理
4. Jump Pressed -> Movement.RequestJump
5. Hotbar01-16 -> 当前阶段忽略
```

规则：

- Move 在 Jump 前写入。
- Router 每帧写 MoveIntent，包括零值。
- Translation Lock 存在时仍写入真实玩家意图。
- 同帧多个 Jump Pressed 最终由 MovementComponent 合并为一个请求。
- Router 不提前读取 Grounded 或 Movement Lock。
- Router 不把 Hotbar Event 转为日志、公共事件或空 Hotbar 对象。

## 37. Movement Result 处理

可预期结果：

| Movement Result | Router 行为 |
|---|---|
| Success | 正常继续 |
| DriverNotBound | 忽略本帧命令，保留 Actor 控制关系 |
| JumpDisabled | 忽略 Jump Pressed |

不变量错误：

- Router 刚解析到 Active Actor，但 MovementComponent 已 Shutdown。
- 转换后的 MoveIntent 包含 NaN 或 Infinity。
- Movement 返回 InvalidMoveIntent。
- Snapshot 包含未知 Action、Phase 或非法组合。

规则：

- Router 不把 DriverNotBound 转成 Actor Unbind。
- View 重新绑定后下一帧自动恢复移动输入。
- Movement Lock 的拒绝和消费继续由 MovementComponent Tick 决定。

## 38. Hotbar 延后边界

S4-A 中：

- Input Action 资产包含完整 Hotbar01 至 Hotbar16。
- InputModule 生成并测试全部 Pressed、Released、Canceled。
- Snapshot 保留完整有序 Hotbar Event。
- GameplayInputRouter 当前忽略 Hotbar Event。

S4-A 不增加：

- IHotbarInputSink。
- HotbarSystem 空实现。
- Hotbar Event 公共委托。
- Slot 到 Ability/Item 的占位映射。
- HotbarUseSession。

下一阶段开始 Hotbar 时，再根据真实消费者扩展 Router，不预先制造空接口。

## 39. Router Result

预期错误至少区分：

```text
RouterNotActive
InvalidActorId
ActorNotFound
ActorNotActive
MovementComponentMissing
ActorAlreadyBound
InputSinkBindFailed
ControlledActorNotBound
InputSinkUnbindFailed
```

规则：

- 可预期绑定和生命周期拒绝使用 Result。
- ActorView 或 Driver 暂时缺失不作为 BindControlledActor 失败。
- InputModule 的底层绑定错误可以作为嵌套错误保留，便于测试定位。
- 数学非法值和内部状态矛盾直接抛出异常。

## 40. GameModule 接入

GameModule 增加：

```text
internal static IInputModule Input
```

规则：

- 使用现有 GameModule.Get<T>() 缓存模式。
- GameModule.Shutdown 清空 Input 缓存引用。
- 外部不直接调用 ModuleSystem.GetModule<IInputModule>()。
- InputModule 与 IInputModule 保持同命名空间和 TEngine 自动解析命名规则。
- GameApp 不在本阶段创建 Router、Actor 或测试场景对象。

## 41. 生产文件规划

```text
Assets/GameScripts/HotFix/GameLogic/Module/CombatModule/
  InputModule/
    IInputModule.cs
    InputModule.cs
    GameplayInputActions.inputactions
    GameplayInputActions.cs
    GameplayInputSnapshot.cs
    GameplayButtonEvent.cs
    GameplayInputSinkBindingHandle.cs
    GameplayInputResult.cs
    IGameplayInputSink.cs
    GameplayInputRouter.cs
    GameplayInputRouterResult.cs
    IMovementBasisProvider.cs
    CameraMovementBasisProvider.cs
```

实现时可以在不改变职责的前提下合并过小 Result 文件，但不能将 Input 代码放入 ActorModule 或 Movement 目录。

## 42. 命名空间与程序集

全部输入代码使用：

```csharp
namespace GameLogic.Combat.Input
```

不增加：

```text
GameLogic.Combat.Input.Actions
GameLogic.Combat.Input.Runtime
GameLogic.Combat.Input.Router
```

规则：

- 继续使用 GameLogic 热更新程序集。
- 不创建独立 Input 热更新程序集。
- 文件夹负责物理组织，不扩张命名空间层级。
- 自动生成 Wrapper 也使用相同命名空间。

## 43. 测试文件规划

```text
Assets/Tests/EditMode/Combat/Input/
  GameplayInputActionsTests.cs
  InputModuleTests.cs
  InputModuleSuspensionTests.cs
  GameplayInputSinkBindingTests.cs
  GameplayInputRouterTests.cs
  MovementBasisProviderTests.cs
```

测试可以按现有组织方式合并文件，但必须覆盖以下语义。

## 44. Action Asset 测试

| 用例 | 期望 |
|---|---|
| Action Map 数量 | 只有 Gameplay |
| Action 总数 | Move、Jump、Hotbar01-16 |
| Move 类型 | Value / Vector2 |
| Move Composite | W/A/S/D 正确映射 |
| Jump | Space |
| Hotbar01-16 | 与确认键位逐一一致 |
| UI Map | 不存在 |
| Rebinding Map | 不存在 |
| Hold/Tap Interaction | 不存在 |
| Wrapper | 可以构造、Enable、Disable 和 Dispose |

## 45. InputModule 测试

使用 Unity.InputSystem.TestFramework.InputTestFixture 和虚拟 Keyboard：

| 用例 | 期望 |
|---|---|
| W/A/S/D | MoveValue 正确 |
| 对角按键 | 原始 Vector2 保留，Router 后续 Clamp |
| 全部松开 | MoveValue 为零 |
| Jump Press | 只产生一次 Pressed |
| Jump Hold | 不重复 |
| Jump Release | 不产生 Event |
| Hotbar 每个键 | 映射到正确 Action |
| Hotbar Release | Released |
| 同帧 Press/Release | 顺序保留 |
| 多 Hotbar 同帧 | 回调顺序保留 |
| 无 Sink | 离散事件当帧丢弃 |
| Sink 抛异常 | Buffer finally 清理后异常继续传播 |
| Shutdown | Disable、解除回调、Dispose 且幂等 |

## 46. Sink Binding 测试

| 用例 | 期望 |
|---|---|
| default Handle | 无效 |
| 首次 Bind | 返回有效 Handle |
| 重复 Bind | SinkAlreadyBound |
| Unbind | 零 Move 和必要 Canceled 后清理 |
| 旧 Handle | 不能解绑新 Sink |
| Bind 时键已按住 | 不补发 Pressed |
| Unbind 时键按住但未分发 | 不产生 Canceled |
| Unbind 时 Hotbar 已分发 | 产生一次 Canceled |
| Handle 溢出 | 结构化失败且不修改绑定 |
| Module Shutdown | 使用相同取消路径 |

## 47. Suspend/Resume 测试

| 用例 | 期望 |
|---|---|
| Suspend | Action Map 保持 Enabled |
| 暂停期间 Move | 不向 Sink 分发 |
| 恢复后 Move 仍按住 | 第一帧使用当前值 |
| 暂停期间 Jump | 恢复不补发 |
| 暂停期间新 Hotbar Press | 恢复不补发 |
| 新 Hotbar 一直按住 | 松开前不能产生 Pressed |
| 暂停前 Hotbar 已 Press | Suspend 不 Canceled |
| 暂停期间松开旧 Hotbar | Resume 补发 Released |
| 暂停前后一直按住 | 不产生第二次 Pressed |
| 重复 Suspend/Resume | 幂等 |
| 失焦 | 使用 Canceled，不使用 Suspend |

## 48. Router 与 Basis 测试

| 用例 | 期望 |
|---|---|
| 无效 ActorId | 拒绝 Bind |
| Actor 不存在 | ActorNotFound |
| Actor 无 Movement | MovementComponentMissing |
| Actor 无 View | 允许 Bind |
| Router 重复 Bind | ActorAlreadyBound |
| Unbind | Input Sink 先取消，再清 ActorId |
| Shutdown | 自动 Unbind 且幂等 |
| View Replace | ControlledActorId 不变 |
| DriverNotBound | 忽略命令且绑定保留 |
| Basis Forward/Right | 世界方向正确 |
| 相机 Pitch | 水平速度不变 |
| 对角输入 | 世界方向长度不超过 1 |
| 模拟量输入 | 大小保留 |
| 垂直相机 | 使用 Right 推导 Forward |
| Provider false | 写零 MoveIntent |
| Provider NaN/Infinity | 暴露不变量错误 |
| Jump Pressed | 调用 RequestJump |
| Hotbar Event | 当前阶段无 Gameplay 行为 |

## 49. 回归与构建验证

- 现有 427 项独立 EditMode 回归继续通过。
- 新增 Input EditMode 测试全部通过。
- GameLogic.csproj 严格编译为 0 warning、0 error。
- Combat EditModeTests 严格编译为 0 warning、0 error。
- Unity Editor 刷新 GameplayInputActions Wrapper 后无脚本编译错误。
- Unity 原生 EditMode Test Runner 执行 InputTestFixture 测试并记录结果。
- 现有 S3-B PlayMode 测试继续编译通过。
- 本阶段不新增生产测试场景或自动 PlayMode Bootstrap。
- 若 Unity Editor 被现有会话占用而无法自动运行 Test Runner，交付时必须明确未完成的原生验证项。

## 50. 验收标准

- 项目使用 `.inputactions` 资产和自动生成 C# Wrapper。
- 资产只有 Gameplay Action Map。
- Move、Jump 和 Hotbar01 至 Hotbar16 的默认键位完全符合确认表。
- InputModule 是 TEngine Module，且不依赖 Actor、ASC、Movement 或 Camera。
- Unity CallbackContext 不离开 InputModule。
- Move 使用持续状态，Button 使用有序领域事件。
- Pressed、Released 和 Canceled 语义明确且不会重复。
- 暂停不 Disable Action Map、不取消暂停前会话，恢复状态正确协调。
- Sink Binding Handle 可以拒绝旧解绑。
- Router 自己管理 Input Sink Handle 和 ControlledActorId。
- View 替换或暂时缺失不破坏 Actor 控制关系。
- 相机相对转换不受 Pitch 影响，退化方向有确定处理。
- 输入在 ActorModule Tick 前同帧写入 MoveIntent 和 JumpRequest。
- Hotbar 输入事实完整，但本阶段不执行技能或物品。
- 不引入 UI、Rebinding、HotbarSystem、技能打断、Locomotion FSM、Animancer 或临时测试场景。

## 51. 已确认规则汇总

1. 下一阶段命名为 S4-A Input Action 与 Input Runtime Core。
2. 完成 InputModule 和 Router 后，外部手动组装 Actor/View/Camera 即可实操移动和跳跃。
3. InputModule 是 TEngine Module，但不知道 Actor、ASC、技能或物品。
4. GameplayInputRouter 是普通 C# Sink，负责连接 InputModule 与 ActorModule。
5. 当前只创建 Gameplay Action Map，不创建 UI 或 Rebinding Action Map。
6. Rebinding 是未来输入上下文，不是当前 Action Map。
7. 使用 `.inputactions` 资产和 Unity 自动生成 C# Wrapper。
8. 正式 Hotbar 槽位数量从 14 调整为 16。
9. Hotbar01 至 Hotbar16 默认键位依次为 1、2、3、4、5、Q、E、R、T、F、G、Z、X、C、V、B。
10. Move 使用 WASD Vector2，Jump 使用 Space。
11. Move 是持续状态，Jump 只产生 Pressed。
12. Hotbar 产生 Pressed、Released 和 Canceled。
13. InputModule 不计算 HeldDuration，技能时间由 Ability 使用 entityDeltaTime 推进。
14. Button Event 使用有序队列，同帧 Pressed/Released 不能丢失顺序。
15. Snapshot 不暴露 Unity Input System 回调对象或控件。
16. InputModule 同时最多绑定一个 IGameplayInputSink。
17. Sink Binding 使用独立单调 Handle，旧 Handle 不能解绑新 Sink。
18. InputModule Priority 为 100，ActorModule Priority 为 0。
19. Input System 使用 Dynamic Update，本帧输入在本帧 Actor Tick 生效。
20. 全局暂停使用 Suspend，不 Disable Gameplay Action Map。
21. 暂停期间继续采集物理状态，但不分发新 Gameplay 命令。
22. 暂停前已按下的 Hotbar 不被取消，暂停期间松开则恢复时补发 Released。
23. 暂停期间新按下的 Hotbar 和 Jump 恢复时不补发。
24. 应用失焦、Sink Unbind、Actor 切换和 Shutdown 使用 Canceled。
25. Router 自己保存 InputModule 返回的 SinkBindingHandle。
26. BindControlledActor 要求 Active Actor 和 MovementComponent，但不要求 View 或 Driver。
27. 更换受控 Actor 使用显式 Unbind 后 Bind，不提供隐式 Replace。
28. Router 绑定 ActorId，不绑定 ActorView；View Replace 不影响控制关系。
29. IMovementBasisProvider 提供 Forward/Right，Router 不直接调用 Camera.main。
30. CameraMovementBasisProvider 是持有 Transform 的普通 C# 适配器。
31. Router 负责水平投影、正交化、相机垂直退化和世界 MoveIntent 转换。
32. Translation Lock 不阻止 Router 更新真实 MoveIntent。
33. DriverNotBound 和 JumpDisabled 是可预期状态，不解除控制关系。
34. Hotbar 输入在 S4-A 完整生成和测试，但 Router 暂时忽略，不增加空 Hotbar 接口。
35. 本阶段不添加临时场景、角色、地面、相机或自动 Bootstrap。
36. 文件位于 CombatModule/InputModule，命名空间固定为 GameLogic.Combat.Input。
37. 测试使用官方 InputTestFixture 和虚拟 Keyboard，不依赖真实键盘或场景。
38. 当前不拆分程序集，不进入 UI、Rebinding、Hotbar 行为、打断、FSM 或动画。

以上规则已经逐项讨论并确认。本文档是 S4-A 代码实现和验收的唯一阶段基线。

## 52. 实现记录

实现日期：2026-07-30。

已完成：

- 创建 `GameplayInputActions.inputactions`，包含唯一的 Gameplay Map、Move、Jump 和 Hotbar01 至 Hotbar16。
- Input Action Importer 已启用自动 Wrapper 生成，类名和命名空间分别为 `GameplayInputActions` 与 `GameLogic.Combat.Input`。
- 实现 InputModule、领域输入快照、有序 Button Event、单 Sink Binding Handle、Suspend/Resume、失焦和设备移除清理。
- 实现 GameplayInputRouter、ControlledActor 生命周期、相机相对移动转换和 CameraMovementBasisProvider。
- `GameModule.Input`、GameLogic InputSystem 引用和 Combat EditModeTests InputSystem 测试引用已经接入。
- 新增 29 个 Input EditMode 测试用例，覆盖 Action、按键、绑定、暂停、失焦、Router 和 Basis 核心规则。
- `GameLogic.csproj` 编译通过，新增生产代码无编译错误；现有 `UIBase.cs` 仍有一项与本阶段无关的 nullable warning。
- `GameLogic.Combat.EditModeTests.csproj` 以 warning-as-error 编译通过，结果为 0 warning、0 error。

待 Unity Editor 验收：

- 当前已打开的 Unity Editor 未刷新本阶段文件，因此 Input Action Importer 尚未重写 Wrapper；仓库内保留兼容生成 API 的过渡 Wrapper，下一次正常 Asset Refresh 将由 Importer 按 `.inputactions` 权威内容覆盖。
- 当前环境未连接可用的 Unity Test Runner 自动化入口，29 个新增用例已完成编译但尚未在 Unity 原生 EditMode Runner 中执行。
- Unity 刷新后需要确认脚本导入无错误，并执行完整 Combat EditMode 回归与现有 S3-B PlayMode 编译回归。

## 53. PlayerInputComponent 重构决策

本节是当前 Input 与 Movement 接入基线，取代本文前面 GameplayInputRouter、PlayerInputController、ControlledActorId、Sink Binding Handle、GameplayInputResult、固定 Movement、Jump、Driver 和 Movement Result 的对应设计。

### 53.1 InputModule 收缩

- InputModule 继续只负责 Unity Input System、原始 MoveValue、ButtonEvents、暂停、失焦和设备移除状态，不依赖 Actor、Movement 或 Camera。
- InputModule 同时只绑定一个 `IGameplayInputSink`。
- 绑定接口收缩为 `BindGameplaySink(IGameplayInputSink sink)` 和 `UnbindGameplaySink(IGameplayInputSink sink)`，均返回 void。
- null、重复绑定和解绑错误 Sink 属于逻辑错误，直接抛异常；删除 GameplayInputResult、GameplayInputError 和 GameplayInputSinkBindingHandle。
- 删除 IsActive、IsGameplaySuspended 和 Priority 接口查询；Priority 仍由 InputModule 实现固定为 100。
- 删除 initializationAttempted、Active、Shutdown、Dispatching 和 BindingId 状态，不为 ModuleSystem 的非法生命周期调用或递归分发兜底。
- 保留 GameplaySuspended、ignoreActionCallbacks、ApplicationFocus 和按键会话字段，因为它们描述真实输入行为。
- Unbind 仍向当前 Sink 分发零 MoveValue 和必要的 Canceled，再清除 Sink。

### 53.2 PlayerInputComponent 所有权

- `PlayerInputComponent` 位于 `GameLogic/Combat/Input`，属于业务逻辑组件，不是 ActorModule 默认组件。
- PlayerInputComponent 继承 ActorComponent，实现 `IAwake<IMovementBasisProvider>` 和 `IGameplayInputSink`。
- 玩家组装入口先添加 MovementComponent，再显式添加 PlayerInputComponent；ActorModule 和 Actor 不引用 PlayerInputComponent。
- Awake 保存 IMovementBasisProvider，通过 `GameModule.Input` 获取 IInputModule，并把自身绑定为唯一 Gameplay Sink。
- Consume 每次通过 Owner 精确查询当前 MovementComponent，不缓存 MovementComponent 或 ActorId。
- 移除 PlayerInputComponent 时调用 `UnbindGameplaySink(this)`；InputModule 的清理 Snapshot 在 Owner 仍有效时把 MoveIntent 归零。
- 切换受控 Actor 使用“旧 Actor Remove PlayerInputComponent，再向新 Actor Add PlayerInputComponent”，不增加独立 Controller 或 Replace API。
- 当前 PlayerInputComponent 只处理 MoveValue，Jump 和 Hotbar ButtonEvents 暂不产生 Gameplay 行为。

### 53.3 相机相对移动

- 原始 MoveValue 先限制到单位圆，保留摇杆模拟量并避免键盘斜向加速。
- 相机 Forward 和 Right 由 IMovementBasisProvider 提供，PlayerInputComponent 将其投影到世界水平面。
- Forward 有效时以 Forward 重建 Right；Forward 退化但 Right 有效时以 Right 重建 Forward。
- 两个水平基准都退化或 Provider 返回 false 时，本帧写入 Vector3.zero，不缓存上一帧基准。
- 世界意图由 `right * move.x + forward * move.y` 组成，并再次限制到单位球。
- InputModule Priority 100 先分发 Snapshot，ActorModule Priority 0 随后驱动 MovementComponent，因此输入在同一帧生效。

## 54. S4-C 镜头输入扩展

本节取代本文档中“Gameplay Map 只有 Move、Jump 和 Hotbar01 至 Hotbar16”
以及“InputModule 不处理 Camera 原始输入”的旧范围描述。

- Gameplay Map 增加 Look、CameraZoom、CameraView 和 CameraActor。
- InputModule 只采集并分发原始鼠标状态，仍不依赖 CameraModule 或 Cinemachine。
- GameplayInputSnapshot 增加 LookDelta、ScrollDelta、CameraViewHeld 和 CameraActorHeld。
- PlayerInputComponent 在 Owner 组合了 ThirdPersonCameraComponent 时转发镜头输入；无该组件时原 Movement 链路保持不变。
- 暂停、失焦、解绑、鼠标设备移除和 Shutdown 会清除镜头拖动状态。
- 具体镜头行为与实现记录见 [S4-C CameraModule 与第三人称镜头](S4CCameraModuleAndThirdPersonCameraDesign.md)。
