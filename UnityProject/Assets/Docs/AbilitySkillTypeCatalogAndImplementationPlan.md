# Ability 技能类型规划与实现路线

## 1. 文档目的

本文档用于固化 Ability System 未来要支持的技能形态，并按照实现难度制定 Runtime 实现顺序。

当前阶段暂不接入 Excel、Luban 或 Unity Editor。技能先以固定的 Runtime Definition 和代码 Execution 实现，用真实技能验证 Ability Runtime 的边界，再根据稳定后的技能模型设计 Editor。

本文档描述的是技能的组合维度，不为每一种组合创建一个独立的技能基类。

## 2. 技能组成模型

一个技能由以下几个相互独立的维度组成：

```text
Ability
  ├── Target Mode       目标获取模式
  ├── Target Filter     目标筛选规则
  ├── Effect Payload    效果内容
  ├── Activation Flow   释放流程
  └── Timing            GCD 与自身 Cooldown
```

示例：

```text
烈焰风暴
  = PointTarget
  + EnemyFilter
  + AreaDamageEffect
  + Immediate
  + GlobalCooldown
  + AbilityCooldown
```

```text
蓄力爆炸
  = PointTarget
  + EnemyFilter
  + AreaDamageEffect
  + Cast
  + GlobalCooldown
  + AbilityCooldown
```

## 3. 目标获取模式

“是否需要目标”和“是否需要瞄准输入”需要分开定义。

例如烈焰风暴不需要选择一个目标实体，但需要选择一个位置；激光不需要选择目标实体，但需要选择一个方向。

### 3.1 Target Mode

| 模式 | 是否选择实体 | 是否需要输入 | 说明 |
|---|---:|---:|---|
| `Self` | 否 | 否 | 直接以自身为中心或作用于自身 |
| `Unit` | 是 | 是 | 选择一个实体目标 |
| `Point` | 否 | 是 | 选择一个世界位置 |
| `Direction` | 否 | 是 | 选择一个方向 |

### 3.2 Self 模式

技能直接使用施法者自身作为目标或中心。

适用形态：

- 自身 Buff
- 自身治疗
- 自身周围圆形范围
- 自身周围扇形范围

示例：

```text
刀扇
  Center: Self
  Shape: Cone
  Radius: 5m
  Angle: 120°
```

### 3.3 Unit 模式

用户选择一个实体目标，随后根据 Target Filter 验证目标关系。

适用形态：

- 敌方单体伤害
- 友方单体治疗
- 对自身或友方施加 Buff
- 对敌方施加 Debuff

### 3.4 Point 模式

用户选择一个位置，系统在该位置计算范围。

必要参数：

- 最大选择距离
- 范围形状
- 范围半径或尺寸
- 是否允许超出施法者视野
- 目标筛选规则

示例：

```text
烈焰风暴
  MaxDistance: 10m
  Shape: Circle
  Radius: 4m
  Filter: Enemy
```

### 3.5 Direction 模式

用户选择方向，系统根据方向计算射线、矩形、扇形或锥形范围。

必要参数：

- 最大距离
- 宽度或角度
- 起点偏移
- 是否穿透目标
- 目标筛选规则

示例：

```text
激光
  MaxDistance: 20m
  Shape: Line
  Width: 1m
  Filter: Enemy
```

## 4. 目标筛选规则

Target Filter 与 Target Mode 独立组合。

| Filter | 说明 |
|---|---|
| `Any` | 不限制阵营 |
| `Enemy` | 只允许敌方目标 |
| `Ally` | 只允许友方目标 |
| `Self` | 只允许施法者自身 |
| `SelfOrAlly` | 允许自身或友方 |

范围技能同样需要 Target Filter：

```text
刀扇       = Self + Enemy
烈焰风暴   = Point + Enemy
治疗区域   = Point + Ally
```

## 5. 效果内容

技能的目标获取和效果内容也要分离。

### 5.1 即时属性效果

一次性修改属性：

- Health 增加或减少
- Mana 增加或减少
- Shield 增加或减少
- Attack、Defense 等属性修改

示例：

```text
FireballDamage
  Health Add -100
```

### 5.2 持续属性效果

在一段时间内持续影响属性：

- 持续 Buff
- 持续 Debuff
- 护盾
- 临时属性强化

示例：

```text
ShieldBuff
  Duration: 10s
  MaxHealth Add +200
```

### 5.3 Tag 效果

通过添加或移除 GameplayTag 改变状态：

- `State.Silenced`
- `State.Invulnerable`
- `Status.Burning`
- `Cooldown.Global`

Tag 可以参与后续技能的激活条件和目标条件。

### 5.4 周期效果

持续时间内按照周期执行：

- 燃烧
- 中毒
- 持续治疗
- 周期性资源回复

周期效果需要额外定义：

- 总持续时间
- Tick 周期
- 每次 Tick 的 GameplayEffect
- 效果结束行为

## 6. 释放流程

### 6.1 Immediate

```text
输入技能
  -> 开始释放
  -> 立即进入 GCD
  -> Commit
  -> 应用 Cost、Cooldown 和 GameplayEffect
```

### 6.2 Cast

```text
输入技能
  -> 通过开始阶段预检
  -> 创建 Execution
  -> 开始释放
  -> 立即进入 GCD
  -> 进入 Casting
  -> 读条完成
  -> 再次验证目标、Tag 和资源
  -> Commit
  -> 应用 Cost、Cooldown 和 GameplayEffect
```

读条期间可能发生：

- 移动
- 受到伤害
- 被沉默
- 目标失效
- 目标离开范围
- Ability 被外部取消

第一阶段只实现明确的取消入口，后续再增加移动取消、受击取消等具体策略。

## 7. GCD 规则

GCD 是共享冷却，但触发时机与 Ability 自身 Cooldown 不同。

| 机制 | 触发时机 | 被读条打断后的结果 |
|---|---|---|
| GCD | 开始释放时 | 保持生效直到自然结束 |
| Ability Cooldown | Commit 成功时 | 不触发 |
| Cost | Commit 成功时 | 不扣除 |
| GameplayEffect | Commit 成功时 | 不应用 |

GCD 建议继续使用 GameplayEffect 表示：

```text
GrantedTag: Cooldown.Global
Duration: 1.5s
```

只有开始释放前预检通过并真正进入释放流程后，才应用该效果。

以下情况不应触发 GCD：

- Ability 被禁用
- 已经处于 GCD
- 目标不合法
- 资源不足
- ExecutionFactory 无法创建 Execution
- 开始释放前的其他校验失败

## 8. 基础技能类型清单

以下技能用于覆盖全部基础组合，不代表最终游戏中的所有技能名称。

### 8.1 不需要选择目标实体

| 技能 | Target Mode | Filter | Flow | 主要效果 |
|---|---|---|---|---|
| 刀扇 | `Self` | `Enemy` | `Immediate` | 自身扇形范围伤害 |
| 自身爆发 | `Self` | `Enemy` | `Immediate` | 自身圆形范围伤害 |
| 烈焰风暴 | `Point` | `Enemy` | `Immediate` | 指定位置范围伤害 |
| 蓄力烈焰风暴 | `Point` | `Enemy` | `Cast` | 读条后范围伤害 |
| 激光 | `Direction` | `Enemy` | `Immediate` | 指定方向直线伤害 |
| 蓄力激光 | `Direction` | `Enemy` | `Cast` | 读条后方向伤害 |

### 8.2 需要选择目标实体

| 技能 | Target Mode | Filter | Flow | 主要效果 |
|---|---|---|---|---|
| 火球术 | `Unit` | `Enemy` | `Immediate` | 单体即时伤害 |
| 蓄力火球 | `Unit` | `Enemy` | `Cast` | 读条后单体伤害 |
| 治疗术 | `Unit` | `Ally` | `Immediate` | 单体即时治疗 |
| 长效治疗 | `Unit` | `Ally` | `Cast` | 读条后持续治疗 |
| 单体护盾 | `Unit` | `SelfOrAlly` | `Immediate` | 持续护盾 |
| 单体沉默 | `Unit` | `Enemy` | `Immediate` | 添加沉默 Tag |

### 8.3 直接释放的 Buff/Debuff

| 技能 | Target Mode | Filter | Flow | 主要效果 |
|---|---|---|---|---|
| 护盾 | `Self` | `Self` | `Immediate` | 持续增加护盾或生命上限 |
| 狂暴 | `Self` | `Self` | `Immediate` | 持续增加攻击属性 |
| 燃烧 | `Unit` | `Enemy` | `Immediate` | 添加持续伤害效果和 Burning Tag |
| 无敌 | `Self` | `Self` | `Immediate` | 添加 Invulnerable Tag |

## 9. 实现难度分级

### D0：释放与冷却基础设施

目标：先建立所有技能共享的释放链路。

包含：

- Ability Grant/Remove
- AbilityExecution 生命周期
- Immediate 释放流程
- Ability 启用状态
- GCD 在开始释放时触发
- Ability 自身 Cooldown 在 Commit 时触发
- Commit 失败处理
- 基础测试和 Shutdown 清理

验收标准：

- 技能开始释放后立即获得 GCD
- GCD 期间不能释放其他技能
- 预检失败不产生 GCD
- Commit 失败不扣资源、不产生自身 Cooldown

### D1：Self 目标 + 即时效果

实现技能：

- 自身 Buff
- 自身即时治疗
- 自身周围范围伤害（先固定范围）

覆盖能力：

- Self Target Mode
- Instant GameplayEffect
- 属性修改
- GCD
- 自身 Cooldown

推荐先实现：

```text
自身体力强化
自身爆发
```

### D2：Unit 目标 + Enemy/Ally 筛选

实现技能：

- 火球术
- 治疗术

覆盖能力：

- Unit Target Mode
- Enemy Filter
- Ally Filter
- 目标失效处理
- 单体伤害和治疗

推荐先实现：

```text
火球术 = Unit + Enemy + Immediate
治疗术 = Unit + Ally + Immediate
```

### D3：Point 和 Direction 目标

实现技能：

- 烈焰风暴
- 激光

覆盖能力：

- 位置输入
- 方向输入
- 范围查询
- 范围内目标筛选
- 距离、半径、角度和宽度限制

推荐顺序：

1. Point + Circle
2. Direction + Line
3. Self + Cone
4. 其他形状

### D4：持久效果和 Tag 状态

实现技能：

- 护盾
- 狂暴
- 燃烧
- 沉默
- 无敌

覆盖能力：

- Persistent GameplayEffect
- Duration
- GameplayEffect 结束与清理
- GrantedTags
- Source/Target Requirements
- Buff/Debuff 条件

### D5：读条和打断

实现技能：

- 蓄力火球
- 蓄力烈焰风暴
- 蓄力激光
- 长效治疗

覆盖能力：

- Casting 状态
- 读条进度
- 读条取消
- 读条完成后的二次校验
- 读条期间 GCD 保持生效
- 目标失效和资源变化处理

### D6：周期效果和复杂组合

实现技能：

- 燃烧
- 中毒
- 持续治疗
- 周期性资源回复

覆盖能力：

- Period
- 周期 Tick
- 持续效果与即时效果组合
- 效果叠加、刷新和覆盖策略
- 更复杂的 Tag 互斥

叠加策略只有在真实技能需要时再实现，不提前引入完整的通用规则。

## 10. 推荐实现顺序

```text
D0 释放、GCD、Cooldown、Commit
 ↓
D1 Self + Immediate
 ↓
D2 Unit + Enemy/Ally
 ↓
D3 Point / Direction
 ↓
D4 Persistent Effect / Tag
 ↓
D5 Cast / Interrupt
 ↓
D6 Periodic / Complex Combination
```

每完成一个阶段，都要补充对应的固定技能和测试，不直接跳到 Editor。

## 11. Runtime 实现约束

### 11.1 技能使用组合，而不是继承树

技能不应该按目标和释放方式创建大量类型：

```text
EnemyPointCastAbility
AllyUnitImmediateAbility
SelfAreaImmediateBuffAbility
```

而应该由定义组合：

```text
TargetMode
TargetFilter
ActivationFlow
GameplayEffect
Cooldown
GCD
```

### 11.2 GCD 与自身 Cooldown 分离

GCD 和自身 Cooldown 可以共享 GameplayEffect 基础设施，但触发时机必须保持不同：

```text
GCD              -> Cast Start
Ability Cooldown -> Commit Success
```

### 11.3 先固定 Runtime Definition

第一阶段直接使用固定的 Runtime Definition：

```text
AbilityDefinition
GameplayEffectDefinition
GameplayEffectModifierDefinition
```

暂不引入配置表转换和 Editor 数据绑定。

### 11.4 真实技能优先于抽象接口

每个新的抽象都必须由实际技能需求驱动。没有真实技能使用的目标形状、叠加规则、触发策略和配置字段暂不加入核心。

## 12. Editor 设计输入

完成 D0～D4 后，Editor 至少应该支持以下领域概念：

- Ability 基础信息
- Target Mode
- Target Filter
- Immediate/Persistent Effect
- Cost 和 Ability Cooldown
- GCD
- Granted Tags
- Source/Target Requirements

完成 D5 后再决定是否需要：

- 读条曲线编辑
- 打断规则编辑
- 目标失效策略编辑
- 释放流程预览

完成 D6 后再决定是否需要：

- 周期效果编辑器
- 叠加策略编辑器
- 效果时间轴

Editor 应该编辑这些领域概念，而不是直接显示 Excel 或 Luban 的原始字段。

## 13. 当前下一步

下一步先实现 D0：

1. 固定一个即时技能和一个读条技能的执行流程。
2. 固定 GCD 在开始释放时触发。
3. 固定 Cost 和自身 Cooldown 在 Commit 时触发。
4. 编写 GCD、Commit、打断和 Shutdown 测试。
5. 再进入 Self、Unit、Point、Direction 四类目标模式的实现。
