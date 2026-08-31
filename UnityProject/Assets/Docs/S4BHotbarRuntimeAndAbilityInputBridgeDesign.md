# S4-B Hotbar Runtime 与 Ability Input Bridge 详细设计

> 文档状态：代码已实现，新增独立行为验证 43/43 通过，等待 Unity 原生 EditMode Test Runner 完整验收
>
> 前置设计：[S4-A Input Action 与 Input Runtime Core 详细设计](S4AInputActionAndRuntimeCoreDesign.md)
>
> 本阶段建立最小 Hotbar 运行时数据、TEngine HotbarModule，并把 Hotbar `Pressed` 输入连接到当前受控 Actor 的 ASC；不实现存档 IO、UI、物品、重绑定、蓄力、抬起释放或 HotbarUseSession。

## 1. 设计目标

S4-A 已经建立：

```text
Unity Input System
  -> InputModule
       -> GameplayInputSnapshot
       -> GameplayInputRouter
            -> MovementComponent
```

S4-B 将 Router 修正为业务含义更明确的 PlayerInputController，并补齐第一条可操作的技能输入链路：

```text
Unity Input System
  -> InputModule
       -> GameplayInputSnapshot
       -> PlayerInputController
            -> Move / Jump
                 -> current Actor.Movement
            -> Hotbar Pressed
                 -> HotbarModule.GetEntry(slotId)
                 -> current Actor.ASC
                 -> resolve unique AbilitySpecHandle by AbilityId
                 -> ASC.TryExecuteAbility(handle)
                 -> AbilityExecution
```

本阶段解决：

1. 输入键位与快捷栏内容如何保持两层独立映射。
2. 16 个固定槽位如何形成可进入未来角色存档的稳定身份。
3. HotbarModule 如何在不执行 IO 的情况下从外部 Provider 初始化布局。
4. Hotbar Entry 如何用最小稳定身份解析当前 Actor 持有的 AbilitySpec。
5. PlayerInputController 如何连接 InputModule、HotbarModule、ActorModule 和 ASC。
6. 路由失败与 GAS 激活拒绝如何保留各自的错误语义。
7. 如何先验证 `Pressed -> TryExecuteAbility`，同时不提前设计尚无真实需求的输入会话。

## 2. 前置事实

- 游戏是纯单机，同时只存在一个本地 Gameplay Input Sink。
- S4-A 已经创建 Gameplay Action Map、Move、Jump 和 Hotbar01 至 Hotbar16。
- Hotbar 默认按键已经固定为 `1 2 3 4 5 Q E R T F G Z X C V B`。
- InputModule 已经提供 `Pressed`、`Released` 和 `Canceled` 领域事件。
- InputModule 不依赖 Actor、Movement、Hotbar、ASC、Ability 或 Item。
- ActorModule 是 TEngine Module，并维护 ActorId 到 Actor、ASCId 到 ASC 的运行时索引。
- 每个 Actor 固定持有一个 AbilitySystemComponent。
- ASC 已经提供 `GetAbilitySpecHandles(AbilityId, List<AbilitySpecHandle>)` 和 `TryExecuteAbility(AbilitySpecHandle)`。
- ASC 当前允许重复授予相同 AbilityId；本阶段不修改该行为。
- 业务层约定单个 Actor 的同一个 AbilityId 只对应一个 AbilitySpec。
- `TryExecuteAbility` 已经通过 `ExecuteAbilityError` 区分冷却、资源不足、技能互斥等失败。
- 当前没有 SaveModule、角色存档、Hotbar UI、物品实例系统或正式玩家场景组装入口。
- 本阶段不拆分新的热更新程序集。

## 3. 本阶段范围

### 3.1 包含

- `HotbarSlotId` 固定 16 槽位身份。
- 只保存 AbilityId 的最小 `HotbarEntry`。
- 内存中的不可变 `HotbarLayout`。
- `IHotbarLayoutProvider` 初始化边界。
- 基于代码数据的 `CodeHotbarLayoutProvider`。
- TEngine `HotbarModule` 和 `IHotbarModule`。
- HotbarModule 的两段初始化、查询、Result 和 Shutdown。
- `GameModule.Hotbar` 统一访问入口。
- `GameplayInputRouter` 重命名、迁移为 `PlayerInputController`。
- PlayerInputController 对 IHotbarModule 的显式依赖。
- GameplayButtonAction 到 HotbarSlotId 的显式转换。
- `Pressed` 到当前 Actor ASC 的同步激活链路。
- AbilityId 到唯一 AbilitySpecHandle 的解析。
- 路由 Result 与 ExecuteAbilityError 的分层保留。
- HotbarModule 与 PlayerInputController EditMode 测试。

### 3.2 不包含

- SaveModule、文件 IO、序列化、反序列化或版本迁移。
- Binding Override JSON、按键重绑定或 Settings UI。
- Hotbar UI、拖放、图标、名称、数量或冷却显示。
- 运行时 Bind、Replace、Swap、Clear Entry。
- Hotbar Entry Changed 通知。
- ItemDefinition、ItemInstanceId 或物品使用。
- HotbarUseSession。
- `Released` 或 `Canceled` 到 Ability 的业务路由。
- 蓄力、抬起释放、蓄满自动释放或持续施法。
- 输入缓冲、连招队列或重复输入合并。
- 移动打断、技能互相打断或角色状态机。
- 目标选择、Animancer、GameplayCue 或 UI 失败反馈。
- 临时场景、测试角色、相机或自动 Bootstrap。
- 修改 ASC 的重复授予规则。

## 4. 两层映射

键位和快捷栏内容必须是两套独立数据：

```text
Keyboard/1
  -> GameplayButtonAction.Hotbar01

HotbarSlotId.Slot01
  -> HotbarEntry(AbilityId)
```

规则：

- Input Action Binding 回答“哪个物理按键对应哪个槽位输入”。
- HotbarLayout 回答“这个槽位当前绑定什么内容”。
- 未来重绑定只修改第一层，不修改角色快捷栏布局。
- 未来角色存档只修改第二层，不修改全局按键设置。
- InputModule 不读取 HotbarLayout。
- HotbarModule 不读取 Unity InputAction、Key 或 Binding。

## 5. 总体所有权

```text
InputModule : TEngine Module
  owns physical input and GameplayInputSnapshot
  binds one IGameplayInputSink

HotbarModule : TEngine Module
  owns registered IHotbarLayoutProvider
  owns current immutable HotbarLayout

PlayerInputController : plain C# object, IGameplayInputSink
  references IInputModule
  references IActorModule
  references IHotbarModule
  references IMovementBasisProvider
  owns ControlledActorId
  owns GameplayInputSinkBindingHandle
  owns reusable AbilitySpecHandle query buffer

ActorModule
  owns Actor
    owns MovementComponent
    owns AbilitySystemComponent
      owns AbilitySpec and AbilityExecution
```

规则：

- HotbarModule 不获取当前 Actor，也不调用 ASC。
- PlayerInputController 是连接输入、当前 Actor、Hotbar 和 ASC 的业务控制器。
- PlayerInputController 不是 TEngine Module。
- InputModule 不创建 PlayerInputController。
- HotbarModule 不创建 PlayerInputController。
- 模块定位只发生在外部组合入口；Controller 内部使用构造参数提供的接口。

## 6. 目录与命名空间

本阶段目标目录：

```text
Assets/GameScripts/HotFix/GameLogic/
├─ Module/
│  └─ CombatModule/
│     ├─ InputModule/
│     │  ├─ IInputModule.cs
│     │  ├─ IGameplayInputSink.cs
│     │  └─ ... existing module boundaries
│     └─ HotbarModule/
│        ├─ IHotbarModule.cs
│        ├─ IHotbarLayoutProvider.cs
│        ├─ HotbarModule.cs
│        └─ HotbarModuleResult.cs
│
└─ Combat/
   ├─ Input/
   │  ├─ PlayerInputController.cs
   │  └─ PlayerInputControllerResult.cs
   └─ Hotbar/
      ├─ HotbarLayout.cs
      ├─ HotbarSlotId.cs
      ├─ HotbarEntry.cs
      └─ CodeHotbarLayoutProvider.cs
```

规则：

- `Module` 目录只保存 TEngine Module 的接口、入口、生命周期和外部依赖边界。
- 真实战斗逻辑和运行时数据放在 `GameLogic/Combat`。
- 本阶段只迁移 GameplayInputRouter 及其 Result。
- S4-A 已经位于旧目录的其他接口和适配器暂不迁移。
- 命名空间最多三层，统一使用：

```text
GameLogic.Combat.Input
GameLogic.Combat.Hotbar
```

- 代码命名统一为 `Hotbar`，不使用 `HotBar`。

## 7. HotbarSlotId

固定枚举：

```csharp
internal enum HotbarSlotId : byte
{
    None = 0,
    Slot01 = 1,
    Slot02 = 2,
    // ...
    Slot16 = 16,
}
```

规则：

- `default` 和 `None` 无效。
- Slot01 至 Slot16 的数值固定，未来可以进入角色存档。
- 不使用数组下标、Input Action 枚举或键盘 Key 作为持久身份。
- HotbarLayout 内部数组索引可以使用 `(int)slotId - 1`。
- 所有对外入口仍必须校验 SlotId，不能只依赖数组访问异常。
- 本阶段不增加动态槽位数量或字符串 SlotId。

## 8. HotbarEntry

首版 Entry 只保存 Ability 的稳定业务身份：

```csharp
internal readonly struct HotbarEntry
{
    internal long AbilityId { get; }

    internal bool IsEmpty => !AbilityId.IsValid;
}
```

规则：

- `default(HotbarEntry)` 表示 Empty。
- 非空 Entry 必须包含有效 AbilityId。
- Entry 不保存 AbilitySpecHandle，因为 Spec Handle 属于某个 Actor ASC 的运行时实例。
- Entry 不保存 AbilityExecutionId，因为每次激活都会变化。
- Entry 不保存 ActorId，因为同一布局要相对当前受控 Actor 解析。
- Entry 不保存 AbilityDefinition、AbilityLevel、图标、名称或键位。
- Entry 暂不保存 Item 数据；物品系统有真实身份后再扩展 Entry 模型。

## 9. HotbarLayout

HotbarLayout 是 HotbarModule 内存中的当前布局：

```text
HotbarLayout
  -> fixed HotbarEntry[16]
```

规则：

- 构造完成后不可变。
- 始终包含 16 个槽位；空槽位保存 default Entry。
- 不暴露内部数组。
- 不提供 Bind、Replace、Swap 或 Clear。
- 不保存版本号、角色 ID 或配置来源。
- 不执行 Provider 读取、ASC 查询或 IO。
- HotbarModule 注册时先构造候选 Layout，验证完成后一次性发布。

## 10. IHotbarLayoutProvider

Provider 接口物理上放在 Module/CombatModule/HotbarModule，因为它表示使用 HotbarModule 时由外部提供的初始化依赖：

```csharp
internal interface IHotbarLayoutProvider
{
    bool TryGetEntry(
        HotbarSlotId slotId,
        out HotbarEntry entry);
}
```

返回语义：

- `true`：该槽位存在非空 Ability Entry。
- `false`：该槽位为空，`entry` 必须为 default。
- Provider 只回答布局数据，不查询 Actor 或 ASC。
- Module 注册时依次读取 Slot01 至 Slot16。
- 注册完成后的普通查询不再调用 Provider。
- Provider 不拥有 HotbarModule，也不主动发布数据。
- 当前不增加 Snapshot、版本、迁移或写回接口。

## 11. CodeHotbarLayoutProvider

首版代码 Provider 通过构造参数接收测试布局：

```csharp
CodeHotbarLayoutProvider(
    IReadOnlyDictionary<HotbarSlotId, AbilityId> bindings)
```

规则：

- 构造时复制输入字典到自己的 16 槽数组。
- 不长期持有外部可变字典。
- 字典未包含的槽位视为空槽位。
- `HotbarSlotId.None`、越界槽位和无效 AbilityId 属于代码配置错误，构造失败。
- Provider 内部不写死某个测试 AbilityId。
- 测试技能与槽位的具体组合由外部启动组合层决定。
- 未来 SaveModule 将存档加载到内存后，可以新增 SaveHotbarLayoutProvider；HotbarModule 不需要改变。

## 12. HotbarModule 状态

状态固定为：

```text
None
  -> OnInit
WaitingForProvider
  -> RegisterLayoutProvider success
Active
  -> Shutdown
Shutdown
```

规则：

- OnInit 只完成状态初始化，不读取布局数据。
- 只有 WaitingForProvider 可以注册 Provider。
- 注册失败保持 WaitingForProvider，允许修正后重试。
- 注册成功后不允许再次注册或替换 Provider。
- 只有 Active 可以查询布局。
- Shutdown 清除 Provider 和 Layout 引用并保持幂等。
- Shutdown 后不能重新 OnInit 或重新注册。
- HotbarModule 不实现 IUpdateModule。

## 13. Provider 注册与原子发布

`RegisterLayoutProvider` 流程：

```text
1. 校验 Module 处于 WaitingForProvider
2. 校验 Provider 非空
3. 创建本地候选 HotbarEntry[16]
4. 依次读取 Slot01..Slot16
5. true  -> 校验 Entry 非空且 AbilityId 有效
6. false -> 校验 out Entry 为 default，并写入 Empty
7. 构造候选 HotbarLayout
8. 发布 Provider 和 Layout
9. State = Active
```

规则：

- 全部槽位为空也是合法布局，注册后进入 Active。
- 任意槽位违反 Provider 契约时不发布部分布局。
- 失败不保存候选 Layout，也不进入 Active。
- Provider 抛出的异常直接向调用方暴露；由于发布发生在最后，Module 仍保持 WaitingForProvider。
- Module 成功注册后复制并拥有运行时 Layout，查询不依赖 Provider 后续状态。
- 本阶段不提供 Reload 或 ReplaceLayout。

## 14. IHotbarModule

最小接口：

```text
IsActive
RegisterLayoutProvider(IHotbarLayoutProvider)
GetEntry(HotbarSlotId, out HotbarEntry)
```

不提供：

- Slot 修改接口。
- Provider 注销或替换接口。
- Import/Export。
- 序列化或存档写回。
- UI 通知。
- Ability 或 Item 执行。
- 当前 Actor 管理。

## 15. Hotbar 查询语义

`GetEntry` 使用结构化 Result：

```csharp
HotbarModuleResult GetEntry(
    HotbarSlotId slotId,
    out HotbarEntry entry);
```

规则：

- Module 为 Active 且 SlotId 合法时，查询操作成功。
- 空槽位也是查询成功，返回 `entry.IsEmpty == true`。
- WaitingForProvider、None 或 Shutdown 时拒绝查询。
- SlotId 为 None 或越界时拒绝查询。
- 查询失败时 `entry` 为 default。
- HotbarModule 只回答槽位内容，不把 Empty 转换为技能使用失败。

预期 Result 错误至少区分：

```text
ModuleNotReady
ModuleNotActive
ModuleShutdown
InvalidProvider
ProviderAlreadyRegistered
InvalidSlotId
InvalidProviderEntry
```

其中 Empty 不属于 HotbarModuleError。

## 16. TEngine 与 GameModule 集成

HotbarModule：

```csharp
internal sealed class HotbarModule : Module, IHotbarModule
```

规则：

- 不实现 IUpdateModule。
- Priority 只满足 Module 基类契约，不承载帧顺序语义。
- 外部统一通过 `GameModule.Hotbar` 取得模块。
- `GameModule` 缓存 IHotbarModule，并在 `GameModule.Shutdown()` 清空缓存引用。
- 生产业务代码不重复直接调用 `ModuleSystem.GetModule<IHotbarModule>()`。
- PlayerInputController 构造时接收 IHotbarModule，不在内部访问静态 GameModule。

## 17. PlayerInputController 更名与迁移

S4-A 的 `GameplayInputRouter` 直接更名为 `PlayerInputController`：

```text
GameplayInputRouter.cs
  -> Combat/Input/PlayerInputController.cs

GameplayInputRouterResult.cs
  -> Combat/Input/PlayerInputControllerResult.cs
```

规则：

- 不保留 GameplayInputRouter 兼容别名。
- 类型、构造函数、Result 和测试名称同步修改。
- 命名空间仍为 `GameLogic.Combat.Input`。
- 原 Move、Jump、Basis 和 Sink Binding 行为继续保留。
- 移动文件时保留 Unity `.meta` GUID。
- 本阶段不顺带迁移其他 InputModule 文件。

## 18. PlayerInputController 依赖

构造依赖固定为：

```text
IInputModule
IActorModule
IHotbarModule
IMovementBasisProvider
```

职责：

- 保存当前 ControlledActorId。
- 持有 InputModule 返回的 Sink Binding Handle。
- 将 Move 转换为当前 Actor 的世界空间 MoveIntent。
- 将 Jump Pressed 转换为当前 Actor Movement 的 JumpRequest。
- 将 Hotbar Action 显式转换为 HotbarSlotId。
- 查询当前 Entry，并相对当前 Actor 解析 AbilitySpec。
- 调用 ASC.TryExecuteAbility。

不负责：

- 修改 HotbarLayout。
- 选择目标。
- 判断 Mana、Cooldown、Tag 或技能互斥。
- 创建 AbilityExecution。
- 推进技能时间。
- 播放动画或通知 UI。

## 19. Controller 生命周期

PlayerInputController 是由外部组合入口拥有的普通对象：

```text
Constructed/Active
  -> BindControlledActor
  -> UnbindControlledActor
  -> Shutdown
```

规则：

- 不注册为 TEngine Module。
- 外部负责创建并在首次业务使用前绑定 Actor。
- 更换角色使用显式 Unbind 后 Bind，不提供隐式 Replace。
- 场景退出或玩家控制结束时显式 Shutdown。
- Controller 必须早于 InputModule、ActorModule 和 HotbarModule Shutdown。
- 本阶段不新增自动 Bootstrap、场景组件或当前玩家查找器。

## 20. Hotbar 初始化与 Actor 绑定解耦

PlayerInputController 绑定 Actor 时不要求 HotbarModule 已经 Active：

- HotbarModule 仍在 WaitingForProvider 时，Move 和 Jump 正常工作。
- 此时 Hotbar Pressed 返回 HotbarNotActive，不访问 Layout 或 ASC。
- Provider 注册成功后，无需重新绑定 Actor。
- 后续 Hotbar Pressed 自动使用已经发布的 Layout。
- HotbarModule Shutdown 后，Hotbar 请求继续被拒绝。

这样受控 Actor 生命周期不依赖存档或测试布局的加载顺序。

## 21. 受控 Actor 失效

当前 GameplayInputRouter 在 Actor 消失时会清空 ActorId，但保留 Sink Handle，形成无法重新绑定的半绑定状态。S4-B 修正规则：

- Actor 销毁流程应先调用 `UnbindControlledActor()`。
- Consume 时 Actor 已不存在：忽略本帧 Move 和 Button，不清空 ControlledActorId，不自动解绑 Sink。
- Actor 已停用：同样忽略本帧输入。
- 直接调用 Hotbar 使用入口时返回 ActorNotFound 或 ActorNotActive。
- 调用方仍可正常 Unbind，随后绑定新 Actor。
- 不在 InputModule 分发回调中修改 Sink 注册关系，避免遍历期间重入。
- Shutdown 继续负责最终解绑和清理。

## 22. Action 到 Slot 的显式映射

PlayerInputController 使用显式映射：

```text
GameplayButtonAction.Hotbar01 -> HotbarSlotId.Slot01
GameplayButtonAction.Hotbar02 -> HotbarSlotId.Slot02
...
GameplayButtonAction.Hotbar16 -> HotbarSlotId.Slot16
```

规则：

- 不通过两个枚举的整数偏移强制转换。
- GameplayButtonAction 属于输入协议。
- HotbarSlotId 属于快捷栏与未来存档协议。
- 两个枚举以后可以独立增加成员。
- 非 Hotbar Action 不进入转换。
- 已经通过输入协议校验却无法转换的 Hotbar Action 属于程序契约错误。

## 23. 首版输入阶段

本阶段只消费：

```text
Hotbar + Pressed
```

规则：

- 每个 Pressed 立即同步尝试使用一次槽位。
- Released 是合法输入事实，但本阶段忽略。
- Canceled 是合法输入事实，但本阶段忽略。
- 不创建 HotbarUseSession。
- 不计算 HeldDuration。
- 不向 Ability 发送 Press/Release/Cancel 命令。
- 未来出现真实蓄力、抬起释放需求时，再设计 Session 与请求上下文。

## 24. AbilitySpec 解析规则

HotbarEntry 保存 AbilityId，Controller 在当前 Actor ASC 中查询运行时 Spec：

```text
0 handles  -> AbilityNotGranted
1 handle   -> ASC.TryExecuteAbility(handle)
>1 handles -> DuplicateAbilitySpecs
```

规则：

- 只有恰好一个 Handle 时允许激活。
- 查询到多个时不选择第一个、最后一个或最高等级 Spec。
- 重复结果违反“单 Actor 单 AbilityId 单 Spec”的业务约定。
- 本阶段返回数据错误，但不修改 ASC 的 GrantAbility 实现。
- AbilityLevel 仍由 AbilitySpec 与 Execution 现有规则管理，Hotbar Entry 不保存 Level。

## 25. 查询 Buffer

PlayerInputController 持有可复用列表：

```csharp
private readonly List<AbilitySpecHandle> _abilitySpecBuffer = new(1);
```

流程：

1. 查询前 Clear。
2. 调用 ASC.GetAbilitySpecHandles。
3. 根据返回数量处理。
4. 只有数量为 1 时读取第一个 Handle。
5. 流程结束后 Clear。

规则：

- 不为每次按键创建临时 List。
- Buffer 只在 Unity 主线程同步使用。
- 本阶段不支持重入、并行或异步 Hotbar 使用。
- 如果未来出现嵌套调用，再修改 ASC 查询 API，而不是现在预埋复杂池化。

## 26. 激活调用链

Controller 提供可测试的同步入口：

```csharp
internal PlayerHotbarUseResult TryUseHotbarSlot(
    HotbarSlotId slotId);
```

`Consume()` 负责把 Hotbar Action 映射为 SlotId，再调用该入口；本阶段暂不消费返回值。

一次 Hotbar Pressed 的完整同步流程：

```text
1. 校验 Controller Active 且已绑定 Actor
2. 显式转换 Action -> HotbarSlotId
3. 校验 HotbarModule Active
4. HotbarModule.GetEntry(slotId)
5. Entry Empty -> EmptySlot
6. ActorModule.TryGetActor(ControlledActorId)
7. 校验 Actor Active
8. 从 Actor 获取 ASC
9. 通过 AbilityId 查询 Spec Handles
10. 校验结果数量恰好为 1
11. ASC.TryExecuteAbility(handle)
12. 返回 PlayerHotbarUseResult
```

规则：

- Controller 不提前检查 Mana、Cooldown、Tag 或排他状态。
- ASC 是技能能否激活的唯一业务裁决者。
- 激活调用发生在 InputModule 分发 Snapshot 的同一帧，不等待 Actor Tick。
- AbilityExecution 的时间推进仍由后续 Actor.Tick 驱动。

## 27. Result 分层

生命周期操作继续使用：

```text
PlayerInputControllerResult
```

它负责 Bind、Unbind、Input Sink 和 Controller Shutdown 前置状态。

单次快捷栏使用使用：

```text
PlayerHotbarUseResult
```

Controller 层错误至少区分：

```text
ControllerNotActive
ControlledActorNotBound
HotbarNotActive
InvalidSlotId
EmptySlot
ActorNotFound
ActorNotActive
AbilityNotGranted
DuplicateAbilitySpecs
AbilityExecutionRejected
```

PlayerHotbarUseResult 同时保留：

```text
HotbarModuleResult
ExecuteAbilityError
```

规则：

- Hotbar 查询失败保留 HotbarModuleResult。
- 找到唯一 Spec 后，原样保存 ASC 返回的 ExecuteAbilityError。
- AbilityExecutionRejected 只表示请求已经送到 ASC 但被拒绝。
- 冷却中、资源不足、AbilityDisabled、AnotherAbilityActive 等具体原因直接读取 ExecuteAbilityError，不在 Controller 重复定义。
- 技能激活失败属于正常业务拒绝，不抛异常。
- 非法输入事件、不可达枚举或内部状态矛盾属于程序错误，可以抛异常。
- Consume 暂时调用并忽略 Hotbar Result；Result 用于测试，并为未来 UI/音效反馈保留依据。

## 28. 同帧事件顺序

PlayerInputController 按 GameplayInputSnapshot.ButtonEvents 的现有顺序同步处理：

```text
Hotbar01 Pressed
Hotbar02 Pressed
```

执行顺序：

```text
TryUse Slot01
TryUse Slot02
```

规则：

- 不合并、不去重、不排序。
- 同一帧重复 Pressed 同一槽位也分别尝试。
- 第一次激活后第二次是否成功，由 ASC 当时状态决定。
- 当前 ASC 的排他规则通常会让第二次返回 AnotherAbilityActive。
- Controller 不实现输入互斥或技能队列。
- 本阶段不建立延迟到 Actor Tick 的命令队列。

## 29. 暂停、失焦与取消

S4-A 的输入事实继续有效：

- Gameplay Suspend 期间不分发新的 Hotbar Pressed。
- 暂停不会取消已经存在的 AbilityExecution。
- 暂停恢复后不补发暂停期间新按下的 Hotbar Pressed。
- 应用失焦、Sink Unbind 和 Shutdown 可以生成 Canceled。
- S4-B 忽略 Released 和 Canceled，因此不会结束已经激活的技能。
- AbilityExecution 继续由 ASC 和 Actor entityDeltaTime 驱动；完全暂停时 Tick(0)，恢复后继续。

未来实现蓄力或抬起释放时，必须在 HotbarUseSession 阶段重新审查 Released、Canceled 和 Suspend 的对应行为。

## 30. 外部组合方式

概念启动顺序：

```csharp
IHotbarModule hotbar = GameModule.Hotbar;

var provider = new CodeHotbarLayoutProvider(bindings);
HotbarModuleResult registerResult =
    hotbar.RegisterLayoutProvider(provider);

var controller = new PlayerInputController(
    GameModule.Input,
    GameModule.Actor,
    hotbar,
    movementBasisProvider);

controller.BindControlledActor(actorId);
```

规则：

- 上述代码表示依赖组装，不要求本阶段添加到 GameApp 或场景。
- Hotbar Provider 可以先于或晚于 Controller 的 Actor Binding 注册。
- 首次正式 Hotbar 使用前应完成 Provider 注册。
- 外部持有 Controller，并负责 Unbind 和 Shutdown。
- 本阶段不自动创建测试 Actor、授予技能或设置 Slot01。

## 31. 失败矩阵

| 条件 | 结果 | 是否调用 ASC |
|---|---|---|
| Controller 已关闭 | ControllerNotActive | 否 |
| 未绑定 Actor | ControlledActorNotBound | 否 |
| Hotbar 未 Active | HotbarNotActive | 否 |
| SlotId 非法 | InvalidSlotId | 否 |
| 槽位为空 | EmptySlot | 否 |
| Actor 不存在 | ActorNotFound | 否 |
| Actor 非 Active | ActorNotActive | 否 |
| AbilityId 对应 0 个 Spec | AbilityNotGranted | 否 |
| AbilityId 对应多个 Spec | DuplicateAbilitySpecs | 否 |
| ASC 拒绝激活 | AbilityExecutionRejected + ExecuteAbilityError | 是 |
| ASC 创建有效 Execution | Success + AbilityExecutionId | 是 |

规则：

- 以上可预期失败不破坏 Controller Binding。
- 失败不自动清空槽位或移除 AbilitySpec。
- 失败不排队等待冷却或资源恢复。
- 本阶段不直接打印每次失败日志。

## 32. HotbarModule 测试

EditMode 测试至少覆盖：

| 用例 | 期望 |
|---|---|
| OnInit | WaitingForProvider，IsActive=false |
| 注册空布局 | 成功进入 Active，16 槽均 Empty |
| 注册代码布局 | 指定槽位返回对应 AbilityId |
| Provider 输入字典后续修改 | 不影响 Code Provider 已复制数据 |
| Provider 注册后状态变化 | 不影响 Module 已复制 Layout |
| null Provider | 结构化失败，仍可重试 |
| Provider 返回非法 Entry | 原子失败，无部分布局 |
| Provider false 但返回非空 Entry | 契约失败 |
| 注册失败后重试 | 有效 Provider 可以成功注册 |
| Active 后重复注册 | 拒绝，不替换现有布局 |
| None/越界 Slot | 查询失败 |
| Active 空槽位 | 查询成功且 Entry Empty |
| Waiting/Shutdown 查询 | 拒绝且 out Entry 为 default |
| Shutdown 重复调用 | 幂等 |

## 33. PlayerInputController 测试

保留并重命名 S4-A Router 测试，同时增加：

| 用例 | 期望 |
|---|---|
| 原 Move/Jump/Basis | 行为不回归 |
| Hotbar01..16 Pressed | 显式映射到 Slot01..16 |
| Released/Canceled | 不调用 ASC |
| Hotbar WaitingForProvider | HotbarNotActive，Move/Jump 仍工作 |
| Empty Slot | EmptySlot |
| Ability 未授予 | AbilityNotGranted |
| Ability 重复授予 | DuplicateAbilitySpecs，不选择任一 Spec |
| 有效唯一 Spec | 创建 AbilityExecution |
| ASC Cooldown 拒绝 | 保留 ExecuteAbilityError.CooldownActive |
| ASC 资源拒绝 | 保留对应 ExecuteAbilityError |
| 同帧两个 Pressed | 按 ButtonEvents 顺序处理 |
| Actor 被移除 | 不清 ActorId、不自动 Unbind、不形成半绑定状态 |
| Actor 被移除后显式 Unbind | 成功清理 Sink，可绑定新 Actor |
| Controller Shutdown | 自动 Unbind 且幂等 |

本阶段不创建临时场景，不使用真实 CharacterController、相机或 UI 进行集成测试。

## 34. 构建与回归

- 现有 GAS、Actor、Movement 和 Input EditMode 测试继续编译通过。
- 原 GameplayInputRouterTests 重命名后保持原覆盖范围。
- 新增 HotbarModule 与 Ability 输入桥接测试。
- GameLogic 工程编译无新增 warning 或 error。
- Combat EditModeTests 工程严格编译无 warning 或 error。
- Unity 原生 EditMode Test Runner 执行新增测试并记录结果。
- S4-A 尚未完成的 Unity 原生 InputTestFixture 验收仍然保留。
- 本阶段不新增生产测试场景或自动 PlayMode Bootstrap。
- 如果当前环境无法调用 Unity Test Runner，交付时必须明确未完成项。

## 35. 验收标准

- HotbarModule 是独立 TEngine Module，且不实现 IUpdateModule。
- HotbarModule OnInit 不做 IO，只进入 WaitingForProvider。
- Provider 注册后，Module 原子发布固定 16 槽布局。
- 空槽位是合法布局状态，不是模块查询错误。
- HotbarEntry 首版只保存 AbilityId。
- AbilitySpecHandle 始终相对当前 Actor ASC 动态解析。
- 单 Actor 同 AbilityId 查询到多个 Spec 时拒绝激活。
- InputModule 仍不依赖 Actor、Hotbar 或 GAS。
- GameplayInputRouter 已更名并迁移为 PlayerInputController。
- PlayerInputController 通过显式依赖连接 Input、Actor、Hotbar 和 Movement Basis。
- Hotbar01 至 Hotbar16 使用显式 Slot 映射。
- Pressed 可以完整到达 ASC.TryExecuteAbility 并创建 AbilityExecution。
- Released 和 Canceled 当前不触发业务行为。
- ASC 激活拒绝原因不被 Controller 吞掉或重新发明。
- 同帧多个 Pressed 按原事件顺序执行，不建立输入队列。
- Actor 消失不会留下 ActorId 与 Sink Handle 不一致的半绑定状态。
- 不引入存档 IO、UI、Item、HotbarUseSession、蓄力、重绑定或临时场景。

## 36. 实现批次

收到明确实现指令后，按以下顺序实施：

| 批次 | 内容 | 完成标志 |
|---|---|---|
| S4-B1 | HotbarSlotId、Entry、Layout、Provider、Result | 纯数据与 Provider 测试通过 |
| S4-B2 | IHotbarModule、HotbarModule、GameModule.Hotbar | Module 生命周期与查询测试通过 |
| S4-B3 | Router 重命名、目录迁移和原测试迁移 | 原 Move/Jump/Input 回归通过 |
| S4-B4 | Hotbar Pressed 到唯一 AbilitySpec 和 ASC 激活 | 端到端 EditMode 测试通过 |
| S4-B5 | 严格构建、完整回归和文档实现记录 | 无新增编译问题，记录 Unity 验收状态 |

## 37. 已确认规则汇总

1. HotbarModule 是全局唯一 TEngine Module，但当前只管理一份运行时布局。
2. HotbarModule 不执行存档 IO、序列化或反序列化。
3. OnInit 不读取数据，只进入 WaitingForProvider。
4. Provider 在 OnInit 后、首次业务使用前通过 RegisterLayoutProvider 手动注册。
5. 注册成功后不允许重复注册；失败保持 WaitingForProvider 并允许重试。
6. HotbarModule 不实现 IUpdateModule。
7. IHotbarLayoutProvider 放在 Module 目录，表示模块的外部初始化依赖。
8. Provider false 表示 Empty，Module 注册时复制全部 16 个槽位。
9. 当前使用 CodeHotbarLayoutProvider，未来可以增加 SaveHotbarLayoutProvider。
10. 暂不设计 HotbarLayoutSnapshot、存档版本或迁移。
11. HotbarSlotId 使用固定 byte 枚举，None=0，Slot01..16=1..16。
12. HotbarEntry 首版只保存 AbilityId，不保存 SpecHandle、ExecutionId 或 ActorId。
13. 当前业务约定单 Actor 的同一 AbilityId 只对应一个 AbilitySpec。
14. 暂不修改 ASC，重复授予仍然允许；解析到多个 Spec 时由 Controller 返回数据错误。
15. PlayerInputController 保留 Input 到当前 Actor 的路由职责，HotbarModule 只保存槽位内容。
16. GameplayInputRouter 直接更名并迁移，不保留旧类型别名。
17. Input Action 到 HotbarSlotId 使用显式映射，不依赖枚举整数关系。
18. 首版只处理 Pressed 立即激活，Released 和 Canceled 暂时忽略。
19. 不实现 HotbarUseSession、输入缓冲、蓄力、抬起释放或持续施法。
20. AbilityId 查询必须得到唯一 SpecHandle 才能调用 ASC。
21. Controller 使用可复用 List，避免每次按键分配查询集合。
22. Controller Result 与 ExecuteAbilityError 分层，GAS 玩法拒绝不抛异常。
23. 同帧多个 Pressed 按 Snapshot 原顺序同步执行。
24. Hotbar 未 Active 不阻止 Actor Binding，也不影响 Move 和 Jump。
25. Actor 消失时不在 Consume 中清空 ActorId 或自动解绑，避免半绑定与重入。
26. PlayerInputController 是外部拥有的普通 C# 对象，不新增自动 Bootstrap。
27. Module 目录只保存 Module 设计；新的真实战斗逻辑放在 GameLogic/Combat。

以上规则已经逐项讨论并确认。本文档是 S4-B 代码实现和验收的唯一阶段基线。

## 38. 实现记录

实现日期：2026-07-31。

已完成：

- 实现 HotbarSlotId、HotbarEntry、不可变 HotbarLayout 和 CodeHotbarLayoutProvider。
- 实现 IHotbarModule、IHotbarLayoutProvider、HotbarModuleResult 与 HotbarModule。
- HotbarModule 支持 WaitingForProvider、原子发布、失败重试、空布局、结构化查询和幂等 Shutdown。
- 在 GameModule 增加 Hotbar 模块缓存入口和 Shutdown 清理。
- GameplayInputRouter 已迁移并更名为 PlayerInputController，原 `.meta` GUID 保持不变。
- PlayerInputController 已接入 IHotbarModule、显式 16 槽映射、唯一 AbilitySpec 查询 Buffer 和 ASC.TryExecuteAbility。
- Released/Canceled 保持无业务行为，同帧多个 Pressed 按 Snapshot 顺序同步处理。
- 修复受控 Actor 销毁时清空 ActorId 但遗留 Sink Handle 的半绑定问题。
- 原 GameplayInputRouterTests 已迁移为 PlayerInputControllerTests，原 `.meta` GUID 保持不变。
- 新增 HotbarModuleTests，并扩展 Controller 到 ASC 的垂直链路测试。

验证结果：

- 新增 HotbarModule 与 PlayerInputController Fixture 使用 Unity 2022.3.62f2 随附 Mono 执行，43/43 通过。
- 43 个用例包含 Hotbar 生命周期、Provider 原子发布、16 个 Action 到 Slot 的逐一映射、Empty/Missing/Duplicate、ASC 拒绝透传、同帧顺序和 Actor 销毁解绑。
- GameLogic.csproj 在 warnings-as-errors 模式下编译通过，验证命令仅抑制项目既有 UI 文件的 CS0169 和 CS8632，结果为 0 warning、0 error。
- GameLogic.Combat.EditModeTests.csproj 使用相同严格参数编译通过，结果为 0 warning、0 error。

待 Unity Editor 验收：

- 当前 Unity Editor 占用项目且尚未刷新生成项目文件，完整原生 EditMode Test Runner 未自动执行。
- 需要在 Editor 完成 Asset Refresh 后确认脚本导入无错误，并运行完整 Combat EditMode 回归。
- S4-A 尚未完成的 InputTestFixture 原生验收继续保留。

## 39. HotbarModule 瘦身修订

修订日期：2026-08-04。

本节取代本文档中关于 `HotbarModuleResult`、`HotbarModuleError`、
`HotbarModuleState`、`IsActive` 和生命周期查询失败的旧设计：

- 删除 `HotbarModuleResult.cs`，普通注册与查询不再返回结构化 Result。
- `RegisterLayoutProvider` 返回 `void`；空 Provider、重复注册和 Provider 契约错误直接抛异常。
- `GetEntry` 直接返回 `HotbarEntry`；空槽位仍是合法值，非法槽位直接抛异常。
- 未注册布局时查询属于调用顺序错误，直接抛异常。
- 删除 Module 内部的 None、WaitingForProvider、Active、Shutdown 状态及 `IsActive`。
- ModuleSystem 负责生命周期调用纪律，HotbarModule 不再为非法生命周期调用提供恢复分支。
- HotbarModule 只保留发布后的不可变布局快照，不再持有 Provider。
- Provider 校验完成后才发布布局，校验异常不会留下半发布状态，调用方修正后仍可重新注册。
