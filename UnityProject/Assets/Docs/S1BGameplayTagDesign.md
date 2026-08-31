# S1-B GameplayTag Core 详细设计

> 文档状态：代码已实现，等待 Unity EditMode 验证
>
> 上级设计：[首个垂直切片详细设计](FirstVerticalSliceDetailedDesign.md)
>
> 前置任务：[S1-A Attribute 与 Modifier 设计](S1AAttributeModifierDesign.md)
>
> GameplayTag Core 代码和 EditMode 测试已经实现；本文档不包含 ASC、GameplayEffect 或 Ability 实现。

## 1. 任务目标

实现一个不依赖 Unity 场景、TEngine Module、ASC、GameplayEffect 或 UI 的纯 C# GameplayTag 基础，为后续能力激活条件、阻塞条件、Cooldown、Granted Tags、技能阶段和打断规则提供统一标签语义。

S1-B 必须验证以下核心行为：

```text
State                  Id=100 Parent=Invalid
State.Ability          Id=101 Parent=100
State.Ability.Casting  Id=102 Parent=101

直接授予 State.Ability.Casting

HasTagExact(State.Ability.Casting) = true
HasTagExact(State.Ability)         = false
HasTag(State.Ability.Casting)      = true
HasTag(State.Ability)              = true
HasTag(State)                      = true
```

还必须验证多个独立来源授予同一个 Tag 时，移除其中一个来源不会错误移除其他来源的有效标签。

## 2. 本任务范围

### 2.1 包含

- `GameplayTagId` 强类型稳定整数 ID。
- `GameplayTagDefinition` 不可变定义。
- `GameplayTagRegistry` 的注册、Seal、父级验证和祖先链预计算。
- `GameplayTagGrantHandle` 内部强类型 Handle。
- `GameplayTagContainer` 的持久授予和按 Handle 移除。
- `DirectCount` 与层级 `MatchCount`。
- `HasTagExact`、`HasTag`、`HasAny` 和 `HasAll`。
- 结构化 Registry、Mutation 和 PresenceChange 结果。
- Clear、旧 Handle 失效、溢出检查和失败原子性。
- 首切片代码定义的测试 Tag。
- EditMode 单元测试。

### 2.2 不包含

- AbilitySystemComponent。
- GameplayEffect Definition、Spec 和生命周期。
- ActiveGameplayEffectId。
- Ability Required Tags、Blocked Tags 的业务封装。
- Cooldown 的添加和到期移除。
- `GameplayTagQuery` 表达式树。
- `HasAnyExact` 和 `HasAllExact`。
- Tag 重定向、别名、重命名和存档迁移工具。
- Luban 配置、生成代码和编辑器工具。
- TEngine `GameEvent`、UI 通知和运行时调试器。
- 多线程读写和对象池。

## 3. 核心边界

### 3.1 Tag 名称不是运行时身份

运行时身份只使用稳定的 `GameplayTagId`：

```text
GameplayTagId.Value = 稳定整数
DebugName            = 日志和调试文本
```

禁止通过以下方式产生或比较运行时身份：

- 字符串哈希。
- 运行时拆分 `State.Ability.Casting`。
- 按字符串前缀判断父子关系。
- 通过 DebugName 查找业务 Tag。

未来接入 Luban 时必须保持已经进入存档或配置引用的 TagId 稳定。

### 3.2 Registry 只描述定义关系

`GameplayTagRegistry` 只负责：

- Tag Definition 注册。
- ID、DebugName 和父级关系验证。
- Seal 后提供只读定义和祖先链。

Registry 不保存任何 Actor 当前拥有的 Tag，也不知道 Tag 来自 Effect、Ability、装备还是调试逻辑。

### 3.3 Container 不知道授予来源

Container 只知道：

```text
某个 GameplayTagGrantHandle
直接授予某个 GameplayTagId
```

后续 ActiveGameplayEffect 可以持有一个或多个 `GameplayTagGrantHandle`。外部系统只操作 `ActiveGameplayEffectId`，不能越过 ActiveGameplayEffect 操作底层 GrantHandle。

Ability、装备或其他长期来源也可以持有自己的 GrantHandle，但来源类型不进入 GameplayTagContainer。

### 3.4 Container 不发布公共事件

GameplayTagContainer 不暴露公共变化事件，也不直接使用 TEngine `GameEvent`。

每次修改只返回结构化 `GameplayTagMutationResult`。后续 ASC 负责合并变化并在 Commit 完成后统一发布，避免观察者看到部分 Tag 已添加、部分 Tag 尚未添加的中间状态。

## 4. 数据模型

### 4.1 GameplayTagId

```csharp
public readonly struct GameplayTagId : IEquatable<GameplayTagId>
{
    public int Value { get; }
    public bool IsValid { get; }
}
```

规则：

- `0` 为无效 ID。
- ID 必须是稳定整数。
- 支持同类型相等比较和稳定 `GetHashCode`。
- 不允许和 `int` 隐式转换。
- 不允许不同 ID/Handle 类型之间隐式转换。

首切片代码测试定义：

| DebugName | Id | Parent |
|---|---:|---|
| `State` | `100` | Invalid |
| `State.Ability` | `101` | `100` |
| `State.Ability.Casting` | `102` | `101` |
| `State.Ability.Channeling` | `103` | `101` |
| `Cooldown` | `200` | Invalid |
| `Cooldown.Ability` | `201` | `200` |
| `Cooldown.Ability.TestCastStrike` | `202` | `201` |

这些值只用于首切片代码 Provider 和测试，不代表最终配置编号方案。

### 4.2 GameplayTagDefinition

```text
Id
DebugName
ParentId
```

规则：

- Definition 创建后不可变。
- `Id` 必须有效。
- `DebugName` 必须非空且在 Registry 内唯一，使用 Ordinal 比较。
- 根 Tag 的 `ParentId` 为 Invalid。
- 非根 Tag 的 Parent 可以晚于 Child 注册，但 Seal 时必须存在。
- DebugName 不用于运行时业务查询。

### 4.3 GameplayTagGrantHandle

```csharp
internal readonly struct GameplayTagGrantHandle
    : IEquatable<GameplayTagGrantHandle>
{
    internal ulong Value { get; }
    internal bool IsValid { get; }
}
```

规则：

- `0` 为无效 Handle。
- 由 GameplayTagContainer 内部递增分配。
- 只要求在所属 Container 生命周期内唯一。
- `Clear` 后旧 Handle 永久失效。
- 计数器不回退，不复用已经发放过的值。
- Handle 溢出时明确失败。
- 只向 GAS 内部暴露。

### 4.4 Registry 状态

Registry 有两个状态：

```text
Building
Sealed
```

`Building` 允许注册 Definition，不允许创建可用的 GameplayTagContainer。`Sealed` 只允许查询，不允许继续注册或改变父级关系。

Registry 不提供 Unseal。需要完全替换定义时创建新的 Registry。

### 4.5 Container 内部状态

Container 至少保存：

```text
Registry（已 Seal，只读引用）
GrantHandle -> Direct GameplayTagId 反向索引
GameplayTagId -> DirectCount
GameplayTagId -> MatchCount
NextGrantHandle
```

定义：

- `DirectCount`：该 Tag 被直接授予的次数。
- `MatchCount`：该 Tag 自身及全部后代当前有效 Grant 的总次数。
- `HasTagExact(tag)` 等价于 `DirectCount(tag) > 0`。
- `HasTag(tag)` 等价于 `MatchCount(tag) > 0`。

零计数项可以从 Dictionary 移除，不要求长期保存空 Entry。

## 5. Registry 构建与 Seal

### 5.1 注册阶段

```text
new GameplayTagRegistry
  -> Register Definition A
  -> Register Definition B
  -> Register Definition C
  -> Seal
```

Register 立即检查：

- Id 是否有效。
- Id 是否重复。
- DebugName 是否为空。
- DebugName 是否重复。
- ParentId 是否等于自身 Id。
- Registry 是否已经 Seal。

Register 阶段不要求 Parent 已存在，因此 Definition 导出顺序不会影响结果。

### 5.2 Seal 阶段

Seal 必须完整验证：

1. 每个有效 ParentId 都能找到 Definition。
2. 不存在直接或间接父级循环。
3. 每条父级链最终都能到达根 Tag。
4. 为每个 Tag 预计算从直接 Parent 到根 Tag 的祖先链。
5. 全部验证和缓存构建成功后，才一次性切换为 `Sealed`。

祖先链顺序固定为由近到远：

```text
State.Ability.Casting
  -> State.Ability
  -> State
```

Seal 失败时：

- 返回结构化错误。
- 不发布部分祖先缓存。
- Registry 保持 `Building`。
- 缺失 Parent 可以继续注册后重试 Seal。
- 已形成循环且没有修改接口时，调用方应丢弃该 Registry 并重新构建。

### 5.3 Registry 共享方式

Registry 不是静态全局单例，也不是 TEngine Module：

```text
ICombatDefinitionProvider
  -> 创建 GameplayTagRegistry
  -> 注册代码 Definition
  -> Seal
  -> 创建 Actor / ASC
  -> ASC 创建 GameplayTagContainer(registry)
```

所有 Actor 可以共享同一个 Sealed Registry。Container 只读取 Registry，不得修改它。

## 6. 层级查询语义

### 6.1 单向匹配

拥有 Child 可以满足 Parent 查询；拥有 Parent 不能满足 Child 查询。

```text
直接拥有 State.Ability.Casting：

HasTag(State.Ability.Casting) = true
HasTag(State.Ability)         = true
HasTag(State)                 = true
```

```text
直接拥有 State.Ability：

HasTag(State.Ability.Casting) = false
```

### 6.2 Exact 与层级查询

```text
HasTagExact(tag) -> DirectCount > 0
HasTag(tag)      -> MatchCount > 0
```

S1-B 的 `HasAny` 和 `HasAll` 使用层级查询，不使用 Exact 查询。

### 6.3 集合查询

```text
HasAny(tags) = 任意一个查询 Tag 的 MatchCount > 0
HasAll(tags) = 所有查询 Tag 的 MatchCount > 0
```

空集合规则：

```text
HasAny(empty) = false
HasAll(empty) = true
```

这使后续 Ability 条件自然成立：

```text
RequiredTags 为空 -> 条件满足
BlockedTags 为空  -> 不产生阻塞
```

### 6.4 非法查询

- `HasTag` 和 `HasTagExact` 遇到无效或未注册 Tag 时返回 false。
- `HasAny` 中无效或未注册项无法匹配；没有其他匹配时返回 false。
- `HasAll` 包含无效或未注册项时返回 false。
- 集合内重复 Tag 不改变查询结果。
- 查询不抛异常、不写日志、不修改状态。

## 7. 授予、引用计数与移除

### 7.1 添加 Grant

首次直接授予 `State.Ability.Casting`：

```text
DirectCount(Casting): 0 -> 1
MatchCount(Casting)  : 0 -> 1
MatchCount(Ability)  : 0 -> 1
MatchCount(State)    : 0 -> 1
```

第二次直接授予相同 Tag：

```text
DirectCount(Casting): 1 -> 2
MatchCount(Casting)  : 1 -> 2
MatchCount(Ability)  : 1 -> 2
MatchCount(State)    : 1 -> 2
```

每次授予都生成独立 `GameplayTagGrantHandle`。相同来源不应重复定义相同 Granted Tag，但 Container 本身不判断来源，仍允许独立 Grant。

### 7.2 添加另一个 Child

已经拥有 Casting 后，再授予 Channeling：

```text
DirectCount(Channeling): 0 -> 1
MatchCount(Channeling)  : 0 -> 1
MatchCount(Ability)     : 1 -> 2
MatchCount(State)       : 1 -> 2
```

此时 Ability 和 State 在添加前已经有效存在，因此不会重复产生 Added PresenceChange。

### 7.3 按 Handle 移除

移除某个 GrantHandle 时，只撤销该 Handle 对应的一次直接授予及其祖先 MatchCount：

```text
Grant A -> State.Slow
Grant B -> State.Slow

移除 Grant A：DirectCount(State.Slow) 2 -> 1
HasTagExact(State.Slow) 仍为 true
```

移除 Grant B 后计数才归零。

禁止通过 `RemoveTag(GameplayTagId)` 猜测要移除哪个来源。

## 8. 变化结果

### 8.1 GameplayTagPresenceChange

```text
TagId
OldMatchCount
NewMatchCount
ChangeType（Added / Removed）
```

PresenceChange 只在 MatchCount 跨越零点时生成：

```text
0 -> 1：Added
1 -> 0：Removed
```

`1 -> 2`、`2 -> 1` 不生成 PresenceChange。

变化顺序固定为：

```text
直接 Tag
  -> 直接 Parent
  -> 更高层 Parent
  -> 根 Tag
```

只有真正跨越零点的项进入结果数组。

### 8.2 GameplayTagMutationResult

```text
Error
GrantHandle
GrantedTagId
OldDirectCount
NewDirectCount
EffectivePresenceChanges
```

规则：

- 添加成功时返回新 GrantHandle。
- 移除成功时返回被移除的 GrantHandle。
- Count 改变但有效存在状态不变时，PresenceChanges 为空。
- 失败时 Handle 无效，Count 和 Container 状态不变。
- Result 持有只读变化数组，不向外暴露 Container 的内部可变集合。
- 第一版允许在 Tag Mutation 时为变化数组分配内存；查询路径不分配。

后续 ASC 可以收集多个 MutationResult，合并相同 Tag 的最终变化后再发布通知。

## 9. 结构化错误

### 9.1 RegistryError

第一版至少包含：

```text
None
RegistryAlreadySealed
InvalidTagId
DuplicateTagId
InvalidDebugName
DuplicateDebugName
SelfParent
ParentNotFound
HierarchyCycle
RegistryNotSealed
```

### 9.2 GameplayTagError

第一版至少包含：

```text
None
RegistryNotSealed
InvalidTagId
TagNotRegistered
InvalidGrantHandle
GrantNotFound
HandleOverflow
CountOverflow
InternalInvariantViolation
```

普通业务拒绝不抛异常。空 Registry 引用、修改 Sealed Registry 内部数据等开发期不变量可以使用断言，但公开操作仍应返回安全失败结果。

`InternalInvariantViolation` 由 Container 返回，ASC 或上层所有者负责记录结构化错误；GameplayTag Core 不直接依赖 TEngine 日志。

## 10. 失败原子性

### 10.1 添加流程

```text
校验 Registry 已 Seal
  -> 校验 Tag 已注册
  -> 校验 Handle 未溢出
  -> 校验 DirectCount 可增加
  -> 校验直接 Tag 和全部祖先 MatchCount 可增加
  -> 分配 Handle
  -> 一次性写入全部计数和反向索引
  -> 返回 Result
```

任何检查失败都不能分配可观察 Handle，也不能修改任何计数。

### 10.2 移除流程

```text
校验 Handle 有效
  -> 通过反向索引定位直接 Tag
  -> 校验 DirectCount > 0
  -> 校验直接 Tag 和全部祖先 MatchCount > 0
  -> 一次性递减全部计数
  -> 移除反向索引
  -> Handle 失效
  -> 返回 Result
```

重复移除同一个 Handle 返回 `GrantNotFound`，不修改其他来源的计数。

### 10.3 计数类型

- DirectCount 和 MatchCount 使用非负 `int`。
- 增加前检查 `int.MaxValue`。
- 任意受影响计数无法增加时，整个 Add 操作返回 `CountOverflow`。
- 正常业务不能产生负数；发现负数风险时返回 `InternalInvariantViolation`。

## 11. 生命周期

### 11.1 创建

GameplayTagContainer 只接受已经 Seal 的 Registry。未 Seal Registry 属于初始化错误，不创建可用 Container。

Container 创建后计数为空，GrantHandle 从 `1` 开始分配。

### 11.2 Clear

`Clear` 执行：

- 清除 GrantHandle 反向索引。
- 清除 DirectCount。
- 清除 MatchCount。
- 使全部旧 Handle 失效。
- 不回退 Handle 计数器。

Clear 用于 ASC/Actor 销毁，不产生 PresenceChange，也不向已经销毁的观察者发布通知。

### 11.3 时间与线程

- Registry 和 Container 都没有 Tick。
- 不读取 Unity Time 或任何 deltaTime。
- GameplayTag Core 不处理 Duration 和到期。
- 第一版不保证多线程安全，所有修改由所属 Actor 的主线程逻辑驱动。
- Sealed Registry 只读，可以由多个 Actor 共享。

## 12. 接口草案

以下签名表达职责，不是最终代码承诺：

```csharp
internal sealed class GameplayTagRegistry
{
    internal bool IsSealed { get; }

    internal GameplayTagRegisterResult Register(
        in GameplayTagDefinition definition);

    internal GameplayTagRegistrySealResult Seal();

    internal bool TryGetDefinition(
        GameplayTagId tagId,
        out GameplayTagDefinition definition);
}
```

```csharp
internal sealed class GameplayTagContainer
{
    internal bool HasTagExact(GameplayTagId tagId);

    internal bool HasTag(GameplayTagId tagId);

    internal bool HasAny(IReadOnlyList<GameplayTagId> tagIds);

    internal bool HasAll(IReadOnlyList<GameplayTagId> tagIds);

    internal bool TryGetDirectCount(
        GameplayTagId tagId,
        out int count);

    internal bool TryGetMatchCount(
        GameplayTagId tagId,
        out int count);

    internal GameplayTagMutationResult AddTag(GameplayTagId tagId);

    internal GameplayTagMutationResult RemoveTag(
        GameplayTagGrantHandle handle);

    internal void Clear();
}
```

不提供以下接口：

```text
RemoveTag(GameplayTagId)
FindTag(string)
AddTag(string)
公开 OnTagChanged 事件
```

## 13. 目录规划

计划创建：

```text
Assets/GameScripts/HotFix/GameLogic/Module/CombatModule/ActorModule/Components/GASLite/Tags/
  GameplayTagId.cs
  GameplayTagGrantHandle.cs
  GameplayTagDefinition.cs
  GameplayTagRegistry.cs
  GameplayTagChange.cs
  GameplayTagResult.cs
  GameplayTagContainer.cs

Assets/Tests/EditMode/Combat/Tags/
  GameplayTagRegistryTests.cs
  GameplayTagContainerTests.cs
```

生产代码统一使用 `GameLogic.Combat.GAS` 命名空间，不增加 `.Tags` 子命名空间。

继续使用当前 `GameLogic` 热更程序集和 `GameLogic.Combat.EditModeTests` 测试程序集，不新增热更 DLL。

## 14. 测试矩阵

### 14.1 GameplayTagId 与 Definition

| 用例 | 期望 |
|---|---|
| Id 为 `0` | `InvalidTagId` |
| 重复 Id | `DuplicateTagId`，原 Definition 不变 |
| 空 DebugName | `InvalidDebugName` |
| 重复 DebugName | `DuplicateDebugName` |
| Parent 等于自身 | `SelfParent` |
| 不同 TagId 比较 | 不相等，不允许隐式整数转换 |

### 14.2 Registry Seal

| 用例 | 期望 |
|---|---|
| Child 先于 Parent 注册 | Seal 成功 |
| Parent 不存在 | `ParentNotFound`，Registry 保持 Building |
| 两节点循环 | `HierarchyCycle` |
| 间接循环 | `HierarchyCycle` |
| 有效多层树 | Seal 成功并缓存正确祖先链 |
| Seal 后再次 Register | `RegistryAlreadySealed` |
| 重复 Seal | 安全返回已 Seal 状态，不改变缓存 |

### 14.3 Exact 与层级查询

| 用例 | 期望 |
|---|---|
| 直接授予 Casting | `HasTagExact(Casting)=true` |
| 直接授予 Casting 后查询 Ability | Exact=false，层级查询=true |
| 只授予 Ability 后查询 Casting | false |
| 查询无效 Id | false |
| 查询未注册 Id | false |
| `HasAny(empty)` | false |
| `HasAll(empty)` | true |
| `HasAny` 存在一个父级匹配 | true |
| `HasAll` 包含未注册项 | false |
| 集合含重复项 | 结果不变 |

### 14.4 GrantHandle 与引用计数

| 用例 | 期望 |
|---|---|
| 首次授予 Casting | DirectCount 和自身/祖先 MatchCount 都为 `1` |
| 两次授予同一 Tag | Handle 唯一，DirectCount 为 `2` |
| 移除其中一个 Handle | DirectCount 为 `1`，Tag 仍有效 |
| 移除最后一个 Handle | 自身和无其他来源支撑的祖先变为无效 |
| Casting 与 Channeling 并存 | Ability MatchCount 为 `2` |
| 移除 Casting | Ability 仍由 Channeling 保持有效 |
| 重复移除 Handle | 第二次 `GrantNotFound`，计数不变 |
| 默认 Handle | `InvalidGrantHandle` |
| Clear 后使用旧 Handle | `GrantNotFound` |
| Clear 后新 Handle | 不复用旧值 |

### 14.5 PresenceChange

| 用例 | 期望 |
|---|---|
| 首次授予 Casting | Casting、Ability、State 均 Added |
| 第二次授予 Casting | PresenceChanges 为空 |
| 已有 Casting 后授予 Channeling | 只有 Channeling Added |
| 两个相同 Grant 移除一个 | PresenceChanges 为空 |
| 移除最后一个 Casting | 对应失效层级按 Child 到 Root 返回 Removed |
| 父级仍被另一个 Child 支撑 | 父级不返回 Removed |

### 14.6 失败原子性

| 用例 | 期望 |
|---|---|
| 授予未注册 Tag | `TagNotRegistered`，无 Handle、无计数变化 |
| Handle 溢出 | `HandleOverflow`，无状态变化 |
| 任一层级计数溢出 | `CountOverflow`，全部层级保持原值 |
| 移除时发现内部计数不一致 | `InternalInvariantViolation`，不部分递减 |

## 15. 性能约束

- Definition 和计数查询使用 Dictionary O(1)。
- `HasTagExact`、`HasTag`、单个 Tag 查询不扫描全部已拥有 Tag。
- Add/Remove 时间复杂度为 O(标签层级深度)。
- Registry Seal 可以使用 DFS 验证父级图并缓存祖先链。
- 不依赖 Dictionary 遍历顺序产生变化结果。
- 查询路径不使用 LINQ、不分配集合。
- 第一版不做对象池；PresenceChanges 数组只在 Mutation 时创建。
- Tag 数量和层级深度可控，优先保证语义正确和清理确定性。

## 16. 验收标准

- 项目编译通过。
- 全部 GameplayTag EditMode 测试通过。
- Child 匹配 Parent、Parent 不匹配 Child。
- Exact 查询只读取 DirectCount。
- 多来源同 Tag 的引用计数和独立移除正确。
- GrantHandle 默认无效、唯一、不复用且重复移除安全失败。
- Registry Seal 能检测缺失 Parent 和任意长度循环。
- PresenceChange 只在 MatchCount 跨越零点时产生。
- 添加和移除对直接 Tag 与全部祖先保持原子性。
- GameplayTagContainer 不公开变化事件。
- GameplayTag Core 不引用 UnityEngine、TEngine、ASC、GameplayEffect 或 UI。
- 不使用字符串哈希或运行时字符串拆分实现标签身份和层级。
- 生产代码位于 `Module/CombatModule`，命名空间保持 `GameLogic.Combat.GAS`。

## 17. 已确认项

1. GameplayTag 支持显式父级关系，运行时不解析字符串路径。
2. `HasTagExact` 只检查直接授予；`HasTag` 支持 Child 向 Parent 的单向层级匹配。
3. 每次持久授予使用内部 `GameplayTagGrantHandle`，引用计数是查询状态，Handle 是清理凭证。
4. ActiveGameplayEffect 持有自己产生的 GrantHandle，GAS 外部只操作 ActiveGameplayEffectId。
5. Registry 采用 Register 后 Seal 的两阶段构建，Seal 时统一验证 Parent 和循环并预计算祖先链。
6. Registry 不是静态全局单例或 TEngine Module，而是由 Definition Provider 构建并以只读引用共享。
7. `HasAny` 和 `HasAll` 使用层级查询；空集合分别返回 false 和 true。
8. 无效或未注册 Tag 的只读查询安全返回 false，不抛异常。
9. Container 同时维护 DirectCount 和 MatchCount，查询不扫描全部已持有 Tag。
10. MutationResult 只在 MatchCount 跨越零点时返回 EffectivePresenceChanges。
11. Container 不提供公共事件，后续 ASC 负责合并和发布变化。
12. Add/Remove 在更新直接 Tag 和全部祖先前完成所有校验，禁止部分修改。
13. Clear 清空全部状态、使旧 Handle 失效且不回退 Handle 计数器。
14. GameplayTag Core 不 Tick、不读取时间、不处理多线程并发。

上述规则已经全部确认并完成 S1-B 代码实现。

## 18. 实现记录

实现日期：`2026-07-29`

- 已实现 GameplayTagId、GameplayTagDefinition、内部 GameplayTagGrantHandle、结构化 Result 和 PresenceChange。
- 已实现 GameplayTagRegistry 的乱序注册、Definition 校验、Seal、缺失 Parent 检测、循环检测和祖先链缓存。
- 已实现 GameplayTagContainer 的 DirectCount、MatchCount、Exact/层级查询、GrantHandle 添加移除、PresenceChange 和 Clear。
- Add/Remove 在修改直接 Tag 和祖先前完成 Handle、计数及不变量检查，不产生部分层级更新。
- 测试程序集定义已从 `Assets/Tests/EditMode/Combat/Attributes/` 上移到 `Assets/Tests/EditMode/Combat/`，程序集名和 GUID 保持不变，使 Attribute 与 Tags 测试共享同一程序集。
- 新增 `30` 个 GameplayTag NUnit 测试实例；连同现有 Attribute 测试，以 .NET Framework 4.7.2 执行结果为 `61/61` 通过。
- Unity Editor 已导入源码并成功生成 `GameLogic.dll` 和 `GameLogic.Combat.EditModeTests.dll`；Unity 生成的两个 csproj 构建均为 `0` 错误。
- Unity 原生 EditMode Test Runner 尚未取得执行结果，S1-B 在该验证完成前不标记为最终验收完成。
