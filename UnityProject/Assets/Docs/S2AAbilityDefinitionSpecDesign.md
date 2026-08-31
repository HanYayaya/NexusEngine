# S2-A AbilityDefinition 与 AbilitySpec 详细设计

> 文档状态：代码已实现，等待 Unity EditMode Test Runner 最终验证
>
> 上级设计：[首个垂直切片详细设计](FirstVerticalSliceDetailedDesign.md)
>
> 前置任务：[S1-C GAS 运行时身份与最小 ASC 容器详细设计](S1CAbilitySystemComponentDesign.md)
>
> 本文档只实现 Ability 的稳定定义和 ASC 持有实例，不实现 AbilityExecution、输入、阶段、Task、GameplayEffect 或动画。

## 1. 任务目标

在最小 ASC 容器之上建立 Ability 的持有层，使 Actor 可以获得、查询、升级、启用、禁用和移除技能，并为 Hotbar 和后续 AbilityExecution 提供稳定的 `AbilitySpecHandle`。

本阶段需要解决：

1. 全局技能定义、ASC 持有实例和单次释放如何分层。
2. 技能定义如何使用稳定 ID，而不依赖字符串或运行时对象身份。
3. 同一个 AbilityId 在同一个 ASC 内重复授予时如何表达。
4. AbilitySpec 的 Level 如何作为计算上下文，而不是固定乘数。
5. 授予、查询、修改和移除如何保持 Handle 所有权与失败原子性。
6. AbilitySpec 如何保持只读外部边界，不反向依赖装备、背包或 Hotbar。
7. ASC Shutdown 如何确定性清理全部 AbilitySpec。

Ability 持有链如下：

```text
上层配置系统
  -> AbilityDefinition
  -> ASC.GrantAbility(definition, level)
  -> AbilitySpec
  -> AbilitySpecHandle
  -> future Hotbar Slot
  -> future ASC.TryExecuteAbility(handle, request)
```

## 2. 本任务范围

### 2.1 包含

- `AbilityId` 使用 `long` 作为稳定 ID。
- `AbilityDefinition` 配置接口。
- ASC 独占的内部 `AbilitySpec`。
- 对外只读 `AbilitySpecSnapshot`。
- AbilitySpec 的 Level 和 Enabled 状态。
- `GrantAbility` 原子授予。
- 按 AbilitySpecHandle 查询。
- 按 AbilityId 判断和追加查询 Handle。
- `SetAbilityLevel`。
- `SetAbilityEnabled`。
- `RemoveAbility`。
- 重复 AbilityId 的独立 Spec 语义。
- AbilitySpec 的稳定授予顺序。
- ASC Shutdown 的 Spec 清理接入。
- 直接返回值、契约异常边界和 EditMode 测试。

### 2.2 不包含

- Ability 行为类或行为工厂。
- `TryExecuteAbility` 和 `AbilityExecution`。
- 排他激活组、并发策略和输入缓存。
- Press、Release、Cancel 输入生命周期。
- Charge、Casting、Active、Recovery 阶段。
- AbilityTask、GameplayEvent 和打断。
- Targeting、目标快照和命中上下文。
- Cost、Cooldown、Commit 和 GameplayEffect。
- Animancer、动画资源和 GameplayCue。
- AbilitySpec 公共事件、UI Bridge 或 TEngine `GameEvent`。
- 装备、技能树、背包和 Hotbar 的具体实现。
- Luban 表、存档格式和资源加载。

## 3. Ability 三层模型

### 3.1 AbilityDefinition

`AbilityDefinition` 表示全局共享的不可变技能定义：

```text
AbilityId
DebugName
MaxLevel
```

它不保存：

```text
Owner ASC
角色当前技能等级
Enabled 状态
当前目标
当前输入
当前阶段
Cooldown 剩余时间
AbilityTask
单次 Commit 状态
```

多个 ASC 可以共享同一个 Definition 实例。Definition 创建完成后不允许修改。

### 3.2 AbilitySpec

`AbilitySpec` 表示某个 ASC 实际持有的一份技能：

```text
AbilitySpecHandle
AbilityDefinition
Level
IsEnabled
```

规则：

- 每个 AbilitySpec 只属于一个 ASC。
- AbilitySpec 生命周期通常长于单次释放。
- 相同 Definition 可以产生多个彼此独立的 Spec。
- AbilitySpec 不保存 Execution、Task、目标和阶段状态。
- Cooldown 后续由 GameplayEffect 表达，不存放在 Spec。

### 3.3 AbilityExecution

`AbilityExecution` 表示 AbilitySpec 的某一次具体释放：

```text
AbilityExecutionId
AbilitySpecHandle
AbilityLevel Snapshot
Input Snapshot
Target Snapshot
Phase
Tasks
Commit State
End Reason
```

AbilityExecution 不在 S2-A 实现，但 S2-A 必须保证 Spec 数据不会承担上述单次执行职责。

关系示例：

```text
Fireball AbilityDefinition
  -> Player ASC / Spec A / Level 5
      -> future Execution 1
      -> future Execution 2
  -> Enemy ASC / Spec B / Level 2
      -> future Execution 3
```

## 4. AbilityId

### 4.1 数据结构

```csharp
long AbilityId
```

规则：

- `0` 为无效 ID。
- AbilityId 使用稳定整数，可以进入配置、存档和 Hotbar 持久化数据。
- 不使用字符串、类型名、对象引用或 `GetHashCode()` 生成身份。
- 支持同类型相等、稳定哈希和日志输出。
- `0` 之外的值直接作为 ID 使用，不引入额外的 ID 包装类型。

### 4.2 AbilityId 与 AbilitySpecHandle

```text
AbilityId
    表示技能定义身份，例如 Fireball

AbilitySpecHandle
    表示某个 ASC 持有的某一份 Fireball
```

同一个 AbilityId 可以同时对应：

- 不同 ASC 的多个 Spec。
- 同一个 ASC 内不同来源的多个 Spec。
- 不同 Level 和 Enabled 状态的多个 Spec。

运行时修改和移除必须使用 AbilitySpecHandle，不能使用 AbilityId 猜测具体实例。

## 5. AbilityDefinition

### 5.1 最小字段

```csharp
internal sealed class AbilityDefinition
{
    long Id { get; }
    string DebugName { get; }
    int MaxLevel { get; }
}
```

Definition 通过接口约束配置标准。具体配置实现由外部提供，多个 Spec 可以共享同一份定义对象。

### 5.2 Definition 有效性

有效 Definition 必须满足：

```text
Id.IsValid
DebugName 非 null、非空、非纯空白
MaxLevel >= 1
```

`GrantAbility` 对 Definition 进行防御性验证：

- Id 无效返回 `InvalidAbilityId`。
- 其他结构无效返回 `InvalidDefinition`。
- 普通配置错误不抛异常。

Definition Provider 也应在构建阶段提前验证唯一 ID 和完整数据，避免把无效 Definition 传入运行时。

### 5.3 Level 支持

第一版等级使用连续区间：

```csharp
SupportsLevel(level)
    => level >= 1 && level <= MaxLevel;
```

规则：

- 没有等级变化的技能使用 `MaxLevel = 1`。
- 第一版不支持只允许 `1、3、5` 等稀疏等级。
- MaxLevel 只负责范围验证，不参与任何数值公式。
- AbilitySpec 保存当前 Level，不复制每级数值配置。

### 5.4 Level 不是固定乘数

禁止在 GAS Core 内隐式使用：

```text
Value = BaseValue * AbilityLevel
```

Level 是技能档位索引和计算上下文。不同字段可以使用完全不同的数据：

```text
Level       1     2     3     4
Damage     20    31    47    70
ManaCost   10    12    18    25
Cooldown    8     8     7     6
CastTime  1.0   0.9  0.65  0.65
```

后续字段可以使用离散配置、曲线、自定义计算器、Attribute 或 SetByCaller。Definition Provider 负责保证数值来源覆盖 `1..MaxLevel`。

### 5.5 本阶段不进入 Definition 的字段

以下字段在对应阶段确认后扩展：

```text
Ability 行为类型
Ability Tags
Execution Required/Blocked Tags
阶段配置
Cost
Cooldown
GameplayEffect
Targeting
动画和资源地址
```

## 6. Definition 查找边界

### 6.1 Definition 传入边界

配置系统负责从代码 Provider、Luban 表或其他配置上下文生成并解析 `AbilityDefinition`。GAS 不维护静态全局 Definition 表，也不通过 DebugName 或字符串查找技能。

应用流程：

```text
AbilityId from save/config
  -> 上层配置系统
  -> AbilityDefinition
  -> ASC.GrantAbility(definition, level)
```

ASC 只保存不可变 Definition 引用，不负责 Definition 的加载、卸载和资源生命周期。

## 7. AbilitySpec 内部模型

### 7.1 运行时记录

```csharp
internal sealed class AbilitySpec
{
    internal AbilitySpecHandle Handle { get; }
    internal AbilityDefinition Definition { get; }
    internal int Level { get; private set; }
    internal bool IsEnabled { get; private set; }
}
```

AbilitySpec 只由所属 ASC 创建、修改和销毁。构造函数不向 GAS 外部调用方开放。

### 7.2 默认状态

新授予 Spec：

```text
Handle = 本次成功分配的 AbilitySpecHandle
Definition = GrantAbility 输入 Definition
Level = GrantAbility 输入 Level
IsEnabled = true
```

### 7.3 不保存 Grant Source

AbilitySpec 不保存：

```text
object SourceObject
Equipment 引用
ItemInstance 引用
SkillTree Node 引用
ActiveGameplayEffect 引用
```

谁成功授予 Spec，谁保存返回的 AbilitySpecHandle，并在来源失效时负责移除：

```text
Equipment / GameplayEffect / Actor Initialization
  -> GrantAbility
  -> 保存 AbilitySpecHandle
  -> 来源结束时 RemoveAbility(handle)
```

这与 AttributeModifierHandle 和 GameplayTagGrantHandle 的来源所有权一致。

### 7.4 Grant Source 与 Execution Source 分离

```text
Grant Source
    解释角色为什么拥有技能

Execution Source
    解释本次释放由哪件武器、物品或上下文触发
```

Execution Source 后续进入类型化 `AbilityExecutionRequest` 或 Ability Context，不使用 AbilitySpec 上的通用 `object SourceObject`。

## 8. AbilitySpecSnapshot

### 8.1 只读快照

```csharp
internal readonly struct AbilitySpecSnapshot
{
    internal AbilitySpecHandle Handle { get; }
    internal AbilityDefinition Definition { get; }
    internal long AbilityId { get; }
    internal int Level { get; }
    internal bool IsEnabled { get; }
}
```

规则：

- ASC 不向外返回内部 AbilitySpec 引用。
- Definition 不可变，因此 Snapshot 可以安全保存 Definition 引用。
- AbilityId 是便利字段，必须等于 `Definition.Id`。
- Snapshot 是查询时值，后续 Level 或 Enabled 修改不反向改变旧 Snapshot。
- 默认 Snapshot 的 Handle 无效。

### 8.2 内部访问

后续 ASC 创建 AbilityExecution 时直接读取内部 AbilitySpec，不通过外部 Snapshot 往返。

## 9. 重复授予规则

GAS Core 允许同一个 ASC 重复授予相同 AbilityId：

```text
Fireball Spec A / Level 3 / Skill Tree
Fireball Spec B / Level 1 / Equipment
```

规则：

- 每次成功 Grant 都创建独立 AbilitySpecHandle。
- ASC 不自动合并 Level。
- 重复 Grant 不解释为升级。
- ASC 不拒绝重复 AbilityId。
- 是否拒绝、替换或升级由上层技能授予服务决定。
- 多个 Spec 的 Level 和 Enabled 状态彼此独立。
- Cooldown 是否共享由后续 Cooldown Tag 和 GameplayEffect 规则表达。
- Remove 只能影响指定 Handle，不能影响同 AbilityId 的其他 Spec。

## 10. ASC 内部存储

### 10.1 主记录表

```text
Dictionary<AbilitySpecHandle, AbilitySpec> abilitySpecs
```

按 Handle 查询平均 O(1)。

### 10.2 稳定授予顺序

```text
List<AbilitySpecHandle> abilitySpecOrder
```

规则：

- Grant 成功后把 Handle 追加到列表末尾。
- 按 AbilityId 查询按授予顺序返回。
- 不依赖 Dictionary 枚举顺序。
- Remove 从列表中保持顺序地移除，不用末尾交换覆盖。
- Shutdown 按授予顺序逆序清理。

### 10.3 暂不增加 AbilityId 二级索引

`HasAbility` 和按 AbilityId 查询使用 O(n) 扫描。角色通常只持有几十个技能，当前优先保持状态简单和失败原子性。

后续性能数据证明需要优化时，可以在 ASC 内增加二级索引，不改变公开 API。

## 11. GrantAbility

### 11.1 接口

```csharp
internal AbilitySpecHandle GrantAbility(
    AbilityDefinition definition,
    int level = 1);
```

### 11.2 原子流程

```text
校验 ASC Active
  -> 校验 Definition 非空
  -> 校验 AbilityId 有效
  -> 校验 Definition 结构有效
  -> 校验 Level >= 1
  -> 校验 Definition.SupportsLevel(level)
  -> 校验 AbilitySpec LocalValue 未溢出
  -> 创建 AbilitySpec 和 Handle
  -> 写入 Handle Dictionary
  -> 追加授予顺序列表
  -> 递增 LocalValue
  -> 返回 AbilitySpecHandle
```

失败时：

- 不创建可查询 Spec。
- 不修改 Dictionary 或授予顺序列表。
- 不消耗 LocalValue。
- 不影响其他相同 AbilityId 的 Spec。

### 11.3 返回值与契约错误

成功时直接返回 `AbilitySpecHandle`。以下失败表示调用契约或组件生命周期错误，直接抛出参数、状态或溢出异常：

```text
ComponentShutdown
NullDefinition
InvalidAbilityId
InvalidDefinition
InvalidLevel
UnsupportedLevel
HandleOverflow
```

规则：

- 返回 Handle 的 OwnerId 必须等于当前 ASC.Id。
- 只返回 Handle，不返回内部 AbilitySpec。
- 相同 AbilityId 不产生 DuplicateAbility 错误。

## 12. 按 Handle 查询

### 12.1 接口与返回值

```csharp
internal AbilitySpecSnapshot GetAbilitySpec(
    AbilitySpecHandle handle);
```

### 12.2 校验顺序

```text
ASC 是否 Active
  -> Handle 是否结构有效
  -> Handle.OwnerId 是否等于 ASC.Id
  -> Spec 是否存在
  -> 创建 Snapshot
```

契约错误：

```text
ComponentShutdown
InvalidHandle
WrongOwner
NotFound
```

规则：

- ASC 非 Active 时优先抛出 `InvalidOperationException`。
- 成功直接返回 Handle 有效的 `AbilitySpecSnapshot`。
- 非法或错误 Owner 的 Handle 抛出 `ArgumentException`。
- 已移除但结构有效的 Handle 抛出 `KeyNotFoundException`。

## 13. 按 AbilityId 查询

### 13.1 HasAbility

```csharp
internal bool HasAbility(AbilityId abilityId);
```

规则：

- 至少存在一个对应 Spec 时返回 true。
- Disabled Spec 仍然算作已持有。
- AbilityId 无效或 ASC 非 Active 时返回 false。
- 不提供返回单个 SpecHandle 的 `GetAbilitySpec(AbilityId)`。

### 13.2 追加 Handle 查询

```csharp
internal int GetAbilitySpecHandles(
    AbilityId abilityId,
    List<AbilitySpecHandle> results);
```

规则：

- 按稳定授予顺序追加匹配 Handle。
- 不清空调用方列表。
- 返回本次追加数量。
- `results == null` 返回 `0`，不抛异常。
- AbilityId 无效或 ASC 非 Active 时返回 `0`。
- 默认包含 Enabled 和 Disabled Spec。
- 不分配临时结果集合，不使用 LINQ。

## 14. SetAbilityLevel

### 14.1 接口

```csharp
internal void SetAbilityLevel(
    AbilitySpecHandle handle,
    int newLevel);
```

不提供 `UpgradeAbility` 或 `AddAbilityLevel`。技能点、金币、升级条件和前置技能属于上层系统。

### 14.2 校验和错误

```text
ASC Active
  -> Handle 有效
  -> Owner 匹配
  -> Spec 存在
  -> newLevel >= 1
  -> Definition.SupportsLevel(newLevel)
  -> 更新 Level
```

契约错误：

```text
ComponentShutdown
InvalidHandle
WrongOwner
NotFound
InvalidLevel
UnsupportedLevel
```

规则：

- 设置为当前等级是无副作用的成功调用。
- 失败通过参数、状态或 `KeyNotFoundException` 表达，不返回 Result。
- 不自动 Clamp 到 MaxLevel。
- 修改等级不更换 Handle。
- 已有 Snapshot 不变化。
- 后续已有 Execution 使用创建时等级快照，不受 Spec 升级影响。
- 已应用 Cost、Cooldown 和 Effect 不重新计算。
- 下一次 Execution 使用新 Level。
- 不允许按 AbilityId 修改等级。

## 15. SetAbilityEnabled

### 15.1 Enabled 语义

Enabled 只表示：

```text
是否允许从该 Spec 创建新的 AbilityExecution
```

Disabled Spec：

- 仍存在且 Handle 有效。
- 保持 Hotbar 绑定。
- 可以查询 Definition 和 Level。
- 后续 TryExecuteAbility 返回 `SpecDisabled`。
- 重新启用后继续使用原 Handle。

### 15.2 接口与错误

```csharp
internal void SetAbilityEnabled(
    AbilitySpecHandle handle,
    bool enabled);
```

契约错误：

```text
ComponentShutdown
InvalidHandle
WrongOwner
NotFound
```

规则：

- 新 Spec 默认启用。
- 设置当前值是无副作用的成功调用。
- 失败通过参数、状态或 `KeyNotFoundException` 表达，不返回 Result。
- 禁用不自动添加 GameplayTag。
- 禁用不自动终止已经存在的 Execution。
- 需要终止当前 Execution 时使用后续显式取消或 RemoveAbility。
- 沉默、眩晕、武器限制等多来源阻塞使用 GameplayTag，不遍历禁用 Spec。
- Enabled 不做多来源引用计数，适用于单一所有者控制的 Loadout 或调试状态。

## 16. RemoveAbility

### 16.1 接口与返回值

```csharp
internal AbilitySpecSnapshot RemoveAbility(
    AbilitySpecHandle handle);
```

契约错误：

```text
ComponentShutdown
InvalidHandle
WrongOwner
NotFound
```

### 16.2 S2-A 移除流程

```text
校验 ASC Active
  -> 校验 Handle
  -> 查找 Spec
  -> 创建 RemovedSpec Snapshot
  -> 从 Dictionary 移除
  -> 从授予顺序列表保持顺序地移除
  -> 直接返回 RemovedSpec Snapshot
```

规则：

- 成功后旧 Handle 的结构 `IsValid` 仍为 true。
- 再次查询或移除抛出 `KeyNotFoundException`。
- LocalValue 不回收、不复用。
- 不影响其他相同 AbilityId Spec。
- 不销毁共享 Definition。
- Hotbar 旧绑定安全失效，ASC 不直接操作 Hotbar。

### 16.3 后续 Execution 清理契约

S2-B 引入 Execution 后，RemoveAbility 必须扩展为：

```text
阻止该 Spec 创建新 Execution
  -> 以 AbilityRemoved 原因绝对终止所属全部 Execution
  -> 取消 Task 并清理 Execution 状态
  -> 再移除 Spec
```

该终止不受技能阶段不可打断规则限制，因为 Spec 所有权已经撤销。

业务如果希望当前释放继续、只禁止后续释放，应先 `SetAbilityEnabled(false)`，等待 Execution 结束后再 Remove。

## 17. 返回值与错误规则

### 17.1 直接值、异常与 Try API

继续遵循 S1-C：

- 不使用 `Result<T>`。
- 不增加全局 `GasError`。
- Grant、Query 和 Remove 直接返回 Handle 或 Snapshot；SetLevel 和 SetEnabled 返回 `void`。
- 非法参数、错误 Owner、缺失记录和组件生命周期错误属于调用契约错误，抛出对应异常。
- 后续冷却、资源不足等正常玩法拒绝由 Try API 的强类型错误枚举表达，不只写日志。

### 17.2 返回值安全

成功返回必须满足：

- Grant 返回有效 Handle。
- Query 返回 Handle 有效的 Snapshot。
- Set 完成后目标 Handle 保持有效。
- Remove 返回 Handle 有效的 RemovedSpec Snapshot。

## 18. Tick、线程与命令时机

### 18.1 Definition 和 Spec 不 Tick

```text
AbilityDefinition：静态只读数据，不 Tick
AbilitySpec：持有状态，不 Tick
AbilityExecution：后续单次执行对象，由 ASC Tick
```

ASC 不每帧遍历全部 AbilitySpec。Level、Enabled 和持有状态只在命令发生时改变。

### 18.2 被动能力

被动技能后续通过授予时注册 Tag、Effect 或事件监听表达。需要持续计时的行为进入 AbilityExecution 或 ActiveGameplayEffect，不增加 `AbilitySpec.Tick`。

### 18.3 线程和重入

- 全部 AbilitySpec 命令只在 Unity 主线程调用。
- S2-A Grant、Query、Set 和 Remove 为同步操作。
- S2-A 不保证线程安全，不加锁。
- 当前没有 Execution/Effect 遍历，因此不增加命令缓冲区。
- S2-B 引入 Execution 后统一设计 Tick 中 Grant、Remove、Cancel 的安全结算点。
- AbilitySpec 自己不能维护延迟队列。

## 19. 变化通知边界

S2-A 不增加 AbilitySpec 公共事件：

- 命令调用方可使用返回 Snapshot 或再次查询获得当前状态。
- 其他系统通过 ASC 只读查询当前状态。
- AbilitySpec 不发送 TEngine `GameEvent`。
- ASC 不直接依赖 UI 或 Hotbar。
- 相同 Level/Enabled 的幂等设置不产生后续变化通知。
- Shutdown 不逐个发布 Removed 通知。

后续统一的 ASC Observer/UI Bridge 再决定 Attribute、Tag、Ability 和 Effect 的提交后通知方式。

## 20. Shutdown 接入

完整目标顺序：

```text
ASC 进入 ShuttingDown
  -> S2-B 终止全部 AbilityExecution
  -> Effect 阶段移除全部 ActiveGameplayEffect
  -> 按授予顺序逆序清理 AbilitySpec
  -> 清空 Spec Dictionary
  -> 清空授予顺序列表
  -> 清理 GameplayTagContainer
  -> 清理 AttributeSet
  -> ASC 进入 Shutdown
```

S2-A 尚无 Execution 和 ActiveGameplayEffect，只接入 Spec 的逆序清理位置。

Shutdown 后：

- 旧 Handle 操作因 ASC 非 Active 抛出 `InvalidOperationException`。
- 简单 AbilityId 查询返回 false 或 0。
- Spec LocalValue 不回退。
- Definition 不销毁。
- 重复 Shutdown 安全返回。

## 21. 接口草案

以下签名表达职责，不是实现细节承诺：

```csharp
internal sealed class AbilitySystemComponent
{
    internal AbilitySpecHandle GrantAbility(
        AbilityDefinition definition,
        int level = 1);

    internal AbilitySpecSnapshot GetAbilitySpec(
        AbilitySpecHandle handle);

    internal bool HasAbility(AbilityId abilityId);

    internal int GetAbilitySpecHandles(
        AbilityId abilityId,
        List<AbilitySpecHandle> results);

    internal void SetAbilityLevel(
        AbilitySpecHandle handle,
        int newLevel);

    internal void SetAbilityEnabled(
        AbilitySpecHandle handle,
        bool enabled);

    internal AbilitySpecSnapshot RemoveAbility(
        AbilitySpecHandle handle);
}
```

不提供：

```text
GetMutableAbilitySpec
RemoveAbility(AbilityId)
SetAbilityLevel(AbilityId)
GetSingleAbilitySpec(AbilityId)
AbilitySpec.Tick
object SourceObject
```

## 22. 目录规划

计划新增：

```text
Assets/GameScripts/HotFix/GameLogic/Module/CombatModule/ActorModule/Components/GASLite/
  Abilities/
    AbilityId.cs
    AbilityDefinition.cs
    AbilitySpec.cs
    AbilitySpecSnapshot.cs

Assets/Tests/EditMode/Combat/
  Abilities/
    AbilityDefinitionTests.cs
    AbilitySpecIdentityTests.cs
    AbilitySystemComponentAbilityTests.cs
```

规则：

- 继续使用 `GameLogic` 热更程序集。
- 继续使用 `GameLogic.Combat.EditModeTests` 测试程序集。
- 不新增热更 DLL 或测试 DLL。
- 生产代码统一使用 `GameLogic.Combat.GAS` 命名空间。
- 不增加 `.Abilities` 子命名空间。

## 23. 测试矩阵

### 23.1 AbilityId 和 Definition

| 用例 | 期望 |
|---|---|
| 默认 AbilityId | 无效 |
| 相同整数 ID | 相等且哈希一致 |
| 不同整数 ID | 不相等 |
| ID 为 `0` 的 Definition | Grant 返回 `InvalidAbilityId` |
| DebugName 为空 | `InvalidDefinition` |
| MaxLevel 小于 `1` | `InvalidDefinition` |
| MaxLevel 为 `1` | 只支持 Level 1 |
| MaxLevel 为 `5` | 支持 1 至 5，不支持 0 和 6 |

### 23.2 GrantAbility

| 用例 | 期望 |
|---|---|
| 默认 Level | 创建 Level 1、Enabled Spec |
| 指定有效 Level | Snapshot 返回对应 Level |
| Definition 为 null | `NullDefinition`，无 Handle 消耗 |
| Level 小于 1 | `InvalidLevel`，无状态变化 |
| Level 超过 MaxLevel | `UnsupportedLevel` |
| 重复 AbilityId | 两次均成功且 Handle 不同 |
| 两个 ASC 授予同一 Definition | OwnerId 各自正确 |
| Handle 计数溢出 | `HandleOverflow`，无记录变化 |
| 失败后再次成功 | LocalValue 连续，不被失败消耗 |
| ASC Shutdown 后 Grant | `ComponentShutdown` |

### 23.3 Handle 查询

| 用例 | 期望 |
|---|---|
| 有效 Handle | 返回只读 Snapshot |
| 默认 Handle | `InvalidHandle` |
| 其他 ASC Handle | `WrongOwner` |
| 已移除 Handle | `NotFound` |
| Shutdown 后旧 Handle | `ComponentShutdown` |
| 修改 Spec 后检查旧 Snapshot | 旧 Snapshot 保持原值 |

### 23.4 AbilityId 查询和顺序

| 用例 | 期望 |
|---|---|
| 没有匹配 Spec | Has=false，追加数量 0 |
| 存在 Disabled Spec | Has=true |
| 重复 AbilityId | 按授予顺序追加全部 Handle |
| 中间 Handle 被移除 | 剩余 Handle 顺序不变 |
| results 已有数据 | 保留原数据并在末尾追加 |
| results 为 null | 返回 0，不抛异常 |
| AbilityId 无效 | false 或 0 |
| ASC Shutdown | false 或 0 |

### 23.5 Level

| 用例 | 期望 |
|---|---|
| 设置新有效等级 | 调用成功，查询得到新 Level |
| 设置当前等级 | 幂等成功 |
| Level 为 0 | 抛出 ArgumentOutOfRangeException，原值不变 |
| Level 超过 MaxLevel | 抛出 ArgumentOutOfRangeException，原值不变 |
| WrongOwner | 抛出 ArgumentException，不修改目标 ASC |
| 修改后 Handle | 保持不变 |

### 23.6 Enabled

| 用例 | 期望 |
|---|---|
| 新 Spec | `IsEnabled=true` |
| true 设置为 false | 查询得到 IsEnabled=false |
| false 再设置 false | 幂等成功 |
| Disabled 后查询 | Spec 和 Handle 仍存在 |
| Disabled 后 HasAbility | true |
| 重新启用 | 原 Handle 恢复 Enabled |

### 23.7 Remove 和 Shutdown

| 用例 | 期望 |
|---|---|
| 移除有效 Handle | 返回 RemovedSpec Snapshot |
| 重复移除 | 抛出 KeyNotFoundException |
| 移除一个重复 Ability | 其他 Spec 保留 |
| 移除后再次 Grant | 不复用旧 LocalValue |
| 移除中间 Spec | 授予顺序保持稳定 |
| Shutdown | 逆序清理并清空全部记录 |
| 重复 Shutdown | 安全无副作用 |
| Shutdown 后旧 Handle | 对 Handle 命令抛出 InvalidOperationException |

### 23.8 契约错误

Grant、Query、SetLevel、SetEnabled 和 Remove 的非法输入分别断言具体异常类型，并确认失败前后容器、Handle 计数和 Spec 状态保持原子一致。

## 24. 性能约束

- Handle 查询使用 Dictionary，平均 O(1)。
- AbilityId 查询 O(n)，n 为当前 ASC 持有 Spec 数量。
- Grant 和 Handle Dictionary 写入平均 O(1)。
- Remove 的授予顺序列表删除 O(n)。
- 不依赖 Dictionary 枚举顺序。
- 查询单个 Spec 不分配集合。
- 按 AbilityId 查询使用调用方列表，不创建返回数组。
- 不使用 LINQ 处理运行时查询。
- AbilityDefinition 和 AbilitySpec 没有逐帧 Tick 成本。
- 第一版不做对象池。

## 25. 验收标准

- 项目编译通过，新增 Ability EditMode 测试通过。
- AbilityId 使用稳定强类型整数，默认值无效。
- Definition 不可变，并正确验证 Id、DebugName 和 MaxLevel。
- Level 只作为档位和计算上下文，不存在隐式乘法公式。
- ASC 可以原子授予 AbilitySpec，失败不消耗 Handle。
- 相同 AbilityId 可以创建多个独立 Spec。
- AbilitySpecHandle 正确携带 ASC OwnerId，LocalValue 不复用。
- 外部只能取得 Snapshot，不能取得可变 AbilitySpec 或内部集合。
- Level 和 Enabled 修改保持 Handle 稳定；调用方可通过 Snapshot 观察结果。
- Remove 只影响指定 Handle，重复移除安全失败。
- AbilityId 多结果查询保持授予顺序和追加语义。
- AbilityDefinition 和 AbilitySpec 不 Tick、不读取时间。
- Shutdown 按逆序清理 Spec，不逐个发送公共事件。
- Ability Core 不引用 UnityEngine、TEngine、Hotbar、Inventory、Animation 或 GameplayEffect。
- 生产代码位于 `Module/CombatModule`，命名空间保持 `GameLogic.Combat.GAS`。

## 26. 已确认规则汇总

1. Ability 使用 Definition、Spec、Execution 三层模型；S2-A 只实现 Definition 和 Spec。
2. AbilitySpec 保留 `int Level`；Level 是档位和计算上下文，不是默认乘数。
3. Execution 创建时快照 Spec Level，释放中升级只影响下一次 Execution。
4. AbilityId 是可持久化的稳定强类型 ID，AbilitySpecHandle 是特定 ASC 持有实例的运行时身份。
5. 上层配置系统负责解析 `AbilityDefinition`，ASC 不维护静态全局定义表。
6. 同一个 ASC 可以重复授予相同 AbilityId，每次生成独立 SpecHandle，不自动合并或升级。
7. AbilitySpec 不保存 `object SourceObject` 或 Grant Source；来源系统保存 Handle 并负责移除。
8. Grant Source 与 Execution Source 分离，后者进入未来的类型化 Execution Context。
9. GrantAbility 完整验证后才创建 Spec 和分配 Handle，失败不消耗 LocalValue。
10. AbilitySpec 是 ASC 独占内部记录，外部查询返回不可变 Snapshot。
11. Snapshot 是查询时值，不随后续 Level 或 Enabled 修改。
12. SetAbilityLevel 只设置绝对目标等级，不处理升级资源和条件，不自动 Clamp。
13. Disabled 只阻止新 Execution，不移除 Spec、不使 Hotbar Handle 失效，也不自动取消当前 Execution。
14. 多来源临时激活阻塞使用 GameplayTag，不对 Enabled 做引用计数。
15. RemoveAbility 只接受 SpecHandle；未来必须先绝对终止所属 Execution，再移除 Spec。
16. AbilityDefinition 最小字段为 Id、DebugName、MaxLevel，等级采用连续 `1..MaxLevel`。
17. ASC 使用 Handle Dictionary 和稳定授予顺序列表，不提前增加 AbilityId 二级索引。
18. Definition 和 Spec 不 Tick；未来只有 Execution、Task 和 ActiveGameplayEffect 推进时间。
19. S2-A 不发布公共变化事件，调用方使用返回 Snapshot 或只读查询，统一通知留给后续 ASC Observer/UI Bridge。
20. Shutdown 按授予逆序清理 Spec，不回退 Handle 计数器，不销毁共享 Definition。

以上规则已经全部确认，并已按本设计完成 S2-A 运行时代码和测试实现。

## 27. 实现记录

### 27.1 已实现内容

- 新增 `AbilityId` 和不可变 `AbilityDefinition`。
- 新增 ASC 独占的 `AbilitySpec` 与对外只读 `AbilitySpecSnapshot`。
- ASC 已接入 AbilitySpec 的授予、Handle 查询、AbilityId 查询、等级修改、启用状态修改和移除。
- 重复 AbilityId 使用独立 SpecHandle，查询保持稳定授予顺序。
- Grant 失败不消耗 LocalValue，Remove 后不复用旧 Handle。
- Shutdown 已按授予逆序清理全部 AbilitySpec。
- 生产代码保持纯 C#，命名空间统一为 `GameLogic.Combat.GAS`。

### 27.2 测试与验证

- 新增 3 个 Ability EditMode 测试文件，共 44 个 NUnit 测试实例。
- 使用与 Unity 一致边界的 `GameLogic` 和 `GameLogic.Combat.EditModeTests` 两个独立程序集编译并运行测试。
- 2026-07-29 外部验证结果：`Passed: 133`、`Failed: 0`、`Total: 133`。
- Unity 已重新编译生产程序集 `GameLogic.dll`。
- 当前 Unity 生成的测试工程和 Bee 响应文件尚未纳入新增 Ability 测试源文件，因此 Unity EditMode Test Runner 最终验证仍待完成。
