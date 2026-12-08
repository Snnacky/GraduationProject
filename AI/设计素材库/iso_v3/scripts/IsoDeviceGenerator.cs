using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace IsoArtV3
{
    public static class IsoDeviceGenerator
    {
        public static readonly string[] DoorStateNames = new string[] { "closed", "half_open", "open", "locked" };
        public static readonly string[] DoorLayerNames = new string[] { "back_frame", "panels", "front_jamb" };
        public static readonly string[] CameraStateNames = new string[] { "active", "paused", "readonly", "alert" };
        public static readonly string[] GatewayStateNames = new string[] { "online", "transmitting", "offline", "alert" };
        public static readonly string[] RelayStateNames = new string[] { "connected", "disconnected" };
        public static readonly string[] ControllerStateNames = new string[] { "standby", "receiving", "alert", "offline" };
        public static readonly string[] MaintStateNames = new string[] { "idle", "connected", "registering", "offline" };
        public static readonly string[] DataStateNames = new string[] { "waiting", "uploading", "completed", "unpowered" };
        public static readonly string[] ExitStateNames = new string[] { "inactive", "active" };
        public static readonly string[] PropNames = new string[]
        {
            "iso_prop_server_rack_se",
            "iso_prop_server_rack_sw",
            "iso_prop_server_rack_alert_se",
            "iso_prop_server_rack_offline_sw",
            "iso_prop_power_cabinet_se",
            "iso_prop_power_cabinet_sw",
            "iso_prop_junction_box_se",
            "iso_prop_cable_crate_sw"
        };

        public static void GenerateAll(string texDir, string indivDir)
        {
            GenerateDoors(texDir, Path.Combine(indivDir, "06_doors"));
            GenerateCameras(texDir, Path.Combine(indivDir, "07_devices"));
            GenerateGateways(texDir, Path.Combine(indivDir, "07_devices"));
            GenerateRelays(texDir, Path.Combine(indivDir, "07_devices"));
            GenerateControllers(texDir, Path.Combine(indivDir, "07_devices"));
            GenerateMaintenanceTerminals(texDir, Path.Combine(indivDir, "07_devices"));
            GenerateDataTerminals(texDir, Path.Combine(indivDir, "07_devices"));
            GenerateExitCheckpoints(texDir, Path.Combine(indivDir, "07_devices"));
            GenerateProps(texDir, Path.Combine(indivDir, "08_props"));
        }

        // =========================================================================
        // 1. SECURITY DOORS (Composite + 3-Layer Depth-Sorting Sheets, Dual-Axis)
        // =========================================================================
        private static void GenerateDoors(string texDir, string indivDir)
        {
            using (Bitmap sheetComp = IsoMath.CreateCanvas(1024, 512))
            using (Bitmap sheetNesw = IsoMath.CreateCanvas(1024, 768))
            using (Bitmap sheetNwse = IsoMath.CreateCanvas(1024, 768))
            {
                for (int state = 0; state < 4; state++)
                {
                    // NE-SW Axis
                    using (Bitmap l0 = RenderDoorLayer(true, state, 0))
                    using (Bitmap l1 = RenderDoorLayer(true, state, 1))
                    using (Bitmap l2 = RenderDoorLayer(true, state, 2))
                    using (Bitmap comp = CompositeLayers(l0, l1, l2))
                    {
                        IsoMath.BlitCell(sheetComp, comp, state, 0, 256, 256);
                        IsoMath.BlitCell(sheetNesw, l0, state, 0, 256, 256);
                        IsoMath.BlitCell(sheetNesw, l1, state, 1, 256, 256);
                        IsoMath.BlitCell(sheetNesw, l2, state, 2, 256, 256);
                        IsoMath.SavePng(comp, Path.Combine(indivDir, "iso_door_nesw_" + DoorStateNames[state] + ".png"));
                        IsoMath.SavePng(l0, Path.Combine(indivDir, "iso_door_nesw_" + DoorStateNames[state] + "_" + DoorLayerNames[0] + ".png"));
                        IsoMath.SavePng(l1, Path.Combine(indivDir, "iso_door_nesw_" + DoorStateNames[state] + "_" + DoorLayerNames[1] + ".png"));
                        IsoMath.SavePng(l2, Path.Combine(indivDir, "iso_door_nesw_" + DoorStateNames[state] + "_" + DoorLayerNames[2] + ".png"));
                    }

                    // NW-SE Axis
                    using (Bitmap l0 = RenderDoorLayer(false, state, 0))
                    using (Bitmap l1 = RenderDoorLayer(false, state, 1))
                    using (Bitmap l2 = RenderDoorLayer(false, state, 2))
                    using (Bitmap comp = CompositeLayers(l0, l1, l2))
                    {
                        IsoMath.BlitCell(sheetComp, comp, state, 1, 256, 256);
                        IsoMath.BlitCell(sheetNwse, l0, state, 0, 256, 256);
                        IsoMath.BlitCell(sheetNwse, l1, state, 1, 256, 256);
                        IsoMath.BlitCell(sheetNwse, l2, state, 2, 256, 256);
                        IsoMath.SavePng(comp, Path.Combine(indivDir, "iso_door_nwse_" + DoorStateNames[state] + ".png"));
                        IsoMath.SavePng(l0, Path.Combine(indivDir, "iso_door_nwse_" + DoorStateNames[state] + "_" + DoorLayerNames[0] + ".png"));
                        IsoMath.SavePng(l1, Path.Combine(indivDir, "iso_door_nwse_" + DoorStateNames[state] + "_" + DoorLayerNames[1] + ".png"));
                        IsoMath.SavePng(l2, Path.Combine(indivDir, "iso_door_nwse_" + DoorStateNames[state] + "_" + DoorLayerNames[2] + ".png"));
                    }
                }

                IsoMath.SavePng(sheetComp, Path.Combine(texDir, "iso_door_composite.png"));
                IsoMath.SavePng(sheetNesw, Path.Combine(texDir, "iso_door_nesw_layers.png"));
                IsoMath.SavePng(sheetNwse, Path.Combine(texDir, "iso_door_nwse_layers.png"));
            }
        }

        private static Bitmap CompositeLayers(Bitmap l0, Bitmap l1, Bitmap l2)
        {
            Bitmap dst = IsoMath.CreateCanvas(256, 256);
            using (Graphics g = Graphics.FromImage(dst))
            {
                IsoMath.ConfigureGraphics(g);
                g.DrawImageUnscaled(l0, 0, 0);
                g.DrawImageUnscaled(l1, 0, 0);
                g.DrawImageUnscaled(l2, 0, 0);
            }
            return dst;
        }

        /// <summary>
        /// Renders one depth-sorting layer of a 1x1 isometric armored security door.
        /// isNesw=true: spans NE-SW wall (b in [0.14,0.86], a in [0,1]); passageway is NW<->SE.
        /// isNesw=false: spans NW-SE wall (a in [0.14,0.86], b in [0,1]); passageway is NE<->SW.
        /// state: 0=Closed, 1=HalfOpen, 2=Open, 3=Locked.
        /// layer: 0=BackJamb+FloorTrack+Lintel, 1=SlidingPanels, 2=FrontJamb.
        /// </summary>
        public static Bitmap RenderDoorLayer(bool isNesw, int state, int layer)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 256);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                const float cx = 128f;
                const float baseY = 256f;
                const float wLo = 0.14f;
                const float wHi = 0.86f;
                const float zTop = 128f;
                const float zLintel = 98f;

                Color ledColor = state == 3 ? IsoPalette.AlertRed
                               : state == 2 ? IsoPalette.ElectricBlue
                               : IsoPalette.NeonCyan;
                Color ledCore = state == 3 ? IsoPalette.PulseCore
                              : state == 2 ? IsoPalette.BlueCore
                              : IsoPalette.CyanCore;

                if (layer == 0) // Back Jamb + Floor Track + Overhead Lintel
                {
                    // Floor threshold track plate
                    if (isNesw)
                    {
                        IsoMath.DrawIsoBox(g, cx, baseY, 0.16f, 0.84f, 0.30f, 0.70f, 0f, 4f,
                            IsoPalette.ConduitShell, IsoPalette.MetalSE, IsoPalette.ConduitRim, false, 1.0f, false);
                        // Recessed groove line
                        using (Pen tr = new Pen(IsoPalette.MetalRecess, 2.2f))
                        {
                            g.DrawLine(tr, IsoMath.Project(cx, baseY, 0.20f, 0.50f, 4.5f), IsoMath.Project(cx, baseY, 0.80f, 0.50f, 4.5f));
                        }
                        // Far-NE Jamb Post (a: 0.78..1.00)
                        IsoMath.DrawIsoBox(g, cx, baseY, 0.78f, 1.00f, wLo, wHi, 0f, zTop,
                            IsoPalette.WallTop, IsoPalette.MetalSW, IsoPalette.WallTopRimLight, true, 1.5f, false);
                        // Overhead Lintel Beam spanning cleanly from FrontJamb inner edge (0.22) to FarJamb (1.00)
                        IsoMath.DrawIsoBox(g, cx, baseY, 0.22f, 1.00f, wLo, wHi, zLintel, zTop,
                            IsoPalette.WallTop, IsoPalette.MetalSW, IsoPalette.WallTopRimLight, false, 1.5f, true);
                        // Glowing status strip on SE face of lintel
                        DrawDoorLintelStrip(g, cx, baseY, true, zLintel + 7f, zTop - 7f, ledColor, ledCore);
                    }
                    else
                    {
                        IsoMath.DrawIsoBox(g, cx, baseY, 0.30f, 0.70f, 0.16f, 0.84f, 0f, 4f,
                            IsoPalette.ConduitShell, IsoPalette.MetalSW, IsoPalette.ConduitRim, false, 1.0f, false);
                        using (Pen tr = new Pen(IsoPalette.MetalRecess, 2.2f))
                        {
                            g.DrawLine(tr, IsoMath.Project(cx, baseY, 0.50f, 0.20f, 4.5f), IsoMath.Project(cx, baseY, 0.50f, 0.80f, 4.5f));
                        }
                        // Far-NW Jamb Post (b: 0.78..1.00)
                        IsoMath.DrawIsoBox(g, cx, baseY, wLo, wHi, 0.78f, 1.00f, 0f, zTop,
                            IsoPalette.WallTop, IsoPalette.MetalSW, IsoPalette.WallTopRimLight, true, 1.5f, false);
                        // Overhead Lintel Beam spanning cleanly from FrontJamb inner edge (0.22) to FarJamb (1.00)
                        IsoMath.DrawIsoBox(g, cx, baseY, wLo, wHi, 0.22f, 1.00f, zLintel, zTop,
                            IsoPalette.WallTop, IsoPalette.MetalSW, IsoPalette.WallTopRimLight, false, 1.5f, true);
                        // Glowing status strip on bright SW face of lintel
                        DrawDoorLintelStrip(g, cx, baseY, false, zLintel + 7f, zTop - 7f, ledColor, ledCore);
                    }
                }
                else if (layer == 1) // Sliding Armored Door Panels
                {
                    if (state == 2) // Open: only glowing recessed edge seals inside jambs
                    {
                        if (isNesw)
                        {
                            IsoMath.DrawIsoBox(g, cx, baseY, 0.74f, 0.79f, 0.36f, 0.64f, 4f, zLintel,
                                IsoPalette.MetalTop, IsoPalette.MetalSW, ledColor, false, 1.0f, false);
                            IsoMath.DrawIsoBox(g, cx, baseY, 0.21f, 0.26f, 0.36f, 0.64f, 4f, zLintel,
                                IsoPalette.MetalTop, IsoPalette.MetalSW, ledColor, false, 1.0f, false);
                        }
                        else
                        {
                            IsoMath.DrawIsoBox(g, cx, baseY, 0.36f, 0.64f, 0.74f, 0.79f, 4f, zLintel,
                                IsoPalette.MetalTop, IsoPalette.MetalSW, ledColor, false, 1.0f, false);
                            IsoMath.DrawIsoBox(g, cx, baseY, 0.36f, 0.64f, 0.21f, 0.26f, 4f, zLintel,
                                IsoPalette.MetalTop, IsoPalette.MetalSW, ledColor, false, 1.0f, false);
                        }
                    }
                    else
                    {
                        // Closed (0), HalfOpen (1), Locked (3)
                        float gapHalf = (state == 1) ? 0.16f : 0.008f;
                        float farMin = 0.50f + gapHalf;
                        float farMax = 0.80f;
                        float nearMin = 0.20f;
                        float nearMax = 0.50f - gapHalf;
                        Color panelCol = state == 3 ? IsoMath.LerpColor(IsoPalette.MetalSW, IsoPalette.AlertRedDark, 0.22f) : IsoPalette.MetalSW;

                        if (isNesw)
                        {
                            // Far leaf first (painter's order)
                            IsoMath.DrawIsoBox(g, cx, baseY, farMin, farMax, 0.36f, 0.64f, 3f, zLintel,
                                IsoPalette.MetalTop, panelCol, IsoPalette.BoltSilver, true, 1.3f, false);
                            DrawDoorPanelFace(g, cx, baseY, true, farMin, farMax, 0.36f, 3f, zLintel, state, true);
                            // Near leaf
                            IsoMath.DrawIsoBox(g, cx, baseY, nearMin, nearMax, 0.36f, 0.64f, 3f, zLintel,
                                IsoPalette.MetalTop, panelCol, IsoPalette.BoltSilver, true, 1.3f, false);
                            DrawDoorPanelFace(g, cx, baseY, true, nearMin, nearMax, 0.36f, 3f, zLintel, state, false);
                        }
                        else
                        {
                            // Far leaf first (higher b)
                            IsoMath.DrawIsoBox(g, cx, baseY, 0.36f, 0.64f, farMin, farMax, 3f, zLintel,
                                IsoPalette.MetalTop, panelCol, IsoPalette.BoltSilver, true, 1.3f, false);
                            DrawDoorPanelFace(g, cx, baseY, false, farMin, farMax, 0.36f, 3f, zLintel, state, true);
                            // Near leaf
                            IsoMath.DrawIsoBox(g, cx, baseY, 0.36f, 0.64f, nearMin, nearMax, 3f, zLintel,
                                IsoPalette.MetalTop, panelCol, IsoPalette.BoltSilver, true, 1.3f, false);
                            DrawDoorPanelFace(g, cx, baseY, false, nearMin, nearMax, 0.36f, 3f, zLintel, state, false);
                        }
                    }
                }
                else if (layer == 2) // Front Jamb Post (occludes player walking through doorway!)
                {
                    if (isNesw)
                    {
                        // Near-SW Jamb Post (a: 0.00..0.22, full height to butt cleanly against lintel)
                        IsoMath.DrawIsoBox(g, cx, baseY, 0.00f, 0.22f, wLo, wHi, 0f, zTop,
                            IsoPalette.WallTop, IsoPalette.MetalSW, IsoPalette.WallTopRimLight, true, 1.5f, false);
                        // Small vertical status keypad on SE face of front jamb
                        DrawDoorJambReader(g, cx, baseY, true, ledColor, ledCore);
                    }
                    else
                    {
                        // Near-SE Jamb Post (b: 0.00..0.22, full height to butt cleanly against lintel)
                        IsoMath.DrawIsoBox(g, cx, baseY, wLo, wHi, 0.00f, 0.22f, 0f, zTop,
                            IsoPalette.WallTop, IsoPalette.MetalSW, IsoPalette.WallTopRimLight, true, 1.5f, false);
                        // Small vertical status keypad on SW face of front jamb
                        DrawDoorJambReader(g, cx, baseY, false, ledColor, ledCore);
                    }
                }
            }
            return bmp;
        }

        private static void DrawDoorLintelStrip(Graphics g, float cx, float baseY, bool isNesw, float z0, float z1, Color ledColor, Color ledCore)
        {
            GraphicsState st = g.Save();
            using (Matrix m = isNesw
                ? IsoMath.MakeSeFaceMatrix(cx, baseY, 0.25f, 0.86f, 0.14f, z0, z1, 160f, 32f)
                : IsoMath.MakeSwFaceMatrix(cx, baseY, 0.14f, 0.25f, 0.86f, z0, z1, 160f, 32f))
            {
                g.Transform = m;
                using (SolidBrush housing = new SolidBrush(IsoPalette.MetalRecess))
                {
                    g.FillRectangle(housing, 6f, 4f, 148f, 24f);
                }
                Color cGlow = isNesw ? IsoMath.ScaleColor(ledColor, 0.85f) : ledColor;
                IsoMath.DrawGlowLine(g, new PointF(20f, 16f), new PointF(140f, 16f), 5.5f, cGlow, ledCore);
                using (SolidBrush rivet = new SolidBrush(IsoPalette.BoltSilver))
                {
                    g.FillRectangle(rivet, 10f, 12f, 6f, 8f);
                    g.FillRectangle(rivet, 144f, 12f, 6f, 8f);
                }
            }
            g.Restore(st);
        }

        private static void DrawDoorPanelFace(Graphics g, float cx, float baseY, bool isNesw, float pMin, float pMax, float faceCoord, float z0, float z1, int state, bool isFarLeaf)
        {
            if (pMax - pMin < 0.08f) return;
            GraphicsState st = g.Save();
            using (Matrix m = isNesw
                ? IsoMath.MakeSeFaceMatrix(cx, baseY, pMin, pMax, faceCoord, z0, z1, 100f, 160f)
                : IsoMath.MakeSwFaceMatrix(cx, baseY, faceCoord, pMin, pMax, z0, z1, 100f, 160f))
            {
                g.Transform = m;
                float mul = isNesw ? 0.78f : 1.0f;
                // Recessed armor inset panel
                using (SolidBrush rec = new SolidBrush(IsoMath.ScaleColor(IsoPalette.MetalDark, mul)))
                {
                    g.FillRectangle(rec, 12f, 14f, 76f, 132f);
                }
                using (SolidBrush plate = new SolidBrush(IsoMath.ScaleColor(IsoPalette.MetalSW, mul * 0.92f)))
                {
                    g.FillRectangle(plate, 18f, 22f, 64f, 52f);
                    g.FillRectangle(plate, 18f, 84f, 64f, 54f);
                }
                // Yellow/black industrial caution stripe near meeting edge
                float stripX = isFarLeaf ? 12f : 74f;
                IsoMath.DrawHazardStripes(g, new RectangleF(stripX, 24f, 14f, 112f), 11f,
                    IsoMath.ScaleColor(IsoPalette.Amber, mul), IsoPalette.MetalRecess);

                // Status lock bar across center
                Color lockCol = state == 3 ? IsoPalette.AlertRed : (state == 0 ? IsoPalette.Amber : IsoPalette.NeonCyan);
                Color lockCore = state == 3 ? IsoPalette.PulseCore : IsoPalette.IceWhite;
                IsoMath.DrawGlowLine(g, new PointF(22f, 79f), new PointF(78f, 79f), 4f, IsoMath.ScaleColor(lockCol, mul), lockCore);
            }
            g.Restore(st);
        }

        private static void DrawDoorJambReader(Graphics g, float cx, float baseY, bool isNesw, Color ledColor, Color ledCore)
        {
            GraphicsState st = g.Save();
            using (Matrix m = isNesw
                ? IsoMath.MakeSeFaceMatrix(cx, baseY, 0.04f, 0.19f, 0.14f, 44f, 82f, 48f, 96f)
                : IsoMath.MakeSwFaceMatrix(cx, baseY, 0.14f, 0.04f, 0.19f, 44f, 82f, 48f, 96f))
            {
                g.Transform = m;
                using (SolidBrush bg = new SolidBrush(IsoPalette.MetalRecess))
                {
                    g.FillRectangle(bg, 6f, 6f, 36f, 84f);
                }
                using (SolidBrush pad = new SolidBrush(IsoPalette.ConduitShell))
                {
                    g.FillRectangle(pad, 10f, 12f, 28f, 72f);
                }
                IsoMath.DrawGlowLed(g, 24f, 28f, 6f, ledColor, ledCore, true);
                using (SolidBrush key = new SolidBrush(IsoPalette.BoltSilver))
                {
                    for (int r = 0; r < 3; r++)
                        for (int c = 0; c < 2; c++)
                            g.FillRectangle(key, 14f + c * 11f, 46f + r * 11f, 7f, 6f);
                }
            }
            g.Restore(st);
        }

        // =========================================================================
        // 2. SECURITY CAMERA (1024x512, 4x2 of 256x256, Dual-Axis Wall-Mounted)
        // =========================================================================
        private static void GenerateCameras(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(1024, 512))
            {
                for (int dir = 0; dir < 2; dir++)
                {
                    bool facingSE = (dir == 0);
                    string dirTag = facingSE ? "se" : "sw";
                    for (int st = 0; st < 4; st++)
                    {
                        using (Bitmap cell = RenderCamera(facingSE, st))
                        {
                            IsoMath.BlitCell(sheet, cell, st, dir, 256, 256);
                            IsoMath.SavePng(cell, Path.Combine(indivDir, "iso_camera_" + dirTag + "_" + CameraStateNames[st] + ".png"));
                        }
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_camera.png"));
            }
        }

        public static Bitmap RenderCamera(bool facingSE, int state)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 256);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                const float cx = 128f;
                const float baseY = 256f;

                // Subtle projected floor shadow directly beneath elevated camera
                IsoMath.DrawSoftEllipseShadow(g, cx + (facingSE ? 10f : -10f), baseY - 64f, 26f, 13f, 70);

                Color lensCol = state == 1 ? IsoPalette.OfflineGray
                              : state == 3 ? IsoPalette.AlertRed
                              : IsoPalette.NeonCyan;
                Color lensCore = state == 1 ? IsoPalette.MetalLight
                               : state == 3 ? IsoPalette.PulseCore
                               : IsoPalette.CyanCore;
                Color ledCol = state == 0 ? IsoPalette.Amber
                             : state == 1 ? IsoPalette.ElectricBlue
                             : state == 2 ? IsoPalette.Amber
                             : IsoPalette.AlertRed;

                if (facingSE)
                {
                    // Mounted on NW wall (b=0.78..0.90), arm extending SE toward lower-right
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.34f, 0.66f, 0.78f, 0.90f, 76f, 118f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, false, 1.4f, false);
                    // Pivot arm
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.44f, 0.56f, 0.56f, 0.80f, 88f, 102f,
                        IsoPalette.ConduitShell, IsoPalette.MetalSE, IsoPalette.ConduitRim, false, 1.2f, false);
                    // Armored camera turret body
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.30f, 0.70f, 0.24f, 0.62f, 66f, 104f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, true, 1.5f, true);
                    // Lens bezel & optical dome on SE front face (b=0.24)
                    GraphicsState st = g.Save();
                    using (Matrix m = IsoMath.MakeSeFaceMatrix(cx, baseY, 0.32f, 0.68f, 0.24f, 66f, 104f, 100f, 100f))
                    {
                        g.Transform = m;
                        DrawCameraFrontFace2D(g, lensCol, lensCore, ledCol, state == 1, state == 2, false);
                    }
                    g.Restore(st);
                    // Side tech stripe on bright SW flank
                    GraphicsState stFlank = g.Save();
                    using (Matrix mf = IsoMath.MakeSwFaceMatrix(cx, baseY, 0.30f, 0.24f, 0.62f, 66f, 104f, 100f, 100f))
                    {
                        g.Transform = mf;
                        DrawCameraFlank2D(g, ledCol, state == 2, true);
                    }
                    g.Restore(stFlank);
                }
                else
                {
                    // Mounted on NE wall (a=0.78..0.90), arm extending SW toward lower-left
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.78f, 0.90f, 0.34f, 0.66f, 76f, 118f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, false, 1.4f, false);
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.56f, 0.80f, 0.44f, 0.56f, 88f, 102f,
                        IsoPalette.ConduitShell, IsoPalette.MetalSW, IsoPalette.ConduitRim, false, 1.2f, false);
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.24f, 0.62f, 0.30f, 0.70f, 66f, 104f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, true, 1.5f, true);
                    // Lens on bright SW front face (a=0.24)
                    GraphicsState st = g.Save();
                    using (Matrix m = IsoMath.MakeSwFaceMatrix(cx, baseY, 0.24f, 0.32f, 0.68f, 66f, 104f, 100f, 100f))
                    {
                        g.Transform = m;
                        DrawCameraFrontFace2D(g, lensCol, lensCore, ledCol, state == 1, state == 2, true);
                    }
                    g.Restore(st);
                    // Flank on dark SE side
                    GraphicsState stFlank = g.Save();
                    using (Matrix mf = IsoMath.MakeSeFaceMatrix(cx, baseY, 0.24f, 0.62f, 0.30f, 66f, 104f, 100f, 100f))
                    {
                        g.Transform = mf;
                        DrawCameraFlank2D(g, ledCol, state == 2, false);
                    }
                    g.Restore(stFlank);
                }

                // Floating ReadOnly Amber Lock Emblem on top edge for unmistakable gameplay readability!
                if (state == 2)
                {
                    DrawReadOnlyBadgeOverlay(g, cx, baseY - 172f);
                }
            }
            return bmp;
        }

        private static void DrawCameraFrontFace2D(Graphics g, Color lensCol, Color lensCore, Color ledCol, bool paused, bool readOnly, bool isBright)
        {
            using (SolidBrush bg = new SolidBrush(IsoPalette.MetalRecess))
            {
                g.FillRectangle(bg, 10f, 12f, 80f, 76f);
            }
            // Outer optical lens barrel
            using (SolidBrush barrel = new SolidBrush(IsoPalette.ConduitShell))
            {
                g.FillEllipse(barrel, 18f, 18f, 64f, 64f);
            }
            using (Pen rim = new Pen(IsoPalette.BoltSilver, 3f))
            {
                g.DrawEllipse(rim, 18f, 18f, 64f, 64f);
            }
            // Inner glowing lens glass
            IsoMath.DrawGlowLed(g, 50f, 50f, 20f, lensCol, lensCore, !paused);
            if (!paused)
            {
                using (SolidBrush spec = new SolidBrush(IsoMath.WithAlpha(Color.White, 220)))
                {
                    g.FillEllipse(spec, 36f, 36f, 9f, 9f);
                }
            }
            // Corner status LED
            IsoMath.DrawGlowLed(g, 82f, 20f, 6f, ledCol, IsoPalette.IceWhite, true);
        }

        private static void DrawCameraFlank2D(Graphics g, Color ledCol, bool readOnly, bool isBright)
        {
            float mul = isBright ? 1.0f : 0.72f;
            using (SolidBrush vent = new SolidBrush(IsoPalette.MetalRecess))
            {
                g.FillRectangle(vent, 18f, 32f, 54f, 10f);
                g.FillRectangle(vent, 18f, 50f, 54f, 10f);
            }
            using (SolidBrush stripe = new SolidBrush(IsoMath.ScaleColor(ledCol, mul)))
            {
                g.FillRectangle(stripe, 14f, 72f, 72f, 10f);
            }
        }

        private static void DrawReadOnlyBadgeOverlay(Graphics g, float x, float y)
        {
            RectangleF box = new RectangleF(x - 16f, y - 16f, 32f, 32f);
            using (SolidBrush bg = new SolidBrush(IsoPalette.Amber))
            {
                g.FillRectangle(bg, box);
            }
            using (Pen rim = new Pen(IsoPalette.MetalRecess, 2.5f))
            {
                g.DrawRectangle(rim, box.X, box.Y, box.Width, box.Height);
            }
            // Crisp padlock icon
            using (Pen shackle = new Pen(IsoPalette.MetalRecess, 3.2f))
            {
                g.DrawArc(shackle, x - 6f, y - 11f, 12f, 12f, 180, 180);
            }
            using (SolidBrush body = new SolidBrush(IsoPalette.MetalRecess))
            {
                g.FillRectangle(body, x - 8f, y - 3f, 16f, 13f);
            }
            using (SolidBrush keyhole = new SolidBrush(IsoPalette.Amber))
            {
                g.FillEllipse(keyhole, x - 2f, y + 1f, 4f, 4f);
            }
        }

        // =========================================================================
        // 3. NETWORK GATEWAY (1024x512, 4x2 of 256x256, Dual-Axis)
        // =========================================================================
        private static void GenerateGateways(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(1024, 512))
            {
                for (int dir = 0; dir < 2; dir++)
                {
                    bool facingSE = (dir == 0);
                    string dirTag = facingSE ? "se" : "sw";
                    for (int st = 0; st < 4; st++)
                    {
                        using (Bitmap cell = RenderGateway(facingSE, st))
                        {
                            IsoMath.BlitCell(sheet, cell, st, dir, 256, 256);
                            IsoMath.SavePng(cell, Path.Combine(indivDir, "iso_gateway_" + dirTag + "_" + GatewayStateNames[st] + ".png"));
                        }
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_gateway.png"));
            }
        }

        public static Bitmap RenderGateway(bool facingSE, int state)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 256);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                const float cx = 128f;
                const float baseY = 256f;

                float a0 = facingSE ? 0.12f : 0.22f;
                float a1 = facingSE ? 0.88f : 0.78f;
                float b0 = facingSE ? 0.22f : 0.12f;
                float b1 = facingSE ? 0.78f : 0.88f;

                IsoMath.DrawFloorContactShadow(g, cx, baseY, a0 - 0.06f, a1 + 0.06f, b0 - 0.06f, b1 + 0.06f, 125);
                // Heavy armored chassis
                IsoMath.DrawIsoBox(g, cx, baseY, a0, a1, b0, b1, 0f, 70f,
                    IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, true, 1.5f, true);
                // Top heat-sink fins
                IsoMath.DrawIsoBox(g, cx, baseY, a0 + 0.08f, a1 - 0.08f, b0 + 0.08f, b1 - 0.08f, 70f, 78f,
                    IsoPalette.ConduitShell, IsoPalette.MetalSE, IsoPalette.WallTopRimLight, false, 1.1f, false);

                Color sigCol = state == 0 ? IsoPalette.NeonCyan
                             : state == 1 ? IsoPalette.ElectricBlue
                             : state == 2 ? IsoPalette.OfflineGray
                             : IsoPalette.AlertRed;
                Color scrBg = state == 2 ? IsoPalette.ScreenBgOff
                            : state == 3 ? IsoPalette.ScreenBgRed
                            : state == 1 ? IsoPalette.ScreenBgBlue
                            : IsoPalette.ScreenBgCyan;
                bool active = (state != 2);

                // Front control & network ports face
                GraphicsState st = g.Save();
                using (Matrix m = facingSE
                    ? IsoMath.MakeSeFaceMatrix(cx, baseY, a0 + 0.04f, a1 - 0.04f, b0, 6f, 66f, 160f, 100f)
                    : IsoMath.MakeSwFaceMatrix(cx, baseY, a0, b0 + 0.04f, b1 - 0.04f, 6f, 66f, 160f, 100f))
                {
                    g.Transform = m;
                    // Upper topology screen
                    using (SolidBrush bezel = new SolidBrush(IsoPalette.MetalRecess))
                        g.FillRectangle(bezel, 18f, 8f, 124f, 48f);
                    using (SolidBrush bg = new SolidBrush(scrBg))
                        g.FillRectangle(bg, 23f, 12f, 114f, 40f);
                    // Crisp network tree emblem
                    using (Pen pTree = new Pen(sigCol, 4f))
                    {
                        g.DrawLine(pTree, 80f, 22f, 80f, 34f);
                        g.DrawLine(pTree, 46f, 34f, 114f, 34f);
                        g.DrawLine(pTree, 46f, 34f, 46f, 44f);
                        g.DrawLine(pTree, 114f, 34f, 114f, 44f);
                    }
                    using (SolidBrush nodeB = new SolidBrush(active ? sigCol : IsoPalette.OfflineGray))
                    {
                        g.FillRectangle(nodeB, 72f, 16f, 16f, 10f);
                        g.FillRectangle(nodeB, 38f, 39f, 16f, 9f);
                        g.FillRectangle(nodeB, 106f, 39f, 16f, 9f);
                    }

                    // Lower 4 illuminated fiber sockets
                    for (int k = 0; k < 4; k++)
                    {
                        float px = 14f + k * 28f;
                        using (SolidBrush sock = new SolidBrush(IsoPalette.MetalRecess))
                            g.FillRectangle(sock, px, 66f, 22f, 22f);
                        using (SolidBrush inner = new SolidBrush(active ? sigCol : IsoPalette.FiberOffline))
                            g.FillRectangle(inner, px + 4f, 72f, 14f, 12f);
                    }
                    // Amber power LEDs on right
                    IsoMath.DrawGlowLed(g, 138f, 72f, 4f, IsoPalette.Amber, IsoPalette.IceWhite, active);
                    IsoMath.DrawGlowLed(g, 138f, 84f, 4f, sigCol, IsoPalette.IceWhite, active);
                }
                g.Restore(st);
            }
            return bmp;
        }

        // =========================================================================
        // 4. NETWORK RELAY (1024x256, 4x1 of 256x256, Dual-Axis Connected/Cut)
        // =========================================================================
        private static void GenerateRelays(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(1024, 256))
            {
                for (int dir = 0; dir < 2; dir++)
                {
                    bool facingSE = (dir == 0);
                    string dirTag = facingSE ? "se" : "sw";
                    for (int st = 0; st < 2; st++)
                    {
                        using (Bitmap cell = RenderRelay(facingSE, st == 0))
                        {
                            IsoMath.BlitCell(sheet, cell, dir * 2 + st, 0, 256, 256);
                            IsoMath.SavePng(cell, Path.Combine(indivDir, "iso_relay_" + dirTag + "_" + RelayStateNames[st] + ".png"));
                        }
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_relay.png"));
            }
        }

        public static Bitmap RenderRelay(bool facingSE, bool connected)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 256);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                const float cx = 128f;
                const float baseY = 256f;

                IsoMath.DrawFloorContactShadow(g, cx, baseY, 0.14f, 0.86f, 0.14f, 0.86f, 125);
                // Pedestal base
                IsoMath.DrawIsoBox(g, cx, baseY, 0.18f, 0.82f, 0.18f, 0.82f, 0f, 18f,
                    IsoPalette.ConduitShell, IsoPalette.MetalSE, IsoPalette.ConduitRim, true, 1.4f, false);
                // Main switch housing
                IsoMath.DrawIsoBox(g, cx, baseY, 0.22f, 0.78f, 0.22f, 0.78f, 18f, 84f,
                    IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, false, 1.5f, true);

                // Top status beacon bar
                Color barCol = connected ? IsoPalette.NeonCyan : IsoPalette.Amber;
                IsoMath.DrawIsoBox(g, cx, baseY, 0.34f, 0.66f, 0.34f, 0.66f, 84f, 92f,
                    barCol, barCol, IsoPalette.IceWhite, false, 1.1f, false);

                // Front switch face with chunky amber knife lever + twin glowing/dark ports
                GraphicsState st = g.Save();
                using (Matrix m = facingSE
                    ? IsoMath.MakeSeFaceMatrix(cx, baseY, 0.24f, 0.76f, 0.22f, 20f, 82f, 120f, 120f)
                    : IsoMath.MakeSwFaceMatrix(cx, baseY, 0.22f, 0.24f, 0.76f, 20f, 82f, 120f, 120f))
                {
                    g.Transform = m;
                    // Recessed switch plate
                    using (SolidBrush plate = new SolidBrush(IsoPalette.MetalDark))
                        g.FillRectangle(plate, 8f, 10f, 104f, 100f);

                    // Left & Right fiber terminal ports
                    DrawRelayPort2D(g, 14f, 44f, connected);
                    DrawRelayPort2D(g, 82f, 44f, connected);

                    // Top dual LEDs
                    IsoMath.DrawGlowLed(g, 40f, 22f, 5.5f, IsoPalette.NeonCyan, IsoPalette.CyanCore, connected);
                    IsoMath.DrawGlowLed(g, 80f, 22f, 5.5f, IsoPalette.Amber, IsoPalette.IceWhite, !connected);

                    // Center lever track
                    using (SolidBrush track = new SolidBrush(IsoPalette.MetalRecess))
                        g.FillRectangle(track, 46f, 34f, 28f, 64f);
                    using (Pen pTrack = new Pen(IsoPalette.ConduitRim, 2.5f))
                        g.DrawRectangle(pTrack, 46f, 34f, 28f, 64f);

                    // High-contrast Amber Lever Handle (UP = Connected, DOWN = Disconnected)
                    float leverY = connected ? 38f : 68f;
                    using (SolidBrush shaft = new SolidBrush(IsoPalette.BoltSilver))
                        g.FillRectangle(shaft, 56f, connected ? 56f : 44f, 8f, 24f);
                    using (SolidBrush handle = new SolidBrush(IsoPalette.Amber))
                        g.FillRectangle(handle, 49f, leverY, 22f, 22f);
                    using (SolidBrush hi = new SolidBrush(IsoPalette.IceWhite))
                        g.FillRectangle(hi, 52f, leverY + 3f, 16f, 5f);
                    using (Pen pLev = new Pen(IsoPalette.MetalRecess, 2f))
                        g.DrawRectangle(pLev, 49f, leverY, 22f, 22f);

                    // Bottom isolation hazard stripe when disconnected
                    if (!connected)
                    {
                        IsoMath.DrawHazardStripes(g, new RectangleF(14f, 96f, 92f, 11f), 10f, IsoPalette.Amber, IsoPalette.MetalRecess);
                    }
                }
                g.Restore(st);
            }
            return bmp;
        }

        private static void DrawRelayPort2D(Graphics g, float x, float y, bool connected)
        {
            using (SolidBrush box = new SolidBrush(IsoPalette.ConduitShell))
                g.FillRectangle(box, x, y, 24f, 32f);
            using (SolidBrush pit = new SolidBrush(IsoPalette.MetalRecess))
                g.FillRectangle(pit, x + 4f, y + 6f, 16f, 20f);
            Color c = connected ? IsoPalette.NeonCyan : IsoPalette.FiberOffline;
            using (SolidBrush bar = new SolidBrush(c))
            {
                g.FillRectangle(bar, x + 6f, y + 10f, 3f, 12f);
                g.FillRectangle(bar, x + 11f, y + 10f, 3f, 12f);
                g.FillRectangle(bar, x + 16f, y + 10f, 3f, 12f);
            }
        }

        // =========================================================================
        // 5. SECURITY CONTROLLER (1024x512, 4x2 of 256x256, Dual-Axis + Beacon Dome)
        // =========================================================================
        private static void GenerateControllers(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(1024, 512))
            {
                for (int dir = 0; dir < 2; dir++)
                {
                    bool facingSE = (dir == 0);
                    string dirTag = facingSE ? "se" : "sw";
                    for (int st = 0; st < 4; st++)
                    {
                        using (Bitmap cell = RenderController(facingSE, st))
                        {
                            IsoMath.BlitCell(sheet, cell, st, dir, 256, 256);
                            IsoMath.SavePng(cell, Path.Combine(indivDir, "iso_controller_" + dirTag + "_" + ControllerStateNames[st] + ".png"));
                        }
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_controller.png"));
            }
        }

        public static Bitmap RenderController(bool facingSE, int state)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 256);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                const float cx = 128f;
                const float baseY = 256f;

                IsoMath.DrawFloorContactShadow(g, cx, baseY, 0.16f, 0.84f, 0.16f, 0.84f, 130);
                // Upright armored cabinet
                IsoMath.DrawIsoBox(g, cx, baseY, 0.22f, 0.78f, 0.22f, 0.78f, 0f, 102f,
                    IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, true, 1.5f, true);
                // Beacon collar base
                IsoMath.DrawIsoBox(g, cx, baseY, 0.36f, 0.64f, 0.36f, 0.64f, 102f, 109f,
                    IsoPalette.ConduitShell, IsoPalette.MetalSE, IsoPalette.BoltSilver, false, 1.2f, false);

                // Front shield display & alarm speaker vents
                Color shieldCol = state == 0 ? IsoPalette.Amber
                                : state == 1 ? IsoPalette.Amber
                                : state == 2 ? IsoPalette.PulseCore
                                : IsoPalette.OfflineGray;
                Color scrBg = state == 2 ? IsoPalette.AlertRedDark
                            : state == 3 ? IsoPalette.ScreenBgOff
                            : Color.FromArgb(255, 62, 26, 22);

                GraphicsState st = g.Save();
                using (Matrix m = facingSE
                    ? IsoMath.MakeSeFaceMatrix(cx, baseY, 0.25f, 0.75f, 0.22f, 8f, 96f, 100f, 160f)
                    : IsoMath.MakeSwFaceMatrix(cx, baseY, 0.22f, 0.25f, 0.75f, 8f, 96f, 100f, 160f))
                {
                    g.Transform = m;
                    using (SolidBrush bezel = new SolidBrush(IsoPalette.MetalRecess))
                        g.FillRectangle(bezel, 12f, 14f, 76f, 64f);
                    using (SolidBrush scr = new SolidBrush(scrBg))
                        g.FillRectangle(scr, 17f, 19f, 66f, 54f);
                    // Crisp security shield glyph
                    PointF[] shield = new PointF[]
                    {
                        new PointF(50f, 26f), new PointF(68f, 33f), new PointF(65f, 54f),
                        new PointF(50f, 66f), new PointF(35f, 54f), new PointF(32f, 33f)
                    };
                    if (state == 2)
                    {
                        using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.AlertRed, 210)))
                            g.FillPolygon(sb, shield);
                    }
                    using (Pen pSh = new Pen(shieldCol, 4f))
                    {
                        pSh.LineJoin = LineJoin.Round;
                        g.DrawPolygon(pSh, shield);
                    }
                    // Three status LEDs
                    IsoMath.DrawGlowLed(g, 26f, 92f, 4.5f, IsoPalette.NeonCyan, IsoPalette.CyanCore, state != 3);
                    IsoMath.DrawGlowLed(g, 50f, 92f, 4.5f, state == 2 ? IsoPalette.AlertRed : IsoPalette.Amber, IsoPalette.IceWhite, state != 3);
                    IsoMath.DrawGlowLed(g, 74f, 92f, 4.5f, IsoPalette.NeonCyan, IsoPalette.CyanCore, state != 3);
                    // Alarm siren louver grille
                    using (SolidBrush vent = new SolidBrush(IsoPalette.MetalRecess))
                    {
                        for (float y = 108f; y <= 140f; y += 11f)
                            g.FillRectangle(vent, 18f, y, 64f, 6f);
                    }
                }
                g.Restore(st);

                // Top rotating warning beacon dome
                PointF domeCenter = IsoMath.Project(cx, baseY, 0.50f, 0.50f, 118f);
                Color domeCol = state == 0 ? IsoPalette.AmberDark
                              : state == 1 ? IsoPalette.Amber
                              : state == 2 ? IsoPalette.AlertRed
                              : IsoPalette.OfflineGray;
                bool domeLit = (state == 1 || state == 2);
                if (domeLit)
                {
                    float rHalo = state == 2 ? 42f : 30f;
                    using (GraphicsPath gp = new GraphicsPath())
                    {
                        gp.AddEllipse(domeCenter.X - rHalo, domeCenter.Y - rHalo * 0.8f, rHalo * 2f, rHalo * 1.6f);
                        using (PathGradientBrush pgb = new PathGradientBrush(gp))
                        {
                            pgb.CenterColor = IsoMath.WithAlpha(domeCol, state == 2 ? 195 : 145);
                            pgb.SurroundColors = new Color[] { Color.Transparent };
                            g.FillPath(pgb, gp);
                        }
                    }
                }
                using (SolidBrush dome = new SolidBrush(domeCol))
                {
                    g.FillEllipse(dome, domeCenter.X - 15f, domeCenter.Y - 12f, 30f, 24f);
                }
                using (SolidBrush spec = new SolidBrush(IsoMath.WithAlpha(state == 2 ? IsoPalette.PulseCore : IsoPalette.IceWhite, domeLit ? 225 : 90)))
                {
                    g.FillEllipse(spec, domeCenter.X - 8f, domeCenter.Y - 8f, 10f, 7f);
                }
                using (Pen pDome = new Pen(IsoPalette.WallEdgeDark, 1.5f))
                {
                    g.DrawEllipse(pDome, domeCenter.X - 15f, domeCenter.Y - 12f, 30f, 24f);
                }
            }
            return bmp;
        }

        // =========================================================================
        // 6. MAINTENANCE TERMINAL (1024x512, 4x2 of 256x256, Slanted Workstation)
        // =========================================================================
        private static void GenerateMaintenanceTerminals(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(1024, 512))
            {
                for (int dir = 0; dir < 2; dir++)
                {
                    bool facingSE = (dir == 0);
                    string dirTag = facingSE ? "se" : "sw";
                    for (int st = 0; st < 4; st++)
                    {
                        using (Bitmap cell = RenderMaintenanceTerminal(facingSE, st))
                        {
                            IsoMath.BlitCell(sheet, cell, st, dir, 256, 256);
                            IsoMath.SavePng(cell, Path.Combine(indivDir, "iso_maint_" + dirTag + "_" + MaintStateNames[st] + ".png"));
                        }
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_maintenance_terminal.png"));
            }
        }

        public static Bitmap RenderMaintenanceTerminal(bool facingSE, int state)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 256);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                const float cx = 128f;
                const float baseY = 256f;

                IsoMath.DrawFloorContactShadow(g, cx, baseY, 0.14f, 0.86f, 0.14f, 0.86f, 125);
                // Lower pedestal
                IsoMath.DrawIsoBox(g, cx, baseY, 0.22f, 0.78f, 0.22f, 0.78f, 0f, 52f,
                    IsoPalette.ConduitShell, IsoPalette.MetalSE, IsoPalette.ConduitRim, true, 1.4f, false);

                // Protruding keyboard deck + upper monitor hood
                if (facingSE)
                {
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.16f, 0.84f, 0.14f, 0.80f, 52f, 64f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, false, 1.4f, false);
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.16f, 0.84f, 0.34f, 0.80f, 64f, 102f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, false, 1.5f, true);
                    // Slanted monitor bezel & screen facing SE
                    PointF tl = IsoMath.Project(cx, baseY, 0.18f, 0.34f, 100f);
                    PointF tr = IsoMath.Project(cx, baseY, 0.82f, 0.34f, 100f);
                    PointF bl = IsoMath.Project(cx, baseY, 0.18f, 0.20f, 64f);
                    DrawMaintScreen(g, tl, tr, bl, state, false);
                    DrawMaintKeyboard(g, cx, baseY, true, state != 3);
                }
                else
                {
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.14f, 0.80f, 0.16f, 0.84f, 52f, 64f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, false, 1.4f, false);
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.34f, 0.80f, 0.16f, 0.84f, 64f, 102f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, false, 1.5f, true);
                    // Slanted monitor screen facing bright SW
                    PointF tl = IsoMath.Project(cx, baseY, 0.34f, 0.82f, 100f);
                    PointF tr = IsoMath.Project(cx, baseY, 0.34f, 0.18f, 100f);
                    PointF bl = IsoMath.Project(cx, baseY, 0.20f, 0.82f, 64f);
                    DrawMaintScreen(g, tl, tr, bl, state, true);
                    DrawMaintKeyboard(g, cx, baseY, false, state != 3);
                }
            }
            return bmp;
        }

        private static void DrawMaintScreen(Graphics g, PointF tl, PointF tr, PointF bl, int state, bool isBright)
        {
            GraphicsState st = g.Save();
            using (Matrix m = IsoMath.MakePlaneMatrix(tl, tr, bl, 140f, 90f))
            {
                g.Transform = m;
                using (SolidBrush bezel = new SolidBrush(IsoPalette.MetalRecess))
                    g.FillRectangle(bezel, 0f, 0f, 140f, 90f);
                Color bgCol = state == 0 ? IsoPalette.ScreenBgCyan
                            : state == 1 ? IsoPalette.ScreenBgBlue
                            : state == 2 ? Color.FromArgb(255, 16, 86, 112)
                            : IsoPalette.ScreenBgOff;
                using (SolidBrush bg = new SolidBrush(bgCol))
                    g.FillRectangle(bg, 8f, 8f, 124f, 74f);

                // Wrench icon
                Color wrenchCol = state == 3 ? IsoPalette.OfflineGray : IsoPalette.Amber;
                using (Pen pW = new Pen(wrenchCol, 9f))
                {
                    pW.StartCap = pW.EndCap = LineCap.Round;
                    g.DrawLine(pW, 50f, 62f, 86f, 26f);
                }
                using (SolidBrush head = new SolidBrush(wrenchCol))
                {
                    g.FillEllipse(head, 76f, 14f, 22f, 22f);
                }
                using (SolidBrush notch = new SolidBrush(bgCol))
                {
                    g.FillRectangle(notch, 86f, 14f, 12f, 10f);
                }

                // State-specific HUD indicators
                if (state == 1) // Connected: 3 glowing cyan dots
                {
                    using (SolidBrush dot = new SolidBrush(IsoPalette.NeonCyan))
                    {
                        g.FillRectangle(dot, 88f, 64f, 9f, 7f);
                        g.FillRectangle(dot, 101f, 64f, 9f, 7f);
                        g.FillRectangle(dot, 114f, 64f, 9f, 7f);
                    }
                }
                else if (state == 2) // Registering: amber progress bar
                {
                    using (SolidBrush trk = new SolidBrush(IsoPalette.MetalRecess))
                        g.FillRectangle(trk, 24f, 64f, 92f, 10f);
                    using (SolidBrush fill = new SolidBrush(IsoPalette.Amber))
                        g.FillRectangle(fill, 26f, 66f, 60f, 6f);
                }

                // Screen rim glow
                Color rimCol = state == 3 ? IsoPalette.ConduitRim : (state == 1 ? IsoPalette.ElectricBlue : IsoPalette.NeonCyan);
                using (Pen pr = new Pen(IsoMath.WithAlpha(rimCol, 185), 2.5f))
                    g.DrawRectangle(pr, 8f, 8f, 124f, 74f);
            }
            g.Restore(st);
        }

        private static void DrawMaintKeyboard(Graphics g, float cx, float baseY, bool facingSE, bool online)
        {
            GraphicsState st = g.Save();
            using (Matrix m = facingSE
                ? IsoMath.MakeFloorPlaneMatrix(cx, baseY, 0.22f, 0.78f, 0.16f, 0.28f, 64.5f, 120f, 24f)
                : IsoMath.MakeFloorPlaneMatrix(cx, baseY, 0.16f, 0.28f, 0.22f, 0.78f, 64.5f, 24f, 120f))
            {
                g.Transform = m;
                if (facingSE)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        using (SolidBrush key = new SolidBrush(k == 3 ? (online ? IsoPalette.Amber : IsoPalette.OfflineGray) : IsoPalette.BoltSilver))
                            g.FillRectangle(key, 8f + k * 27f, 4f, 20f, 16f);
                    }
                }
                else
                {
                    for (int k = 0; k < 4; k++)
                    {
                        using (SolidBrush key = new SolidBrush(k == 3 ? (online ? IsoPalette.Amber : IsoPalette.OfflineGray) : IsoPalette.BoltSilver))
                            g.FillRectangle(key, 4f, 8f + k * 27f, 16f, 20f);
                    }
                }
            }
            g.Restore(st);
        }

        // =========================================================================
        // 7. DATA TERMINAL (1024x512, 4x2 of 256x256, Tall Audit Kiosk)
        // =========================================================================
        private static void GenerateDataTerminals(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(1024, 512))
            {
                for (int dir = 0; dir < 2; dir++)
                {
                    bool facingSE = (dir == 0);
                    string dirTag = facingSE ? "se" : "sw";
                    for (int st = 0; st < 4; st++)
                    {
                        using (Bitmap cell = RenderDataTerminal(facingSE, st))
                        {
                            IsoMath.BlitCell(sheet, cell, st, dir, 256, 256);
                            IsoMath.SavePng(cell, Path.Combine(indivDir, "iso_data_terminal_" + dirTag + "_" + DataStateNames[st] + ".png"));
                        }
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_data_terminal.png"));
            }
        }

        public static Bitmap RenderDataTerminal(bool facingSE, int state)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 256);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                const float cx = 128f;
                const float baseY = 256f;

                IsoMath.DrawFloorContactShadow(g, cx, baseY, 0.14f, 0.86f, 0.14f, 0.86f, 130);
                // Tall upright audit kiosk body
                IsoMath.DrawIsoBox(g, cx, baseY, 0.20f, 0.80f, 0.20f, 0.80f, 0f, 118f,
                    IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, true, 1.5f, true);

                bool powered = (state != 3);
                GraphicsState st = g.Save();
                using (Matrix m = facingSE
                    ? IsoMath.MakeSeFaceMatrix(cx, baseY, 0.23f, 0.77f, 0.20f, 6f, 112f, 120f, 200f)
                    : IsoMath.MakeSwFaceMatrix(cx, baseY, 0.20f, 0.23f, 0.77f, 6f, 112f, 120f, 200f))
                {
                    g.Transform = m;
                    // Upper audit display screen
                    using (SolidBrush bezel = new SolidBrush(IsoPalette.MetalRecess))
                        g.FillRectangle(bezel, 10f, 10f, 100f, 76f);
                    Color scrBg = powered ? IsoPalette.ScreenBgCyan : IsoPalette.ScreenBgOff;
                    using (SolidBrush scr = new SolidBrush(scrBg))
                        g.FillRectangle(scr, 16f, 16f, 88f, 64f);

                    if (state == 0 || state == 1) // Waiting or Uploading: Document glyph
                    {
                        using (SolidBrush doc = new SolidBrush(IsoPalette.IceWhite))
                        {
                            g.FillRectangle(doc, 46f, 24f, 28f, 34f);
                        }
                        using (Pen pLine = new Pen(IsoPalette.ScreenBgCyan, 3f))
                        {
                            g.DrawLine(pLine, 52f, 34f, 68f, 34f);
                            g.DrawLine(pLine, 52f, 43f, 68f, 43f);
                            g.DrawLine(pLine, 52f, 52f, 63f, 52f);
                        }
                        if (state == 1) // Uploading progress segments
                        {
                            using (SolidBrush onSeg = new SolidBrush(IsoPalette.NeonCyan))
                            using (SolidBrush offSeg = new SolidBrush(IsoPalette.CyanDim))
                            {
                                g.FillRectangle(onSeg, 26f, 65f, 20f, 8f);
                                g.FillRectangle(onSeg, 50f, 65f, 20f, 8f);
                                g.FillRectangle(offSeg, 74f, 65f, 20f, 8f);
                            }
                        }
                    }
                    else if (state == 2) // Completed: Crisp Checkmark
                    {
                        using (Pen chk = new Pen(IsoPalette.CyanCore, 9f))
                        {
                            chk.StartCap = chk.EndCap = LineCap.Round;
                            chk.LineJoin = LineJoin.Round;
                            g.DrawLines(chk, new PointF[] { new PointF(34f, 48f), new PointF(52f, 64f), new PointF(86f, 30f) });
                        }
                    }

                    // 3 mid status bars
                    for (int k = 0; k < 3; k++)
                    {
                        using (SolidBrush sb = new SolidBrush(powered ? IsoPalette.NeonCyan : IsoPalette.OfflineGray))
                            g.FillRectangle(sb, 16f + k * 32f, 96f, 24f, 9f);
                    }
                    // Card slot + amber LEDs
                    using (SolidBrush slot = new SolidBrush(IsoPalette.MetalRecess))
                        g.FillRectangle(slot, 16f, 114f, 52f, 12f);
                    IsoMath.DrawGlowLed(g, 82f, 120f, 4.5f, IsoPalette.Amber, IsoPalette.IceWhite, powered);
                    IsoMath.DrawGlowLed(g, 98f, 120f, 4.5f, IsoPalette.Amber, IsoPalette.IceWhite, powered);

                    // Lower twin hot-swap drive bays
                    for (int bay = 0; bay < 2; bay++)
                    {
                        float by = 136f + bay * 30f;
                        using (SolidBrush bFrame = new SolidBrush(IsoPalette.ConduitShell))
                            g.FillRectangle(bFrame, 14f, by, 92f, 24f);
                        using (SolidBrush handle = new SolidBrush(IsoPalette.BoltSilver))
                            g.FillRectangle(handle, 20f, by + 6f, 12f, 12f);
                        using (SolidBrush led = new SolidBrush(powered ? IsoPalette.NeonCyan : IsoPalette.FiberOffline))
                            g.FillRectangle(led, 72f, by + 8f, 24f, 8f);
                    }
                }
                g.Restore(st);
            }
            return bmp;
        }

        // =========================================================================
        // 8. EXIT CHECKPOINT (1024x256, 4x1 of 256x256, Dual-Axis Extraction Gate)
        // =========================================================================
        private static void GenerateExitCheckpoints(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(1024, 256))
            {
                for (int dir = 0; dir < 2; dir++)
                {
                    bool isNesw = (dir == 0);
                    string dirTag = isNesw ? "nesw" : "nwse";
                    for (int st = 0; st < 2; st++)
                    {
                        using (Bitmap cell = RenderExitCheckpoint(isNesw, st == 1))
                        {
                            IsoMath.BlitCell(sheet, cell, dir * 2 + st, 0, 256, 256);
                            IsoMath.SavePng(cell, Path.Combine(indivDir, "iso_exit_" + dirTag + "_" + ExitStateNames[st] + ".png"));
                        }
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_exit_checkpoint.png"));
            }
        }

        public static Bitmap RenderExitCheckpoint(bool isNesw, bool active)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 256);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                const float cx = 128f;
                const float baseY = 256f;

                // Raised extraction platform pad
                IsoMath.DrawIsoBox(g, cx, baseY, 0.06f, 0.94f, 0.06f, 0.94f, 0f, 10f,
                    IsoPalette.ConduitShell, IsoPalette.MetalSE, active ? IsoPalette.NeonCyan : IsoPalette.ConduitRim, false, 1.4f, false);

                // Illuminated triple chevron on top pad surface
                GraphicsState stPad = g.Save();
                using (Matrix m = IsoMath.MakeFloorPlaneMatrix(cx, baseY, 0.14f, 0.86f, 0.14f, 0.86f, 10.5f, 200f, 200f))
                {
                    g.Transform = m;
                    using (SolidBrush pit = new SolidBrush(active ? IsoPalette.ScreenBgCyan : IsoPalette.MetalRecess))
                        g.FillRectangle(pit, 12f, 12f, 176f, 176f);
                    // Amber corner brackets
                    using (Pen pAmb = new Pen(IsoPalette.Amber, 8f))
                    {
                        g.DrawLines(pAmb, new PointF[] { new PointF(14, 48), new PointF(14, 14), new PointF(48, 14) });
                        g.DrawLines(pAmb, new PointF[] { new PointF(152, 14), new PointF(186, 14), new PointF(186, 48) });
                        g.DrawLines(pAmb, new PointF[] { new PointF(186, 152), new PointF(186, 186), new PointF(152, 186) });
                        g.DrawLines(pAmb, new PointF[] { new PointF(48, 186), new PointF(14, 186), new PointF(14, 152) });
                    }
                    // Rotated chevron arrows aligned to passage axis
                    GraphicsState stChev = g.Save();
                    if (!isNesw)
                    {
                        g.TranslateTransform(100f, 100f);
                        g.RotateTransform(90f);
                        g.TranslateTransform(-100f, -100f);
                    }
                    Color cChev = active ? IsoPalette.NeonCyan : IsoPalette.OfflineGray;
                    for (int k = 0; k < 2; k++)
                    {
                        float ox = 36f + k * 56f;
                        PointF[] chev = new PointF[]
                        {
                            new PointF(ox, 42f), new PointF(ox + 28f, 42f), new PointF(ox + 72f, 100f),
                            new PointF(ox + 28f, 158f), new PointF(ox, 158f), new PointF(ox + 44f, 100f)
                        };
                        using (SolidBrush sb = new SolidBrush(active && k == 1 ? IsoPalette.CyanCore : cChev))
                            g.FillPolygon(sb, chev);
                    }
                    g.Restore(stChev);
                }
                g.Restore(stPad);

                // Flanking beacon bollards + active vertical holographic light curtain
                if (isNesw)
                {
                    // Far bollard (b=0.80..0.96), Near bollard (b=0.04..0.20)
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.36f, 0.64f, 0.80f, 0.96f, 10f, 68f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, active ? IsoPalette.NeonCyan : IsoPalette.BoltSilver, false, 1.4f, false);
                    if (active) DrawExitLightCurtain(g, cx, baseY, true);
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.36f, 0.64f, 0.04f, 0.20f, 10f, 68f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, active ? IsoPalette.NeonCyan : IsoPalette.BoltSilver, false, 1.4f, false);
                }
                else
                {
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.80f, 0.96f, 0.36f, 0.64f, 10f, 68f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, active ? IsoPalette.NeonCyan : IsoPalette.BoltSilver, false, 1.4f, false);
                    if (active) DrawExitLightCurtain(g, cx, baseY, false);
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.04f, 0.20f, 0.36f, 0.64f, 10f, 68f,
                        IsoPalette.MetalTop, IsoPalette.MetalSW, active ? IsoPalette.NeonCyan : IsoPalette.BoltSilver, false, 1.4f, false);
                }
            }
            return bmp;
        }

        private static void DrawExitLightCurtain(Graphics g, float cx, float baseY, bool isNesw)
        {
            PointF[] beam = isNesw
                ? IsoMath.SwFaceQuad(cx, baseY, 0.50f, 0.20f, 0.80f, 12f, 92f)
                : IsoMath.SeFaceQuad(cx, baseY, 0.20f, 0.80f, 0.50f, 12f, 92f);
            using (LinearGradientBrush br = new LinearGradientBrush(beam[3], beam[0],
                IsoMath.WithAlpha(IsoPalette.NeonCyan, 130),
                IsoMath.WithAlpha(IsoPalette.NeonCyan, 0)))
            {
                g.FillPolygon(br, beam);
            }
        }

        // =========================================================================
        // 9. TALL SCENE PROPS (1024x640, 4x2 of 256x320, Pivot = (0.5, 0.20))
        // =========================================================================
        private static void GenerateProps(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(1024, 640))
            {
                for (int i = 0; i < 8; i++)
                {
                    using (Bitmap cell = RenderProp(i))
                    {
                        IsoMath.BlitCell(sheet, cell, i % 4, i / 4, 256, 320);
                        IsoMath.SavePng(cell, Path.Combine(indivDir, PropNames[i] + ".png"));
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_props.png"));
            }
        }

        public static Bitmap RenderProp(int index)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 320);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                const float cx = 128f;
                const float baseY = 320f;

                switch (index)
                {
                    case 0: // ServerRack SE (Online)
                    case 1: // ServerRack SW (Online)
                    case 2: // ServerRack SE (Alert)
                    case 3: // ServerRack SW (Offline)
                        bool rackSE = (index == 0 || index == 2);
                        int rackMode = (index == 2) ? 2 : (index == 3 ? 1 : 0); // 0=online, 1=offline, 2=alert
                        DrawServerRack(g, cx, baseY, rackSE, rackMode);
                        break;

                    case 4: // PowerCabinet SE
                    case 5: // PowerCabinet SW
                        DrawPowerCabinet(g, cx, baseY, index == 4);
                        break;

                    case 6: // JunctionBox SE
                        DrawJunctionBox(g, cx, baseY);
                        break;

                    case 7: // CableCrate SW
                        DrawCableCrate(g, cx, baseY);
                        break;
                }
            }
            IsoMath.ApplySubtleGrain(bmp, 700 + index * 29, 3);
            return bmp;
        }

        private static void DrawServerRack(Graphics g, float cx, float baseY, bool facingSE, int mode)
        {
            IsoMath.DrawFloorContactShadow(g, cx, baseY, 0.08f, 0.92f, 0.08f, 0.92f, 140);
            // Tall armored cabinet (z = 0..162)
            IsoMath.DrawIsoBox(g, cx, baseY, 0.14f, 0.86f, 0.14f, 0.86f, 0f, 162f,
                IsoPalette.WallTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, true, 1.6f, true);
            // Top exhaust unit
            IsoMath.DrawIsoBox(g, cx, baseY, 0.24f, 0.76f, 0.24f, 0.76f, 162f, 172f,
                IsoPalette.ConduitShell, IsoPalette.MetalSE, IsoPalette.WallTopRimLight, false, 1.2f, false);

            // Front server blades (3 stacked bays)
            GraphicsState st = g.Save();
            using (Matrix m = facingSE
                ? IsoMath.MakeSeFaceMatrix(cx, baseY, 0.18f, 0.82f, 0.14f, 10f, 154f, 120f, 240f)
                : IsoMath.MakeSwFaceMatrix(cx, baseY, 0.14f, 0.18f, 0.82f, 10f, 154f, 120f, 240f))
            {
                g.Transform = m;
                using (SolidBrush frame = new SolidBrush(IsoPalette.MetalRecess))
                    g.FillRectangle(frame, 8f, 8f, 104f, 224f);

                // Top status strip
                Color stripCol = mode == 0 ? IsoPalette.NeonCyan : (mode == 2 ? IsoPalette.AlertRed : IsoPalette.OfflineGray);
                using (SolidBrush sb = new SolidBrush(stripCol))
                    g.FillRectangle(sb, 38f, 14f, 44f, 7f);

                // 3 Drive Bays
                for (int bay = 0; bay < 3; bay++)
                {
                    float by = 32f + bay * 64f;
                    using (SolidBrush bBg = new SolidBrush(IsoPalette.ConduitShell))
                        g.FillRectangle(bBg, 14f, by, 92f, 54f);
                    // 4 vertical drive sleds
                    for (int s = 0; s < 4; s++)
                    {
                        float sx = 20f + s * 16f;
                        using (SolidBrush sled = new SolidBrush(IsoPalette.MetalDark))
                            g.FillRectangle(sled, sx, by + 12f, 12f, 34f);
                        Color ledC = mode == 1 ? IsoPalette.FiberOffline
                                   : (mode == 2 && (bay == 1 || s == 2)) ? IsoPalette.AlertRed
                                   : IsoPalette.NeonCyan;
                        using (SolidBrush led = new SolidBrush(ledC))
                            g.FillRectangle(led, sx + 2f, by + 15f, 8f, 5f);
                    }
                    // Amber activity LEDs on right
                    IsoMath.DrawGlowLed(g, 92f, by + 22f, 3.5f, mode == 2 ? IsoPalette.AlertRed : IsoPalette.Amber, IsoPalette.IceWhite, mode != 1);
                    IsoMath.DrawGlowLed(g, 92f, by + 38f, 3.5f, IsoPalette.Amber, IsoPalette.IceWhite, mode == 0);
                }
            }
            g.Restore(st);
        }

        private static void DrawPowerCabinet(Graphics g, float cx, float baseY, bool facingSE)
        {
            IsoMath.DrawFloorContactShadow(g, cx, baseY, 0.08f, 0.92f, 0.08f, 0.92f, 140);
            IsoMath.DrawIsoBox(g, cx, baseY, 0.14f, 0.86f, 0.14f, 0.86f, 0f, 146f,
                IsoPalette.WallTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, true, 1.6f, true);

            // Top armored power conduits
            IsoMath.DrawIsoBox(g, cx, baseY, 0.24f, 0.40f, 0.24f, 0.40f, 146f, 162f,
                IsoPalette.ConduitShell, IsoPalette.MetalSE, IsoPalette.ConduitRim, false, 1.2f, false);
            IsoMath.DrawIsoBox(g, cx, baseY, 0.56f, 0.72f, 0.56f, 0.72f, 146f, 162f,
                IsoPalette.ConduitShell, IsoPalette.MetalSE, IsoPalette.ConduitRim, false, 1.2f, false);

            // Front high-voltage panel
            GraphicsState st = g.Save();
            using (Matrix m = facingSE
                ? IsoMath.MakeSeFaceMatrix(cx, baseY, 0.18f, 0.82f, 0.14f, 10f, 138f, 120f, 220f)
                : IsoMath.MakeSwFaceMatrix(cx, baseY, 0.14f, 0.18f, 0.82f, 10f, 138f, 120f, 220f))
            {
                g.Transform = m;
                using (Pen door = new Pen(IsoPalette.MetalRecess, 4f))
                    g.DrawRectangle(door, 10f, 10f, 100f, 200f);
                // Warning hazard header
                IsoMath.DrawHazardStripes(g, new RectangleF(16f, 18f, 88f, 22f), 12f, IsoPalette.Amber, IsoPalette.MetalRecess);
                // High-voltage lightning plaque
                using (SolidBrush pl = new SolidBrush(IsoPalette.Amber))
                    g.FillRectangle(pl, 36f, 56f, 48f, 48f);
                PointF[] bolt = new PointF[]
                {
                    new PointF(64f, 62f), new PointF(47f, 82f), new PointF(59f, 82f),
                    new PointF(54f, 99f), new PointF(73f, 77f), new PointF(61f, 77f)
                };
                using (SolidBrush bk = new SolidBrush(IsoPalette.MetalRecess))
                    g.FillPolygon(bk, bolt);
                // Breaker handle
                using (SolidBrush hBg = new SolidBrush(IsoPalette.MetalRecess))
                    g.FillRectangle(hBg, 84f, 120f, 18f, 42f);
                using (SolidBrush hBar = new SolidBrush(IsoPalette.BoltSilver))
                    g.FillRectangle(hBar, 89f, 126f, 8f, 30f);
                // Lower ventilation louvers
                using (SolidBrush vent = new SolidBrush(IsoPalette.MetalRecess))
                {
                    for (float y = 166f; y <= 194f; y += 10f)
                        g.FillRectangle(vent, 18f, y, 56f, 5f);
                }
            }
            g.Restore(st);
        }

        private static void DrawJunctionBox(Graphics g, float cx, float baseY)
        {
            IsoMath.DrawFloorContactShadow(g, cx, baseY, 0.14f, 0.86f, 0.14f, 0.86f, 125);
            IsoMath.DrawIsoBox(g, cx, baseY, 0.20f, 0.80f, 0.20f, 0.80f, 0f, 90f,
                IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, true, 1.5f, true);

            GraphicsState st = g.Save();
            using (Matrix m = IsoMath.MakeSeFaceMatrix(cx, baseY, 0.24f, 0.76f, 0.20f, 10f, 82f, 100f, 120f))
            {
                g.Transform = m;
                using (SolidBrush bg = new SolidBrush(IsoPalette.MetalRecess))
                    g.FillRectangle(bg, 10f, 10f, 80f, 100f);
                // Glowing cyan fiber patch bus lines
                for (int k = 0; k < 4; k++)
                {
                    float y = 24f + k * 22f;
                    IsoMath.DrawGlowLine(g, new PointF(18f, y), new PointF(82f, y), 3.2f, IsoPalette.NeonCyan, IsoPalette.CyanCore);
                }
            }
            g.Restore(st);
        }

        private static void DrawCableCrate(Graphics g, float cx, float baseY)
        {
            IsoMath.DrawFloorContactShadow(g, cx, baseY, 0.12f, 0.88f, 0.12f, 0.88f, 120);
            IsoMath.DrawIsoBox(g, cx, baseY, 0.16f, 0.84f, 0.20f, 0.80f, 0f, 52f,
                IsoPalette.ConduitShell, IsoPalette.MetalSW, IsoPalette.BoltSilver, true, 1.5f, true);
            // Lid overhang
            IsoMath.DrawIsoBox(g, cx, baseY, 0.14f, 0.86f, 0.18f, 0.82f, 46f, 56f,
                IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.WallTopRimLight, false, 1.4f, true);
            // Amber corner strapping band on SW face
            GraphicsState st = g.Save();
            using (Matrix m = IsoMath.MakeSwFaceMatrix(cx, baseY, 0.16f, 0.20f, 0.80f, 6f, 44f, 100f, 60f))
            {
                g.Transform = m;
                using (SolidBrush strap = new SolidBrush(IsoPalette.Amber))
                {
                    g.FillRectangle(strap, 18f, 0f, 10f, 60f);
                    g.FillRectangle(strap, 72f, 0f, 10f, 60f);
                }
                using (SolidBrush lbl = new SolidBrush(IsoPalette.IceWhite))
                {
                    g.FillRectangle(lbl, 38f, 18f, 24f, 14f);
                }
            }
            g.Restore(st);
        }
    }
}
