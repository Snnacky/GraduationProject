# 权限迷城：2.5D 等距原型

项目当前仅保留 `Assets/IsometricPrototype/Scenes/Isometric25DPrototype.unity`。直接打开该场景，点击 Unity 编辑器的 Play 按钮运行。构建列表只启用此场景，构建索引为 `0`。

## 操作

- `WASD` 或方向键：移动。
- 按住 `Shift`：潜行。
- 靠近门或中继设备后按 `E`：与设备交互。

## 场景与资源工具

- `Tools → Setup Isometric 2.5D Scene`：重新生成 2.5D 场景，会覆盖已有场景内容，执行前请提交需要保留的手工修改。
- `Tools → Import Isometric V3 Art Catalog`：导入等距原型的素材目录。

2.5D 场景、脚本、图块和素材配置位于 `Assets/IsometricPrototype`；渲染配置位于 `Assets/Settings`。角色素材和动画仍复用 `Assets/AccessMaze/Art/Characters/Player` 与 `Assets/AccessMaze/Generated/Player`，因此这些资源和对应的通用生成方法继续保留。

监控 C1 的 `VisionCone` 从镜头位置投射半透明锥形光束，远端椭圆截面与透明度渐变表现纵深，墙体截断范围，断网后继续显示本地监控。可在 `Assets/IsometricPrototype/CameraVisionSettings.asset` 调整 `EmissionOffset`（镜头起点）、`ViewDistance`、`ViewAngle`、`EndDepthRatio`（截面纵深）及颜色；重新生成场景会自动接入该组件并复用配置。

## 旧原型退役与测试

授权灰盒、隔离作业、示例及临时测试场景已移除，旧场景生成菜单和依赖旧场景的专用测试同时退役。保留的 `AccessMaze` 运行时模块、资源配置方法和 EditMode 测试继续用于共用资源与规则逻辑验证。

在 Unity Test Runner 中运行保留的 EditMode 测试；场景验收直接运行上述 2.5D 场景，检查角色、镜头、门和中继设备。
