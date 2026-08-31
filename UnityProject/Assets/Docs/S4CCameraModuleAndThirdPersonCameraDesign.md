# S4-C CameraModule 与第三人称镜头实现记录

实现日期：2026-08-04。

## 1. 目标

在已经打通的 Actor、View、Movement 和 Input 链路上增加第一种玩家镜头模式：
使用 Cinemachine 2.10.7 实现类似《魔兽世界》的第三人称跟随、旋转和缩放。

## 2. 已确认行为

- 左键拖动只旋转镜头，不修改 Actor 朝向。
- 右键按下本身不修改 Actor；产生鼠标位移后，Actor 才同步镜头水平朝向。
- 左右键同时按住不产生向前移动；右键仍决定是否同步 Actor 朝向。
- WASD 保持相机相对移动，A/D 不改为转向。
- 松开鼠标后镜头保持当前角度，不自动回正。
- 拖动期间隐藏并锁定鼠标，最后一个镜头按键松开后恢复鼠标位置和显示。
- 第一版不实现镜头碰撞、移动自动朝向、第一人称切换或多模式抽象。

## 3. 职责边界

`CameraModule` 位于独立 Module 目录，负责创建、配置和销毁
`CinemachineFreeLook`，不直接依赖 Actor。

`ThirdPersonCameraComponent` 位于 Combat 逻辑目录并动态挂载到玩家 Actor：

- 创建 ActorRoot 下的 `CameraTarget`。
- 绑定和解除 CameraModule 的第三人称目标。
- 解释左右键拖动语义。
- 管理鼠标锁定、坐标恢复和显示。
- 在右键拖动产生位移后设置 Owner Rotation。

Main Camera 和 `CinemachineBrain` 是场景对象，不由 CameraModule 创建或销毁。
`CameraMovementBasisProvider` 继续持有 Main Camera Transform。

## 4. Cinemachine 配置

- 使用 `CinemachineFreeLook`。
- Follow 与 LookAt 都指向 `CameraTarget`。
- Binding Mode 使用 `WorldSpace`，Actor 转向不会带动镜头二次旋转。
- 水平与垂直 Recentering 均关闭。
- 不使用 `CinemachineInputProvider`；FreeLook 轴由 InputModule 链路显式驱动。
- 不添加 `CinemachineCollider`。
- CameraModule 优先级为 10，确保 Actor 在模块关闭时先销毁相机组件。

## 5. 默认参数

| 参数 | 默认值 |
|---|---:|
| CameraTargetOffset | `(0, 1.5, 0)` |
| 水平灵敏度 | `0.2` |
| 垂直灵敏度 | `0.002` |
| 初始距离 | `6` |
| 最小距离 | `2` |
| 最大距离 | `12` |
| 每格滚轮缩放 | `1` |
| 初始垂直轴 | `0.5` |
| Follow Damping | `0.15` |

首版通过 `ThirdPersonCameraDefinition.Default` 提供，不接入 Luban 或玩家设置存档。

## 6. 输入扩展

Gameplay Action Map 新增：

- `Look`：`<Mouse>/delta`
- `CameraZoom`：`<Mouse>/scroll/y`
- `CameraView`：`<Mouse>/leftButton`
- `CameraActor`：`<Mouse>/rightButton`

`GameplayInputSnapshot` 增加 LookDelta、ScrollDelta、CameraViewHeld 和
CameraActorHeld。InputModule 仍是唯一输入采集者；暂停、失焦、Sink 解绑、
鼠标设备移除和 Shutdown 会向当前 Sink 发送解除拖动所需的清理状态。

## 7. 运行时组装

GameApp 当前最小体验链路按以下顺序组合：

```text
CreateActor
  -> MovementComponent
  -> ActorViewComponent
  -> ThirdPersonCameraComponent
  -> PlayerInputComponent
```

场景必须存在带 MainCamera Tag 的 Camera，并挂载 `CinemachineBrain`。

## 8. 验收范围

- CameraTarget 属于 ActorRoot，且不依赖 ActorView 是否存在。
- 左键与右键拖动语义正确。
- 右键无位移不旋转 Actor。
- 滚轮缩放限制在 2 至 12。
- 解除拖动与异常输入清理能够恢复鼠标。
- 原 WASD 移动、Jump 和 Hotbar 输入行为保持不变。
- GameLogic、Combat EditModeTests 和 Combat PlayModeTests 工程继续编译通过。

## 9. 验证结果

- 三个工程普通编译均通过；两个测试工程为 0 warning，0 error。
- `GameLogic.csproj` 存在 4 项与本功能无关的既有 UI 模块告警：1 项
  `UIBase.cs` CS8632，以及 3 项 `UIComponentEditor.cs` CS0169。
- 仅排除这些已定位告警后，`GameLogic.csproj`、EditModeTests 和 PlayModeTests
  均通过 `TreatWarningsAsErrors` 严格编译：0 warning，0 error。
- `GameplayInputActions.inputactions` 通过 JSON 解析校验。
- Unity Editor 已完成 Cinemachine 2.10.7 导入和脚本编译，Editor 日志未发现编译错误。

当前环境未通过 Unity Test Runner 执行 EditMode/PlayMode 测试；原生测试运行仍需在现有
Unity Editor 中完成。
