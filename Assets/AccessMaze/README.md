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

监控 C1 使用“镜头光束＋地面范围”：`VisionCone` 保留地面 pivot 为射线与检测起点，`VisionBeam` 从 `BeamOrigin` 透镜锚点展开至同批遮挡采样的落点，形成具有高度感的 2.5D 照射。光束不增加物理射线；连续遮挡表面保持连面，真实深度断层只裁掉遮挡后的远端部分，保留近镜头的连续光束。机柜、墙体和监控本体按排序遮住光束。玩家、门禁和阴影仍共用原来的地面可见性规则，断网后继续显示本地监控。

在 `Assets/IsometricPrototype/CameraVisionSettings.asset` 调整 `EnableBeam`、`BeamOpacity`（默认 0.08）、`ViewDistance`、`ViewAngle` 与警戒颜色。光束默认关闭，仅当前监控配置启用；缺少透镜锚点时隐藏光束，地面检测继续工作。光束与地面复用共享材质，通过独立 `MaterialPropertyBlock` 控制颜色和透明度，光束排序为 -6，地面填充为 -5、轮廓为 -4。运行与编辑预览复用动态网格，停用或销毁时释放临时资源。

使用 `Tools → Refresh Camera Vision In Scene` 接入已有场景，无需重新生成场景。工具幂等创建并绑定 `BeamOrigin` 与 `VisionBeam`，保留已存在锚点的位置；可直接移动 `Camera_C1_ReadOnly/BeamOrigin` 对齐透镜，不要为此移动地面 `visionOrigin` 或修改 `OriginOffset`。刷新会保存当前原型场景，请先保存其他场景的修改。

测试结果、运行截图和测量范围见[监控光束验收记录](../../Docs/CameraBeam/验收记录.md)。

## 旧原型退役与测试

授权灰盒、隔离作业、示例及临时测试场景已移除，旧场景生成菜单和依赖旧场景的专用测试同时退役。保留的 `AccessMaze` 运行时模块、资源配置方法和 EditMode 测试继续用于共用资源与规则逻辑验证。

在 Unity Test Runner 中运行保留的 EditMode 测试；场景验收直接运行上述 2.5D 场景，检查角色、镜头、门和中继设备。
