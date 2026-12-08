# 《权限迷城》设计素材库

本目录用于统一归档整理后的正式设计贴图、实机预览图、切图规范文档与生成脚本，与临时调试目录 `output/` 和原始草图目录 `美术素材/` 隔离存放。

## 目录结构

```text
设计素材库/
├── README.md                  # 本导航文档
├── ui_v2/                     # 极简轻量战术 HUD（UI 贴图 V2）
│   ├── UI_SPEC_V2.md          # UI 色板、切片坐标与 Unity 九宫格规范
│   ├── textures/              # 6 张透明底 UI 贴图集
│   ├── previews/              # 1 张总览 + 3 张 1600×900 实机预览
│   └── scripts/               # generate_ui_skin.ps1
├── env_v2/                    # 旧版正俯视场景与光纤电线 V2（历史归档）
│   ├── ENV_SPEC_V2.md         # 场景/电线色板、切片坐标与接入对照规范
│   ├── textures/              # 10 张场景、墙体、地漆、电线与脉冲贴图集
│   ├── previews/              # 1 张总览 + 2 张 1600×900 联网/隔离对比预览
│   └── scripts/               # generate_env_skin.ps1
└── iso_v3/                    # 2:1 等距 2.5D 全场景、光纤与机关设备 V3（现行正式视角基准）
    ├── ISO_SPEC_V3.md         # 2:1 投影公式、受光色板、切片表、Pivot/菱形碰撞与 Unity 接入规范
    ├── textures/              # 21 张透明底固定网格等距图集（环境+光纤+6+2双轴设备+门禁拆层+道具）
    ├── tiles_individual/      # 188 张按目录拆分的单砖散图（可直接拖入 IsometricPrototype）
    ├── previews/              # 2 张高清组件总览板 + 2 张 1600×900 第三关联网/隔离等距实机预览
    └── scripts/               # generate_iso_v3.ps1 + IsoMath/Env/Device/Preview.cs
```

## 快速入口

- **2:1 等距 2.5D 套件 V3（推荐主线）**：[ISO_SPEC_V3.md](file:///E:/UnityGame/GraduationProject/AI/设计素材库/iso_v3/ISO_SPEC_V3.md) · [generate_iso_v3.ps1](file:///E:/UnityGame/GraduationProject/AI/设计素材库/iso_v3/scripts/generate_iso_v3.ps1)
- **UI 规范与脚本**：[UI_SPEC_V2.md](file:///E:/UnityGame/GraduationProject/AI/设计素材库/ui_v2/UI_SPEC_V2.md) · [generate_ui_skin.ps1](file:///E:/UnityGame/GraduationProject/AI/设计素材库/ui_v2/scripts/generate_ui_skin.ps1)
- **旧版俯视环境 V2**：[ENV_SPEC_V2.md](file:///E:/UnityGame/GraduationProject/AI/设计素材库/env_v2/ENV_SPEC_V2.md) · [generate_env_skin.ps1](file:///E:/UnityGame/GraduationProject/AI/设计素材库/env_v2/scripts/generate_env_skin.ps1)

> 运行任一 `scripts/*.ps1` 时，都会自动把贴图重新输出到同模块下的 `textures/` 与 `previews/`，不会写入 `output/`。
