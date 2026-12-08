# 《权限迷城》2:1 等距 2.5D 贴图库 V3 设计规范与切图指南（`iso_v3`）

- **视角基准**：经典斜 45° 正交 2:1 等距视角（Unity `Grid`：`Cell Layout = Isometric Z as Y`、`Cell Size = (1, 0.5, 1)`、`PPU = 256`、`Transparency Sort Mode = Custom Axis (0, 1, 0)`），100% 兼容 `Assets/IsometricPrototype/` 原型管线。
- **美术风格**：冷灰蓝数据中心高清硬朗工业科幻风（程序化矢量 2:1 等距环境与硬表面机关设备 + 既有 8 方向像素主角），与 [UI_SPEC_V2.md](file:///E:/UnityGame/GraduationProject/AI/设计素材库/ui_v2/UI_SPEC_V2.md) 共享完整语义色板。
- **一键重生成脚本**：[generate_iso_v3.ps1](file:///E:/UnityGame/GraduationProject/AI/设计素材库/iso_v3/scripts/generate_iso_v3.ps1)（调用同目录下 `IsoMath.cs`、`IsoEnvGenerator.cs`、`IsoDeviceGenerator.cs`、`IsoPreviewGenerator.cs`，零外部依赖，Windows PowerShell 5.1 原生运行）。

---

## 一、核心投影与受光基准

### 1.1 2:1 等距投影公式
在宽 `256px`、高 `H`（`128 / 256 / 320`）的单格画布内，令局部等距坐标为 `(a, b, z)`：
- `a ∈ [0, 1]`：沿 Unity Grid `+X`（SW → NE）
- `b ∈ [0, 1]`：沿 Unity Grid `+Y`（SE → NW）
- `z ≥ 0`：垂直挤出高度（px），全高墙 `z = 128px`，矮墙 `z = 72px`，高体量机柜 `z = 146–172px`

左上原点画布像素坐标：
```text
px = 128 + (a - b) * 128
py = H   - (a + b) * 64 - z
```
底部 2:1 菱形四顶点严格落在南 `(128, H)`、东 `(256, H-64)`、西 `(0, H-64)`、北 `(128, H-128)`。

### 1.2 固定左上主光源与双轴朝向
**严禁通过水平镜像（`Scale.x = -1` / `flipX`）复用朝向**，全部结构与机关均原生提供 **NE-SW 与 NW-SE（或 SE 与 SW）双朝向**：
- **顶面（Top Cap）**：深冷石板 `#1E242E`，靠镜头双棱（SW/SE 上缘）带冷灰高光 `#526278`，远侧双棱压暗 `#12161E`。
- **西南面（SW Face，左侧面）**：主受光面（`1.15×` 亮），`#384252`（墙）/ `#4E5A6D`（金属机壳）。
- **东南面（SE Face，右侧面）**：背光面（`0.72×` 暗），`#222934`（墙）/ `#2F3745`（金属机壳）。

### 1.3 语义色彩规范（对齐策划案 10.2 & `ui_v2`）
| 语义 | Hex | 应用范围 |
|---|---|---|
| 主抗静电地板 | `#3D4552` | 标准房间通道与基础平铺砖 |
| 安全凹室微光 | `#304856` / `#3DD3E0` | 遮挡盲区与安全操作区地砖 |
| 霓虹青（在线/可授权/激活） | `#26E6F2`（芯 `#B8FAFF`） | 连通光纤、矮墙腰线、门禁待机、终端与激活出口 |
| 电光蓝（已授权/暂停） | `#2B8CFF`（芯 `#A5D6FF`） | 开启态门禁过梁灯带、已暂停摄像头指示灯、已接入终端 |
| 工业琥珀（释放/只读/断口/警戒） | `#F5B82E` | 只读摄像头锁徽章、中继拉杆与断口隔离端盖、黄黑警戒条、维护扳手 |
| 暗钢灰（离线/断网） | `#2E3844` / `#5A6673` | 断网光纤槽、离线设备屏幕与熄灭指示灯 |
| 警示红（警戒/封锁/脉冲） | `#FF4D4F`（芯 `#FFE2E2`） | 警报脉冲、红灯封锁门禁、安防控制器顶灯、警戒摄像头 |

---

## 二、全量贴图集（`textures/`）与 Unity 导入参数

> **统一导入设置**：`TextureType = Sprite`、`Pixels Per Unit = 256`、`FilterMode = Bilinear`、`TextureCompression = Uncompressed`、`Mipmap = false`、`WrapMode = Clamp`。  
> 全部 188 张单砖散图同步输出在 `tiles_individual/`（按 `01_floors` ~ `08_props` 分类），可直接作为 `Single` Sprite 拖入 `IsometricPrototype` Tilemap 试用。

### 2.1 三类标准尺寸的 Unity Pivot 与 Custom Physics Shape

| 规格类别 | 单格尺寸 | `Pivot`（归一化） | `Sprite Sort Point` | Custom Physics Shape（相对贴图中心像素坐标） |
|---|---:|---|---|---|
| 平面地砖 / 线槽 / 地漆 / 脉冲 | `256 × 128` | `(0.5, 0.5)` | `Center` | Tile `Collider Type = None` |
| 立体墙 / 门禁 / 机关设备 | `256 × 256` | `(0.5, 0.25)` | `Pivot` | `(-128,-64), (0,0), (128,-64), (0,-128)` |
| 高体量机柜与配电道具 | `256 × 320` | `(0.5, 0.20)` | `Pivot` | `(-128,-96), (0,-32), (128,-96), (0,-160)` |
| 接触阴影（`iso_shadows.png`） | `128 × 64` | `(0.5, 0.5)` | `Pivot` | 无碰撞，`Order in Layer = -1` |

### 2.2 21 张图集文件总表

| 文件名 | 尺寸 | 固定网格（列×行 · 单格） | 切片排列（从左到右、从上到下） |
|---|---:|---|---|
| `iso_floors.png` | `1024 × 256` | `4×2` (`256×128`) | `0:Main_A`, `1:Main_B`, `2:SafeAlcove`, `3:MonitorZone`, `4:VentGrate`, `5:AccessHatch`, `6:Caution_NESW`, `7:Caution_NWSE` |
| `iso_walls_full.png` | `1024 × 768` | `4×3` (`256×256`) | `0:Pillar`, `1:Straight_NESW`, `2:Straight_NWSE`, `3:Corner_N`, `4:Corner_S`, `5:Corner_W`, `6:Corner_E`, `7:T_NE`, `8:T_NW`, `9:T_SE`, `10:T_SW`, `11:Cross`（`extrude=128px`） |
| `iso_walls_low.png` | `1024 × 768` | `4×3` (`256×256`) | 同上 12 块（`extrude=72px`，带青色警示腰线） |
| `iso_walls_detail.png` | `1024 × 512` | `4×2` (`256×256`) | `0:End_NE`, `1:End_SW`, `2:End_NW`, `3:End_SE`, `4:Panel_NESW`, `5:Panel_NWSE`, `6:LowGlass_NESW`, `7:LowGlass_NWSE` |
| `iso_conduits_online.png` | `1024 × 512` | `4×4` (`256×128`) | 4-bit 连通掩码 `0..15`（`bit0=NE, bit1=SE, bit2=SW, bit3=NW`），连通青光态 |
| `iso_conduits_offline.png` | `1024 × 512` | `4×4` (`256×128`) | 同上 16 态，断网暗钢灰态 |
| `iso_conduits_extras.png` | `1024 × 512` | `4×2` (`256×256`) | `0:Cut_NESW`, `1:Cut_NWSE`, `2:Riser_SW_On`, `3:Riser_SW_Off`, `4:Riser_SE_On`, `5:Riser_SE_Off`, `6:NodePort_On`, `7:NodePort_Off` |
| `iso_floor_decals.png` | `1024 × 384` | `4×3` (`256×128`) | `0:Arrow_NE`, `1:Arrow_SE`, `2:Arrow_SW`, `3:Arrow_NW`, `4:HazardStripe`, `5:MaintZone`, `6:RobotDock`, `7:Checkpoint`, `8:PowerSocket`, `9:NoisePoint`, `10:SafeAlcoveFrame`, `11:ExitChevron` |
| `iso_signal_pulse.png` | `1024 × 128` | `4×1` (`256×128`) | 4 帧 2:1 椭圆透视红色警报脉冲（聚集 → 亮起 → 外扩 → 消退） |
| `iso_shadows.png` | `512 × 64` | `4×1` (`128×64`) | `0:Character`, `1:DeviceSmall`, `2:DeviceLarge`, `3:WallAO` |
| `iso_door_composite.png` | `1024 × 512` | `4×2` (`256×256`) | Row 0 `NE-SW` / Row 1 `NW-SE`；Col `0:Closed`, `1:HalfOpen`, `2:Open`, `3:Locked` |
| `iso_door_nesw_layers.png` | `1024 × 768` | `4×3` (`256×256`) | NE-SW 门禁三层拆解：Col `0..3` 为 4 态；Row `0:BackFrame+Lintel`, `1:SlidingPanels`, `2:FrontJamb` |
| `iso_door_nwse_layers.png` | `1024 × 768` | `4×3` (`256×256`) | NW-SE 门禁三层拆解：Col `0..3` 为 4 态；Row `0:BackFrame+Lintel`, `1:SlidingPanels`, `2:FrontJamb` |
| `iso_camera.png` | `1024 × 512` | `4×2` (`256×256`) | Row 0 俯扫 SE / Row 1 俯扫 SW；Col `0:Active`, `1:Paused`, `2:ReadOnly(琥珀锁)`, `3:Alert` |
| `iso_gateway.png` | `1024 × 512` | `4×2` (`256×256`) | Row 0 朝 SE / Row 1 朝 SW；Col `0:Online`, `1:Transmitting`, `2:Offline`, `3:Alert` |
| `iso_relay.png` | `1024 × 256` | `4×1` (`256×256`) | `0:SE_Connected`, `1:SE_Disconnected`, `2:SW_Connected`, `3:SW_Disconnected` |
| `iso_controller.png` | `1024 × 512` | `4×2` (`256×256`) | Row 0 朝 SE / Row 1 朝 SW；Col `0:Standby`, `1:Receiving`, `2:Alert`, `3:Offline` |
| `iso_maintenance_terminal.png` | `1024 × 512` | `4×2` (`256×256`) | Row 0 朝 SE / Row 1 朝 SW；Col `0:Idle`, `1:Connected`, `2:Registering`, `3:Offline` |
| `iso_data_terminal.png` | `1024 × 512` | `4×2` (`256×256`) | Row 0 朝 SE / Row 1 朝 SW；Col `0:Waiting`, `1:Uploading`, `2:Completed`, `3:Unpowered` |
| `iso_exit_checkpoint.png` | `1024 × 256` | `4×1` (`256×256`) | `0:NESW_Inactive`, `1:NESW_Active`, `2:NWSE_Inactive`, `3:NWSE_Active` |
| `iso_props.png` | `1024 × 640` | `4×2` (`256×320`) | `0:ServerRack_SE`, `1:ServerRack_SW`, `2:ServerRack_Alert_SE`, `3:ServerRack_Offline_SW`, `4:PowerCabinet_SE`, `5:PowerCabinet_SW`, `6:JunctionBox_SE`, `7:CableCrate_SW` |

---

## 三、验收预览图清单（`previews/`）

| 文件 | 尺寸 | 验证重点 |
|---|---:|---|
| [iso_env_overview.png](file:///E:/UnityGame/GraduationProject/AI/设计素材库/iso_v3/previews/iso_env_overview.png) | `1920 × 1280` | 全部地砖、全高/矮墙模块、16 态通断光纤槽、立管隔离件、12 种地漆、4 帧脉冲与阴影总览 |
| [iso_devices_overview.png](file:///E:/UnityGame/GraduationProject/AI/设计素材库/iso_v3/previews/iso_devices_overview.png) | `1920 × 1280` | 6+2 类双轴机关设备全状态、门禁三层穿门遮挡拆解图解与高体量机柜道具总览 |
| [preview_iso_level3_online_1600x900.png](file:///E:/UnityGame/GraduationProject/AI/设计素材库/iso_v3/previews/preview_iso_level3_online_1600x900.png) | `1600 × 900` | 第三关「隔离作业」联网态实机合成（D1 授权开启、主角踏入门洞、青色在线光纤、红脉冲传播、ui_v2 HUD） |
| [preview_iso_level3_isolated_1600x900.png](file:///E:/UnityGame/GraduationProject/AI/设计素材库/iso_v3/previews/preview_iso_level3_isolated_1600x900.png) | `1600 × 900` | 第三关「隔离作业」隔离态实机合成（J1 断开、D1 撤权关闭、下游暗灰+琥珀断口阻断警报、主角安全读取 T1） |

---

## 四、后续接入 Unity 工程指引（视觉验收通过后执行）

1. **Tilemap 层级分配**：
   - `GroundTilemap`（`Order = -10`，`Mode = Chunk`）：铺设 `iso_floors`（`ColliderType = None`）。
   - `DecalConduitTilemap`（`Order = -8`，`Mode = Chunk`）：铺设 `iso_floor_decals` 与 `iso_conduits_online/offline`。
   - `WallTilemap`（`Order = 0`，`Mode = Individual`）：铺设 `iso_walls_full` / `iso_walls_low` / `iso_walls_detail`，挂接 `TilemapCollider2D (Merge)` + `CompositeCollider2D` + 静态 `Rigidbody2D`。
2. **门禁穿门三层排序（`iso_door_nesw_layers` / `iso_door_nwse_layers`）**：
   - 门禁预制体下挂载 3 个 `SpriteRenderer`（均设 `SpriteSortPoint = Pivot`，`Sorting Layer = Default`，`Order = 0`）：
     - `BackFrame`：局部偏移 `y + 0.14`（位于穿门角色后方）；
     - `SlidingPanels`：位于门洞中心 `y = 0`（关/半开时开启碰撞，开启后禁用碰撞）；
     - `FrontJamb`：局部偏移 `y - 0.18`（当角色位于门洞中心时始终遮挡角色近侧身体，彻底消除穿门穿帮）。
3. **设备与道具排序**：
   - 所有设备、高体量机柜与 `Player` 同属 `Order = 0`、`SpriteSortPoint = Pivot`，由 URP 2D `Custom Axis (0, 1, 0)` 自动完成前后双向遮挡；阴影子物体统一挂 `iso_shadows` 于 `Order = -1`。
