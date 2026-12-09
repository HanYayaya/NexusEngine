# VoxelWorld 插件实现规划

> 文档状态：规划基线
>
> 版本：4.9
>
> 更新日期：2026-08-31
>
> 规则：VoxelWorld 的后续设计、实现顺序和目录调整，必须先更新本文档，再修改代码。

## 1. 目标

VoxelWorld 是一个独立的空间管理插件，为游戏运行时和编辑器提供统一的体素数据与空间查询能力。

本插件服务于：

- 玩家移动和碰撞。
- 重力、落地和跳跃。
- AI 寻路。
- 动态障碍物管理。
- 通用射线、范围和视线检测。
- 编辑器中的白膜场景体素化与体素编辑。

VoxelWorld 不负责：

- 角色输入与操作逻辑。
- 地图美术表现（模型、材质、特效等）。
- 体素渲染与可视化输出。

## 2. 目录与程序集边界

```text
Assets/
└─ GameScripts/
   └─ VoxelWorld/
      ├─ Runtime/
      │  ├─ Data/
      │  ├─ World/
      │  ├─ Components/
      │  ├─ Layers/
      │  ├─ Chunks/
      │  ├─ Dynamic/
      │  └─ Shapes/
      │
      ├─ Editor/
      │  ├─ Inspectors/
      │  ├─ Baking/
      │  └─ Preview/
      │
      └─ Docs/
```

当前目录职责如下：

- `Runtime/Data/`：坐标、设置、体素状态、Span 和 Asset 等数据结构。
- `Runtime/World/`：运行时世界对象及其空间查询入口。
- `Runtime/Components/`：挂载到场景对象上的 `MonoBehaviour` 组件。
- `Runtime/Layers/`：静态层、动态层等空间数据层。
- `Runtime/Chunks/`：Chunk 及其局部存储结构。
- `Runtime/Dynamic/`：动态体素 Entry、Handle 等生命周期数据。
- `Runtime/Shapes/`：运行时空间查询形状接口、基础形状及形状相交规则。
- `Editor/Inspectors/`：Unity Inspector 扩展。
- `Editor/Baking/`：场景几何体采集和体素烘焙工具。
- `Editor/Preview/`：SceneView 预览和调试绘制工具。

暂未创建 `Queries/`、`Collision/`、`Pathfinding/` 等目录；待对应功能落地时再添加，避免保留空目录。

计划程序集：

```text
VoxelWorld.Runtime
VoxelWorld.Editor
```

依赖方向：

```text
VoxelWorld.Runtime  → 不依赖具体业务逻辑程序集
VoxelWorld.Editor   → 依赖 VoxelWorld.Runtime 和 UnityEditor
业务逻辑程序集      → 按需依赖 VoxelWorld.Runtime
```

初期为了避免影响现有 HotFix 加载流程，Runtime 可以暂时由现有热更工程编译；核心数据结构稳定后，再拆分为独立 Runtime 程序集。

## 3. 已确认的基础规则

### 3.1 坐标

- 世界坐标使用 Unity 世界坐标。
- 体素坐标使用整数坐标。
- 世界坐标和体素坐标之间必须提供双向转换。
- `VoxelWorld` 创建时捕获 `VoxelWorldData.transform` 的局部到世界、世界到局部矩阵；World 创建后不跟随 Data Transform 自动变化，Transform 变化后需要重新创建 World。
- 静态 Asset 中的体素坐标属于 `VoxelWorldData` 局部空间；World 的世界坐标查询先通过世界到局部矩阵转换，再查询 `StaticVoxelLayer`。
- 动态对象的 Asset 坐标属于对象自身局部空间；`DynamicVoxelObject.Bind` 将局部体素集合和 Transform 注册到 `DynamicVoxelLayer`，动态层查询时再转换到世界坐标。
- 实体对象使用连续世界坐标，不吸附到体素中心。
- 体素只负责空间占用、碰撞和可行走性查询。

### 3.2 体素和 Chunk 尺寸

`VoxelSize` 表示单个体素在世界空间中的长方体尺寸，使用 `Vector3`，三个分量分别对应 X、Y、Z 轴，且都必须大于 0。

`ChunkSize` 表示一个 Chunk 在三个轴向包含的体素数量，使用 `Vector3Int`，三个分量都必须为正整数。它不是世界空间尺寸。

```text
VoxelSize      = (0.5, 0.1, 0.5)
ChunkSize      = (16, 32, 16)
ChunkWorldSize = (8.0, 3.2, 8.0) // Vector3.Scale(VoxelSize, ChunkSize)
```

当前默认配置采用上例数值。默认配置优先让 X/Z 使用相同尺寸，并根据地图规模和局部更新需求独立调整 Y 方向的 Chunk 体素数量。`ChunkWorldSize` 为运行时计算值，不单独序列化。

静态层和动态层可以使用不同的 `VoxelWorldSettings` 实例。设置类型保持统一，不定义 `StaticVoxelSettings` 或 `DynamicVoxelSettings`；每个 `StaticVoxelAsset` 或 `DynamicVoxelAsset` 直接内嵌自己的 Settings 对象，差异只存在于配置实例和所属网格组。

`VoxelWorldSettings` 是可序列化、运行时只读的配置对象。它的私有序列化字段由 Asset Inspector 编辑，对外只暴露只读属性；Asset 配置发生改变后必须重新创建 `VoxelWorld`，已有运行时层不会自动改变坐标规则。

Settings 的合法性检查属于 Editor 数据校验：Asset Inspector 在编辑、初始化、烘焙和预览前调用 `VoxelWorldSettings.Validate()`，发现非法配置时阻止操作并显示错误。运行时 Layer 直接使用已经通过 Editor 校验的 Asset 数据，不重复执行配置校验。

修改 `VoxelSize` 或 `ChunkSize` 会改变坐标映射和 Chunk 边界，必须重新构建或重新初始化已有体素数据；编辑器不得将已有数据静默解释为新尺寸。

后续如果修改体素或 Chunk 尺寸，必须先更新本文档，并重新评估角色高度、台阶高度、跳跃高度、局部重建开销和寻路性能。

### 3.3 数据分层

体素数据分为：

```text
StaticVoxelLayer   地面、墙体、静态障碍物
DynamicVoxelLayer  移动对象、移动障碍物、临时阻挡
NavigationLayer    可站立面、跳跃边、寻路标记
```

静态层和动态层的存储来源不同，区别在于运行时生命周期：

- `StaticVoxelLayer`：地图的不可变基础数据，运行时只读，不能被 Gameplay 直接修改。
- `DynamicVoxelLayer`：运行时动态体素的全局查询入口，同时保存运行时新增的网格占用和对象级动态体素 Entry。对象级 Entry 保存局部体素数据与 `Transform` 引用，查询时先用对象当前 WorldBounds 做线性粗筛，再转换到对象局部空间精查。
- 静态数据烘焙后保存到 `StaticVoxelAsset` 的 `StaticSpanRegion`；每个动态对象的预处理结果保存到自身的 `DynamicVoxelAsset`。
- `VoxelWorldData` 是场景中的预处理数据提供者，引用一个 `StaticVoxelAsset` 和多个 `DynamicVoxelObject`，不创建或持有运行时 `VoxelWorld`。
- `DynamicVoxelAsset` 保存单个动态对象或特殊区域的烘焙体素。其配置结构与 `StaticVoxelAsset` 统一使用 `VoxelWorldSettings`，但动态对象可以使用独立精度。
- `VoxelWorld` 由使用者根据指定的 `VoxelWorldData` 创建，将静态 Asset 加载到 `StaticVoxelLayer`，创建 `DynamicVoxelLayer`，再遍历 Data 中的动态对象并调用 `Bind` 完成初始注册。动态对象负责将自己的局部 Asset 数据和 Transform 注册到动态层，并管理占用生命周期。

静态层和动态层不使用覆盖关系，也不引入 `ForceEmpty`、`StaticOverride` 或 `DynamicOverride`。最终空间占用采用并集规则：

```text
FinalSolid = StaticSolid OR DynamicSolid
```

因此，动态体素与静态体素重叠时不需要特殊处理；移除动态体素后，静态体素仍然有效。需要打开、移动或破坏的对象，其实体部分必须完整标记为 `DynamicVoxelObject`，不能依赖动态层去清除静态实体。

动态体素允许同一坐标存在多份占用记录。每次 Add 都创建独立的 `DynamicVoxelEntry`，并返回只拥有本次添加记录的 `DynamicVoxelHandle`；Handle 的 `Release` 只移除自身创建的 Entry，不使用引用计数，也不触发 Chunk 重建。查询动态层时只判断对应占用桶是否存在，不需要区分来源。

`NavigationLayer` 是根据静态层和动态层的最终空间状态派生出的查询缓存，不反向修改静态或动态体素源数据。

### 4.4 场景数据提供者与运行时 World

```text
VoxelWorldData
  ├─ StaticVoxelAsset
  └─ DynamicVoxelObject[]

VoxelWorld(data)
  ├─ StaticVoxelLayer
  └─ DynamicVoxelLayer
```

- `VoxelWorldData` 是场景中的预处理数据提供者，保存静态 Asset、动态对象引用和场景坐标基准，不创建或缓存运行时 `VoxelWorld`。
- `VoxelWorldData` 序列化保存 `DynamicVoxelObject[]` 引用数组；数组由 Editor 维护并供 World 初始化读取，不保存运行时 Handle。
- `VoxelWorld` 的构造函数直接接收一个明确的 `VoxelWorldData`，具体使用哪个数据对象由调用方决定。
- `VoxelWorld` 根据 `VoxelWorldData` 加载一个静态 Asset，并创建动态 Layer；动态对象在绑定 World 后将自己的局部体素和 `Transform` 注册为对象级 Entry。
- `VoxelWorld` 创建动态 Layer 后遍历 `VoxelWorldData.DynamicObjects`，逐个调用对象的 `Bind(VoxelWorld)` 完成初始注册。
- `DynamicVoxelObject` 持有自己的 `DynamicVoxelAsset`、运行时 `DynamicVoxelHandle` 和绑定的 `VoxelWorld`；只有 `Bind(VoxelWorld)` 建立对象级注册关系，注册时保存局部体素集合与 Transform 引用，查询时再转换到世界空间，`OnEnable` 只恢复已有绑定，`OnDisable` 或销毁时释放 Handle。
- `VoxelWorldData` 只在 Editor 的 `Bake Static Voxel` 操作中全局扫描并缓存动态对象引用，不持有动态 Handle，也不保存独立的动态 Asset 列表；单个动态对象的 Bake 不修改该引用数组。
- `VoxelWorld` 只负责将静态 Asset 交给 StaticLayer、创建 DynamicLayer 并触发动态对象绑定，不解析动态对象 Asset 内部数据，也不保存全局 Settings。静态查询和 Editor 构建辅助使用 `StaticVoxelLayer.Settings`；运行时临时体素查询由各 `DynamicVoxelGridGroup.Settings` 独立完成坐标转换，对象级动态体素查询由各自 Entry 的 Settings 和 Transform 完成坐标转换。
- `StaticVoxelAsset == null` 或 `VoxelWorldData.DynamicObjects` 为空时，对应 Layer 创建为空；两者同时为空时仍然可以创建有效的空 `VoxelWorld`，所有查询返回 Empty/false。
- 场景加载完成后，由业务层的场景生命周期组件查找唯一的 `VoxelWorldData`，创建并持有 `VoxelWorld`；World 创建时会自动注册 Data 中的动态对象，普通业务系统只依赖这个运行时 World。
- `VoxelWorldData` 的 Transform 是静态 Asset 局部坐标映射到 Unity 世界坐标的坐标基准；动态 Asset 使用所属 `DynamicVoxelObject` 的 Transform。

## 4. 核心数据结构规划

### 4.1 坐标类型

```text
VoxelCoordinate
VoxelChunkCoordinate
VoxelLocalCoordinate
VoxelWorldBounds
```

必须支持：

- 世界坐标转体素坐标。
- 体素坐标转 Chunk 坐标和 Local 坐标。
- 体素坐标转世界坐标。
- 跨 Chunk 坐标访问。

### 4.2 体素内容

第一版只支持：

```text
Empty
Solid
```

后续扩展：

```text
Walkable
Blocked
Water
Ladder
Danger
Jumpable
```

体素状态和材质属性分开：

```text
VoxelState     是否实体、是否可通过
VoxelMaterial  石头、泥土、水等材质属性
```

### 4.3 Chunk 与 World

```text
VoxelWorld
  ├─ StaticVoxelLayer
  │   └─ StaticSpanRegion
  └─ DynamicVoxelLayer
      └─ DynamicVoxelGridGroup[]
          └─ Dictionary<ChunkCoordinate, DynamicVoxelChunk>

StaticSpanRegion
  ├─ XZ 索引表
  └─ 可共享的 Span 数组

DynamicVoxelChunk
  └─ Dictionary<LocalIndex, OccupancyBucket>

DynamicVoxelObjectEntry
  ├─ DynamicVoxelAsset 的局部体素集合
  ├─ Transform 引用
  ├─ LocalBounds
  └─ 当前 WorldBounds（按查询时 Transform 计算）

OccupancyBucket
  └─ DynamicVoxelEntry[]

DynamicVoxelHandle
  └─ 本次 Add 或对象注册创建的 Entry

DynamicVoxelObject
  ├─ DynamicVoxelAsset
  ├─ DynamicVoxelHandle（运行时）
  └─ 绑定的 VoxelWorld（运行时）
```

Chunk/Region 是 VoxelWorld 的内部空间分区和存储单元，不是场景中的 GameObject 或 MonoBehaviour。对外查询只使用连续世界坐标；`VoxelCoordinate`、Chunk 和 Region 仅供内部存储、Editor 烘焙和调试遍历使用，业务模块不应直接依赖具体布局。

分区的主要作用是支持稀疏存储、范围查询、局部更新、局部序列化以及后续的流式加载和并行处理。单个体素查询可以直接通过分区坐标和 Local 坐标定位，不要求所有查询都经过额外的空间树。

动态 Chunk 按 `ChunkSize` 进行空间分区，但只为实际存在动态体素的局部坐标创建占用桶；同一局部坐标的桶中可以保存多个 Entry。静态 Region 主要按 X/Z 组织列数据，Y 方向使用 Span 表达连续实体区间。

动态层初版不使用引用计数、BitSet 或运行时 Chunk 重建。运行时新增体素继续使用稀疏网格；`DynamicVoxelObject` 使用对象局部体素集合、Transform 引用和 WorldBounds 线性粗筛，查询时不要求 Transform 变化通知。静态 Region 在烘焙阶段进行 Span 合并和重复 SpanArray 消除。

## 5. 分阶段实现顺序

### 第 0 阶段：规则和坐标系统

目标：确定体素世界的基础规则和坐标转换方式，不创建体素存储，也不进行地图体素化。

内容：

- `VoxelWorldSettings`：定义 `VoxelSize`、`ChunkSize` 和世界原点。
- `VoxelCoordinate`：表示全局体素坐标。
- `VoxelChunkCoordinate`：表示 Chunk 坐标。
- `VoxelLocalCoordinate`：表示 Chunk 内的局部坐标。
- `VoxelWorldBounds`：提供坐标范围和 Chunk 世界范围计算。
- 世界坐标、体素坐标、Chunk 坐标和 Local 坐标之间的双向转换。
- 使用数学意义上的 Floor 和 Mod 处理负坐标及 Chunk 边界。
- 坐标转换单元测试。

实现约束：

- `VoxelSize` 使用 `Vector3`，`ChunkSize` 使用 `Vector3Int`；两个配置均必须经过合法性校验。
- `ChunkWorldSize` 由 `VoxelSize` 与 `ChunkSize` 按轴相乘计算，不单独保存。
- 运行过程中不修改已创建世界的坐标规则。
- 坐标类型使用值类型，支持相等比较和字典键使用。

验收：

- 正坐标、负坐标和原点附近坐标转换结果正确。
- 体素坐标拆分为 Chunk 坐标和 Local 坐标后，Local 坐标始终处于合法范围。
- Chunk 边界两侧的坐标不会落入错误的 Chunk。
- 体素中心世界坐标转换后再转回体素坐标，结果保持一致。
- 非法体素尺寸、Chunk 尺寸能够被拒绝。

### 第 1 阶段：Runtime 基础数据和 Chunk 存储

目标：基于第 0 阶段的坐标规则建立最小运行时数据层，支持内部 Chunk 管理和 Chunk 内体素存储。

内容：

- `VoxelState`：第一版只包含 `Empty` 和 `Solid`。
- `VoxelData`：第一版只保存体素状态，不加入材质和业务属性。
- `VoxelChunk`：使用 `ChunkSize.x × ChunkSize.y × ChunkSize.z` 个体素的固定大小数组存储。
- `VoxelWorld`：内部使用字典按 Chunk 坐标管理构建期间的 Chunk。
- 构建期间的 Chunk 创建、读取和清理由 World 内部完成，不作为运行时公开接口。
- Chunk 内 Local 坐标的读写和范围检查。
- 新建 Chunk 默认全部为 `Empty`。
- 基础存储单元测试，不接入 Unity 场景。

实现约束：

- 第一版使用一维数组实现 Chunk 存储，索引规则保持稳定。
- 运行时查询不因读取而创建构建 Chunk；只有静态数据构建辅助会按需创建 Chunk。
- 动态数据、导航数据和材质数据暂不加入本阶段的存储结构。

验收：

- 一个 Chunk 的全部 `ChunkSize.x × ChunkSize.y × ChunkSize.z` 个体素位置都可以独立读写。
- 多个 Chunk 之间的数据互不污染。
- Local 坐标越界访问能够被拒绝或明确返回失败。
- 同一坐标的构建写入复用同一个内部 Chunk，不重复创建。
- 新建 Chunk 的所有体素状态均为 `Empty`。

### 第 2 阶段：World 级体素读写和手动设置

目标：提供基于全局体素坐标的读写接口，让调用方无需直接处理 Chunk 拆分，即可使用代码构造测试白膜数据。

内容：

```text
GetVoxel
SetVoxel
FillBox
ClearBox
SetColumn
SetLayer
IsSolid
```

接口语义：

- `GetVoxel` 和 `IsSolid` 对外接收连续世界坐标。Chunk 已加载时返回实际数据，Chunk 未加载时返回 `Empty`，读取不会隐式创建 Chunk；Editor 构建辅助仍可在内部使用 `VoxelCoordinate`。
- `SetVoxel` 设置 `Solid` 时自动创建目标 Chunk；设置 `Empty` 时，目标 Chunk 不存在则忽略，已存在则写入 Empty。
- `FillBox` 使用 `VoxelWorldBounds`，范围为 `MinInclusive` 到 `MaxExclusive`，支持跨 Chunk 填充。
- `ClearBox` 只清空已存在 Chunk 的目标范围，不为不存在的区域创建空 Chunk。
- `SetColumn` 设置固定 X/Z 坐标上的 Y 轴范围，Y 范围为 Inclusive/Exclusive。
- `SetLayer` 设置固定 Y 坐标上的 X/Z 平面范围，X/Z 范围为 Inclusive/Exclusive。
- `IsSolid` 只判断体素状态；未加载区域返回 `false`，不会创建 Chunk。

实现约束：

- 所有 World 级接口必须通过第 0 阶段的坐标转换处理正坐标、负坐标和 Chunk 边界。
- 跨 Chunk 操作由 `VoxelWorld` 统一拆分为 Chunk/Local 坐标，调用方不需要感知存储布局。
- 第一版不自动删除已经变空的 Chunk。
- 第一版不产生数据变更事件，也不触发 Editor 刷新。
- 体素写入只修改基础 `VoxelState`，不处理材质、导航和动态占用数据。

使用代码创建测试白膜：地面、墙、台阶、平台和缺口。

验收：

- 单体素读写在正坐标、负坐标和 Chunk 边界处结果正确。
- `FillBox` 跨一个或多个 Chunk 写入正确，范围不多写也不少写。
- `ClearBox` 不创建新的空 Chunk，且不会影响范围外或相邻 Chunk 的数据。
- 未加载区域的 `GetVoxel` 返回 Empty，`IsSolid` 返回 false，Chunk 数量保持不变。
- `SetColumn` 和 `SetLayer` 的上下界及四个平面边界符合 Inclusive/Exclusive 规则。
- 设置 Empty 不会破坏静态存储结构，后续读取结果稳定。

### 第 3 阶段：Editor 可视化和编辑（已完成）

状态：已完成当前阶段范围。当前提供 Asset 配置编辑、场景初始化、SceneView 预览、显示过滤和 Undo/Redo；SceneView 直接体素编辑暂时保留代码但未启用。预览使用 `VoxelSize` 的三个轴向尺寸绘制长方体体素。

目标：提供面向空间编辑的资产和场景编辑入口，支持体素数据的可视化、修改、撤销和保存。

核心对象：

```text
StaticVoxelAsset     ScriptableObject，保存批量烘焙的静态体素数据
DynamicVoxelAsset    ScriptableObject，保存单个对象或特殊区域的精细体素数据
VoxelWorldData       场景中的预处理数据提供者，引用静态 Asset 和动态对象列表
VoxelWorld           运行时内存数据，由使用者根据 VoxelWorldData 创建
```

数据流：

```text
VoxelWorldData
       ├─ StaticVoxelAsset → StaticVoxelLayer
       └─ DynamicVoxelObject[] → DynamicVoxelLayer
                    ↓
             VoxelWorld(data)
```

`VoxelWorldData` 不负责创建运行时 World、体素渲染、移动碰撞或寻路；它只负责在场景中引用预处理后的静态 Asset 和动态对象，并通过自身 Transform 提供坐标基准。动态对象由自身负责运行时绑定和占用生命周期。

资产数据结构：

```text
StaticVoxelAsset
  ├─ VoxelWorldSettings
  └─ StaticSpanRegion[]

DynamicVoxelAsset
  ├─ VoxelWorldSettings
  └─ DynamicVoxelData[]
```

`StaticVoxelAsset` 只保存静态 Region 和配置；`DynamicVoxelAsset` 保存单个动态对象或特殊区域的预处理体素。两者共享 `VoxelWorldSettings` 的字段定义，但数据载荷不同。Asset 不保存运行时动态修改结果，除非未来单独定义存档格式。

动态对象的 Editor 预处理结果写入对象持有的 `DynamicVoxelAsset`。动态 Asset 的坐标数据始终位于 `DynamicVoxelObject` 自身 Transform 的局部空间，不依赖 `VoxelWorldData`；运行时由对应的 `DynamicVoxelObject` 按 Asset 配置加入 `DynamicVoxelLayer`。

Editor 直接使用最终分层数据格式：静态对象体素写入 `StaticSpanRegion` 并保存到 `StaticVoxelAsset`，动态对象体素写入 `DynamicVoxelAsset`。Asset 数据始终采用静态 Region 与动态对象数据分层保存。

坐标和场景变换：

- Asset 中保存的是局部网格坐标，不绑定某个场景的绝对坐标。
- `VoxelWorldSettings.WorldOrigin` 表示网格局部原点。
- `VoxelWorldData.transform` 负责将局部网格坐标映射到 Unity 世界坐标。
- 同一组 Asset 可以被多个 `VoxelWorldData` 放置在不同场景位置。

编辑器数据流：

```text
VoxelWorldData
       ├─ StaticVoxelAsset
       └─ DynamicVoxelObject[]
                    ↓ 对象绑定
             VoxelWorld(data)
              ├─ StaticVoxelLayer
              └─ DynamicVoxelLayer
```

内容：

- SceneView 绘制体素边界。
- SceneView 暂时只提供体素预览，不响应体素编辑输入。
- `VoxelWorldData` 提供 `Show In SceneView` 开关；关闭后跳过该数据对象的体素和 Chunk 绘制，以降低 SceneView 开销。
- `VoxelWorldData` 提供 `Show Selected Objects Only` 开关；开启后只预览当前 Unity Selection 中一个或多个场景物体范围内的 Solid 体素。
- Solid/Empty 颜色显示；体素预览尺寸按 `VoxelSize.x/y/z` 分别绘制，不再假定体素为正方体。
- `StaticVoxelAsset`、`DynamicVoxelAsset` 的创建、加载、保存和脏数据管理。
- `VoxelWorldData` 的场景位置、静态 Asset 和动态对象引用编辑。
- `DynamicVoxelObject` 的 Asset 引用、烘焙数据和运行时绑定状态编辑。
- `DynamicVoxelObject` 的 Bake 不要求也不创建 `VoxelWorldData`；Asset 为空时先创建 Asset，再以对象自身 Transform 作为烘焙坐标基准。Data 中的动态对象引用只在 `Bake Static Voxel` 时统一扫描和缓存。
- `VoxelWorldData` Inspector 可独立控制是否在 SceneView 绘制当前数据。
- Asset 存在时，`VoxelWorldData` Inspector 在 Asset 配置缩进区域内同步显示并编辑 `VoxelSize`、`ChunkSize` 和 `WorldOrigin`。
- `VoxelWorldData` Inspector 的数据顺序为 `Static Asset`、`Static Asset Settings`、`Static Regions`、`Dynamic Voxel Objects` 引用数组、SceneView 开关，最后显示三个功能按钮。
- `VoxelWorldData` 上的场景静态体素初始化入口。
- 暂不提供独立的 VoxelWorld 编辑器窗口，所有入口集中在 `VoxelWorldData` Inspector。
- Undo/Redo 支持。

SceneView 预览：

- 只绘制 Solid 体素和 Chunk 边界，Empty 体素默认不绘制。
- `VoxelWorldData.ShowInSceneView` 只控制数据提供者自身预览；动态对象预览通过自身开关独立控制，不受数据提供者的选中对象过滤限制。
- SceneView 不处理鼠标选中、刷子和擦除操作；原有实现暂时保留，待后续编辑器方案确定后重新启用。
- 选中物体过滤使用该物体及其子物体中启用的 `Renderer.bounds`，并显示中心落在这些包围盒内的现有 Solid 体素。
- Asset 当前不保存体素来源对象，因此过滤表达的是空间范围，不表达体素所有权；多个物体重叠时，相同位置的体素可能同时属于多个过滤结果。
- 过滤模式下只绘制实际包含可见体素的 Chunk 边界；未选中有效 Renderer 时不绘制体素。

撤销和保存：

- 每次编辑前使用 `Undo.RecordObject(StaticVoxelAsset)` 或 `Undo.RecordObject(DynamicVoxelAsset)`。
- 编辑完成后同步 Asset 数据并标记 Dirty。
- Undo/Redo 完成后，编辑器必须刷新相关 `VoxelWorldData` 的预览状态；运行时 `VoxelWorld` 由其拥有者按需重新创建。
- `VoxelWorldDataEditor` 和选中物体预览器订阅 Unity 的 `Undo.undoRedoPerformed`，刷新相关数据对象、选中状态和 SceneView。
- 保存使用 `EditorUtility.SetDirty` 和 `AssetDatabase.SaveAssets`。
- 编辑器关闭或切换 Asset 时，如果存在未保存修改，必须提示用户。

场景初始化：

- `VoxelWorldData` Inspector 提供“Bake Static Voxel”、“Bake Dynamic Voxel”和“Clear”三个操作。Bake Static Voxel 在没有静态 Asset 时先创建 Asset，然后烘焙静态体素并刷新场景中的动态对象引用缓存；Bake Dynamic Voxel 只处理当前场景中启用的 `DynamicVoxelObject`；Clear 清空静态 Asset、场景动态对象的烘焙体素和 Data 引用缓存。
- 初始化开始前必须读取 Asset 中最新的 `VoxelSize`、`ChunkSize` 和 `WorldOrigin`，不能使用运行时缓存覆盖 Asset 设置。
- 已有 Asset 时先清空当前 World，再重新计算场景物体并写入体素数据。
- 没有 Asset 时先通过资源保存对话框创建 Asset；用户取消或创建失败时初始化直接失败，不修改场景体素数据。
- 场景初始化的具体体素化规则由第 4 阶段的 Collider 体素化实现提供。
- 初始化完成后同步保存到 Asset，并刷新 SceneView。

验收：

- 可以创建新的 `StaticVoxelAsset`，并在场景中挂载 `VoxelWorldData`。
- 可以从 Asset 加载 World，并将修改后的数据保存回 Asset。
- 静态对象生成的 Solid 体素会按 X/Z 列合并为 Span 并保存到 `StaticVoxelAsset`；动态对象的初始体素由 Editor 烘焙操作生成并保存到 `DynamicVoxelAsset`。
- SceneView 可以显示 Solid 体素和 Chunk 边界，但暂不响应编辑输入。
- 关闭 `Show In SceneView` 后不再绘制当前 Map 的体素和 Chunk 边界，且重新打开后可以恢复预览。
- 开启 `Show Selected Objects Only` 后，可以通过 Hierarchy 单选或多选物体查看对应范围内的体素状态。
- Asset 配置在 `VoxelWorldData` Inspector 中修改后直接保存到 Asset；运行时 `VoxelWorld` 在下一次初始化时读取最新配置。
- 初始化操作可以清空已有数据，并根据场景物体生成新的 Solid 体素。
- 初始化操作支持 Undo/Redo，且撤销后运行时缓存与 Asset 保持一致。
- 重新加载 Asset 后数据不丢失。
- 同一个 Asset 放置到不同场景位置时，局部体素数据保持一致。

本阶段不实现：

- SceneView 直接体素编辑（原有代码保留但暂时禁用）。
- 精确网格相交体素化。
- BoxCollider、MeshCollider 和 Terrain 采样。
- 运行时体素渲染。
- 移动碰撞、寻路和动态占用。
- 材质编辑和导航层编辑。

### 第 4 阶段：场景体素化（BoxCollider 和 MeshCollider）

当前状态：BoxCollider 和 MeshCollider 体素化已实现，并支持按 `VoxelSize` 三个轴向尺寸进行长方体体素相交检测；基础 Static/Dynamic 分类已接入，Terrain 和其他精确体素化方式暂不实现。

内容：

- 扫描当前已加载场景中的所有启用 `BoxCollider`。
- 忽略禁用的 GameObject、禁用的 BoxCollider、Camera、Light，以及 `VoxelWorldData` 对象和其子对象。
- 通过明确的场景对象标记区分 Static 和 Dynamic；未标记对象的默认归类规则在分层存储阶段确定。
- 使用 BoxCollider 的实际姿态和尺寸进行体素与几何体相交检测。
- 体素与 BoxCollider 相交即标记为 `Solid`。
- 扫描当前已加载场景中的所有启用 `MeshCollider`；仅有 `MeshRenderer` 但没有 `MeshCollider` 的对象暂不参与体素化。
- MeshCollider 使用网格与体素空间的实际交段进行体素化，闭合网格内部的体素也标记为 `Solid`。
- MeshCollider 的 `sharedMesh` 必须允许读取网格数据；不可读 Mesh 暂时跳过，后续再补充无需读回 Mesh 数据的方案。
- 静态对象的体素结果进入 `StaticVoxelLayer`。
- 初始化结果将静态数据保存为 `StaticVoxelAsset`；动态数据由各动态对象的 Editor 烘焙操作单独保存到 `DynamicVoxelAsset`。
- Terrain 体素化。
- 静态体素重建。

基本规则：体素与 BoxCollider 或 MeshCollider 相交则标记为 Solid。对象的 Static/Dynamic 标记只决定数据进入的层，不改变体素化的相交规则。静态体素通过 `VoxelWorldData` Inspector 的 `Bake Static Voxel` 烘焙；动态体素通过 `Bake Dynamic Voxel` 批量触发各启用动态对象的 Bake。

验收：白膜场景中符合采集规则的 BoxCollider 和 MeshCollider 都能被体素化，旋转、缩放、跨 Chunk 和负坐标结果正确；闭合 MeshCollider 的内部体素完整；Camera、Light、VoxelWorldData 及其子对象、禁用对象不会产生体素；普通对象写入静态构建数据并保存到 `StaticVoxelAsset`；动态对象由其 Editor Bake 操作写入 `DynamicVoxelAsset`。

### 第 4.5 阶段：静态/动态分层存储与运行时合并

当前状态：第 4.5 阶段已完成基础架构实现；静态数据使用共享 SpanArray 保存到 `StaticVoxelAsset`，运行时新增体素按网格配置分组并在组内按 Chunk 分区，场景动态对象保存局部体素与 Transform 引用，所有对外查询使用世界坐标。动态对象移动、旋转或缩放时由查询实时读取 Transform，不需要重建或重新注册；空间树优化属于后续阶段。

目标：将场景烘焙产生的静态数据保存为只读 Span，并在运行时由动态对象通过 Handle 建立可变动态层，提供统一空间查询。

内容：

- `StaticVoxelLayer`：使用 XZ 索引表和共享 SpanArray 保存不可变静态场景数据。
- `DynamicVoxelLayer`：按 `VoxelSize`、`ChunkSize`、`WorldOrigin` 和坐标轴规则匹配 `DynamicVoxelGridGroup`；每个组使用按 Chunk 分区的稀疏字典管理动态占用，每个局部坐标对应一个 `OccupancyBucket`，桶内允许多个 `DynamicVoxelEntry`。
- `VoxelWorldData` 引用一个可选的 `StaticVoxelAsset` 和零个或多个 `DynamicVoxelObject`，在 Editor 中维护对象引用和缓存，不创建或持有运行时 `VoxelWorld`。
- `DynamicVoxelObject` 的 Editor Inspector 保存或引用对象自己的 `DynamicVoxelAsset`，并显示 `Show Baked Voxels In SceneView` 开关以及同一排的 Bake/Clear 按钮；Bake 只更新对象 Asset，运行时对象持有自己的 `DynamicVoxelHandle`，通过绑定的 `VoxelWorld` 管理启停。
- `DynamicVoxelObject` 由 `VoxelWorld` 初始化流程调用 `Bind(World)`；绑定后在启用状态下通过对象级注册创建自己的 Handle。查询时使用当前 Transform，不需要 Transform 变化通知；`OnDisable` 和 `OnDestroy` 释放 Handle，`OnEnable` 仅在已绑定 World 时重新添加。
- 技能、道具和临时阻挡等运行时来源统一调用 `Add(settings, coordinates)` 或 `AddWorld(settings, worldPositions)`，通过返回的 `DynamicVoxelHandle.Release()` 移除本次添加的数据。
- 动态对象支持运行时添加、删除和破坏；对象启用时通过自身 Handle 注册烘焙的局部体素和当前 Transform，禁用或销毁时释放 Handle。查询时先用当前 Transform 计算 WorldBounds，再转换到对象局部空间判断占用；Transform 移动、旋转或缩放不需要通知动态层，也不触发体素重建或重新注册。不使用引用计数。
- 统一查询使用并集规则：`FinalSolid = StaticSolid OR DynamicSolid`。
- 不实现静态/动态覆盖、`ForceEmpty`、`StaticOverride` 或 `DynamicOverride`。
- 需要打开、移动或破坏的对象必须在烘焙时完整标记为 Dynamic；其实体部分不能依赖动态层清除静态实体。
- 静态层和动态层的内部存储可以不同；对外的 `IsSolid`、范围和碰撞查询统一接收世界坐标。动态层内部先将世界坐标转换到每个网格组，再判断对应占用桶是否存在。
- `VoxelWorld` 构造函数直接接收指定的 `VoxelWorldData`，由使用者决定使用哪个数据对象；初始化时将静态 Asset 交给 StaticLayer，创建 DynamicLayer，并注册 Data 中的动态对象。没有静态 Asset 或动态对象时仍然构造合法空 World。

验收：

- 静态体素加载后无法通过运行时动态接口修改。
- 烘焙得到的 `DynamicVoxelObject` 初始状态可以在运行时通过 Handle 添加、删除和恢复。
- 动态体素与静态体素重叠时最终结果为 Solid；删除动态占用后静态体素仍保持有效。
- 多个动态对象重叠时删除其中一个不会清除其他对象的占用。
- 门、机关和可破坏物体的实体部分完全由 Dynamic 数据表达，状态切换不修改 Static 数据。
- 根据同一个 `VoxelWorldData` 重新创建 `VoxelWorld` 后静态数据保持一致；动态对象重新绑定后恢复各自的初始占用状态。
- 两个 `DynamicVoxelObject` 可以使用不同的 `VoxelSize`，并分别通过 Handle 加入不同动态网格组；世界坐标查询能够同时命中任意精度组。
- 动态对象体素始终保存为对象局部坐标；对象移动、旋转或缩放后，查询时直接读取当前 Transform 并重新计算 WorldBounds，不触发体素重建或重新注册。

第 4.5 阶段完成标准：

- Asset 不再保存单层 Chunk 或动态初始数据。
- 静态数据可以独立加载、查询和序列化；`VoxelWorld` 的静态写入辅助只供 Editor 烘焙路径使用，Gameplay 运行时不开放静态修改。
- 动态对象和运行时新增体素都通过 `DynamicVoxelHandle.Release` 管理生命周期；对象注册使用局部体素与 Transform，运行时临时体素继续使用 `Add` / `AddWorld`。
- World 重建、对象禁用、对象销毁和 Undo/Redo 不会留下动态占用。
- DynamicLayer 对象级查询初版按动态对象数量线性遍历，以 WorldBounds 作为第一层粗筛；空间 Chunk、空间树和其他更高效索引不在本阶段实现。

### 第 5 阶段：可站立面和空间查询

当前状态：基础空间查询统一使用 `IVoxelShape`；第一版实现 `VoxelCapsule`、`VoxelBox` 和 `VoxelSphere`，并新增 `VoxelShape` MonoBehaviour 作为场景编辑和可视化入口。组件保存局部形状参数，Editor 负责校验和预览，Runtime 每次调用 `GetShape()` 时根据当前 Transform 和参数即时创建世界空间 Shape。高频 Runtime 查询使用受约束的结构体泛型路径，避免结构体转换为接口时产生装箱；接口查询保留为低频调用和扩展形状的兜底路径。`VoxelWorld` 支持任意已实现形状的阻挡、空闲、接地、查找地面和站立判断。复杂 Raycast、范围查询、视线检测和导航查询暂不在本阶段实现。

内容：

- `IsSolid`：按 `StaticSolid OR DynamicSolid` 返回最终实体结果。
- `IsEmpty`：基于最终合并结果判断。
- `IVoxelShape`：统一暴露世界包围范围、底部参考点，以及带查询偏移量的体素包围盒相交判断能力。
- `VoxelCapsule`：世界 Y 轴胶囊体。
- `VoxelBox`：世界轴对齐长方体。
- `VoxelSphere`：球体。
- `VoxelShape`：挂载到 GameObject 的形状编辑组件，通过形状类型和局部参数生成当前世界空间 Shape。
- `IsFree` / `IsBlocked`：接收 `IVoxelShape`，判断形状是否与任意 Solid 体素相交。
- `IsGrounded`：根据形状底部和指定检测距离判断是否接触地面。
- `FindGround`：将形状向下移动并查找最近的可站立支撑面。
- `IsStandable`：判断形状当前位置是否为空且下方存在支撑。
- `VoxelWorld`、`StaticVoxelLayer`、`DynamicVoxelLayer` 和几何检测工具提供 `where TShape : struct, IVoxelShape` 的泛型查询重载；泛型调用链必须保持结构体类型，不得在内部转换为 `IVoxelShape`、`object` 或接口集合。

形状查询规则：

- `IVoxelShape` 是纯 Runtime 接口，不继承或引用 `MonoBehaviour`；`VoxelShape` 组件负责根据 Inspector 和 Transform 生成具体形状，并在编辑阶段完成参数校验。
- 第一版胶囊体使用世界坐标系 Y 轴作为轴向，角色水平旋转不改变胶囊体方向；由 `center`、`radius` 和 `height` 描述，`height` 不得小于 `2 * radius`。
- 第一版长方体使用世界轴对齐 Bounds 表达；球体由 `center` 和 `radius` 表达。
- `VoxelShape` 当前将 Transform 的位置和缩放应用到形状；胶囊体和长方体仍保持世界 Y 轴/世界轴对齐方向，Transform 旋转不改变形状方向。
- `VoxelShapeEditor` 的胶囊体 SceneView 预览使用顶部和底部半球圆弧、圆柱侧边以及半球接缝圆绘制真实线框，不使用多个完整球体近似。
- `VoxelShapeEditor` 的 SceneView 编辑保留位置和高度手柄；胶囊半径通过 Inspector 数值编辑，避免额外球形半径手柄遮挡胶囊线框。
- 查询时根据 `IVoxelShape.WorldBounds` 枚举可能相交的体素，再调用具体形状实现判断其是否与体素世界包围盒相交；AABB 只作为内部候选范围和体素包围盒，不限制对外形状类型。
- 静态和动态体素统一按照 `StaticSolid OR DynamicSolid` 判断。
- 接地查询允许形状与支撑体素处于接触边界；实现使用微小接触容差区分接触和实际穿透。
- Runtime 形状构造不执行参数校验；形状参数的合法性由 Editor 数据编辑和可视化组件保证，运行时默认接收合法数据。
- `VoxelShape` 只序列化形状类型和局部参数；不序列化 `IVoxelShape` 实例或最终世界空间数据。每次调用 `GetShape()` 都直接读取当前 Transform 和参数并创建新的世界空间 Shape，不保存运行时形状缓存，也不需要缓存失效逻辑。
- 形状结构体直接赋值给 `IVoxelShape`、`object` 或接口集合会产生装箱；移动、碰撞等每帧高频逻辑必须保留具体结构体类型并调用泛型查询重载。接口版本用于编辑器、低频逻辑和无法在编译期确定具体形状类型的扩展场景。

可站立面基本规则：形状当前位置无阻挡、形状底部下方存在支撑、角色高度范围内没有其他阻挡。

验收：能正确判断胶囊体、长方体和球体与地面、墙体、平台和缺口的相交及接地状态；查询结果同时覆盖静态体素和动态体素。

### 第 6 阶段：玩家移动、碰撞和跳跃

内容：

- MoveComponent 接入 VoxelWorld。
- 连续世界坐标移动。
- 重力。
- 地面检测。
- 墙体阻挡。
- 台阶处理。
- 跳跃。

验收：玩家可以在白膜地图中正常行走、碰撞、跳跃和落地。

### 第 7 阶段：静态地图寻路

内容：

- 基于 Standable 体素建立寻路图。
- A*。
- 平面移动边。
- 台阶边。
- 高度差判断。

后续边类型：

```text
Walk
Step
Jump
Drop
Climb
```

验收：AI 可以绕过墙体和障碍物到达目标。

### 第 8 阶段：动态占用

内容：

- `DynamicVoxelObject` 场景对象占用注册。
- `DynamicVoxelLayer.Add(settings, coordinates)`、`DynamicVoxelLayer.AddWorld(settings, worldPositions)` 和 `DynamicVoxelHandle.Release()`。
- 移动障碍物。
- 临时阻挡区域。
- 局部寻路图更新。
- 静态层和动态层合并查询。

动态占用只能新增或移除 Dynamic 数据，不修改 StaticVoxelLayer。每次 Add 都拥有独立 Entry，Release 只移除当前 Handle 创建的 Entry；即使同一体素仍被其他动态对象占用，也不会被错误清除。

验收：动态对象移动后，碰撞和寻路结果能够正确更新。

### 第 9 阶段：通用空间检测

内容：

- 直线碰撞。
- 距离和范围查询。
- 视线检测。
- 范围查询。
- 高度和障碍物遮挡。

验收：调用方获得的空间查询和遮挡结果与白膜空间一致。

## 6. 集成边界

VoxelWorld 只提供体素坐标、存储和空间查询能力，调用方根据查询结果实现各自的移动、寻路或空间判定逻辑。

Runtime 不持有调用方的业务状态；Editor 只依赖 Runtime 提供的数据进行编辑和调试。

## 7. 第一阶段最小交付（已完成）

第 1 阶段已完成以下基础内容：

```text
VoxelWorldSettings
VoxelCoordinate
VoxelChunkCoordinate
VoxelLocalCoordinate
VoxelWorldBounds
VoxelState
VoxelData
VoxelChunk
VoxelWorld
内部构建 Chunk 管理
Chunk 内 Local 坐标读写
```

以下内容属于后续阶段，已在后续阶段逐步实现或规划：

- 动态对象的移动和 Transform 变化后的局部更新。
- 玩家移动。
- 跳跃。
- 寻路。
- 动态障碍物的移动和业务接入（基础动态层已完成）。
- 复杂空间碰撞。

## 8. 变更规则

出现以下情况时，必须先更新本文档：

- 修改体素尺寸或 Chunk 尺寸。
- 修改静态/动态数据层定义、对象分类规则或最终并集查询规则。
- 修改动态网格分组规则、对象独立 `VoxelWorldSettings` 或世界坐标查询语义。
- 修改 StaticSpanRegion、DynamicVoxelChunk 或 Asset 分层存储格式。
- 修改坐标系。
- 修改 Runtime/Editor 目录结构。
- 修改静态层、动态层或导航层定义。
- 修改 VoxelWorld 与 GameLogic 的依赖方向。
- 调整实现阶段顺序。
- 将体素用于新的业务模块。

代码实现必须与本文档保持一致；如果代码与文档冲突，以更新后的文档为准。

## 9. 代码风格约束

- 所有私有字段统一使用 `m_` 前缀加大驼峰命名。
- 示例：`m_Settings`、`m_Chunks`、`m_Asset`。
- 该规则同时适用于普通私有字段、`static` 私有字段和 `[SerializeField]` 私有字段。
- 属性使用大驼峰命名，不添加 `m_` 前缀。
- 局部变量和方法参数继续使用小驼峰命名。
