using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace IsoArtV3
{
    public static class IsoPreviewGenerator
    {
        private static PrivateFontCollection s_pfc;
        private static FontFamily s_mainFamily;

        public static void InitFont(string fontTtfPath)
        {
            s_pfc = new PrivateFontCollection();
            if (!string.IsNullOrEmpty(fontTtfPath) && File.Exists(fontTtfPath))
            {
                try
                {
                    s_pfc.AddFontFile(fontTtfPath);
                    if (s_pfc.Families.Length > 0)
                    {
                        s_mainFamily = s_pfc.Families[0];
                        return;
                    }
                }
                catch
                {
                }
            }
            s_mainFamily = new FontFamily("Microsoft YaHei");
        }

        private static Font MakeFont(float size)
        {
            return new Font(s_mainFamily ?? FontFamily.GenericSansSerif, size, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        private static Font MakeBodyFont(float size)
        {
            return new Font("Microsoft YaHei", size, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public static void GenerateAll(string texDir, string prevDir, string uiV2TexDir, string playerSheetPath)
        {
            GenerateEnvOverview(texDir, Path.Combine(prevDir, "iso_env_overview.png"));
            GenerateDevicesOverview(texDir, Path.Combine(prevDir, "iso_devices_overview.png"));
            GenerateLevel3Preview(texDir, uiV2TexDir, playerSheetPath, true, Path.Combine(prevDir, "preview_iso_level3_online_1600x900.png"));
            GenerateLevel3Preview(texDir, uiV2TexDir, playerSheetPath, false, Path.Combine(prevDir, "preview_iso_level3_isolated_1600x900.png"));
        }

        // =========================================================================
        // 1. ENVIRONMENT OVERVIEW BOARD (1920 x 1280)
        // =========================================================================
        private static void GenerateEnvOverview(string texDir, string outPath)
        {
            using (Bitmap bmp = IsoMath.CreateCanvas(1920, 1280))
            using (Graphics g = Graphics.FromImage(bmp))
            using (Bitmap floors = new Bitmap(Path.Combine(texDir, "iso_floors.png")))
            using (Bitmap wallsFull = new Bitmap(Path.Combine(texDir, "iso_walls_full.png")))
            using (Bitmap wallsLow = new Bitmap(Path.Combine(texDir, "iso_walls_low.png")))
            using (Bitmap wallsDetail = new Bitmap(Path.Combine(texDir, "iso_walls_detail.png")))
            using (Bitmap condOn = new Bitmap(Path.Combine(texDir, "iso_conduits_online.png")))
            using (Bitmap condOff = new Bitmap(Path.Combine(texDir, "iso_conduits_offline.png")))
            using (Bitmap condEx = new Bitmap(Path.Combine(texDir, "iso_conduits_extras.png")))
            using (Bitmap decals = new Bitmap(Path.Combine(texDir, "iso_floor_decals.png")))
            using (Bitmap pulse = new Bitmap(Path.Combine(texDir, "iso_signal_pulse.png")))
            using (Bitmap shadows = new Bitmap(Path.Combine(texDir, "iso_shadows.png")))
            {
                IsoMath.ConfigureGraphics(g);
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                DrawBoardBackground(g, 1920, 1280,
                    "《权限迷城》2:1 等距环境与光纤贴图 V3 总览",
                    "Isometric Z as Y · PPU=256 · 左上主光源 (SW 1.12× 亮 / SE 0.72× 暗) · 兼容 IsometricPrototype 底座");

                // Section 01: Floors (Top Left)
                DrawCard(g, 36, 106, 660, 310, "01 / 2:1 等距地砖变体 (iso_floors.png · 256×128)");
                string[] flLabels = new string[] { "主砖 A", "主砖 B", "安全凹室", "监控防滑", "通风格栅", "检修井盖", "NE-SW 警戒", "NW-SE 警戒" };
                for (int i = 0; i < 8; i++)
                {
                    int c = i % 4, r = i / 4;
                    float dx = 58 + c * 158;
                    float dy = 156 + r * 124;
                    g.DrawImage(floors, new RectangleF(dx, dy, 144, 72), new RectangleF(c * 256, r * 128, 256, 128), GraphicsUnit.Pixel);
                    DrawLabel(g, flLabels[i], dx + 72, dy + 82, true);
                }

                // Section 02: Modular Walls Full & Low (Top Right)
                DrawCard(g, 718, 106, 1166, 560, "02 / 双轴模块化立体墙：全高墙 128px (左) · 矮墙 72px (中) · 端头与面板变体 (右)");
                string[] wallShort = new string[] { "方柱", "NE-SW", "NW-SE", "北角", "南角", "西角", "东角", "T-NE", "T-NW", "T-SE", "T-SW", "十字" };
                for (int i = 0; i < 12; i++)
                {
                    int c = i % 4, r = i / 4;
                    float xF = 736 + c * 102;
                    float yF = 160 + r * 160;
                    g.DrawImage(wallsFull, new RectangleF(xF, yF, 96, 96), new RectangleF(c * 256, r * 256, 256, 256), GraphicsUnit.Pixel);
                    DrawLabel(g, wallShort[i], xF + 48, yF + 102, true);

                    float xL = 1158 + c * 102;
                    g.DrawImage(wallsLow, new RectangleF(xL, yF, 96, 96), new RectangleF(c * 256, r * 256, 256, 256), GraphicsUnit.Pixel);
                    DrawLabel(g, wallShort[i], xL + 48, yF + 102, true);
                }
                string[] detShort = new string[] { "端 NE", "端 SW", "端 NW", "端 SE", "检修 NE", "检修 NW", "玻矮 NE", "玻矮 NW" };
                for (int i = 0; i < 8; i++)
                {
                    int c = i % 2, r = i / 2;
                    float xD = 1584 + c * 142;
                    float yD = 156 + r * 124;
                    g.DrawImage(wallsDetail, new RectangleF(xD, yD, 106, 106), new RectangleF((i % 4) * 256, (i / 4) * 256, 256, 256), GraphicsUnit.Pixel);
                    DrawLabel(g, detShort[i], xD + 53, yD + 108, true);
                }

                // Section 03: 16-State Floor Conduits Online vs Offline + Extras (Bottom Left)
                DrawCard(g, 36, 434, 660, 810, "03 / 16 态地埋等距光纤槽 (连通青光 vs 断网暗灰) 与爬墙立管/隔离件");
                DrawSubTitle(g, "连通态 iso_conduits_online (16 态)", 58, 480);
                DrawSubTitle(g, "断网态 iso_conduits_offline (16 态)", 374, 480);
                for (int m = 0; m < 16; m++)
                {
                    int c = m % 4, r = m / 4;
                    float xo = 56 + c * 74;
                    float yo = 510 + r * 44;
                    g.DrawImage(floors, new RectangleF(xo, yo, 70, 35), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                    g.DrawImage(condOn, new RectangleF(xo, yo, 70, 35), new RectangleF(c * 256, r * 128, 256, 128), GraphicsUnit.Pixel);

                    float xf = 372 + c * 74;
                    g.DrawImage(floors, new RectangleF(xf, yo, 70, 35), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                    g.DrawImage(condOff, new RectangleF(xf, yo, 70, 35), new RectangleF(c * 256, r * 128, 256, 128), GraphicsUnit.Pixel);
                }
                DrawSubTitle(g, "断口隔离端盖 · SW/SE 爬墙立管 · 设备底座法兰口 (iso_conduits_extras.png)", 58, 706);
                string[] exLabels = new string[] { "断口 NE-SW", "断口 NW-SE", "SW 立管通", "SW 立管断", "SE 立管通", "SE 立管断", "底座口在线", "底座口离线" };
                for (int i = 0; i < 8; i++)
                {
                    int c = i % 4, r = i / 4;
                    float dx = 56 + c * 158;
                    float dy = 740 + r * 238;
                    g.DrawImage(floors, new RectangleF(dx + 8, dy + 112, 136, 68), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                    g.DrawImage(condEx, new RectangleF(dx + 8, dy + 44, 136, 136), new RectangleF(c * 256, r * 256, 256, 256), GraphicsUnit.Pixel);
                    DrawLabel(g, exLabels[i], dx + 76, dy + 190, true);
                }

                // Section 04: Floor Decals + Pulse + Shadows (Bottom Right)
                DrawCard(g, 718, 686, 1166, 558, "04 / 等距工业地漆 (12 种) · 4 帧等距警报脉冲 · 4 种接触阴影");
                string[] decLabels = new string[] { "NE 箭头", "SE 箭头", "SW 箭头", "NW 箭头", "警戒斜纹", "维护区框", "停靠十字", "检查点", "供电接口", "噪声点", "安全凹室框", "出口三阶" };
                for (int i = 0; i < 12; i++)
                {
                    int c = i % 6, r = i / 6;
                    float dx = 742 + c * 188;
                    float dy = 742 + r * 134;
                    g.DrawImage(floors, new RectangleF(dx, dy, 168, 84), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                    g.DrawImage(decals, new RectangleF(dx, dy, 168, 84), new RectangleF((i % 4) * 256, (i / 4) * 128, 256, 128), GraphicsUnit.Pixel);
                    DrawLabel(g, decLabels[i], dx + 84, dy + 94, true);
                }

                // Pulse strip
                DrawSubTitle(g, "4 帧等距红色警报脉冲 (聚集 → 亮起 → 外扩 → 消退)", 742, 1024);
                for (int f = 0; f < 4; f++)
                {
                    float px = 742 + f * 158;
                    float py = 1060;
                    g.DrawImage(floors, new RectangleF(px, py, 148, 74), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                    g.DrawImage(condOn, new RectangleF(px, py, 148, 74), new RectangleF(1 * 256, 1 * 128, 256, 128), GraphicsUnit.Pixel); // mask=5 (NE|SW)
                    g.DrawImage(pulse, new RectangleF(px, py, 148, 74), new RectangleF(f * 256, 0, 256, 128), GraphicsUnit.Pixel);
                    DrawLabel(g, "帧 " + (f + 1), px + 74, py + 84, true);
                }

                // Shadows
                DrawSubTitle(g, "接触阴影 (角色 / 小设备 / 机柜 / 墙脚 AO)", 1400, 1024);
                string[] shLabels = new string[] { "角色影", "小设备影", "机柜菱影", "墙脚 AO" };
                for (int s = 0; s < 4; s++)
                {
                    float sx = 1400 + s * 116;
                    float sy = 1072;
                    g.DrawImage(floors, new RectangleF(sx, sy, 108, 54), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                    g.DrawImage(shadows, new RectangleF(sx, sy, 108, 54), new RectangleF(s * 128, 0, 128, 64), GraphicsUnit.Pixel);
                    DrawLabel(g, shLabels[s], sx + 54, sy + 64, true);
                }

                IsoMath.SavePng(bmp, outPath);
            }
        }

        // =========================================================================
        // 2. DEVICES & PROPS OVERVIEW BOARD (1920 x 1280)
        // =========================================================================
        private static void GenerateDevicesOverview(string texDir, string outPath)
        {
            using (Bitmap bmp = IsoMath.CreateCanvas(1920, 1280))
            using (Graphics g = Graphics.FromImage(bmp))
            using (Bitmap floors = new Bitmap(Path.Combine(texDir, "iso_floors.png")))
            using (Bitmap doorComp = new Bitmap(Path.Combine(texDir, "iso_door_composite.png")))
            using (Bitmap doorNeswL = new Bitmap(Path.Combine(texDir, "iso_door_nesw_layers.png")))
            using (Bitmap cam = new Bitmap(Path.Combine(texDir, "iso_camera.png")))
            using (Bitmap gw = new Bitmap(Path.Combine(texDir, "iso_gateway.png")))
            using (Bitmap relay = new Bitmap(Path.Combine(texDir, "iso_relay.png")))
            using (Bitmap ctrl = new Bitmap(Path.Combine(texDir, "iso_controller.png")))
            using (Bitmap maint = new Bitmap(Path.Combine(texDir, "iso_maintenance_terminal.png")))
            using (Bitmap dataT = new Bitmap(Path.Combine(texDir, "iso_data_terminal.png")))
            using (Bitmap exitC = new Bitmap(Path.Combine(texDir, "iso_exit_checkpoint.png")))
            using (Bitmap props = new Bitmap(Path.Combine(texDir, "iso_props.png")))
            {
                IsoMath.ConfigureGraphics(g);
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                DrawBoardBackground(g, 1920, 1280,
                    "《权限迷城》2:1 等距机关设备与道具贴图 V3 总览",
                    "双轴全适配 (NE-SW / NW-SE · SE / SW) · 门禁三层穿门遮挡架构 · 高体量 256×320 机柜道具");

                // Section 01: Doors + 3-Layer Breakdown (Top Full Width)
                DrawCard(g, 36, 106, 1848, 336, "01 / 双轴等距门禁 (NE-SW 上排 · NW-SE 下排 · 4 态) 与穿门 Y 轴三层遮挡拆解");
                string[] doorSt = new string[] { "关闭", "半开", "开启", "红灯封锁" };
                for (int r = 0; r < 2; r++)
                {
                    DrawSubTitle(g, r == 0 ? "NE-SW" : "NW-SE", 56, 194 + r * 124);
                    for (int c = 0; c < 4; c++)
                    {
                        float dx = 128 + c * 150;
                        float dy = 150 + r * 130;
                        g.DrawImage(floors, new RectangleF(dx, dy + 60, 120, 60), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                        g.DrawImage(doorComp, new RectangleF(dx, dy, 120, 120), new RectangleF(c * 256, r * 256, 256, 256), GraphicsUnit.Pixel);
                        if (r == 1) DrawLabel(g, doorSt[c], dx + 60, dy + 124, true);
                    }
                }

                // 3-layer exploded diagram on right side of Section 01
                DrawSubTitle(g, "穿门无穿帮三层拆解 (以 NE-SW 半开态为例)：", 780, 152);
                string[] layerTitles = new string[] { "Layer 0: 远侧门框 + 过梁", "Layer 1: 双开活动门扇", "Layer 2: 近侧前景门柱", "叠合效果 (角色穿行中间)" };
                for (int k = 0; k < 4; k++)
                {
                    float lx = 780 + k * 270;
                    float ly = 192;
                    g.DrawImage(floors, new RectangleF(lx + 16, ly + 100, 200, 100), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                    if (k < 3)
                    {
                        g.DrawImage(doorNeswL, new RectangleF(lx + 16, ly, 200, 200), new RectangleF(1 * 256, k * 256, 256, 256), GraphicsUnit.Pixel);
                    }
                    else
                    {
                        g.DrawImage(doorNeswL, new RectangleF(lx + 16, ly, 200, 200), new RectangleF(1 * 256, 0, 256, 256), GraphicsUnit.Pixel);
                        g.DrawImage(doorNeswL, new RectangleF(lx + 16, ly, 200, 200), new RectangleF(1 * 256, 256, 256, 256), GraphicsUnit.Pixel);
                        g.DrawImage(doorNeswL, new RectangleF(lx + 16, ly, 200, 200), new RectangleF(1 * 256, 512, 256, 256), GraphicsUnit.Pixel);
                    }
                    DrawLabel(g, layerTitles[k], lx + 116, ly + 210, true);
                    if (k < 3)
                    {
                        using (Font fPlus = MakeFont(26f))
                        using (SolidBrush sb = new SolidBrush(IsoPalette.NeonCyan))
                        {
                            g.DrawString(k == 2 ? "=" : "+", fPlus, sb, lx + 232, ly + 96);
                        }
                    }
                }

                // Section 02: Camera, Gateway, Relay, Controller (Middle Row)
                DrawCard(g, 36, 460, 912, 400, "02 / 挂墙摄像头 (俯扫 SE / SW · 含只读锁) 与运维网关 (SE / SW)");
                DrawDeviceMatrixMini(g, floors, cam, 56, 506, 4, 2, 100, new string[] { "运行", "暂停", "只读", "警戒" }, "摄像头 SE / SW");
                DrawDeviceMatrixMini(g, floors, gw, 496, 506, 4, 2, 100, new string[] { "在线", "传输", "离线", "警报" }, "运维网关 SE / SW");

                DrawCard(g, 968, 460, 916, 400, "03 / 安防控制器 (SE / SW · 旋转顶灯) 与物理中继开关 (SE / SW)");
                DrawDeviceMatrixMini(g, floors, ctrl, 988, 506, 4, 2, 100, new string[] { "待机", "接收", "警戒", "离线" }, "安防控制器 SE / SW");
                DrawSubTitle(g, "网络中继开关 (SE 通/断 · SW 通/断)", 1434, 506);
                string[] relLbl = new string[] { "SE 接通", "SE 断开", "SW 接通", "SW 断开" };
                for (int i = 0; i < 4; i++)
                {
                    int c = i % 2, r = i / 2;
                    float dx = 1434 + c * 210;
                    float dy = 538 + r * 150;
                    g.DrawImage(floors, new RectangleF(dx + 20, dy + 65, 130, 65), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                    g.DrawImage(relay, new RectangleF(dx + 20, dy, 130, 130), new RectangleF(i * 256, 0, 256, 256), GraphicsUnit.Pixel);
                    DrawLabel(g, relLbl[i], dx + 85, dy + 132, true);
                }

                // Section 04: Maintenance Terminal, Data Terminal, Exit Checkpoint (Bottom Left)
                DrawCard(g, 36, 878, 1140, 366, "04 / 维护终端 (SE / SW) · 数据终端 (SE / SW) · 撤离出口 (NE-SW / NW-SE)");
                DrawDeviceMatrixMini(g, floors, maint, 54, 922, 4, 2, 92, new string[] { "待接入", "已接入", "注册中", "离线" }, "维护终端");
                DrawDeviceMatrixMini(g, floors, dataT, 444, 922, 4, 2, 92, new string[] { "等待", "上传中", "完成", "断电" }, "数据终端");
                DrawSubTitle(g, "撤离出口 (双轴未激活/激活)", 836, 922);
                string[] exLbl = new string[] { "NE 暗", "NE 激活", "NW 暗", "NW 激活" };
                for (int i = 0; i < 4; i++)
                {
                    int c = i % 2, r = i / 2;
                    float dx = 836 + c * 158;
                    float dy = 952 + r * 136;
                    g.DrawImage(floors, new RectangleF(dx + 10, dy + 56, 112, 56), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                    g.DrawImage(exitC, new RectangleF(dx + 10, dy, 112, 112), new RectangleF(i * 256, 0, 256, 256), GraphicsUnit.Pixel);
                    DrawLabel(g, exLbl[i], dx + 66, dy + 114, true);
                }

                // Section 05: Tall Props (Bottom Right)
                DrawCard(g, 1196, 878, 688, 366, "05 / 高体量工业道具 (iso_props.png · 256×320 · Pivot 0.5, 0.20)");
                string[] prLbl = new string[] { "机柜 SE", "机柜 SW", "告警 SE", "断电 SW", "配电 SE", "配电 SW", "配线箱", "运维箱" };
                for (int i = 0; i < 8; i++)
                {
                    int c = i % 4, r = i / 4;
                    float dx = 1218 + c * 164;
                    float dy = 924 + r * 156;
                    g.DrawImage(floors, new RectangleF(dx + 22, dy + 84, 108, 54), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                    g.DrawImage(props, new RectangleF(dx + 22, dy + 2, 108, 135), new RectangleF(c * 256, r * 320, 256, 320), GraphicsUnit.Pixel);
                    DrawLabel(g, prLbl[i], dx + 76, dy + 138, true);
                }

                IsoMath.SavePng(bmp, outPath);
            }
        }

        private static void DrawDeviceMatrixMini(Graphics g, Bitmap floors, Bitmap sheet, float x0, float y0, int cols, int rows, float size, string[] colLabels, string title)
        {
            DrawSubTitle(g, title, x0, y0);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float dx = x0 + c * (size + 4);
                    float dy = y0 + 28 + r * (size + 36);
                    g.DrawImage(floors, new RectangleF(dx, dy + size * 0.5f, size, size * 0.5f), new RectangleF(0, 0, 256, 128), GraphicsUnit.Pixel);
                    g.DrawImage(sheet, new RectangleF(dx, dy, size, size), new RectangleF(c * 256, r * 256, 256, 256), GraphicsUnit.Pixel);
                    if (r == rows - 1 && c < colLabels.Length)
                    {
                        DrawLabel(g, colLabels[c], dx + size * 0.5f, dy + size + 8, true);
                    }
                }
            }
        }

        // =========================================================================
        // 3. LEVEL 3 "ISOLATION OPERATION" 1600x900 ISOMETRIC IN-GAME MOCKUPS
        // =========================================================================
        private static void GenerateLevel3Preview(string texDir, string uiV2TexDir, string playerSheetPath, bool onlineState, string outPath)
        {
            const int W = 1600;
            const int H = 900;
            const float tileW = 128f;  // 0.5x scale of 256px (matches Unity orthographicSize = 3.5 at 1600x900!)
            const float tileH = 64f;
            const float blockH = 128f;
            const float tallH = 160f;
            const float originX = 760f;
            const float originY = 740f;

            // Grid coordinates: gx in [0..8] goes NE (+64, -32), gy in [0..6] goes NW (-64, -32)
            Func<float, float, PointF> cellCenter = delegate(float gx, float gy)
            {
                return new PointF(
                    originX + (gx - gy) * (tileW * 0.5f),
                    originY - (gx + gy) * (tileH * 0.5f));
            };

            using (Bitmap bmp = IsoMath.CreateCanvas(W, H))
            using (Graphics g = Graphics.FromImage(bmp))
            using (Bitmap floors = new Bitmap(Path.Combine(texDir, "iso_floors.png")))
            using (Bitmap wallsFull = new Bitmap(Path.Combine(texDir, "iso_walls_full.png")))
            using (Bitmap wallsLow = new Bitmap(Path.Combine(texDir, "iso_walls_low.png")))
            using (Bitmap wallsDetail = new Bitmap(Path.Combine(texDir, "iso_walls_detail.png")))
            using (Bitmap condOn = new Bitmap(Path.Combine(texDir, "iso_conduits_online.png")))
            using (Bitmap condOff = new Bitmap(Path.Combine(texDir, "iso_conduits_offline.png")))
            using (Bitmap condEx = new Bitmap(Path.Combine(texDir, "iso_conduits_extras.png")))
            using (Bitmap decals = new Bitmap(Path.Combine(texDir, "iso_floor_decals.png")))
            using (Bitmap pulse = new Bitmap(Path.Combine(texDir, "iso_signal_pulse.png")))
            using (Bitmap shadows = new Bitmap(Path.Combine(texDir, "iso_shadows.png")))
            using (Bitmap doorNwseL = new Bitmap(Path.Combine(texDir, "iso_door_nwse_layers.png")))
            using (Bitmap cam = new Bitmap(Path.Combine(texDir, "iso_camera.png")))
            using (Bitmap gw = new Bitmap(Path.Combine(texDir, "iso_gateway.png")))
            using (Bitmap relay = new Bitmap(Path.Combine(texDir, "iso_relay.png")))
            using (Bitmap ctrl = new Bitmap(Path.Combine(texDir, "iso_controller.png")))
            using (Bitmap maint = new Bitmap(Path.Combine(texDir, "iso_maintenance_terminal.png")))
            using (Bitmap dataT = new Bitmap(Path.Combine(texDir, "iso_data_terminal.png")))
            using (Bitmap exitC = new Bitmap(Path.Combine(texDir, "iso_exit_checkpoint.png")))
            using (Bitmap props = new Bitmap(Path.Combine(texDir, "iso_props.png")))
            {
                IsoMath.ConfigureGraphics(g);
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                // Deep cold slate background (exact IsometricSceneSetup camera clear color #181D25)
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    new Point(0, 0), new Point(0, H),
                    Color.FromArgb(255, 18, 22, 30), Color.FromArgb(255, 25, 31, 41)))
                {
                    g.FillRectangle(bg, 0, 0, W, H);
                }

                // Subtle isometric background blueprint grid lines
                using (Pen pBg = new Pen(Color.FromArgb(18, 84, 110, 125), 1f))
                {
                    for (int k = -10; k <= 20; k++)
                    {
                        PointF a = cellCenter(k, -4);
                        PointF b = cellCenter(k, 12);
                        g.DrawLine(pBg, a, b);
                        PointF c = cellCenter(-4, k);
                        PointF d = cellCenter(14, k);
                        g.DrawLine(pBg, c, d);
                    }
                }

                // -----------------------------------------------------------------
                // PASS 1: FLOOR TILES (9x7 room: gx 0..8, gy 0..6)
                // -----------------------------------------------------------------
                for (int gy = 6; gy >= 0; gy--)
                {
                    for (int gx = 8; gx >= 0; gx--)
                    {
                        int flIdx = ((gx + gy) % 3 == 0) ? 1 : 0;
                        // Safe Alcove zone around Relay J1: gx in [4..5], gy in [1..2]
                        if (gx >= 4 && gx <= 5 && gy >= 1 && gy <= 2) flIdx = 2;
                        // Monitored Data Zone: gx in [6..7], gy in [2..5]
                        else if (gx >= 6 && gx <= 7 && gy >= 2 && gy <= 5) flIdx = 3;
                        // Vent grates in corridor
                        else if ((gx == 2 && gy == 2) || (gx == 5 && gy == 4)) flIdx = 4;
                        // Access hatch in start room
                        else if (gx == 1 && gy == 3) flIdx = 5;
                        // Caution borders near monitor zone
                        else if (gx == 5 && gy == 3) flIdx = 7;

                        PointF c = cellCenter(gx, gy);
                        DrawSheetTile(g, floors, flIdx % 4, flIdx / 4, 256, 128, c.X - tileW * 0.5f, c.Y - tileH * 0.5f, tileW, tileH);
                    }
                }

                // -----------------------------------------------------------------
                // PASS 2: FLOOR DECALS & CONDUIT NETWORK
                // -----------------------------------------------------------------
                // Floor decals
                DrawFloorCell(g, decals, 1, 1, cellCenter(1, 4), tileW, tileH); // Maintenance zone under maint terminal
                DrawFloorCell(g, decals, 2, 2, cellCenter(4, 2), tileW, tileH); // Safe Alcove frame near J1
                DrawFloorCell(g, decals, 0, 0, cellCenter(3, 3), tileW, tileH); // NE Arrow through door D1
                DrawFloorCell(g, decals, 3, 2, cellCenter(7, 1), tileW, tileH); // Exit chevron

                // Conduit network topology:
                // Upstream (always online): Controller(1,5) <-> Gateway(2,5) <-> Relay J1(4,2)
                // Downstream (online only when onlineState==true): Relay J1(4,2) <-> Door D1(3,3) & Camera C1(7,5)
                DrawConduitCell(g, condOn, 2 | 1, cellCenter(1, 5), tileW, tileH); // Controller -> Gateway
                DrawConduitCell(g, condOn, 4 | 2, cellCenter(2, 5), tileW, tileH); // Gateway corner SE
                DrawConduitCell(g, condOn, 8 | 2, cellCenter(2, 4), tileW, tileH);
                DrawConduitCell(g, condOn, 8 | 2, cellCenter(2, 3), tileW, tileH);
                DrawConduitCell(g, condOn, 8 | 1, cellCenter(2, 2), tileW, tileH); // Turn NE toward J1
                DrawConduitCell(g, condOn, 4 | 1, cellCenter(3, 2), tileW, tileH); // Runs NE under divider
                DrawConduitCell(g, condOn, 4 | 1 | 8, cellCenter(4, 2), tileW, tileH); // Relay J1 hub!

                Bitmap downCond = onlineState ? condOn : condOff;
                // Downstream branch 1: J1(4,2) -> (4,3) -> D1(3,3)
                DrawConduitCell(g, downCond, 2 | 4, cellCenter(4, 3), tileW, tileH);
                DrawConduitCell(g, downCond, 1, cellCenter(3, 3), tileW, tileH);
                // Downstream branch 2: J1(4,2) -> (5,2) -> (6,2) -> (7,2) -> (7,3) -> (7,4) -> C1(7,5)
                DrawConduitCell(g, downCond, 4 | 1, cellCenter(5, 2), tileW, tileH);
                DrawConduitCell(g, downCond, 4 | 1, cellCenter(6, 2), tileW, tileH);
                DrawConduitCell(g, downCond, 4 | 8, cellCenter(7, 2), tileW, tileH);
                DrawConduitCell(g, downCond, 2 | 8, cellCenter(7, 3), tileW, tileH);
                DrawConduitCell(g, downCond, 2 | 8, cellCenter(7, 4), tileW, tileH);
                DrawConduitCell(g, downCond, 2, cellCenter(7, 5), tileW, tileH);

                // Camera C1 70-degree Isometric Vision Cone covering Data Terminal T1 (gx 6..7, gy 2..5)
                DrawIsoVisionCone(g, cellCenter(7.2f, 5.2f), cellCenter(5.6f, 2.5f), cellCenter(7.8f, 1.9f), !onlineState);

                // -----------------------------------------------------------------
                // PASS 3: Y-SORTED 2.5D OBJECTS (Strict Painter's Order by gx+gy desc)
                // -----------------------------------------------------------------
                List<RenderItem> items = new List<RenderItem>();

                // Outer North-West & North-East Back Perimeter Full Walls
                items.Add(MakeBlock(wallsFull, 3 % 4, 3 / 4, 8, 6)); // Corner N at (8,6)
                for (int gx = 1; gx <= 7; gx++)
                {
                    bool isPanel = (gx == 2 || gx == 6);
                    items.Add(isPanel ? MakeBlock(wallsDetail, 0, 1, gx, 6) : MakeBlock(wallsFull, 1, 0, gx, 6)); // Straight NE-SW
                }
                items.Add(MakeBlock(wallsFull, 5 % 4, 5 / 4, 0, 6)); // Corner W at (0,6)
                for (int gy = 2; gy <= 5; gy++)
                {
                    bool isPanel = (gy == 4);
                    items.Add(isPanel ? MakeBlock(wallsDetail, 1, 1, 0, gy) : MakeBlock(wallsFull, 2, 0, 0, gy)); // Straight NW-SE
                }
                items.Add(MakeBlock(wallsDetail, 3, 0, 0, 1)); // End SE bumper at West wall southern tip
                for (int gy = 3; gy <= 5; gy++)
                {
                    items.Add(MakeBlock(wallsFull, 2, 0, 8, gy)); // East back wall (gy 3..5)
                }
                items.Add(MakeBlock(wallsDetail, 3, 0, 8, 2)); // End SE bumper at East wall southern tip

                // Interior Divider Wall along gx = 3 (separating Start Room & Isolation Area) with Door D1 at (3,3)
                items.Add(MakeBlock(wallsFull, 9 % 4, 9 / 4, 3, 6)); // T-junction at top wall
                items.Add(MakeBlock(wallsFull, 2, 0, 3, 5));
                items.Add(MakeBlock(wallsFull, 2, 0, 3, 4));
                items.Add(MakeBlock(wallsLow, 2, 0, 3, 2)); // Low partition wall next to alcove!
                items.Add(MakeBlock(wallsLow, 0, 0, 3, 1)); // Low pillar

                // Low protective cover wall shielding Safe Alcove from Camera C1 (gx=5, gy=2..3)
                items.Add(MakeBlock(wallsDetail, 3, 1, 5, 4)); // Glass low wall NW-SE
                items.Add(MakeBlock(wallsLow, 1, 0, 5, 3));    // Low wall NE-SW shielding alcove!

                // Standalone Pillar in South foreground to show occlusion & depth
                items.Add(MakeBlock(wallsLow, 0, 0, 1, 1));

                // Door D1 at (3,3) — NW-SE Axis, rendered via our 3-layer occlusion slices!
                int doorState = onlineState ? 2 : 0; // Online = Open (Authorized), Isolated = Closed (Revoked)
                items.Add(MakeCustomBlock(doorNwseL, doorState, 0, 3f, 3f, 0.35f)); // Layer 0: BackFrame + Lintel (behind player)
                items.Add(MakeCustomBlock(doorNwseL, doorState, 1, 3f, 3f, 0.0f));  // Layer 1: Panels
                items.Add(MakeCustomBlock(doorNwseL, doorState, 2, 3f, 3f, -0.45f)); // Layer 2: FrontJamb (in front of player!)

                // Wall conduit riser up to Camera C1 at (7,5)
                items.Add(MakeCustomBlock(condEx, onlineState ? 0 : 1, 1, 7f, 5.2f, 0.15f)); // SE Riser

                // Cut Isolator on severed conduit right next to Relay J1 in Isolated mode!
                if (!onlineState)
                {
                    items.Add(MakeCustomBlock(condEx, 0, 0, 5f, 2f, -0.05f)); // NE-SW Cut Isolator
                }

                // Devices!
                items.Add(MakeBlock(ctrl, onlineState ? 1 : 0, 0, 1, 5));            // Security Controller (SE)
                items.Add(MakeBlock(gw, onlineState ? 1 : 0, 0, 2, 5));              // Network Gateway (SE)
                items.Add(MakeBlock(maint, 1, 1, 1, 4));                             // Maintenance Terminal (SW, Connected)
                items.Add(MakeBlock(relay, onlineState ? 0 : 1, 0, 4, 2));           // Relay Switch J1 (SE, Connected / Disconnected)
                items.Add(MakeBlock(cam, onlineState ? 2 : 3, 0, 7, 5));             // ReadOnly Camera C1 (SE, ReadOnly / Alert!)
                items.Add(MakeBlock(dataT, onlineState ? 0 : 1, 1, 7, 3));           // Data Terminal T1 (SW, Waiting / Uploading)
                items.Add(MakeBlock(exitC, onlineState ? 0 : 1, 0, 7, 1));           // Exit Checkpoint (Inactive / Active)

                // Tall Server Rack & Power Cabinet Props (256x320)
                items.Add(MakeTallProp(props, 0, 0, 4, 5)); // Server Rack SE
                items.Add(MakeTallProp(props, 0, 0, 5, 5)); // Server Rack SE
                items.Add(MakeTallProp(props, 0, 1, 1, 2)); // Power Cabinet SE
                items.Add(MakeTallProp(props, 3, 1, 4, 1)); // Cable Crate SW near alcove

                // Pixel Player Character + Contact Shadow!
                // Online: approaching & crossing open Door D1 threshold at (2.55, 2.95) -> full silhouette visible!
                // Isolated: reading Data Terminal T1 at (6.25, 3.05) inside isolated monitor zone!
                float px = onlineState ? 2.55f : 6.25f;
                float py = onlineState ? 2.95f : 3.05f;
                items.Add(new RenderItem
                {
                    SortKey = (px + py),
                    DrawAction = delegate(Graphics gr)
                    {
                        DrawPixelPlayer(gr, playerSheetPath, shadows, cellCenter(px, py));
                    }
                });

                // Sort back-to-front: higher (gx + gy) draws FIRST (farther north), lower draws LAST (closer south)
                items.Sort(delegate(RenderItem a, RenderItem b)
                {
                    return b.SortKey.CompareTo(a.SortKey);
                });

                foreach (RenderItem item in items)
                {
                    if (item.DrawAction != null)
                    {
                        item.DrawAction(g);
                    }
                    else
                    {
                        PointF c = cellCenter(item.Gx, item.Gy);
                        float dw = tileW;
                        float dh = item.IsTall ? tallH : blockH;
                        float dstX = c.X - dw * 0.5f;
                        // Bottom diamond center is at tileH*0.5 above sprite bottom
                        float dstY = c.Y + tileH * 0.5f - dh;
                        DrawSheetTile(g, item.Sheet, item.Col, item.Row, item.SrcW, item.SrcH, dstX, dstY, dw, dh);
                    }
                }

                // -----------------------------------------------------------------
                // PASS 4: FLOATING ALARM PULSE & WORLD LABELS
                // -----------------------------------------------------------------
                if (onlineState)
                {
                    // Red alarm pulse racing along live conduit toward Relay J1 -> Gateway!
                    PointF p1 = cellCenter(6.1f, 2.0f);
                    PointF p2 = cellCenter(2.0f, 3.5f);
                    DrawSheetTile(g, pulse, 1, 0, 256, 128, p1.X - tileW * 0.5f, p1.Y - tileH * 0.5f, tileW, tileH);
                    DrawSheetTile(g, pulse, 2, 0, 256, 128, p2.X - tileW * 0.5f, p2.Y - tileH * 0.5f, tileW, tileH);
                }
                else
                {
                    // Pulse blocked right at Cut Isolator (5,2) + Amber BLOCKED badge
                    PointF pCut = cellCenter(5.35f, 2.0f);
                    DrawSheetTile(g, pulse, 3, 0, 256, 128, pCut.X - tileW * 0.5f, pCut.Y - tileH * 0.5f, tileW, tileH);
                    DrawWorldTag(g, "警报已阻断", cellCenter(5.25f, 1.55f), 8f, IsoPalette.Amber);
                }

                DrawWorldTag(g, onlineState ? "D1 门禁 [已授权]" : "D1 门禁 [已撤权关闭]", cellCenter(3, 3), -114f,
                    onlineState ? IsoPalette.ElectricBlue : IsoPalette.OfflineGray);
                DrawWorldTag(g, onlineState ? "J1 中继 [连通]" : "J1 中继 [已断开]", cellCenter(4, 2), -94f,
                    onlineState ? IsoPalette.NeonCyan : IsoPalette.Amber);
                DrawWorldTag(g, onlineState ? "C1 摄像头 [只读]" : "C1 摄像头 [离线监视]", cellCenter(7, 5), -114f,
                    onlineState ? IsoPalette.Amber : IsoPalette.AlertRed);
                DrawWorldTag(g, onlineState ? "T1 数据终端" : "T1 上传中 68%", cellCenter(7, 3), -102f, IsoPalette.NeonCyan);

                // -----------------------------------------------------------------
                // PASS 5: UI_V2 TACTICAL HUD OVERLAY (1600x900)
                // -----------------------------------------------------------------
                DrawHudOverlay(g, uiV2TexDir, onlineState);

                IsoMath.SavePng(bmp, outPath);
            }
        }

        private class RenderItem
        {
            public Bitmap Sheet;
            public int Col;
            public int Row;
            public int SrcW;
            public int SrcH;
            public float Gx;
            public float Gy;
            public bool IsTall;
            public float SortKey;
            public Action<Graphics> DrawAction;
        }

        private static RenderItem MakeBlock(Bitmap sheet, int col, int row, float gx, float gy)
        {
            return new RenderItem
            {
                Sheet = sheet, Col = col, Row = row, SrcW = 256, SrcH = 256,
                Gx = gx, Gy = gy, IsTall = false, SortKey = gx + gy
            };
        }

        private static RenderItem MakeCustomBlock(Bitmap sheet, int col, int row, float gx, float gy, float sortBias)
        {
            return new RenderItem
            {
                Sheet = sheet, Col = col, Row = row, SrcW = 256, SrcH = 256,
                Gx = gx, Gy = gy, IsTall = false, SortKey = gx + gy + sortBias
            };
        }

        private static RenderItem MakeTallProp(Bitmap sheet, int col, int row, float gx, float gy)
        {
            return new RenderItem
            {
                Sheet = sheet, Col = col, Row = row, SrcW = 256, SrcH = 320,
                Gx = gx, Gy = gy, IsTall = true, SortKey = gx + gy
            };
        }

        private static void DrawFloorCell(Graphics g, Bitmap sheet, int col, int row, PointF c, float tileW, float tileH)
        {
            DrawSheetTile(g, sheet, col, row, 256, 128, c.X - tileW * 0.5f, c.Y - tileH * 0.5f, tileW, tileH);
        }

        private static void DrawConduitCell(Graphics g, Bitmap sheet, int mask, PointF c, float tileW, float tileH)
        {
            DrawSheetTile(g, sheet, mask % 4, mask / 4, 256, 128, c.X - tileW * 0.5f, c.Y - tileH * 0.5f, tileW, tileH);
        }

        private static void DrawSheetTile(Graphics g, Bitmap sheet, int col, int row, int sw, int sh, float dx, float dy, float dw, float dh)
        {
            g.DrawImage(sheet, new RectangleF(dx, dy, dw, dh), new RectangleF(col * sw, row * sh, sw, sh), GraphicsUnit.Pixel);
        }

        private static void DrawIsoVisionCone(Graphics g, PointF origin, PointF pLeft, PointF pRight, bool alert)
        {
            PointF[] cone = new PointF[] { origin, pLeft, pRight };
            Color col = alert ? IsoPalette.AlertRed : IsoPalette.NeonCyan;
            using (LinearGradientBrush br = new LinearGradientBrush(origin, new PointF((pLeft.X + pRight.X) * 0.5f, (pLeft.Y + pRight.Y) * 0.5f),
                IsoMath.WithAlpha(col, alert ? 115 : 85), IsoMath.WithAlpha(col, 15)))
            {
                g.FillPolygon(br, cone);
            }
            using (Pen edge = new Pen(IsoMath.WithAlpha(col, 165), 1.8f))
            {
                edge.DashStyle = DashStyle.Dash;
                g.DrawLine(edge, origin, pLeft);
                g.DrawLine(edge, origin, pRight);
            }
        }

        private static void DrawPixelPlayer(Graphics g, string playerSheetPath, Bitmap shadows, PointF footCenter)
        {
            // Contact shadow under player feet
            g.DrawImage(shadows,
                new RectangleF(footCenter.X - 30f, footCenter.Y - 14f, 60f, 30f),
                new RectangleF(0, 0, 128, 64), GraphicsUnit.Pixel);

            if (!string.IsNullOrEmpty(playerSheetPath) && File.Exists(playerSheetPath))
            {
                using (Bitmap pSheet = new Bitmap(playerSheetPath))
                {
                    int cw = pSheet.Width / 4;
                    int ch = pSheet.Height / 4;
                    // Row 1 Col 1: Diagonal walk down-right / NE-ish stride frame
                    GraphicsState st = g.Save();
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    float drawH = 92f;
                    float drawW = drawH * ((float)cw / ch);
                    g.DrawImage(pSheet,
                        new RectangleF(footCenter.X - drawW * 0.5f, footCenter.Y - drawH + 10f, drawW, drawH),
                        new RectangleF(cw * 1, ch * 0, cw, ch), GraphicsUnit.Pixel);
                    g.Restore(st);
                }
            }
        }

        private static void DrawWorldTag(Graphics g, string text, PointF anchor, float offsetY, Color accent)
        {
            using (Font f = MakeFont(14f))
            {
                SizeF sz = g.MeasureString(text, f);
                float w = sz.Width + 18f;
                float h = 24f;
                float x = anchor.X - w * 0.5f;
                float y = anchor.Y + offsetY;
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(205, 11, 19, 28)))
                    g.FillRectangle(bg, x, y, w, h);
                using (SolidBrush bar = new SolidBrush(accent))
                    g.FillRectangle(bar, x, y, 4f, h);
                using (Pen border = new Pen(IsoMath.WithAlpha(accent, 170), 1.2f))
                    g.DrawRectangle(border, x, y, w, h);
                using (SolidBrush tb = new SolidBrush(IsoPalette.IceWhite))
                    g.DrawString(text, f, tb, x + 9f, y + 4f);
            }
        }

        private static void DrawHudOverlay(Graphics g, string uiV2TexDir, bool onlineState)
        {
            // Load real ui_v2 HUD assets if available, fallback to crisp vector match
            string panelsPath = Path.Combine(uiV2TexDir, "ui_panels.png");
            string hudPath = Path.Combine(uiV2TexDir, "ui_hud.png");
            bool hasUi = File.Exists(panelsPath) && File.Exists(hudPath);

            Bitmap uiPanels = hasUi ? new Bitmap(panelsPath) : null;
            Bitmap uiHud = hasUi ? new Bitmap(hudPath) : null;
            try
            {
                // Top-Left Mission Bar
                if (uiPanels != null)
                {
                    g.DrawImage(uiPanels, new RectangleF(28, 22, 430, 62), new RectangleF(30, 208, 340, 64), GraphicsUnit.Pixel);
                }
                else
                {
                    DrawFallbackPanel(g, 28, 22, 430, 62, IsoPalette.NeonCyan);
                }
                using (Font fTitle = MakeFont(20f))
                using (Font fSub = MakeBodyFont(14f))
                using (SolidBrush cyan = new SolidBrush(IsoPalette.NeonCyan))
                using (SolidBrush white = new SolidBrush(IsoPalette.IceWhite))
                {
                    g.DrawString("第三关 · 隔离作业", fTitle, cyan, 48, 30);
                    g.DrawString(onlineState ? "当前目标：穿过 D1 并切断中继 J1 隔离监控区" : "当前目标：在隔离区内完成 T1 审计记录读取", fSub, white, 48, 56);
                }

                // Top-Right Authorization Token Slots (2 concurrent tokens)
                if (uiPanels != null)
                {
                    g.DrawImage(uiPanels, new RectangleF(1224, 22, 348, 68), new RectangleF(30, 208, 340, 64), GraphicsUnit.Pixel);
                }
                else
                {
                    DrawFallbackPanel(g, 1224, 22, 348, 68, IsoPalette.ElectricBlue);
                }
                if (uiHud != null)
                {
                    // Slot 1: Occupied in onlineState, Empty in isolated
                    RectangleF srcSlot1 = onlineState ? new RectangleF(448, 64, 128, 128) : new RectangleF(128, 64, 128, 128);
                    RectangleF srcSlot2 = new RectangleF(128, 64, 128, 128);
                    g.DrawImage(uiHud, new RectangleF(1244, 30, 52, 52), srcSlot1, GraphicsUnit.Pixel);
                    g.DrawImage(uiHud, new RectangleF(1408, 30, 52, 52), srcSlot2, GraphicsUnit.Pixel);
                }
                using (Font fSlot = MakeFont(15f))
                using (Font fHint = MakeBodyFont(12f))
                using (SolidBrush bBlue = new SolidBrush(IsoPalette.ElectricBlue))
                using (SolidBrush bGray = new SolidBrush(IsoPalette.OfflineGray))
                using (SolidBrush bIce = new SolidBrush(IsoPalette.IceWhite))
                {
                    g.DrawString(onlineState ? "槽 1 · D1 门禁" : "槽 1 · 空闲", fSlot, onlineState ? bBlue : bGray, 1304, 36);
                    g.DrawString(onlineState ? "已授权维持中" : "可分配授权", fHint, bIce, 1304, 58);
                    g.DrawString("槽 2 · 空闲", fSlot, bGray, 1468, 36);
                    g.DrawString("可分配授权", fHint, bIce, 1468, 58);
                }

                // Bottom Event Bar
                if (uiPanels != null)
                {
                    g.DrawImage(uiPanels, new RectangleF(440, 818, 720, 58), new RectangleF(430, 204, 340, 72), GraphicsUnit.Pixel);
                }
                else
                {
                    DrawFallbackPanel(g, 440, 818, 720, 58, onlineState ? IsoPalette.NeonCyan : IsoPalette.Amber);
                }
                using (Font fEv = MakeFont(18f))
                using (SolidBrush evCol = new SolidBrush(onlineState ? IsoPalette.IceWhite : IsoPalette.Amber))
                {
                    string evText = onlineState
                        ? "【联网态预览】D1 已授权开启 · 中继 J1 接通 · 摄像头警报脉冲可沿青色光纤回传"
                        : "【隔离态预览】中继 J1 已断开 · D1 授权结束并关闭 · C1 警报脉冲在琥珀断口处阻断";
                    g.DrawString(evText, fEv, evCol, 470, 836);
                }

                // Bottom-Right Mode Watermark
                using (Font fTag = MakeBodyFont(13f))
                using (SolidBrush muted = new SolidBrush(Color.FromArgb(180, 136, 163, 179)))
                {
                    g.DrawString("iso_v3 · 2:1 Isometric 2.5D Preview (1600×900 · PPU=256)", fTag, muted, 1235, 868);
                }
            }
            finally
            {
                if (uiPanels != null) uiPanels.Dispose();
                if (uiHud != null) uiHud.Dispose();
            }
        }

        private static void DrawFallbackPanel(Graphics g, float x, float y, float w, float h, Color accent)
        {
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(195, 11, 19, 28)))
                g.FillRectangle(bg, x, y, w, h);
            using (Pen border = new Pen(IsoMath.WithAlpha(accent, 180), 1.8f))
                g.DrawRectangle(border, x, y, w, h);
        }

        private static void DrawBoardBackground(Graphics g, int w, int h, string title, string subtitle)
        {
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(255, 14, 20, 29)))
                g.FillRectangle(bg, 0, 0, w, h);
            using (SolidBrush hdr = new SolidBrush(Color.FromArgb(255, 18, 26, 38)))
                g.FillRectangle(hdr, 0, 0, w, 88);
            using (SolidBrush accent = new SolidBrush(IsoPalette.NeonCyan))
                g.FillRectangle(accent, 0, 86, w, 2);
            using (Font ft = MakeFont(30f))
            using (Font fs = MakeBodyFont(15f))
            using (SolidBrush bIce = new SolidBrush(IsoPalette.IceWhite))
            using (SolidBrush bMuted = new SolidBrush(Color.FromArgb(255, 136, 163, 179)))
            {
                g.DrawString(title, ft, bIce, 36, 16);
                g.DrawString(subtitle, fs, bMuted, 38, 56);
            }
        }

        private static void DrawCard(Graphics g, float x, float y, float w, float h, string header)
        {
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(255, 22, 30, 42)))
                g.FillRectangle(bg, x, y, w, h);
            using (Pen p = new Pen(Color.FromArgb(255, 52, 68, 86), 1.5f))
                g.DrawRectangle(p, x, y, w, h);
            using (SolidBrush bar = new SolidBrush(IsoPalette.NeonCyan))
                g.FillRectangle(bar, x, y, 5, 32);
            using (Font fh = MakeFont(17f))
            using (SolidBrush bCyan = new SolidBrush(IsoPalette.NeonCyan))
            {
                g.DrawString(header, fh, bCyan, x + 16, y + 7);
            }
        }

        private static void DrawSubTitle(Graphics g, string text, float x, float y)
        {
            using (Font f = MakeBodyFont(13.5f))
            using (SolidBrush sb = new SolidBrush(IsoPalette.IceWhite))
            {
                g.DrawString(text, f, sb, x, y);
            }
        }

        private static void DrawLabel(Graphics g, string text, float cx, float y, bool centered)
        {
            using (Font f = MakeBodyFont(12.5f))
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(255, 172, 194, 210)))
            {
                if (centered)
                {
                    SizeF sz = g.MeasureString(text, f);
                    g.DrawString(text, f, sb, cx - sz.Width * 0.5f, y);
                }
                else
                {
                    g.DrawString(text, f, sb, cx, y);
                }
            }
        }
    }

    public static class IsoV3EntryPoint
    {
        public static void RunAll(string texDir, string indivDir, string prevDir, string uiV2TexDir, string fontPath, string playerSheetPath)
        {
            IsoPreviewGenerator.InitFont(fontPath);
            IsoEnvGenerator.GenerateAll(texDir, indivDir);
            IsoDeviceGenerator.GenerateAll(texDir, indivDir);
            IsoPreviewGenerator.GenerateAll(texDir, prevDir, uiV2TexDir, playerSheetPath);
        }
    }
}
