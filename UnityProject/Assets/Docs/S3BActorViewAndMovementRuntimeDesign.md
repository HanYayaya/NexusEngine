# S3-B Actor View 与 Movement Runtime Core 详细设计

> 文档状态：代码实现完成，等待 Unity 原生 EditMode / PlayMode Test Runner 最终验证
>
> 前置设计：[S3-A Actor Runtime Core 与统一 Entity Tick 详细设计](S3AActorRuntimeCoreAndEntityTickDesign.md)
>
> 本阶段建立逻辑 Actor 与 Unity GameObject 的可替换 View 边界，并实现由 Actor 统一时间驱动的 MovementComponent 和 CharacterController Adapter；不实现 Input System、Locomotion FSM、技能打断或 Animancer。

## 1. 设计目标

S3-A 已经建立 Actor 对 ASC 的所有权和统一实体时间入口：

```text
Actor.Tick(worldDeltaTime)
  -> localTimeScale = ASC.CurrentTimeScale
  -> entityDeltaTime = worldDeltaTime * localTimeScale
  -> ASC.Tick(entityDeltaTime)
```

S3-B 在此基础上增加第一个非 GAS Actor 功能组件：

```text
ActorModule.Update(worldDeltaTime)
  -> Actor.Tick(worldDeltaTime)
       -> snapshot localTimeScale
       -> calculate entityDeltaTime once
       -> ASC.Tick(entityDeltaTime)
       -> MovementComponent.Tick(entityDeltaTime)
            -> ICharacterMotorDriver
                 -> CharacterController.Move
```

本阶段解决：

1. 逻辑 Actor 如何与 Unity GameObject 建立可绑定、可解绑、可原子替换的关系。
2. MovementComponent 与 CharacterController Adapter 如何划分逻辑和 Unity 职责。
3. 移动意图、水平速度、重力、落地和跳跃如何使用统一实体时间推进。
4. 多个技能或控制来源如何独立限制平移、跳跃和朝向。
5. View 销毁、替换、Actor Shutdown 和异常情况下如何保持确定生命周期。
6. 如何为后续 Input、Locomotion FSM、移动打断和 Animancer 提供稳定边界。

## 2. 前置事实

- ActorModule 已经是 TEngine Module，并按稳定创建顺序驱动 Actor。
- 一个 Actor 固定持有一个不可替换的 ASC。
- Actor 每帧只读取一次 ASC TimeScale，并计算唯一 entityDeltaTime。
- TimeScale 范围为 `[0,1]`，用于实体暂停和减速。
- 全局暂停和实体暂停都会继续执行 `Tick(0)`。
- Actor 当前通过 `CreateActor(long actorConfigId)` 同步创建，外部只传配置表 ID。
- 首切片使用 CharacterController，不使用 Rigidbody 驱动力或 Root Motion。
- 首切片使用场景中已存在的测试 GameObject，不在 ActorModule 中加载 Prefab。
- 当前不拆分新的热更程序集，也不接入 Luban Actor 表。
- 当前没有正式 Movement、Input、Locomotion FSM 或 Animancer 运行时代码。

## 3. 本阶段范围

### 3.1 包含

- `IActorView` Unity 实体边界。
- `ActorView` MonoBehaviour 实现。
- Actor View Binding Handle、Bind、Replace 和 Unbind。
- View 延迟销毁回调和失效兜底。
- 可选 `MovementDefinition`。
- Actor 原子创建可选 MovementComponent。
- MovementComponent 生命周期和只读状态。
- 世界空间 MoveIntent。
- 水平期望速度、实际位移和实际水平速度。
- 默认移动朝向。
- 重力、贴地速度、首次 Ground Sample 和单次跳跃请求。
- Translation、Jump、Facing Movement Lock。
- `ICharacterMotorDriver` 和 CharacterController Driver。
- Actor 对 ASC 与 Movement 的统一 Tick。
- Fake Driver EditMode 测试。
- Actor/View 生命周期测试。
- CharacterController PlayMode 集成测试。

### 3.2 不包含

- Unity Input System Action Asset 或 InputModule。
- GameplayInputRouter 和相机相对输入转换实现。
- Hotbar、HotbarUseSession 或按键重绑定。
- Grounded、JumpRise、Falling Locomotion FSM。
- AbilityExecution 移动打断协调。
- GameplayEvent 或 Movement Event。
- 输入缓存、土狼时间、通用 Jump Buffer 或二段跳。
- 技能位移、击退、移动平台继承或 Root Motion。
- 目标锁定、技能朝向覆盖或旋转插值。
- Animancer Presenter、Mixer 或动画事件。
- Rigidbody、自定义 Kinematic Motor 或网络预测。
- 独立 Ground Probe、斜坡滑落或复杂台阶修正。
- MoveSpeed、Gravity、JumpHeight 的 GAS Attribute 化。
- 通用 ActorComponent 容器、组件字典或动态组件依赖图。
- Prefab 加载、对象池或 Spawn Service。
- Luban Movement 配置表。

## 4. 总体所有权

所有权和绑定关系固定为：

```text
ActorModule
  owns Actor
    owns AbilitySystemComponent
    owns optional MovementComponent
    binds optional IActorView
      provides optional ICharacterMotorDriver
        adapts CharacterController
```

规则：

- Actor 是逻辑生命周期所有者。
- ActorView 是 Actor 当前的 Unity 场景实体边界。
- ASC 和 MovementComponent 不由 ActorView 创建或拥有。
- View 替换不会重建 Actor、ASC、Attribute、Ability、Effect 或 Cooldown。
- ActorModule 对外提供 View 绑定 API，但不负责加载或实例化 GameObject。
- Actor 内部保存当前 View、BindingHandle 和 Movement Driver 绑定状态。
- 一个 Actor 同时最多绑定一个 View。
- 一个 View 同时最多绑定一个 Actor。
- ASC 不依赖 View，没有 View 时仍然保持逻辑生命周期。

## 5. IActorView 边界

`IActorView` 表示 Actor 当前绑定的 Unity 实体，不是任意 GameObject 的通用包装器。

概念接口：

```csharp
internal interface IActorView
{
    bool IsValid { get; }

    bool TryGetMovementDriver(
        out ICharacterMotorDriver driver);

    bool TryClaimBinding(
        ActorViewBindingHandle handle,
        Action<ActorViewBindingHandle> invalidatedCallback);

    bool ReleaseBinding(
        ActorViewBindingHandle handle);
}
```

签名用于表达职责，具体 Result 和可见性以实现时的现有代码风格为准。

规则：

- IActorView 不暴露 `GameObject`、`Transform`、`CharacterController` 或 `GetComponent<T>()`。
- 逻辑组件不能绕过 View 和 Driver 直接访问 Unity 组件。
- 当前只加入已有真实消费者的 Movement Driver 能力。
- Animancer 阶段开始前不预先加入 Animation Driver。
- 固定目标或非移动 Actor 的 View 可以不提供 Movement Driver。
- ActorView 保存当前 BindingHandle 和失效回调，用于阻止重复绑定。
- ReleaseBinding 必须校验传入 Handle 与当前 BindingHandle 相同。
- Release 后清空 Handle 和回调，避免 Module 被 View 长期引用。

## 6. ActorView 实现边界

场景实现概念结构：

```text
ActorView : MonoBehaviour, IActorView
  -> serialized CharacterController
  -> creates CharacterControllerDriver
  -> stores current ActorViewBindingHandle
  -> stores invalidated callback while bound
```

规则：

- ActorView 是唯一直接持有 CharacterController 引用的场景入口。
- CharacterControllerDriver 是普通 C# 适配器，不额外挂载 MonoBehaviour。
- ActorView 不读取 Input，不驱动 Actor Tick，也不直接调用 ASC。
- ActorView 不通过 GameModule.Actor 主动创建 ActorModule。
- 绑定时由 ActorModule 安装内部失效回调。
- ActorView.OnDestroy 在当前 Handle 有效时调用失效回调。
- OnDestroy 回调只请求解绑，不负责销毁逻辑 Actor。
- 正常 ReleaseBinding 会先清除回调，避免 View 销毁时重复解绑。
- 未来对象池返回必须先显式 Unbind；OnDisable 首版不自动销毁 Actor。

## 7. ActorViewBindingHandle

每次成功 View Binding 使用独立 Handle：

```text
ActorViewBindingHandle
  OwnerActorId
  LocalValue
```

规则：

- 使用独立结构体，不复用 GAS 或 MovementLock Handle。
- default Handle 无效。
- OwnerActorId 必须有效。
- LocalValue 从 1 开始单调递增。
- 绑定成功发布后才消耗候选 LocalValue。
- 已释放的 LocalValue 永不复用。
- LocalValue 溢出返回结构化失败。
- Handle 相等要求 OwnerActorId 与 LocalValue 都相等。
- 旧 Handle 不能解绑同一 Actor 后续绑定的新 View。

Handle 解决延迟销毁问题：

```text
View A -> Handle 1
Replace -> View B -> Handle 2
View A 延迟 OnDestroy(Handle 1)
Actor 当前 Handle = 2
=> 拒绝旧解绑，不影响 View B
```

## 8. View 绑定 API

IActorModule 增加概念入口：

```csharp
ActorViewBindResult BindActorView(
    ActorId actorId,
    IActorView view);

ActorViewBindResult ReplaceActorView(
    ActorId actorId,
    IActorView newView);

ActorViewUnbindResult UnbindActorView(
    ActorViewBindingHandle handle);
```

ActorViewBindResult 成功时返回新的 BindingHandle。

预期 Bind 错误至少区分：

```text
ModuleNotActive
InvalidActorId
ActorNotFound
ActorNotActive
InvalidView
ActorAlreadyHasView
ViewAlreadyBound
RequiredMovementDriverMissing
InvalidMovementDriver
BindingHandleOverflow
```

预期 Unbind 错误至少区分：

```text
ModuleNotActive
InvalidBindingHandle
ActorNotFound
BindingNotFound
BindingHandleMismatch
```

Result 命名和字段遵循现有 ActorResult 模式，不使用异常表达这些可预期拒绝。

## 9. 普通 Bind

普通 Bind 流程：

```text
1. 校验 ActorModule Active
2. 查询 Active Actor
3. 校验 Actor 当前没有 View
4. 校验 View 有效且未绑定其他 Actor
5. 根据 Actor 组件验证 View 必要能力
6. 为本次绑定构造候选 BindingHandle
7. View Claim 候选 Handle 和失效回调
8. MovementComponent 绑定 Driver
9. Actor 原子发布 View、Handle 和 Driver 关系
10. 消耗 BindingHandle LocalValue
```

规则：

- 可移动 Actor 必须获得有效 Movement Driver。
- 无 MovementComponent 的 Actor 不要求 Driver。
- View 提供多余 Driver 不会让 Actor 自动获得 MovementComponent。
- 任意验证失败都不 Claim View，不修改 Actor。
- Claim 后的后续步骤失败必须逆序 Release View 并恢复原状。
- 失败不消耗候选 Handle。

## 10. 原子 Replace

ReplaceView 用于同一个逻辑 Actor 更换 GameObject 表现：

```text
1. 保留 OldView、OldHandle 和 OldDriver
2. 完整验证 NewView 和全部必要 Driver
3. NewView Claim NewHandle
4. MovementComponent 原子切换到 NewDriver
5. Actor 发布 NewView 与 NewHandle
6. OldHandle 失效
7. Release OldView
```

规则：

- NewView 不能与 OldView 是同一个当前绑定实例。
- NewView 验证或 Claim 失败时 OldView 继续工作。
- 在 NewView 完整可用前不解绑 OldView。
- Replace 成功后旧 OnDestroy 回调不能影响新绑定。
- Replace 保留 MoveIntent、JumpRequest、Grounded、VerticalVelocity、实际运动状态和 Movement Lock。
- Replace 不触发 ASC Shutdown 或 Ability Cancel。
- 当前没有 Animation 组件；未来增加能力时必须先验证全部新 Driver，再统一切换。

## 11. 显式 Unbind

UnbindView 表示 Actor 暂时失去场景实体，而不是销毁 Actor：

```text
1. 根据 Handle.OwnerActorId 查询 Actor
2. 校验 Handle 是当前 BindingHandle
3. MovementComponent UnbindDriver
4. Actor 清除 View 和 BindingHandle
5. View.ReleaseBinding(handle)
```

MovementComponent 显式解绑时：

- 清除 Driver 引用。
- 清除 MoveIntent。
- 清除 JumpRequest。
- 清除 HasGroundSample 和 IsGrounded。
- VerticalVelocity 归零。
- ActualDisplacement 和 ActualHorizontalVelocity 归零。
- 保留 MovementDefinition。
- 保留全部 Movement Lock。
- ASC、Ability、Effect 和 Cooldown 继续运行。

没有 Driver 的 MovementComponent 不推进运动，也不积累重力。

## 12. View 失效兜底

正常销毁路径：

```text
ActorView.OnDestroy
  -> invalidatedCallback(currentHandle)
  -> ActorModule 按 Handle 解绑
```

ActorModule 每次 Actor Tick 前仍进行兜底校验：

```text
Actor 有 View && !View.IsValid
  -> 清理当前绑定
  -> 本帧不执行 Movement Driver 调用
```

规则：

- Unity View 被外部销毁属于可预期场景生命周期，不导致整帧异常。
- 失效清理使用当前 BindingHandle，不扫描其他 Actor。
- 失效 View 的 ReleaseBinding 可以成为安全 no-op。
- 失效后 ASC 继续运行。
- 是否重新绑定 View 或销毁 Actor由后续 Spawn/Scene 生命周期决定。
- ActorView 不自行调用 DestroyActor。

## 13. MovementDefinition

ActorDefinition 增加可选 MovementDefinition：

```csharp
internal sealed class ActorDefinition
{
    long Id { get; }
    string DebugName { get; }
    IReadOnlyList<AttributeDefinition> InitialAttributes { get; }
    MovementDefinition Movement { get; }
}
```

语义：

```text
Movement == null
  -> Actor 不创建 MovementComponent

Movement != null
  -> Actor 创建固定的 MovementComponent
```

MovementDefinition 首版字段：

```csharp
internal sealed class MovementDefinition
{
    float MoveSpeed { get; }
    float Gravity { get; }
    float JumpHeight { get; }
    float GroundStickSpeed { get; }
}
```

规则：

- Definition 是不可变运行时配置。
- MovementComponent 保存 Definition 引用或不可变值，不修改配置。
- MoveSpeed、Gravity、JumpHeight 和 GroundStickSpeed 首版不注册为 GAS Attribute。
- TimeScale 继续通过 entityDeltaTime 统一影响全部运动。
- 后续出现移速装备或 Buff 时，再讨论 MoveSpeed 业务 Attribute。
- CodeActorDefinitionProvider 提供一个可移动测试 Actor。
- 现有无 Movement 测试 Actor 保持可用，用于固定目标和回归测试。
- 具体测试数值只作为代码 Provider 测试数据，不形成正式配置规则。

## 14. MovementDefinition 校验

校验规则：

| 字段 | 规则 |
|---|---|
| MoveSpeed | 有限且 `>= 0` |
| Gravity | 有限且 `> 0` |
| JumpHeight | 有限且 `>= 0` |
| GroundStickSpeed | 有限且 `>= 0` |

补充规则：

- NaN、PositiveInfinity 和 NegativeInfinity 全部无效。
- JumpHeight 为 0 表示不能主动跳跃。
- MoveSpeed 为 0 允许创建只能垂直运动的 Actor。
- GroundStickSpeed 为 0 合法，但可能降低贴地稳定性。
- Definition Provider 在 ActorModule.OnInit 时统一验证代码配置。
- 运行时 CreateActor 仍重复保护性校验，避免错误 Provider 发布无效数据。

MovementDefinitionError 至少区分字段错误，便于定位配置：

```text
InvalidMoveSpeed
InvalidGravity
InvalidJumpHeight
InvalidGroundStickSpeed
```

## 15. Actor 原子创建扩展

Actor 创建流程扩展为：

```text
1. 校验 ActorId、ActorDefinition 和 GameplayTagRegistry
2. 创建 ASC
3. 如果 MovementDefinition != null，创建 MovementComponent
4. 构造 Actor
5. ActorModule 注册 Actor 和 ASC 索引
6. 成功后消耗 ActorId
```

规则：

- MovementComponent 使用 ActorId 作为 MovementLockHandle OwnerId。
- MovementComponent 创建不依赖 View 或 CharacterController。
- Movement 创建失败时先关闭已经创建的 ASC。
- 创建失败不注册 Actor、ASC 或 View 关系。
- 创建失败不消耗 ActorId。
- Actor 创建后不允许动态添加、删除或替换 MovementComponent。
- Actor 直接暴露 `HasMovement` 和可选 `Movement`，不增加组件字典。

ActorCreateError 增加 Movement 初始化失败表达，并携带具体 MovementDefinitionError。

## 16. MovementComponent 职责

MovementComponent 是 Actor 持有的纯 C# 移动逻辑组件。

负责：

- 保存世界空间 MoveIntent。
- 保存水平期望速度和实际水平速度。
- 保存垂直速度、Ground Sample 和 Grounded。
- 接收并消费 JumpRequest。
- 计算重力、跳跃和贴地速度。
- 管理 Translation、Jump、Facing Lock。
- 使用 entityDeltaTime 计算位移。
- 调用 ICharacterMotorDriver。
- 保存本次 Driver Move 的结果。

不负责：

- 读取 Unity Input System。
- 获取相机或转换原始 WASD 输入。
- 读取 Unity Time。
- 再次读取 ASC TimeScale。
- 直接取消 AbilityExecution。
- 播放 Animancer 动画。
- 加载 Prefab 或查找 GameObject。
- 直接持有 CharacterController。
- 计算技能位移、击退或 Root Motion。

## 17. MovementComponent 生命周期

MovementComponent 对外生命周期：

```text
Active
  -> Shutdown
```

Driver 绑定是 Active 内的独立状态：

```text
Active + UnboundDriver
Active + BoundDriver
Shutdown
```

规则：

- Actor 创建成功时 MovementComponent 立即 Active，但可以没有 Driver。
- BindDriver、ReplaceDriver 和 UnbindDriver 只由 Actor/View 绑定内部调用。
- Gameplay 调用方不能直接替换 Driver。
- Active 且无 Driver 时不推进移动状态。
- Shutdown 幂等。
- Shutdown 后拒绝所有命令、锁和绑定操作。
- Shutdown 清除 Driver、意图、请求、运动状态和全部 Movement Lock。

## 18. ICharacterMotorDriver

概念接口：

```csharp
internal interface ICharacterMotorDriver
{
    bool IsValid { get; }

    void SetFacing(Vector3 worldDirection);

    CharacterMotorMoveResult Move(
        Vector3 worldDisplacement);
}
```

规则：

- 接口允许使用 UnityEngine.Vector3；Movement 属于 Unity 游戏运行层，GAS Core 仍保持纯 C#。
- Driver 不接收 deltaTime。
- Driver 不读取 Unity Time。
- Driver 不保存 MoveIntent、速度、重力或跳跃状态。
- Driver 不访问 ASC、Ability 或 GameplayTag。
- Driver 只执行最终世界位移和最终朝向。
- Driver Move 每帧最多由其 MovementComponent 调用一次。
- Driver 无效时禁止调用 SetFacing 或 Move。

## 19. CharacterMotorMoveResult

Driver 每次 Move 返回本次移动结果：

```csharp
internal readonly struct CharacterMotorMoveResult
{
    Vector3 ActualDisplacement { get; }
    bool IsGrounded { get; }
    bool HitCeiling { get; }
    bool HitSides { get; }
}
```

规则：

- ActualDisplacement 由 Move 前后位置差计算。
- IsGrounded 来自 `CollisionFlags.Below`。
- HitCeiling 来自 `CollisionFlags.Above`。
- HitSides 来自 `CollisionFlags.Sides`。
- ActualDisplacement 必须是有限 Vector3。
- Result 不包含 Collider 集合、法线或接触点。
- Grounded 权威只来自 MoveResult，不同时维护自定义 Physics Ground Probe。

## 20. CharacterControllerDriver

CharacterControllerDriver 是普通 C# 适配器：

```text
CharacterControllerDriver
  holds CharacterController
  holds Transform
  implements ICharacterMotorDriver
```

实现规则：

- 只使用 `CharacterController.Move`。
- 不使用 `CharacterController.SimpleMove`。
- 不使用 Rigidbody 驱动力。
- 不直接通过 Transform 改写位置。
- 不启用 Root Motion 位移。
- SetFacing 只修改水平旋转，不改变位置和缩放。
- CharacterController 的 Step Offset、Slope Limit、Skin Width 等继续由 Unity 组件配置。
- Driver IsValid 同时检查 Unity 对象引用和必要的可调用状态。
- Move 前后记录位置并计算 ActualDisplacement。
- CollisionFlags 只转换为统一 Result，不向上暴露 CharacterController。

## 21. 世界空间 MoveIntent

MovementComponent 接收已经完成坐标转换的世界空间意图：

```csharp
MovementCommandResult SetMoveIntent(
    Vector3 worldIntent);
```

未来输入链：

```text
Input System Move Vector2
  -> GameplayInputRouter
  -> 根据相机朝向转换到世界水平面
  -> MovementComponent.SetMoveIntent(worldIntent)
```

规则：

- MovementComponent 不知道 WASD、手柄或 Input Action。
- worldIntent 必须是有限 Vector3。
- 输入先投影到以 `Vector3.up` 为法线的世界水平面。
- 投影后长度 Clamp 到 `[0,1]`。
- 不无条件 Normalize，保留模拟输入 Magnitude。
- 长度超过 1 的键盘对角线不会提高最大速度。
- 零向量表示清除移动意图。
- View 未绑定或 Driver 无效时拒绝命令，不缓存场景外输入。
- Input Cancel、失焦或 Gameplay 输入挂起后，未来 Input 模块必须显式写入零意图。

## 22. MoveIntent 与实际移动分离

必须区分：

```text
MoveIntent
  = 玩家或 AI 想移动

DesiredHorizontalVelocity
  = Movement 规则允许后希望达到的速度

ActualHorizontalVelocity
  = CharacterController 碰撞处理后的实体时间速度
```

示例：

```text
玩家按住前进
技能持有 Translation Lock

MoveIntent != 0
DesiredHorizontalVelocity == 0
ActualHorizontalVelocity == 0
```

后续移动打断必须根据 MoveIntent，而不是根据是否真的发生位移。

本阶段不直接把意图变化发送给 ASC，也不增加 Movement Event。

## 23. 水平移动公式

第一版不实现加速度、减速度、惯性或移动曲线：

```text
intentMagnitude = clamp(length(projectedIntent), 0, 1)
intentDirection = normalized(projectedIntent), if non-zero

desiredHorizontalVelocity =
  intentDirection
  * intentMagnitude
  * MovementDefinition.MoveSpeed

desiredHorizontalDisplacement =
  desiredHorizontalVelocity
  * entityDeltaTime
```

Translation Lock 有效时：

```text
desiredHorizontalVelocity = Vector3.zero
desiredHorizontalDisplacement = Vector3.zero
```

规则：

- MoveSpeed 是实体时间下的空间速度。
- TimeScale 通过 entityDeltaTime 改变真实世界每帧位移。
- TimeScale 减速不会修改 MoveSpeed 配置本身。
- ActualHorizontalVelocity 使用 ActualDisplacement 的水平投影除以 entityDeltaTime。
- entityDeltaTime 为 0 时 ActualHorizontalVelocity 为零，避免除零。
- 被墙阻挡时 ActualHorizontalVelocity 可以小于 DesiredHorizontalVelocity。

## 24. 默认移动朝向

第一版朝向规则：

- 非零 MoveIntent 默认朝向世界空间意图方向。
- 零 MoveIntent 保持最后朝向。
- 第一版立即转向，不做旋转插值。
- MovementComponent 决定期望朝向。
- Driver 只执行 SetFacing。
- Translation Lock 不自动阻止原地转向。
- Facing Lock 有效时不调用 SetFacing。
- 当前不实现目标锁定、技能朝向覆盖或独立 Facing Controller。

## 25. 重力与垂直运动

MovementComponent 保存：

```text
VerticalVelocity
HasGroundSample
IsGrounded
```

重力使用实体时间：

```text
VerticalVelocity -= Gravity * entityDeltaTime
VerticalDisplacement = VerticalVelocity * entityDeltaTime
```

规则：

- Movement Lock 不停止重力。
- Translation Lock 不冻结已有垂直速度。
- 空中被锁定移动的 Actor 仍然下落。
- Grounded 且未起跳时，将 VerticalVelocity 维持为 `-GroundStickSpeed`。
- HitCeiling 且 VerticalVelocity 大于 0 时将 VerticalVelocity 清零。
- MoveResult.IsGrounded 成为下一帧的 Grounded 输入。
- 第一版不使用精确抛物线积分，采用固定半隐式更新规则。

## 26. 跳跃请求

跳跃是边沿请求：

```csharp
MovementCommandResult RequestJump();
```

起跳速度：

```text
JumpSpeed = sqrt(2 * Gravity * JumpHeight)
```

规则：

- JumpHeight 为 0 时 RequestJump 返回 JumpDisabled。
- RequestJump 只提交待处理请求，不在调用点直接修改位置。
- 同一 Tick 前重复请求合并为一次。
- Grounded 且没有 Jump Lock 时起跳。
- 起跳时 VerticalVelocity 设为 JumpSpeed。
- 空中请求首版拒绝并清除。
- Jump Lock 有效时拒绝并清除，不在技能结束后自动跳跃。
- entityDeltaTime 为 0 时不消费 JumpRequest。
- Unbind 或 Shutdown 清除 JumpRequest。
- 第一版不实现二段跳、土狼时间或通用输入缓存。

使用 entityDeltaTime 后，TimeScale 减速会延长真实世界跳跃时长，但空间跳跃高度基本保持不变。

## 27. 首次 Ground Sample

CharacterController.isGrounded 只表示上一次 Move 结果，新 Driver 刚绑定时没有可靠样本。

绑定普通新 Driver 后：

```text
HasGroundSample = false
IsGrounded = false
VerticalVelocity = 0
```

第一次 `Tick(entityDeltaTime > 0)`：

```text
按未落地状态施加正常重力
  -> 产生小幅向下位移
  -> Driver.Move
  -> 使用 CollisionFlags.Below 建立首次 Ground Sample
```

规则：

- BindView 时不偷偷调用 CharacterController.Move。
- 不增加射线或 CheckSphere 作为第二套落地权威。
- 首次 Ground Sample 完成前不消费 JumpRequest。
- 首次结果 Grounded 时，下一有效 Tick 执行等待的 JumpRequest。
- 首次结果为空中时，下一有效 Tick 拒绝并清除请求。
- 该等待只解决首次 Driver 样本，不是通用 Jump Buffer。
- 原子 ReplaceView 保留已有 Ground Sample 和垂直状态。
- 普通 Unbind 后重新 Bind 需要重新采样。

## 28. Movement Lock

MovementComponent 支持多个独立来源同时限制移动：

```csharp
[Flags]
internal enum MovementLockFlags
{
    None = 0,
    Translation = 1 << 0,
    Jump = 1 << 1,
    Facing = 1 << 2,
}
```

语义：

- Translation：MoveIntent 不产生普通 Locomotion 水平位移。
- Jump：不能开始新的跳跃。
- Facing：MoveIntent 不能改变当前朝向。

规则：

- 多个有效 Handle 的 Flags 按位 OR 得到 EffectiveLockFlags。
- 一个来源释放自己的 Handle 不影响其他来源。
- Lock 不停止重力或冻结垂直速度。
- Translation 只限制普通 Locomotion；后续技能位移和击退另行设计。
- UnbindView 保留全部 Lock。
- Shutdown 兜底清除全部 Lock。

## 29. MovementLockHandle

```text
MovementLockHandle
  OwnerActorId
  LocalValue
```

规则：

- 使用独立结构体，不复用 GAS Handle 或 ActorViewBindingHandle。
- default Handle 无效。
- OwnerActorId 固定为 MovementComponent 所属 ActorId。
- LocalValue 从 1 开始单调递增。
- 成功加入 Lock 集合后才消耗 LocalValue。
- 已释放 LocalValue 永不复用。
- 跨 Actor Release 返回 OwnerMismatch。
- 重复释放或未知 Handle 返回结构化失败。
- Flags 为 None 或包含未知位时 Acquire 失败。

概念入口：

```csharp
MovementLockResult AcquireLock(
    MovementLockFlags flags,
    out MovementLockHandle handle);

MovementLockResult ReleaseLock(
    MovementLockHandle handle);
```

## 30. Movement 命令面

写入入口：

```text
SetMoveIntent(worldIntent)
RequestJump()
AcquireLock(flags)
ReleaseLock(handle)
```

命令规则：

- Component 必须 Active。
- SetMoveIntent 和 RequestJump 要求已绑定有效 Driver。
- AcquireLock 和 ReleaseLock 在 Active 且无 View 时仍然可用。
- SetMoveIntent 非法时保留旧意图。
- RequestJump 只返回是否成功排入请求；Grounded 和 Lock 在 Tick 时判断。
- Tick 只由 Actor 调用，不对 Gameplay 层公开。
- 外部不能直接写入速度、Grounded 或 Driver。

MovementCommandError 至少区分：

```text
ComponentNotActive
DriverNotBound
InvalidMoveIntent
JumpDisabled
```

## 31. Movement 只读状态

MovementComponent 对后续系统提供只读事实：

```text
IsActive
IsDriverBound

MoveIntent
HasMoveIntent

DesiredHorizontalVelocity
ActualHorizontalVelocity

VerticalVelocity
HasGroundSample
IsGrounded

EffectiveLockFlags
HasPendingJumpRequest
```

规则：

- ActualHorizontalVelocity 是实体时间空间速度。
- entityDeltaTime 为 0、没有 Driver 或没有执行 Move 时，本帧 ActualHorizontalVelocity 为零。
- Grounded 保留上一次有效 MoveResult，除非显式 Unbind。
- 本阶段不增加固定 LocomotionPhase 枚举。
- 后续 Locomotion FSM 根据 IsGrounded、VerticalVelocity 和 ActualHorizontalVelocity 分类状态。
- 当前不增加 OnMoveStarted、OnLanded 等委托或 TEngine GameEvent。

## 32. Actor Tick 顺序

Actor Tick 扩展为：

```csharp
float localTimeScale = AbilitySystem.CurrentTimeScale;
float entityDeltaTime = worldDeltaTime * localTimeScale;

AbilitySystem.Tick(entityDeltaTime);
Movement?.Tick(entityDeltaTime);
```

规则：

- Actor 每帧只读取一次 TimeScale。
- ASC 和 Movement 收到同一个 entityDeltaTime。
- Movement 不再次读取 ASC。
- ASC Tick 位于 Movement Tick 之前。
- ASC Tick 中获取或释放 Movement Lock 可在本帧 Movement Tick 生效。
- ASC Tick 中修改 TimeScale 仍从下一帧同时影响 ASC 和 Movement。
- 无 MovementComponent 时保持现有 ASC Tick 行为。

未来完整同帧顺序：

```text
InputModule / GameplayInputRouter
  -> 写 MoveIntent 和 JumpRequest
  -> 先处理允许的移动打断
ActorModule.Update
  -> ASC.Tick
  -> Movement.Tick
  -> Animation Tick
```

Input System 和移动打断不在本阶段实现，但 S3-B API 必须允许该顺序。

## 33. Tick(0) 与暂停

Actor 在全局暂停或实体 TimeScale 为 0 时仍调用 Movement.Tick(0)。

Movement.Tick(0)：

- 不调用 Driver.SetFacing。
- 不调用 Driver.Move。
- 不推进水平位移。
- 不推进重力或垂直位移。
- 不消费 JumpRequest。
- 不建立首次 Ground Sample。
- ActualDisplacement 和本帧 ActualHorizontalVelocity 记为零。
- 保留 MoveIntent、VerticalVelocity、Grounded 和全部 Lock。

因此暂停不会取消当前运动状态，恢复后继续使用实体时间推进。

## 34. Actor Shutdown 顺序

Actor 销毁顺序扩展为：

```text
1. Actor 停止接受新命令和绑定
2. ASC.Shutdown，终止 Execution、Task 和 Effect
3. MovementComponent.Shutdown
4. Release 当前 ActorView Binding
5. Actor 进入 Shutdown
```

规则：

- ASC 先关闭，使 AbilityExecution 在终止过程中仍可释放自己持有的 MovementLockHandle。
- Movement Shutdown 随后兜底清除剩余 Lock 和请求。
- 最后断开 View，避免逻辑组件在清理中访问已释放场景对象。
- Shutdown 保持幂等。
- ActorModule 仍然先移除 Actor/ASC 外部索引，再调用 Actor Shutdown。
- Shutdown 中的内部不变量错误直接暴露，不吞掉。

## 35. 预期失败与不变量

可预期失败使用结构化 Result：

- 无效或不存在的 ActorId。
- Actor 没有 MovementComponent。
- View 无效、重复绑定或已经绑定其他 Actor。
- 可移动 Actor 缺少有效 Driver。
- BindingHandle 无效、过期或不匹配。
- MoveIntent 包含 NaN 或 Infinity。
- 无 Driver 时提交移动或跳跃。
- JumpHeight 为 0。
- MovementLockFlags 无效。
- MovementLockHandle 跨 Actor、未知或重复释放。
- Handle LocalValue 溢出。

以下属于不变量错误并抛出异常：

- Actor 保存的 View 与 BindingHandle 不匹配。
- MovementComponent 有 Driver，但 Actor 没有 View。
- Actor 已 Shutdown，但 MovementComponent 仍 Active。
- ActorDefinition 要求 Movement，但成功 Actor 缺少 MovementComponent。
- ActorModule 与 Actor 的绑定记录不一致。
- Actor 向 Movement 传入负数、NaN 或 Infinity deltaTime。
- Driver Move 返回非法 ActualDisplacement。
- 内部 Lock 集合出现重复有效 Handle。

## 36. Driver 异常策略

- Driver IsValid 为 false 时不调用 SetFacing 或 Move。
- View/Driver 失效触发可预期 Unbind 清理。
- CharacterControllerDriver 调用抛出的非预期异常不做宽泛 catch。
- ActorModule Update 的 finally 仍然恢复 `_isUpdating` 和 UpdateSnapshot。
- 不自动吞异常、禁用 Actor 或改用 Transform 位移兜底。
- 不在异常后伪造 Grounded 或 ActualDisplacement。

## 37. 生产文件规划

```text
Assets/GameScripts/HotFix/GameLogic/Module/CombatModule/
  ActorModule/
    Actor.cs
    ActorDefinition.cs
    ActorModule.cs
    IActorModule.cs
    IActorView.cs
    ActorView.cs
    ActorViewBindingHandle.cs
    ActorViewBindingResult.cs
    Components/
      Movement/
        MovementDefinition.cs
        MovementDefinitionResult.cs
        MovementComponent.cs
        MovementComponentState.cs
        MovementCommandResult.cs
        MovementLockFlags.cs
        MovementLockHandle.cs
        MovementLockResult.cs
        ICharacterMotorDriver.cs
        CharacterMotorMoveResult.cs
        CharacterControllerDriver.cs
```

实际实现可以在不改变职责边界的前提下合并过小 Result 文件，但不建立通用组件框架。

## 38. 命名空间与程序集

```csharp
namespace GameLogic.Combat.Actor
namespace GameLogic.Combat.Movement
```

不增加：

```text
GameLogic.Combat.Actor.Views
GameLogic.Combat.Movement.Drivers
GameLogic.Combat.Movement.Runtime
```

规则：

- 文件夹只负责物理组织，不继续扩张命名空间。
- 当前继续使用 GameLogic 热更程序集。
- GAS 文件和命名空间不移动。
- 测试继续加入现有 Combat EditModeTests；真实 CharacterController 行为使用 PlayMode 测试边界。

## 39. 测试文件规划

```text
Assets/Tests/EditMode/Combat/
  Actors/
    ActorMovementCreationTests.cs
    ActorViewBindingTests.cs
    ActorViewReplacementTests.cs
    ActorMovementTickTests.cs
    ActorMovementShutdownTests.cs
  Movement/
    MovementDefinitionTests.cs
    MovementIntentTests.cs
    MovementHorizontalMotionTests.cs
    MovementGravityTests.cs
    MovementJumpTests.cs
    MovementGroundSampleTests.cs
    MovementLockTests.cs
    MovementPauseTests.cs

Assets/Tests/PlayMode/Combat/Movement/
  CharacterControllerDriverTests.cs
  CharacterControllerMovementTests.cs
  ActorViewDestructionTests.cs
```

具体文件数量可以按现有测试组织合并，但测试语义必须覆盖以下规则。

## 40. EditMode 测试计划

### 40.1 Definition 与创建

| 用例 | 期望 |
|---|---|
| MovementDefinition 为 null | Actor 无 MovementComponent |
| 合法 MovementDefinition | Actor 创建固定 MovementComponent |
| MoveSpeed 非法 | InvalidMoveSpeed |
| Gravity 非法 | InvalidGravity |
| JumpHeight 非法 | InvalidJumpHeight |
| GroundStickSpeed 非法 | InvalidGroundStickSpeed |
| Movement 创建失败 | ASC 逆序关闭，无索引残留 |
| 创建失败后再次成功 | ActorId 未被失败创建消耗 |
| 无 Movement Actor 绑定无 Driver View | 成功 |
| 有 Movement Actor 绑定无 Driver View | 原子失败 |

### 40.2 MoveIntent 与水平运动

| 用例 | 期望 |
|---|---|
| 零意图 | 清除 MoveIntent |
| Y 分量 | 投影到水平面 |
| 长度大于 1 | Clamp 到 1 |
| 模拟量 0.5 | 速度为最大值的一半 |
| 对角输入 | 不超过最大速度 |
| NaN/Infinity | 拒绝并保留旧意图 |
| 无 Driver SetMoveIntent | DriverNotBound |
| entityDeltaTime 0.5 | 位移为速度乘 0.5 |
| Driver 被墙阻挡 | ActualVelocity 使用实际位移 |

### 40.3 重力、跳跃和 Ground Sample

| 用例 | 期望 |
|---|---|
| 首次绑定 | HasGroundSample=false |
| 首次 Tick | 使用 MoveResult 建立 Ground Sample |
| 首次样本前 Jump | 请求保留 |
| 首次样本 Grounded | 下一 Tick 起跳 |
| 首次样本 Airborne | 下一 Tick 拒绝请求 |
| Grounded 无跳跃 | 使用 GroundStickSpeed |
| Grounded Jump | 设置计算出的 JumpSpeed |
| Airborne Jump | 拒绝并清除 |
| HitCeiling | 向上速度清零 |
| 落地 | 下帧进入 Grounded 处理 |
| JumpHeight=0 | JumpDisabled |

### 40.4 Movement Lock

| 用例 | 期望 |
|---|---|
| Translation Lock | 保留意图但无水平位移 |
| Jump Lock | 请求在 Tick 时拒绝并清除 |
| Facing Lock | 不调用 SetFacing |
| Translation 无 Facing | 允许原地转向 |
| 多来源 Flags | EffectiveLockFlags 按位 OR |
| 释放一个来源 | 其他来源继续有效 |
| 跨 Actor Handle | OwnerMismatch |
| 重复释放 | UnknownHandle 或 AlreadyReleased |
| Unbind View | Lock 保留 |
| Shutdown | Lock 全部清除 |

### 40.5 View 生命周期

| 用例 | 期望 |
|---|---|
| Bind 成功 | Actor、View、Driver 和 Handle 一致 |
| View 已绑定其他 Actor | 失败且原关系不变 |
| Actor 已有 View 调用 Bind | ActorAlreadyHasView |
| Replace 成功 | 新 Driver 生效，旧 Handle 失效 |
| Replace 失败 | 旧 View 继续工作 |
| Replace | 保留完整 Movement 状态和 Lock |
| 显式 Unbind | 清理场景运动状态，ASC 保持 Active |
| 旧 Handle Unbind | 不影响新 View |
| View IsValid=false | 自动解绑，本帧不 Move |
| Actor Shutdown | ASC、Movement、View 按顺序清理 |

### 40.6 时间与 Tick

| 用例 | 期望 |
|---|---|
| TimeScale=1 | 使用完整 worldDeltaTime |
| TimeScale=0.5 | ASC 和 Movement 使用同一半速 deltaTime |
| TimeScale=0 | 两者 Tick(0)，无 Driver 调用 |
| 全局暂停 | Tick(0)，状态保留 |
| ASC Tick 修改 TimeScale | 下一帧影响 Movement |
| ASC Tick 获取 Translation Lock | 本帧 Movement 受限 |
| ASC Tick 释放 Translation Lock | 本帧 Movement 恢复 |
| Actor 无 Movement | ASC 回归行为不变 |

## 41. PlayMode 测试计划

使用真实 GameObject、CharacterController 和简单 Collider：

| 用例 | 期望 |
|---|---|
| 向地面 Move | Result.IsGrounded=true |
| 向墙 Move | Result.HitSides=true |
| 向天花板 Move | Result.HitCeiling=true |
| 碰撞受阻 | ActualDisplacement 小于 DesiredDisplacement |
| SetFacing | 只改变水平旋转 |
| Driver 无效 | 不接受后续调用 |
| 销毁 ActorView GameObject | 当前 BindingHandle 被解绑 |
| Replace GameObject | ActorId 和 ASCId 保持不变 |

测试不依赖 Input System、Animancer 或正式战斗场景。

## 42. 回归与构建验证

- 现有 372 项测试全部继续通过。
- 新增 Movement 和 Actor/View EditMode 测试全部通过。
- 新增 CharacterController PlayMode 测试全部通过。
- GameLogic.csproj 严格编译为 0 warning、0 error。
- Combat EditModeTests 严格编译为 0 warning、0 error。
- PlayMode 测试程序集严格编译为 0 warning、0 error。
- Unity Editor 刷新程序集后无脚本编译错误。
- Unity 原生 EditMode 与 PlayMode Test Runner 执行结果需要记录。
- 若 Editor 占用导致命令行无法执行，交付说明必须明确未完成的原生验证项。

## 43. 验收标准

- Actor 可以在不改变 ActorId 和 ASCId 的情况下绑定、解绑和原子替换 GameObject View。
- IActorView 不泄漏 GameObject、Transform、CharacterController 或通用 GetComponent。
- ActorModule 不负责加载或实例化 Prefab。
- MovementComponent 由 ActorDefinition 决定并由 Actor 固定持有。
- 固定目标可以没有 MovementComponent 和 Movement Driver。
- CharacterController 只通过 ICharacterMotorDriver 被 Movement 调用。
- Movement 不读取 Unity Time 或 ASC TimeScale。
- Actor 每帧只计算一次 entityDeltaTime，并先驱动 ASC 再驱动 Movement。
- MoveIntent、DesiredVelocity 和 ActualVelocity 语义独立。
- 重力、跳跃和 Grounded 使用唯一 Driver MoveResult 权威。
- Translation、Jump 和 Facing Lock 支持多来源独立持有和释放。
- 暂停执行 Tick(0)，不推进移动且不取消状态。
- View 延迟销毁回调不能解绑后续新 View。
- Actor Shutdown 按 ASC、Movement、View 顺序清理。
- 不引入 Input、Locomotion FSM、Ability Interrupt、Animancer 或通用 ActorComponent 框架。

## 44. 已确认规则汇总

1. S3-B 实现 Actor View 与 Movement Runtime Core，不进入 Input、FSM、打断或动画。
2. Actor 是逻辑生命周期所有者，IActorView 是可绑定、可替换的 Unity 实体边界。
3. ActorModule 管理绑定关系，但不承担 GameObject 加载和实例化。
4. IActorView 不暴露 GameObject、Transform、CharacterController 或 GetComponent<T>。
5. IActorView 当前只提供已经存在真实消费者的 Movement Driver 能力。
6. ActorView 是 MonoBehaviour，CharacterControllerDriver 是普通 C# 适配器。
7. CreateActor 继续只接收 actorConfigId，View 在 Actor 创建后独立绑定。
8. 每次 View Binding 使用 OwnerActorId + LocalValue 独立 Handle。
9. 普通 Bind 不隐式替换现有 View，替换必须显式调用 Replace。
10. Replace 在新 View 完整验证后原子切换，失败时旧 View 继续有效。
11. 旧 BindingHandle 不能解绑新 View。
12. Unbind 清理场景运动状态但保留 ASC 和 Movement Lock。
13. View OnDestroy 请求解绑，不自动销毁 Actor。
14. View 失效是可预期生命周期，Actor Tick 前执行兜底解绑。
15. MovementDefinition 是 ActorDefinition 的可选不可变配置。
16. 是否拥有 MovementComponent 由 ActorDefinition 决定，不由 View 能力决定。
17. MovementComponent 在 Actor 创建时原子创建，之后不动态添加、删除或替换。
18. 固定目标可以没有 MovementComponent。
19. MoveSpeed、Gravity、JumpHeight 和 GroundStickSpeed 首版使用代码配置，不注册为 GAS Attribute。
20. MovementComponent 负责移动意图、水平运动、重力、跳跃、Grounded 和 Movement Lock。
21. CharacterControllerDriver 只执行世界位移和朝向，不读取输入、时间或 GAS。
22. 第一版只使用 CharacterController.Move，不使用 SimpleMove、Rigidbody 或 Root Motion。
23. MoveIntent 是世界空间水平意图，长度 Clamp 到 0 到 1 并保留模拟量。
24. GameplayInputRouter 以后负责相机相对 Vector2 到世界空间的转换。
25. MoveIntent 与实际位移独立，移动打断以后读取意图而不是碰撞后的位移。
26. 第一版水平移动没有加速度、惯性或旋转插值。
27. ActualHorizontalVelocity 使用 CharacterController 的实际位移计算。
28. 非零移动意图默认立即朝向移动方向，Facing Lock 可以阻止转向。
29. 重力和垂直速度由 MovementComponent 计算，Movement Lock 不停止重力。
30. JumpHeight 通过 sqrt(2*Gravity*JumpHeight) 计算起跳速度。
31. 跳跃是边沿请求，同一 Tick 前多次请求合并。
32. 首版不实现二段跳、土狼时间或通用 Jump Buffer。
33. 新 Driver 首次 Grounded 只来自第一次有效 MoveResult，不增加第二套 Ground Probe。
34. 首次 Ground Sample 前的 JumpRequest 最多等待首次样本完成。
35. Movement Lock 分为 Translation、Jump 和 Facing，多个来源按位 OR。
36. MovementLockHandle 使用 OwnerActorId + LocalValue，跨 Actor 释放被拒绝。
37. Unbind 保留 Lock，Movement Shutdown 清除全部 Lock。
38. SetMoveIntent 和 RequestJump 要求绑定有效 Driver，Lock 操作不要求 View。
39. Movement 只暴露只读运动事实，不增加 Movement Event 或 GameplayEvent。
40. Actor 每帧只读取一次 TimeScale，先 Tick ASC，再 Tick Movement。
41. ASC Tick 中修改 TimeScale 下一帧影响 Movement；锁变化本帧可以影响 Movement。
42. Movement.Tick(0) 不调用 Driver、不推进重力且不消费 JumpRequest。
43. Actor Shutdown 顺序为 ASC、Movement、View。
44. 可预期拒绝使用 Result，不变量错误和 Driver 非预期异常直接暴露。
45. 继续使用 GameLogic.Combat.Actor 和 GameLogic.Combat.Movement，不继续细化命名空间。
46. 当前不拆分程序集，不建立通用 ActorComponent 框架。

以上规则已经逐项讨论并确认。本文档是 S3-B 代码实现和验收的唯一阶段基线。

## 45. 实施记录

S3-B 已按本文档完成以下运行时代码：

- ActorDefinition 可选 MovementDefinition，以及代码测试配置中的可移动 Actor。
- Actor 原子创建和固定持有 MovementComponent，并以同一 entityDeltaTime 依次驱动 ASC 与 Movement。
- IActorView、ActorView、ActorViewBindingHandle，以及 ActorModule 的 Bind、Replace、Unbind 和 View 失效清理。
- MovementComponent 的世界空间移动意图、水平速度、重力、跳跃、首次 Ground Sample、暂停语义和 Movement Lock。
- ICharacterMotorDriver、CharacterControllerDriver 和 CharacterMotorMoveResult；Unity 位移只通过 CharacterController.Move 执行。
- Actor Shutdown 按 ASC、Movement、View 顺序清理，View 销毁只解绑而不销毁逻辑 Actor。

测试与构建记录：

- 独立 EditMode 回归：427/427 通过。
- GameLogic 严格构建：0 warning、0 error。
- Combat EditModeTests 严格构建：0 warning、0 error。
- UnityEngine 真实程序集引用下的 Production 与 PlayModeTests 严格构建：0 warning、0 error。
- 新增 PlayMode 覆盖包括真实 CharacterController 位移、朝向、地面、墙体、天花板、Driver 失效、View 替换身份保持和 View 销毁解绑。
- 所有新增生产代码与测试资产均已具备 Unity .meta 文件。

当前 Unity Editor 已被现有会话占用，本次未启动第二个 Editor 实例，因此尚未执行 Unity 原生 EditMode / PlayMode Test Runner。该项保留为最终场景与物理行为验证，不影响本阶段代码实现完成状态。
