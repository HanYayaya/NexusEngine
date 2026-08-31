# S1-A Attribute 与 Modifier 设计

> 文档状态：代码已实现，等待 Unity EditMode 验证
>
> 上级设计：[首个垂直切片详细设计](FirstVerticalSliceDetailedDesign.md)
>
> 本文档中的六项设计规则已经确认，S1-A 运行时代码和 EditMode 测试已经实现。

## 1. 任务目标

实现一个不依赖 Unity 场景、TEngine Module、Input System、Animancer 或 Ability 的纯 C# Attribute 基础，为后续 ASC、GameplayEffect、Cost、Damage、Cooldown 和 TimeScale 提供统一数值计算。

本任务必须验证：

```text
TimeScale BaseValue = 1.0
应用 Multiply 0.2
应用 Multiply 0.5
CurrentValue = 0.1
移除 0.5 对应 Modifier
CurrentValue = 0.2
```

## 2. 本任务范围

### 2.1 包含

- `GameplayAttributeId` 强类型 ID。
- `AttributeModifierHandle` 强类型 Handle。
- `ModifierOperation`：Add、Multiply、Override。
- Attribute 注册、查询和 BaseValue 修改。
- Modifier 添加和按 Handle 移除。
- CurrentValue 重算、固定边界 Clamp 和确定性顺序。
- 结构化成功/失败结果。
- Attribute 变化记录。
- `Health`、`Mana`、`TimeScale` 的代码定义测试数据。
- EditMode 单元测试。

### 2.2 不包含

- AbilitySystemComponent。
- GameplayEffect Definition、Spec 和生命周期。
- ActiveGameplayEffectId。
- Duration、Periodic、Stacking 和 Granted Tags。
- Cost、Cooldown 和 Commit。
- Actor、ActorModule 和逐帧 Tick。
- TEngine `GameEvent` 或 UI 通知。
- Luban 配置和生成代码。
- 对象池和运行时调试器。

## 3. 核心边界

### 3.1 Attribute 层不知道 Modifier 来源

Attribute 层只知道：

```text
某个 AttributeModifierHandle
对某个 GameplayAttributeId
施加某个 Operation 和 Magnitude
```

它不知道 Modifier 来自 GameplayEffect、装备、难度、调试命令还是测试代码。

后续 ActiveGameplayEffect 可以拥有一个或多个 `AttributeModifierHandle`。移除 Effect 时，由 Effect 逐个移除自己持有的 ModifierHandle，并继续清理该 Effect 持有的 Tag 和 Cue。

不直接使用 `ActiveGameplayEffectId` 作为 Attribute Modifier 身份，原因是一个 GameplayEffect 可能对多个 Attribute 添加多个 Modifier。

`AttributeModifierHandle` 只在 GAS 内部使用，且只要求在所属 AttributeSet 生命周期内唯一。GAS 外部只持有 `ActiveGameplayEffectId`，不能越过 ActiveGameplayEffect 单独操作底层 Modifier。

移除 ActiveGameplayEffect 时，即使某个 Modifier 清理失败，也必须继续清理其余 Modifier、Tag 和 Cue，并记录结构化错误，避免部分清理失败阻塞整个 Effect 的生命周期收尾。Instant Effect 不创建需要跨帧持有的 `AttributeModifierHandle`。

### 3.2 Attribute 层不负责 Tick

Attribute 聚合只在以下操作发生时重新计算：

- 注册 Attribute。
- 修改 BaseValue。
- 添加 Modifier。
- 移除 Modifier。
- 清空 AttributeSet。

它没有 `Tick`，也不读取任何 deltaTime。

### 3.3 Attribute 层不直接发布全局事件

S1-A 不使用 TEngine `GameEvent`，也不暴露会立刻通知 UI 的公共事件。

每次修改返回结构化 `AttributeMutationResult`。后续 ASC 决定立即发布、合并发布或在 Commit 完成后统一发布，保证 Commit 期间外部看不到中间值。

## 4. 数据模型

### 4.1 GameplayAttributeId

```csharp
public readonly struct GameplayAttributeId : IEquatable<GameplayAttributeId>
{
    public int Value { get; }
    public bool IsValid { get; }
}
```

规则：

- `0` 为无效 ID。
- ID 是稳定整数，不使用字符串哈希。
- 支持相等比较和稳定 `GetHashCode`。
- 不允许和 `int` 隐式转换。
- 字符串名称只用于 Definition、日志和调试。

首切片代码定义：

```text
Health    = 1
Mana      = 2
TimeScale = 3
```

这些值只是首切片代码配置，未来配置方案必须保持已存档 ID 稳定。

### 4.2 AttributeModifierHandle

```csharp
internal readonly struct AttributeModifierHandle
    : IEquatable<AttributeModifierHandle>
{
    public ulong Value { get; }
    public bool IsValid { get; }
}
```

规则：

- `0` 为无效 Handle。
- Handle 由 AttributeSet 内部递增分配。
- Handle 在当前 AttributeSet 生命周期内唯一。
- `Clear` 后旧 Handle 永久失效。
- Handle 溢出时必须明确失败，不能重新使用仍可能存活的值。
- 不允许不同 Handle 类型之间隐式转换。
- 只向 GAS 内部暴露，不作为 Actor、UI 或其他外部系统的操作凭证。

### 4.3 AttributeDefinition

```text
Id
DebugName
DefaultBaseValue
MinValue
MaxValue
```

规则：

- Definition 创建后不可变。
- `MinValue <= MaxValue`。
- 所有数值必须是有限数，禁止 NaN 和正负无穷。
- S1-A 的上下限是固定数值，不引用其他 Attribute。

首切片定义：

| Attribute | Default | Min | Max |
|---|---:|---:|---:|
| Health | `100` | `0` | `100` |
| Mana | `100` | `0` | `100` |
| TimeScale | `1` | `0` | `10` |

`TimeScale = 0` 可以停止单个 Actor 的移动、动画、技能阶段、Cooldown 和 ActiveGameplayEffect。完全暂停仍使用 `RootModule.GameSpeed = 0`，以统一冻结世界并挂起 Gameplay 输入；两者职责不同。

### 4.4 AttributeModifier

```text
Handle
AttributeId
Operation
Magnitude
Priority
Sequence
```

规则：

- Magnitude 必须是有限数。
- Sequence 由 AttributeSet 递增生成，用于确定性重算和 Override 平局处理。
- Priority 第一版只影响 Override；Add 和 Multiply 忽略 Priority。
- Modifier 创建后不可变。改变倍率使用“移除旧 Modifier，再添加新 Modifier”。

### 4.5 AttributeEntry

每个已注册 Attribute 内部保存：

```text
Definition
BaseValue
CurrentValue
Modifiers（按 Sequence 排列）
```

`AttributeEntry` 不对 AttributeSet 外部公开可变集合。

## 5. 数值计算规则

### 5.1 无 Override

```text
RawValue = BaseValue * Product(Multiply Magnitude)
           + Sum(Add Magnitude)

CurrentValue = Clamp(RawValue, MinValue, MaxValue)
```

Multiply 只作用于 BaseValue，Add 是倍率计算后的固定加算。第一版 AttributeSet 使用这一种基础聚合规则，不在每个 Attribute 上选择不同公式。

示例：

```text
Base = 100
Add +20
Add -10
Multiply 1.5

Raw = 100 * 1.5 + 20 - 10 = 160
```

需要百分比加成只作用于部分来源、按来源分桶、属性间联动或伤害结算等复杂业务时，通过后续的 `IModifierMagnitudeCalculation` 和 `IGameplayEffectExecution` 扩展，不修改本基础聚合公式。这两个扩展接口不属于 S1-A 实现范围。

### 5.2 有 Override

存在一个或多个 Override 时，选出一个生效 Override：

1. Priority 较高者优先。
2. Priority 相同时，Sequence 较大者优先，也就是后添加者生效。

```text
RawValue = SelectedOverride.Magnitude
CurrentValue = Clamp(RawValue, MinValue, MaxValue)
```

生效 Override 会忽略所有 Add 和 Multiply。移除生效 Override 后，重新选择剩余 Override；没有 Override 时恢复 Add/Multiply 公式。

### 5.3 确定性

- Add 按 Sequence 从小到大求和。
- Multiply 按 Sequence 从小到大相乘。
- 不依赖 Dictionary 的遍历顺序。
- 同一组输入和操作顺序必须得到相同结果。

### 5.4 Clamp

- BaseValue 在写入时先 Clamp，并保存 Clamp 后的值。
- CurrentValue 在聚合完成后 Clamp。
- Clamp 后若 CurrentValue 没有变化，不生成数值变化记录。
- S1-A 不实现动态 MaxHealth 或 MaxMana 依赖。

## 6. 操作接口草案

以下签名表达职责，不是最终代码承诺：

```csharp
internal sealed class AttributeSet
{
    public AttributeRegisterResult Register(
        in AttributeDefinition definition);

    public bool TryGetBaseValue(
        GameplayAttributeId attributeId,
        out float value);

    public bool TryGetCurrentValue(
        GameplayAttributeId attributeId,
        out float value);

    public AttributeMutationResult SetBaseValue(
        GameplayAttributeId attributeId,
        float value);

    public AddModifierResult AddModifier(
        GameplayAttributeId attributeId,
        ModifierOperation operation,
        float magnitude,
        int priority = 0);

    public AttributeMutationResult RemoveModifier(
        AttributeModifierHandle handle);

    public void Clear();
}
```

`AddModifierResult` 成功时返回新 `AttributeModifierHandle` 和本次 AttributeChange。

## 7. 结构化结果

### 7.1 AttributeError

第一版至少包含：

```text
None
InvalidAttributeId
AttributeAlreadyRegistered
AttributeNotFound
InvalidDefinition
InvalidNumber
InvalidModifierHandle
ModifierNotFound
HandleOverflow
```

普通业务拒绝不抛异常。开发期不变量破坏可以使用断言和 Error 日志，但仍要返回安全失败结果。

### 7.2 AttributeChange

```text
AttributeId
OldBaseValue
NewBaseValue
OldCurrentValue
NewCurrentValue
Reason
ModifierHandle（若适用）
```

Reason 第一版：

```text
Registered
BaseValueChanged
ModifierAdded
ModifierRemoved
```

### 7.3 无变化

操作成功但 Clamp 或聚合后数值相同时：

- 操作仍然可以成功。
- Result 的 `HasCurrentValueChange` 为 false。
- Modifier 仍然必须被保存或移除。
- 不生成对外 AttributeChanged 通知。

例如 Health 已经达到 MaxValue 时添加 `Add +10`，Modifier 仍存在；以后 BaseValue 降低时它可能重新影响 CurrentValue。

## 8. 生命周期

### 8.1 创建

```text
new AttributeSet
  -> 注册代码 Definition
  -> BaseValue 使用 DefaultBaseValue
  -> CurrentValue 完成首次计算
```

重复注册同一个 AttributeId 返回 `AttributeAlreadyRegistered`，不覆盖原数据。

### 8.2 Modifier 添加

```text
校验 AttributeId 和 Magnitude
  -> 分配 ModifierHandle 和 Sequence
  -> 保存不可变 Modifier
  -> 重算目标 Attribute
  -> 返回 Handle 和 Change
```

### 8.3 Modifier 移除

```text
通过 Handle 定位 Attribute 和 Modifier
  -> 不存在：返回 ModifierNotFound
  -> 移除
  -> 重算目标 Attribute
  -> 旧 Handle 失效
  -> 返回 Change
```

重复移除相同 Handle 是安全失败，不修改任何数值。

### 8.4 Clear

- 清除全部 Attribute、Modifier 和反向 Handle 索引。
- 旧 Handle 失效。
- Handle 计数器不回退，防止旧 Handle 在同一 AttributeSet 对象上重新有效。
- Clear 后必须重新注册 Definition 才能查询 Attribute。

## 9. 目录规划

计划创建：

```text
Assets/GameScripts/HotFix/GameLogic/Module/CombatModule/ActorModule/Components/GASLite/Attributes/
  GameplayAttributeId.cs
  AttributeModifierHandle.cs
  AttributeDefinition.cs
  AttributeModifier.cs
  AttributeChange.cs
  AttributeResult.cs
  AttributeSet.cs

Assets/Tests/EditMode/Combat/Attributes/
  AttributeSetTests.cs
```

上述生产代码统一使用 `GameLogic.Combat.GAS` 命名空间，不增加 `.Attributes` 子命名空间。物理目录可以继续细分，命名空间最多三层。

不新增热更程序集。测试程序集的具体 asmdef 引用在实现前核对 Unity Test Framework 和当前 GameLogic asmdef。

## 10. 测试矩阵

### 10.1 Definition 与注册

| 用例 | 期望 |
|---|---|
| 注册有效 Definition | Base/Current 等于 Clamp 后 Default |
| 重复注册相同 ID | 安全失败，原值不变 |
| ID 为 0 | `InvalidAttributeId` |
| Min 大于 Max | `InvalidDefinition` |
| Definition 含 NaN/Infinity | `InvalidNumber` |

### 10.2 BaseValue

| 用例 | 期望 |
|---|---|
| SetBaseValue `80` | Base/Current 变为 `80` |
| SetBaseValue `200`，Max `100` | Base/Current Clamp 为 `100` |
| 修改不存在 Attribute | `AttributeNotFound` |
| 写入 NaN/Infinity | `InvalidNumber`，原值不变 |

### 10.3 Add 与 Multiply

以下算术用例使用专用测试 Attribute：`Base=100, Min=0, Max=1000`，避免 Health 的 `Max=100` 干扰聚合公式验证。

| 用例 | 期望 |
|---|---|
| Base `100` + Add `20` | `120` |
| Base `100` + Add `20` + Multiply `1.5` | `170` |
| Base `100` + Add `20` + Add `-10` + Multiply `1.5` | `160` |
| TimeScale Multiply `0.2` 和 `0.5` | `0.1` |
| 移除 `0.5` Handle | 恢复 `0.2` |
| 移除全部 TimeScale Modifier | 恢复 Base `1.0` |
| TimeScale Override `0` | 单个 Actor 的 CurrentValue 为 `0` |
| Multiply 导致越界 | CurrentValue Clamp |

### 10.4 Override

| 用例 | 期望 |
|---|---|
| Override `50` | 忽略 Add/Multiply，结果 `50` |
| 两个不同 Priority Override | 高 Priority 生效 |
| 相同 Priority Override | 后添加者生效 |
| 移除生效 Override | 恢复下一个 Override 或普通公式 |

### 10.5 Handle 与变化结果

| 用例 | 期望 |
|---|---|
| 连续添加 Modifier | Handle 唯一且有效 |
| 重复移除 Handle | 第二次返回 `ModifierNotFound` |
| Clear 后使用旧 Handle | 安全失败 |
| Clamp 导致 Current 不变 | Modifier 保存，`HasCurrentValueChange=false` |
| 移除无数值影响的 Modifier | 移除成功，不发布数值变化 |

## 11. 性能约束

- 查询 BaseValue 和 CurrentValue 使用 Dictionary O(1)。
- 通过 Handle 移除 Modifier 使用反向索引，不扫描全部 Attribute。
- 重算只处理发生变化的单个 Attribute。
- 不在查询路径使用 LINQ。
- 第一版不做对象池；先通过测试确认生命周期，再在性能检查阶段评估。
- Attribute 数量和单 Attribute Modifier 数量较少，优先保证正确性和确定性。

## 12. 验收标准

- 项目编译通过。
- 全部 EditMode 测试通过。
- TimeScale 的 `0.2 * 0.5 = 0.1` 和按 Handle 恢复通过测试。
- Add、Multiply 和 Override 计算顺序符合本文档。
- 所有非法输入安全失败且不破坏原数据。
- AttributeSet 不引用 UnityEngine、TEngine、ASC、GameplayEffect 或 UI。
- 不使用字符串哈希作为 AttributeId。
- AttributeSet 不直接发布 TEngine GameEvent。
- Clear 后没有仍可操作内部数据的旧 Handle。
- `AttributeModifierHandle` 不向 GAS 外部暴露；外部只能通过 `ActiveGameplayEffectId` 管理持久 Effect。

## 13. 已确认项

1. 基础聚合公式为 `BaseValue * ProductMultiply + SumAdd`；Multiply 只作用于 Base，Add 是最终固定加算。
2. Override 直接作为最终 RawValue，完全忽略 Base、Multiply 和 Add，之后只执行 Clamp。
3. 多个 Override 按 Priority 从高到低决胜；Priority 相同时后添加者生效，移除后恢复下一个候选。
4. TimeScale 的边界为 `[0, 10]`；`0` 可以停止单个 Actor，完全暂停仍由 `RootModule.GameSpeed = 0` 负责。
5. AttributeSet 不提供公共变化事件，只返回结构化 `AttributeMutationResult`；后续 ASC 负责合并和发布，UI Bridge 再转发给 TEngine UI。
6. 每个持久 Modifier 使用独立且仅 GAS 内部可见的 `AttributeModifierHandle`。ActiveGameplayEffect 持有一个或多个 ModifierHandle，外部只操作 `ActiveGameplayEffectId`；移除 Effect 时统一清理 Modifier、Tag 和 Cue，单项失败不阻塞其余清理。Instant Effect 不持有长期 ModifierHandle。

六项规则已全部确认并完成 S1-A 代码实现。

## 14. 实现记录

实现日期：`2026-07-29`

- 已实现 `GameplayAttributeId`、内部 `AttributeModifierHandle`、Definition、Modifier、结构化 Result、AttributeChange 和 AttributeSet。
- 已实现注册、查询、BaseValue 修改、Add/Multiply/Override、Priority/Sequence 决胜、按 Handle 移除、Clamp 和 Clear 生命周期。
- 生产代码不引用 UnityEngine、TEngine、ASC、GameplayEffect、UI 或 LINQ。
- 已建立独立 `GameLogic.Combat.EditModeTests` 测试程序集，并通过 `InternalsVisibleTo` 测试 GAS 内部 API。
- 使用 .NET Framework 4.7.2 编译同一份生产源码和 NUnit 测试，`31/31` 个测试实例通过。
- Unity 批处理测试因当前项目已被另一个 Unity Editor 实例占用而未运行；关闭占用实例后仍需执行 Unity EditMode Test Runner，才能把 S1-A 标记为最终验收完成。
