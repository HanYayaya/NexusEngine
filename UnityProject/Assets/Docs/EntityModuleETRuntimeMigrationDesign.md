# EntityModule ET Runtime 迁移设计

> 文档状态：已确认，正在按本文执行迁移。
>
> 本文档是本次 EntityModule 重建任务的唯一执行基线。实现过程中如与旧版
> `EntityModuleMinimalCoreDesign.md` 冲突，以本文档为准。

## 1. 任务目标

删除当前 `Assets/GameScripts/HotFix/GameLogic/EntityModule/` 下的运行时代码，
以以下 ET 源码为基线重新迁移 Entity 运行时：

```text
D:/Project/GameNetty/Unity/Assets/ET/Runtime/Core/Entity/
  Entity.cs
  EntityRef.cs
  EntityHelper.cs
  Scene.cs
  IScene.cs
  IAwakeSystem.cs
  IUpdateSystem.cs
  IDestroySystem.cs

D:/Project/GameNetty/Unity/Assets/ET/Runtime/Core/Fiber/
  EntitySystem.cs

D:/Project/GameNetty/Unity/Assets/ET/Runtime/Core/World/Module/ObjectPool/
  ObjectPool.cs
```

迁移目标是保留 ET 的 Entity 树、Child/Component、身份、引用、对象池、Update
队列和 Dispose 算法，只应用本文明确列出的适配。不兼容当前 EntityModule API，
也不为 ActorModule 或其他现有 Module 保留过渡代码。

## 2. 权威规则

实现遵循以下优先级：

1. 本文已经确认的适配规则。
2. 上述 GameNetty ET 运行时源码的实际实现。
3. NexusEngine 的程序集和命名空间要求。

除本文明确允许的差异外，不修改 ET 的实现与算法，不自行增加或删除行为。

禁止额外增加：

- 参数校验、状态保护和重复调用防御。
- `try/catch`、Result、错误转换、回滚和自动修复。
- 日志、统计、调试入口和测试专用生产 API。
- 未讨论的接口、状态、缓存、抽象或扩展点。
- 为兼容旧 EntityModule、ActorModule 或其他 Module 而增加的代码。
- 基于个人判断的数据结构替换、性能优化或代码重构。

ET 原实现已有的检查、状态和分支原样保留。

## 3. 明确不迁移的内容

以下内容不进入 NexusEngine EntityModule：

- Fiber、Fiber Root、Zone 和 Fiber 内的多运行域能力。
- MemoryPack、MongoDB 以及其他序列化框架。
- `childrenDB`、`componentsDB`、`BeginInit`、Deserialize、Serialize 等序列化状态与流程。
- ET 外部 `AwakeSystem`、`UpdateSystem`、`DestroySystem` 和 `EntitySystemSingleton`。
- Roslyn Analyzer、Source Generator 和 Editor 工具。
- `ChildOf`、`ComponentOf`、`EnableMethod`、`EntitySystem` 等静态分析或代码生成特性。
- `ComponentView` 以及 Entity 调试 GameObject。
- `EntityWeakRef<T>`。
- 与 Fiber/网络运行域分类绑定的 ET `SceneType`。

不得为上述能力增加替代实现或占位接口。

## 4. 目录与命名空间

运行时代码位于：

```text
Assets/GameScripts/HotFix/GameLogic/EntityModule/
```

统一命名空间：

```csharp
namespace GameLogic.EntityModule
```

删除旧类型：

```text
World
Component
```

对象池类型由 ET 的 `ObjectPool` 改名为：

```text
EntityPool
```

`EntityPool` 只允许 EntityModule 运行时代码访问，不作为 TEngine Module，也不向其他
业务模块公开。

私有字段按 NexusEngine 当前命名规范使用 `m_` 加大驼峰。该差异只允许改变标识符，
不得改变 ET 字段的数量、职责、数据结构或算法。

## 5. 根模型

EntityModule 不再持有 World，而是在初始化时创建唯一 RootScene：

```text
EntityModule
└─ RootScene
   ├─ Child Entity
   ├─ Component Entity
   └─ CurrentSceneComponent
      └─ CurrentScene
         ├─ Child Entity
         └─ Component Entity
```

`CurrentSceneComponent` 及 Unity Scene 加载流程不在本次迁移中实现。本文只保证新的
Entity 运行时能够表达该结构。

## 6. Parent、Scene 与 Root

所有 Scene、普通 Entity 和作为 Component 挂载的对象都使用同一个 `Entity` 基类。

三个引用的含义固定如下：

- `Parent`：当前 Entity 直接挂载的父节点，可以是 Scene、普通 Entity 或作为
  Component 挂载的 Entity。
- `Scene`：沿 Parent 关系向上最近的 Scene 节点。
- `Root`：EntityModule 创建的唯一 RootScene。

RootScene 的固定关系：

```text
Parent = null
Scene  = RootScene
Root   = RootScene
```

嵌套 Scene 的固定关系：

```text
Parent = 直接父节点
Scene  = 自身
Root   = RootScene
```

普通 Entity 的固定关系：

```text
Parent = 直接父节点
Scene  = Parent.Scene
Root   = Parent.Root
```

Parent 改变时，按照 ET 的 Parent 设置算法维护旧父级和新父级的索引，并递归更新整棵
子树的 Scene 与 Root。Scene 节点始终以自身作为最近 Scene，但 Root 继续继承
RootScene。

## 7. Child 与 Component 模型

不保留独立 `Component` 基类。Component 本质上是通过 Component 入口挂载的 Entity。

ET 的两种挂载关系原样保留：

- Child 使用 `Parent` 设置入口。
- Component 使用仅供 `AddComponent` 调用的 ComponentParent 设置入口。
- Child 存入 `SortedDictionary<long, Entity>`，Key 为 Child Id。
- Component 存入 `SortedDictionary<long, Entity>`，Key 为组件具体类型的长哈希。
- 同一个 Parent 可以存在多个相同类型 Child，但不能存在两个相同具体类型 Component。
- Child 创建时获得独立 Id。
- Component 默认使用 Parent 的 Id。
- Component 仍然可以持有自己的 Child 与 Component。
- `IsComponent` 只描述当前挂载方式，不引入独立 Component 类型。

保留 ET 的以下能力面及其重载结构：

```text
AddChild
AddChildWithId
GetChild
RemoveChild

AddComponent
AddComponentWithId
GetComponent
RemoveComponent
```

Remove 使用 ET 语义：从父级索引移除后立即 Dispose，不产生脱离 Entity 树但继续存活
的对象。

## 8. Id 与 InstanceId

保留 ET 的双身份模型：

- `Id`：Entity 的逻辑身份。
- `InstanceId`：当前 C# 实例本次生命周期的身份。
- `InstanceId == 0` 表示 Entity 已经 Dispose。
- 对象从池中再次取出并重新挂载时获得新的 InstanceId。
- Child 创建时获得新的 Id。
- Component 默认继承 Parent Id。

不迁移 ET 的时间、进程编码 IdGenerater。按已确认规则实现两个相互独立的简单自增器：

```text
GenerateId
GenerateInstanceId
```

0 保留为无效值。自增器只负责生成 Id，不引入时间、进程、网络或持久化语义。

## 9. EntityRef

迁移 ET `EntityRef<T>` 的实现与算法：

- 创建引用时同时保存 Entity 引用和当前 InstanceId。
- 读取时比较 Entity 当前 InstanceId 与保存值。
- InstanceId 不一致时清空内部 Entity 引用并返回 null。
- 保留 Entity 到 EntityRef、EntityRef 到 Entity 的隐式转换。
- 不增加异常、日志或其他有效性 API。

本次不迁移 `EntityWeakRef<T>`。

## 10. EntityPool

ET `ObjectPool` 改名为 `EntityPool`，其余池实现和算法原样迁移：

- 每个具体 Type 对应一个 Pool。
- 使用一个 FastItem 快速槽。
- 使用 `ConcurrentQueue<object>` 保存其余对象。
- 使用 Interlocked 维护并发计数和快速槽交换。
- 每个 Type 的默认最大缓存容量保持 1000。
- `Fetch<T>()`、`Fetch(Type, bool)`、`Recycle(object)` 行为保持 ET 实现。
- `IPool.IsFromPool` 用于记录对象来源并防止同一池化对象重复入池。
- 非池化 Entity Dispose 后不进入 EntityPool。
- Entity 内部 Children/Components 容器使用同一个 EntityPool。

EntityPool 只服务 EntityModule，不复用 `TEngine.MemoryPool`，也不注册到
`TEngine.ObjectPoolModule`。

由于不迁移 ET World/Singleton 基础设施，EntityPool 只允许对实例持有方式做最小适配；
Pool、Fetch、Recycle、容量和并发算法不得改变。

## 11. 生命周期接口

不迁移 ET 的外部生命周期 System。生命周期由 Entity 类型自身实现接口：

```csharp
public interface IAwake
{
    void Awake();
}

public interface IAwake<A>
{
    void Awake(A a);
}

public interface IUpdate
{
    void Update(float elapseSeconds, float realElapseSeconds);
}

public interface IDestroy
{
    void OnDestroy();
}
```

Awake 泛型参数数量及 AddChild/AddComponent 重载数量以 ET 当前 Entity 实现为准。
创建顺序保持 ET：创建或取池对象、设置 Id、挂入 Parent、完成注册，然后直接调用对应
Awake 接口。

生命周期调用不增加 `try/catch`。接口内部异常直接向上传递，不增加回滚或清理分支。

## 12. Update 调度

不迁移 Fiber，但保留 ET EntitySystem 的 Update 队列算法。Update 队列下放到
RootScene，由 RootScene 提供注册和执行入口：

```text
Queue<EntityRef<Entity>>
```

EntityModule 只负责驱动 RootScene：

```text
EntityModule.Update()
  -> RootScene.Update(elapseSeconds, realElapseSeconds)
```

Entity 首次进入 RootScene 树并实现 IUpdate 时，通过 `Root.RegisterSystem` 注册到
RootScene 的队列。RootScene 是稳定的运行域边界，CurrentScene 切换不需要迁移 Update
队列。

每帧规则保持 ET：

```text
读取帧开始时 queue.Count
  -> 只处理该数量的条目
  -> Dequeue EntityRef
  -> 引用失效则跳过
  -> Entity 已 Dispose 则跳过
  -> 不实现 IUpdate 则跳过
  -> 有效 Entity 重新 Enqueue
  -> 调用 Update(elapseSeconds, realElapseSeconds)
```

因此：

- 本帧新注册的 Entity 从下一帧开始 Update。
- Dispose 后的旧 EntityRef 自动失效并在后续轮询中被丢弃。
- 不增加独立注销扫描或额外 Update 集合。
- 不实现 Fiber、多队列、LateUpdate 或 FixedUpdate。
- EntityModule 继续通过 TEngine `IUpdateModule` 接收两个时间参数。

生命周期改为实例接口后，ET 外部 System 的异常捕获不迁移；EntityModule 不增加新的
异常处理。

## 13. Dispose 顺序

Dispose 使用 ET 顺序和幂等语义：

```text
若 IsDisposed 则返回
  -> 取消运行时注册
  -> InstanceId = 0
  -> 递归 Dispose Children
  -> 清空并回收 Children 容器
  -> 递归 Dispose Components
  -> 清空并回收 Components 容器
  -> 若实现 IDestroy，调用 OnDestroy()
  -> 清空 Scene 与 Root
  -> 若 Parent 仍存活，从 Parent 对应索引移除
  -> 清空 Parent
  -> 重置 Entity 状态
  -> 若来自池，则回收到 EntityPool
```

关键行为：

- InstanceId 在递归销毁前归零，外部 EntityRef 立即失效。
- Children 先于 Components 销毁。
- 自身 IDestroy 在 Children 和 Components 全部 Dispose 后调用。
- 重复 Dispose 直接返回，不抛异常。
- 不使用旧 EntityModule 的“自身回调先于下级”顺序。
- 不增加异常聚合、继续清理、回滚或 Faulted 状态。

## 14. Scene

Scene 继续继承 Entity。RootScene 与嵌套 Scene 使用同一个 Scene 类型。

本次只保留 Entity 作用域所需的 Scene 状态：

- Name。
- Scene 指向自身。
- RootScene 的 Root 指向自身。
- 嵌套 Scene 的 Root 继承 Parent.Root。
- `Scene.CreateScene(string name)` 统一生成 Scene 的 Id 与 InstanceId。
- `Scene.CreateScene(Entity parent, string name)` 创建并挂载嵌套 Scene。

不迁移 Fiber 属性。ET `SceneType` 属于 Fiber/网络运行域分类，本次不迁移；RootScene
与 CurrentScene 的角色由它们在 Entity 树中的位置及上层业务组件决定。

## 15. EntityModule

EntityModule 继续继承 `TEngine.Module` 并实现 `TEngine.IUpdateModule`。

职责仅包括：

- 初始化 EntityPool 和简单 Id 生成器。
- 创建并持有唯一 RootScene。
- 提供 RootScene 查询。
- 驱动 RootScene 执行 ET 风格 Update 队列。
- Shutdown 时 Dispose RootScene。

EntityModule 不负责：

- CurrentScene 切换。
- Unity Scene 或 YooAsset 加载卸载。
- 业务 Entity 创建。
- Actor、Input、Camera、Hotbar 或 GAS 迁移。
- 兼容旧 `CreateWorld()` API。

`IEntityModule` 只暴露本阶段实际需要的 RootScene 能力，不保留 World API。

## 16. 文件替换范围

删除旧运行时代码及对应无效 meta：

```text
Component.cs
World.cs
```

完整重写：

```text
Entity.cs
EntityModule.cs
IEntityModule.cs
Lifecycle.cs
Scene.cs
```

新增运行时代码：

```text
EntityPool.cs
EntityRef.cs
EntityIdGenerator.cs
```

如实现 ET 原能力需要拆分纯运行时文件，可以按 ET 的职责边界拆分，但不得增加新抽象。

## 17. 测试范围

旧 EntityModule 测试不作为兼容目标，直接按新模型重写。定向测试至少覆盖：

- EntityModule 创建唯一 RootScene。
- RootScene 的 Parent、Scene、Root 关系。
- 普通 Child、Component 和嵌套 Scene 的 Parent、Scene、Root 传播。
- Parent 改变后旧索引、新索引以及子树 Scene/Root 更新。
- Child 独立 Id 和 Component 共用 Parent Id。
- 相同类型 Component 唯一性。
- RemoveChild、RemoveComponent 立即 Dispose。
- ET Update 队列的本帧数量快照。
- Dispose 后 EntityRef 失效。
- 池化实例复用后获得新 InstanceId，旧 EntityRef 仍为空。
- ET Dispose 顺序：Children、Components、自身 IDestroy。
- 重复 Dispose 幂等。
- Shutdown Dispose RootScene。

测试不得促使生产代码增加 ET 原实现不存在的防御或测试入口。

## 18. 验收标准

满足以下条件才认为本次迁移完成：

1. 当前 EntityModule 旧实现已经删除，不保留兼容层。
2. Entity 树运行时行为与指定 ET 源码一致。
3. 所有差异都能在本文档中找到明确依据。
4. EntityPool 保持 ET ObjectPool 算法，只完成类型改名和实例持有适配。
5. Parent、Scene、Root 模型符合本文定义。
6. 生命周期由 Entity 自身接口执行，Update 使用两个时间参数。
7. EntityRef 能阻止销毁或池复用后的旧引用访问新生命周期对象。
8. Dispose 使用 ET 顺序。
9. 不包含 Fiber、序列化、Analyzer、Generator 或其他未授权逻辑。
10. EntityModule 定向测试通过。

其他 Module 或旧 Actor 代码因 API 变化产生的编译问题不属于本次迁移的阻塞条件，后续
迁移任务单独处理。

## 19. 实施顺序

文档确认后严格按以下顺序执行：

1. 删除旧 Component、World 和旧 EntityModule 实现。
2. 迁移 EntityPool、IPool、Id/InstanceId 生成和 EntityRef。
3. 迁移并适配 Entity、Scene 和生命周期接口。
4. 迁移 ET Update 队列到 RootScene，由 EntityModule 驱动。
5. 重写 EntityModule 定向测试。
6. 运行能够独立执行的编译和测试。
7. 将实际实现结果和验证结果回填本文档。

本文档已于 2026-08-14 获得确认，可以执行第 1 步。

## 20. 实现记录

实现日期：2026-08-14。

已完成：

- 删除旧 `World` 和独立 `Component` 实现，不保留旧 API 兼容层。
- 按 ET 模型重建 Entity、Scene、Child/Component 索引、Parent 重挂载和 Scene/Root 传播。
- 迁移 ET Dispose 顺序、InstanceId 失效和幂等 Dispose 语义。
- 迁移 ET `EntityRef<T>`，并使用两个独立的简单自增器生成 Id 与 InstanceId。
- 迁移 ET ObjectPool 算法并重命名为 EntityPool，仅供 EntityModule 使用。
- 以 Entity 自身 `IAwake/IUpdate/IDestroy` 接口替换外部生命周期 System。
- 将 ET Update 队列接入 EntityModule 的双时间参数 `IUpdateModule.Update` 入口。
- `Scene` 提供静态创建入口，封装 RootScene 与嵌套 Scene 的身份生成和挂载流程；
  EntityModule 与业务调用方不再直接调用 Scene 参数构造函数或 EntityIdGenerator。
- 将 ET 风格 Update 队列从 EntityModule 下放到 RootScene；Entity 统一通过 Root 注册，
  EntityModule 只负责驱动 RootScene。
- 重写 EntityModule 定向测试，共 10 个用例。

验证结果：

- `GameLogic.csproj` 编译通过，0 error；保留项目既有 `UIBase.cs` nullable warning。
- `GameLogic.Combat.EditModeTests.csproj` 编译通过，0 error。
- EntityModule 定向测试使用 Unity 2022.3.62f2 自带 Mono 执行，10/10 通过。
- Unity 原生 Test Runner 尚未在当前已打开 Editor 中执行，保留为后续 Editor 刷新后的验证项。
