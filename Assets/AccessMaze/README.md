# 权限迷城：2.5D 等距原型

项目当前仅保留 `Assets/IsometricPrototype/Scenes/Isometric25DPrototype.unity`。直接打开该场景，点击 Unity 编辑器的 Play 按钮运行。构建列表只启用此场景，构建索引为 `0`。

## 操作

- `WASD` 或方向键：移动。
- 按住 `Shift`：潜行。
- 靠近门或中继设备后按 `E`：与设备交互。

## 场景与资源工具

- `Tools → Setup Isometric 2.5D Scene`：重新生成 2.5D 场景，会覆盖已有场景内容，执行前请提交需要保留的手工修改。
- `Tools → Import Isometric V3 Art Catalog`：导入等距原型的素材目录。
- `Tools → Refresh Camera Vision In Scene`：局部刷新原型场景 `Isometric25DPrototype.unity` 的监控范围与透镜光束。
- `Tools → Refresh Login Scene Camera`：仅当 `LoginScene.unity` 为活动场景且非运行状态时可用；局部同步登录机房监控的西南向机身/立管、`BeamOrigin`、`VisionBeam` 与扫视基准并保存，不重建登录场景、不修改 Build Settings。

2.5D 场景、脚本、图块和素材配置位于 `Assets/IsometricPrototype`；渲染配置位于 `Assets/Settings`。角色素材和动画仍复用 `Assets/AccessMaze/Art/Characters/Player` 与 `Assets/AccessMaze/Generated/Player`，因此这些资源和对应的通用生成方法继续保留。

## 监控透镜光束约定

项目后续所有新增或刷新的监控默认采用“视觉统一从蓝色透镜发射、物理检测保持地面 pivot”的设计，严格遵守以下开发约定：

1. **视觉统一从蓝色透镜发射**：
   - `VisionConeSettings.EnableBeam` 与 `SecurityCamera.EnableBeam` 默认均为 `true`；
   - 启用光束且具备有效 `BeamOrigin` 与 `VisionBeamView` 时，由 `VisionBeamView` 作为唯一填充主体（隐藏立管脚底的地面填充尖角），`LineRenderer` 轮廓线改为“蓝色透镜 → 地面外沿与遮挡边 → 蓝色透镜”，彻底消除脚底视差尖角与交叉边线，同时清晰标出地面可见边界与障碍物遮挡阶梯；
   - 若某监控显式关闭 `EnableBeam` 或缺失 `BeamOrigin` / `VisionBeamView`，安全隐藏光束并回退显示原有地面扇形与脚底轮廓，不影响地面遮挡检测。
2. **统一生产创建入口与蓝点自动校准**：
   - 2.5D 等距监控（`ProjectedVisionCone` 路径）统一通过 `IsometricCameraVisionBuilder.Attach` 接入（含 `IsometricSceneSetup`、`LoginSceneSetup` 及各场景刷新菜单）；
   - 通用规则监控（`AccessMaze.Runtime.SecurityCamera` 路径）统一通过 `AccessMaze.Editor.SecurityCameraBuilder`（`Create` / `Configure` / `AttachBeam`）创建或补齐光束；
   - 透镜默认局部坐标统一由 `CameraLensAnchorUtility` 按素材像素实测提供（支持 2.5D 东南向 SE、西南向 SW、`flipX` 镜像与隔离关 2D 监控精灵）；新建自动对齐蓝点，重复刷新时仅自动纠正仍停留在内置旧默认/反方向默认坐标的锚点，人工手动微调过的 `BeamOrigin` 位置始终保留。
3. **透镜与地面原点分离**：`VisionCone` / `SecurityCamera` 保留地面 pivot（`visionOrigin` / `VisionOrigin` + `OriginOffset`）作为物理射线与发现玩家判定起点；`VisionBeam` 与轮廓线发射端点来自独立的 `BeamOrigin` 蓝色透镜锚点。不要为了对齐透镜外观而移动地面 `visionOrigin` 或修改 `OriginOffset`。
4. **复用采样与渲染资源**：光束仅负责显示，直接复用 `ProjectedVisionCone` 或 `SecurityCamera` 已求出的地面遮挡采样，不新增物理查询或重复玩家检测。连续遮挡表面保持连面，真实深度断层仅裁掉遮挡后的远端部分，保留近镜头的连续光束。光束与轮廓复用共享材质，通过独立 `MaterialPropertyBlock` 控制颜色与透明度（光束排序 `-6`、轮廓 `-4`，均位于机身与障碍物 `0` 之后，不会糊住蓝色透镜），运行与编辑预览复用动态网格，授权暂停、停用或销毁时同步隐藏并释放临时资源。
5. **配置资产与场景参数**：在 `Assets/IsometricPrototype/CameraVisionSettings.asset` 调整 `EnableBeam`、`BeamOpacity`（代码默认 `0.08`，当前场景配置 `0.24`）、`ViewDistance`、`ViewAngle` 与警戒颜色。玩家、门禁、阴影与断网后的本地监控规则保持不变；光束不扩展到主渲染 Camera 或无监控关卡。

历史原型光束测试结果、运行截图和测量范围见[监控光束验收记录](../../Docs/CameraBeam/验收记录.md)。

## 旧原型退役与测试

授权灰盒、隔离作业、示例及临时测试场景已移除，旧场景生成菜单和依赖旧场景的专用测试同时退役。保留的 `AccessMaze` 运行时模块、资源配置方法和 EditMode 测试继续用于共用资源与规则逻辑验证。

在 Unity Test Runner 中运行保留的 EditMode 测试；场景验收直接运行上述 2.5D 场景，检查角色、镜头、门和中继设备。
