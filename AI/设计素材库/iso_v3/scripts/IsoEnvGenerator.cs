using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace IsoArtV3
{
    public static class IsoEnvGenerator
    {
        public static readonly string[] FloorNames = new string[]
        {
            "iso_floor_main_a",
            "iso_floor_main_b",
            "iso_floor_safe_alcove",
            "iso_floor_monitor_zone",
            "iso_floor_vent_grate",
            "iso_floor_access_hatch",
            "iso_floor_caution_nesw",
            "iso_floor_caution_nwse"
        };

        // 12 core modular wall shapes (indices 0..11)
        public static readonly string[] WallModuleNames = new string[]
        {
            "pillar",
            "straight_nesw",
            "straight_nwse",
            "corner_n",
            "corner_s",
            "corner_w",
            "corner_e",
            "t_ne",
            "t_nw",
            "t_se",
            "t_sw",
            "cross"
        };

        // Connectivity masks: bit0=NE(+a), bit1=SE(-b), bit2=SW(-a), bit3=NW(+b)
        // pillar is special (-1 -> full 1x1 heavy block)
        private static readonly int[] WallMasks = new int[]
        {
            -1,                 // 0: pillar
            1 | 4,              // 1: straight_nesw (NE + SW)
            2 | 8,              // 2: straight_nwse (SE + NW)
            4 | 2,              // 3: corner_n (connects SW & SE -> north exterior corner)
            1 | 8,              // 4: corner_s (connects NE & NW -> south corner)
            1 | 2,              // 5: corner_w (connects NE & SE -> west corner)
            4 | 8,              // 6: corner_e (connects SW & NW -> east corner)
            1 | 2 | 8,          // 7: t_ne (NW-SE spine + NE branch)
            1 | 4 | 8,          // 8: t_nw (NE-SW spine + NW branch)
            1 | 2 | 4,          // 9: t_se (NE-SW spine + SE branch)
            2 | 4 | 8,          // 10: t_sw (NW-SE spine + SW branch)
            1 | 2 | 4 | 8       // 11: cross
        };

        public static readonly string[] WallDetailNames = new string[]
        {
            "iso_wall_end_ne",
            "iso_wall_end_sw",
            "iso_wall_end_nw",
            "iso_wall_end_se",
            "iso_wall_panel_nesw",
            "iso_wall_panel_nwse",
            "iso_wall_low_glass_nesw",
            "iso_wall_low_glass_nwse"
        };

        public static readonly string[] ConduitExtraNames = new string[]
        {
            "iso_conduit_cut_nesw",
            "iso_conduit_cut_nwse",
            "iso_conduit_riser_sw_online",
            "iso_conduit_riser_sw_offline",
            "iso_conduit_riser_se_online",
            "iso_conduit_riser_se_offline",
            "iso_conduit_port_online",
            "iso_conduit_port_offline"
        };

        public static readonly string[] DecalNames = new string[]
        {
            "iso_decal_arrow_ne",
            "iso_decal_arrow_se",
            "iso_decal_arrow_sw",
            "iso_decal_arrow_nw",
            "iso_decal_hazard_stripe",
            "iso_decal_maintenance_zone",
            "iso_decal_robot_dock",
            "iso_decal_checkpoint",
            "iso_decal_power_socket",
            "iso_decal_noise_point",
            "iso_decal_safe_alcove_frame",
            "iso_decal_exit_chevron"
        };

        public static readonly string[] ShadowNames = new string[]
        {
            "iso_shadow_character",
            "iso_shadow_device_small",
            "iso_shadow_device_large",
            "iso_shadow_wall_ao"
        };

        public static void GenerateAll(string texDir, string indivDir)
        {
            GenerateFloors(texDir, Path.Combine(indivDir, "01_floors"));
            GenerateWalls(texDir, Path.Combine(indivDir, "02_walls"));
            GenerateConduits(texDir, Path.Combine(indivDir, "03_conduits"));
            GenerateDecals(texDir, Path.Combine(indivDir, "04_decals"));
            GenerateSignalPulse(texDir, Path.Combine(indivDir, "05_fx"));
            GenerateShadows(texDir, Path.Combine(indivDir, "05_fx"));
        }

        // =========================================================================
        // 1. FLOOR TILES (1024x256, 4x2 of 256x128)
        // =========================================================================
        private static void GenerateFloors(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(1024, 256))
            {
                for (int i = 0; i < 8; i++)
                {
                    using (Bitmap tile = RenderFloorTile(i))
                    {
                        IsoMath.BlitCell(sheet, tile, i % 4, i / 4, 256, 128);
                        IsoMath.SavePng(tile, Path.Combine(indivDir, FloorNames[i] + ".png"));
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_floors.png"));
            }
        }

        public static Bitmap RenderFloorTile(int variant)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 128);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                PointF[] diamond = IsoMath.FloorDiamond(128f, 128f, 0f);

                using (GraphicsPath clipPath = new GraphicsPath())
                {
                    clipPath.AddPolygon(diamond);
                    g.SetClip(clipPath);

                    // Base matte slate gradient (subtle top-left key light)
                    Color cBase = variant == 3 ? IsoPalette.FloorMonitor
                                : variant == 1 ? IsoPalette.FloorMainAlt
                                : IsoPalette.FloorMain;
                    Color cLight = IsoMath.ScaleColor(cBase, 1.07f);
                    Color cDark = IsoMath.ScaleColor(cBase, 0.93f);
                    using (LinearGradientBrush bg = new LinearGradientBrush(new PointF(0, 0), new PointF(256, 128), cLight, cDark))
                    {
                        g.FillPolygon(bg, diamond);
                    }

                    // Draw interior details in exact orthogonal [0..256]x[0..256] floor plane
                    GraphicsState st = g.Save();
                    using (Matrix m = IsoMath.MakeFloorPlaneMatrix(128f, 128f, 0f, 1f, 0f, 1f, 0f, 256f, 256f))
                    {
                        g.Transform = m;
                        DrawFloorInterior2D(g, variant);
                    }
                    g.Restore(st);

                    // Crisp outer chamfered bevel & seam (matches IsometricPrototype tile readability)
                    using (Pen pHi = new Pen(IsoMath.WithAlpha(variant == 2 ? IsoPalette.FloorSafeEdge : IsoPalette.FloorHighlight, 95), 2.4f))
                    {
                        g.DrawLine(pHi, diamond[3], diamond[0]); // W->N
                        g.DrawLine(pHi, diamond[0], diamond[1]); // N->E
                    }
                    using (Pen pSeam = new Pen(IsoMath.WithAlpha(IsoPalette.FloorSeam, 235), 2.4f))
                    {
                        pSeam.LineJoin = LineJoin.Miter;
                        g.DrawPolygon(pSeam, diamond);
                    }
                }
            }
            IsoMath.ApplySubtleGrain(bmp, 100 + variant * 17, 3);
            return bmp;
        }

        private static void DrawFloorInterior2D(Graphics g, int variant)
        {
            // Subtle anti-static 2x2 sub-panel groove on standard tiles
            if (variant == 0 || variant == 1 || variant == 2 || variant == 6 || variant == 7)
            {
                using (Pen pSub = new Pen(IsoMath.WithAlpha(IsoPalette.FloorSeam, 65), 2f))
                {
                    g.DrawLine(pSub, 128f, 14f, 128f, 242f);
                    g.DrawLine(pSub, 14f, 128f, 242f, 128f);
                }
                using (Pen pSubHi = new Pen(IsoMath.WithAlpha(IsoPalette.FloorHighlight, 35), 1.5f))
                {
                    g.DrawLine(pSubHi, 130f, 14f, 130f, 242f);
                    g.DrawLine(pSubHi, 14f, 130f, 242f, 130f);
                }
            }

            // Corner flush rivets
            float[] cx = new float[] { 18f, 238f, 18f, 238f };
            float[] cy = new float[] { 18f, 18f, 238f, 238f };
            for (int k = 0; k < 4; k++)
            {
                using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.FloorSeam, 180)))
                {
                    g.FillEllipse(sb, cx[k] - 4f, cy[k] - 4f, 8f, 8f);
                }
                using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.FloorHighlight, 110)))
                {
                    g.FillEllipse(sb, cx[k] - 2f, cy[k] - 2f, 3.5f, 3.5f);
                }
            }

            switch (variant)
            {
                case 1: // Floor_Main_B: subtle maintenance inspection seam & corner clips
                    using (Pen p = new Pen(IsoMath.WithAlpha(IsoPalette.FloorSeam, 125), 2.5f))
                    {
                        g.DrawRectangle(p, 46f, 46f, 164f, 164f);
                    }
                    using (Pen pHi = new Pen(IsoMath.WithAlpha(IsoPalette.FloorHighlight, 65), 1.8f))
                    {
                        g.DrawLine(pHi, 48f, 48f, 208f, 48f);
                        g.DrawLine(pHi, 48f, 48f, 48f, 208f);
                    }
                    // Tiny technical tick bars
                    using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.FloorSeam, 150)))
                    {
                        g.FillRectangle(sb, 108f, 54f, 40f, 6f);
                        g.FillRectangle(sb, 108f, 196f, 40f, 6f);
                    }
                    break;

                case 2: // Floor_SafeAlcove: chamfered teal-cyan inset (matches IsometricPrototype iso_floor_accent)
                    PointF[] oct = ChamferRect(24f, 24f, 208f, 208f, 18f);
                    using (SolidBrush fill = new SolidBrush(IsoMath.WithAlpha(IsoPalette.FloorSafeFill, 215)))
                    {
                        g.FillPolygon(fill, oct);
                    }
                    using (Pen glow = new Pen(IsoMath.WithAlpha(IsoPalette.FloorSafeEdge, 70), 7f))
                    {
                        g.DrawPolygon(glow, oct);
                    }
                    using (Pen border = new Pen(IsoMath.WithAlpha(IsoPalette.FloorSafeEdge, 210), 2.6f))
                    {
                        g.DrawPolygon(border, oct);
                    }
                    // Inner subtle cross hair
                    using (Pen pIn = new Pen(IsoMath.WithAlpha(IsoPalette.FloorSafeEdge, 55), 1.6f))
                    {
                        g.DrawLine(pIn, 128f, 44f, 128f, 212f);
                        g.DrawLine(pIn, 44f, 128f, 212f, 128f);
                    }
                    break;

                case 3: // Floor_MonitorZone: anti-slip embossed tread + faint caution edge lines
                    using (SolidBrush tread = new SolidBrush(IsoMath.WithAlpha(IsoPalette.FloorHighlight, 48)))
                    using (SolidBrush treadDark = new SolidBrush(IsoMath.WithAlpha(IsoPalette.FloorSeam, 95)))
                    {
                        for (int gy = 32; gy <= 224; gy += 32)
                        {
                            for (int gx = 32; gx <= 224; gx += 32)
                            {
                                bool alt = ((gx + gy) / 32) % 2 == 0;
                                RectangleF r = alt ? new RectangleF(gx - 9f, gy - 3f, 18f, 6f) : new RectangleF(gx - 3f, gy - 9f, 6f, 18f);
                                g.FillRectangle(treadDark, r.X + 2f, r.Y + 2f, r.Width, r.Height);
                                g.FillRectangle(tread, r);
                            }
                        }
                    }
                    using (Pen pFrame = new Pen(IsoMath.WithAlpha(IsoPalette.AlertRed, 50), 3f))
                    {
                        g.DrawRectangle(pFrame, 16f, 16f, 224f, 224f);
                    }
                    break;

                case 4: // Floor_VentGrate: deep recessed subfloor + metallic louver slats
                    using (SolidBrush frame = new SolidBrush(IsoPalette.ConduitShell))
                    {
                        g.FillRectangle(frame, 20f, 20f, 216f, 216f);
                    }
                    using (SolidBrush pit = new SolidBrush(IsoPalette.FloorVentDark))
                    {
                        g.FillRectangle(pit, 34f, 34f, 188f, 188f);
                    }
                    // Cross support beams inside pit
                    using (SolidBrush beam = new SolidBrush(IsoMath.ScaleColor(IsoPalette.FloorVentBar, 0.55f)))
                    {
                        g.FillRectangle(beam, 92f, 34f, 10f, 188f);
                        g.FillRectangle(beam, 154f, 34f, 10f, 188f);
                    }
                    // Slats
                    for (int y = 44; y <= 206; y += 18)
                    {
                        using (SolidBrush shadow = new SolidBrush(Color.FromArgb(180, 8, 10, 15)))
                        {
                            g.FillRectangle(shadow, 36f, y + 7f, 184f, 5f);
                        }
                        using (SolidBrush bar = new SolidBrush(IsoPalette.FloorVentBar))
                        {
                            g.FillRectangle(bar, 36f, y, 184f, 7f);
                        }
                        using (SolidBrush hi = new SolidBrush(IsoMath.WithAlpha(IsoPalette.MetalLight, 130)))
                        {
                            g.FillRectangle(hi, 36f, y, 184f, 2f);
                        }
                    }
                    using (Pen pRim = new Pen(IsoPalette.FloorSeam, 3.5f))
                    {
                        g.DrawRectangle(pRim, 20f, 20f, 216f, 216f);
                    }
                    break;

                case 5: // Floor_AccessHatch: industrial service hatch with recessed handle & 4 locks
                    PointF[] outer = ChamferRect(26f, 26f, 204f, 204f, 14f);
                    using (SolidBrush sb = new SolidBrush(IsoPalette.ConduitShell))
                    {
                        g.FillPolygon(sb, outer);
                    }
                    PointF[] lid = ChamferRect(38f, 38f, 180f, 180f, 10f);
                    using (SolidBrush sb = new SolidBrush(IsoPalette.FloorHatch))
                    {
                        g.FillPolygon(sb, lid);
                    }
                    using (Pen pLid = new Pen(IsoPalette.FloorHighlight, 2.5f))
                    {
                        g.DrawPolygon(pLid, lid);
                    }
                    // Recessed pull-handle slot
                    using (SolidBrush slot = new SolidBrush(IsoPalette.MetalRecess))
                    {
                        g.FillRectangle(slot, 96f, 178f, 64f, 22f);
                    }
                    using (SolidBrush bar = new SolidBrush(IsoPalette.BoltSilver))
                    {
                        g.FillRectangle(bar, 106f, 185f, 44f, 7f);
                    }
                    // 4 locking dogs
                    using (SolidBrush dog = new SolidBrush(IsoPalette.MetalLight))
                    {
                        g.FillRectangle(dog, 52f, 52f, 18f, 10f);
                        g.FillRectangle(dog, 186f, 52f, 18f, 10f);
                        g.FillRectangle(dog, 52f, 194f, 18f, 10f);
                        g.FillRectangle(dog, 186f, 194f, 18f, 10f);
                    }
                    break;

                case 6: // Floor_Caution_NESW (runs along +u / NE-SW near SE edge v=206..240)
                    DrawFloorCautionStrip(g, new RectangleF(12f, 202f, 232f, 38f));
                    break;

                case 7: // Floor_Caution_NWSE (runs along +v / NW-SE near SW edge u=16..54)
                    DrawFloorCautionStrip(g, new RectangleF(16f, 12f, 38f, 232f));
                    break;
            }
        }

        private static void DrawFloorCautionStrip(Graphics g, RectangleF r)
        {
            using (SolidBrush frame = new SolidBrush(IsoPalette.ConduitShell))
            {
                g.FillRectangle(frame, r.X - 3f, r.Y - 3f, r.Width + 6f, r.Height + 6f);
            }
            IsoMath.DrawHazardStripes(g, r, 16f, IsoMath.ScaleColor(IsoPalette.Amber, 0.90f), IsoPalette.MetalRecess);
            using (Pen rim = new Pen(IsoPalette.FloorSeam, 2.5f))
            {
                g.DrawRectangle(rim, r.X - 3f, r.Y - 3f, r.Width + 6f, r.Height + 6f);
            }
        }

        private static PointF[] ChamferRect(float x, float y, float w, float h, float c)
        {
            return new PointF[]
            {
                new PointF(x + c, y),
                new PointF(x + w - c, y),
                new PointF(x + w, y + c),
                new PointF(x + w, y + h - c),
                new PointF(x + w - c, y + h),
                new PointF(x + c, y + h),
                new PointF(x, y + h - c),
                new PointF(x, y + c)
            };
        }

        // =========================================================================
        // 2. MODULAR 2.5D WALLS (Full 128px, Low 72px, Detail & Ends)
        // =========================================================================
        private static void GenerateWalls(string texDir, string indivDir)
        {
            // Full-height walls (1024x768, 4x3 of 256x256)
            using (Bitmap sheetFull = IsoMath.CreateCanvas(1024, 768))
            {
                for (int i = 0; i < 12; i++)
                {
                    using (Bitmap cell = RenderWallModule(WallMasks[i], IsoMath.FullWallZ, false, 0))
                    {
                        IsoMath.BlitCell(sheetFull, cell, i % 4, i / 4, 256, 256);
                        IsoMath.SavePng(cell, Path.Combine(indivDir, "iso_wall_full_" + WallModuleNames[i] + ".png"));
                    }
                }
                IsoMath.SavePng(sheetFull, Path.Combine(texDir, "iso_walls_full.png"));
            }

            // Low walls with cyan waist stripe (1024x768, 4x3 of 256x256)
            using (Bitmap sheetLow = IsoMath.CreateCanvas(1024, 768))
            {
                for (int i = 0; i < 12; i++)
                {
                    using (Bitmap cell = RenderWallModule(WallMasks[i], IsoMath.LowWallZ, true, 0))
                    {
                        IsoMath.BlitCell(sheetLow, cell, i % 4, i / 4, 256, 256);
                        IsoMath.SavePng(cell, Path.Combine(indivDir, "iso_wall_low_" + WallModuleNames[i] + ".png"));
                    }
                }
                IsoMath.SavePng(sheetLow, Path.Combine(texDir, "iso_walls_low.png"));
            }

            // Wall End-Caps & Architectural Detail Variants (1024x512, 4x2 of 256x256)
            // 0: End NE (connects SW=4), 1: End SW (connects NE=1), 2: End NW (connects SE=2), 3: End SE (connects NW=8)
            // 4: Full Panel NE-SW (1|4, detail=1), 5: Full Panel NW-SE (2|8, detail=1)
            // 6: Low Glass NE-SW (1|4, detail=2), 7: Low Glass NW-SE (2|8, detail=2)
            int[] detailMasks = new int[] { 4, 1, 2, 8, 1 | 4, 2 | 8, 1 | 4, 2 | 8 };
            float[] detailHeights = new float[] { 128f, 128f, 128f, 128f, 128f, 128f, 72f, 72f };
            bool[] detailStripes = new bool[] { false, false, false, false, false, false, true, true };
            int[] detailModes = new int[] { 3, 3, 3, 3, 1, 1, 2, 2 };

            using (Bitmap sheetDetail = IsoMath.CreateCanvas(1024, 512))
            {
                for (int i = 0; i < 8; i++)
                {
                    using (Bitmap cell = RenderWallModule(detailMasks[i], detailHeights[i], detailStripes[i], detailModes[i]))
                    {
                        IsoMath.BlitCell(sheetDetail, cell, i % 4, i / 4, 256, 256);
                        IsoMath.SavePng(cell, Path.Combine(indivDir, WallDetailNames[i] + ".png"));
                    }
                }
                IsoMath.SavePng(sheetDetail, Path.Combine(texDir, "iso_walls_detail.png"));
            }
        }

        /// <summary>
        /// Renders a modular 2:1 isometric wall block.
        /// mask = -1 -> Full 1x1 standalone pillar (matching IsometricPrototype iso_wall_pillar/iso_wall_low).
        /// Otherwise mask uses bit0=NE(+a), bit1=SE(-b), bit2=SW(-a), bit3=NW(+b) with sleek 0.72-wide architectural wall core.
        /// detailMode: 0=standard, 1=service louver panel, 2=reinforced glass strip, 3=end-cap armor bumper.
        /// </summary>
        public static Bitmap RenderWallModule(int mask, float extrudeH, bool cyanStripe, int detailMode)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 256);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                const float cx = 128f;
                const float baseY = 256f;

                if (mask == -1)
                {
                    // Standalone full 1x1 heavy structural pillar (direct visual successor to IsometricPrototype)
                    IsoMath.DrawIsoBox(g, cx, baseY, 0.01f, 0.99f, 0.01f, 0.99f, 0f, extrudeH,
                        IsoPalette.WallTop, IsoPalette.WallFaceBase, IsoPalette.WallTopRimLight, true, 1.6f, true);
                    DrawWallSurfaceDecorations(g, cx, baseY, 0.01f, 0.99f, 0.01f, 0.99f, extrudeH, true, true, cyanStripe, 0);
                }
                else
                {
                    bool connNE = (mask & 1) != 0;
                    bool connSE = (mask & 2) != 0;
                    bool connSW = (mask & 4) != 0;
                    bool connNW = (mask & 8) != 0;

                    const float lo = 0.14f;
                    const float hi = 0.86f;

                    // Subtle base curb shadow on exposed sides
                    IsoMath.DrawFloorContactShadow(g, cx, baseY,
                        connSW ? 0f : 0.06f, connNE ? 1f : 0.94f,
                        connSE ? 0f : 0.06f, connNW ? 1f : 0.94f, 75);

                    // Draw wall arms & core in strict isometric back-to-front painter's order:
                    // 1. Far arms: NE and NW
                    if (connNE)
                        DrawWallSegmentNoTopSeam(g, cx, baseY, hi, 1.0f, lo, hi, extrudeH, false, true, cyanStripe);
                    if (connNW)
                        DrawWallSegmentNoTopSeam(g, cx, baseY, lo, hi, hi, 1.0f, extrudeH, true, false, cyanStripe);

                    // 2. Center core
                    DrawWallSegmentNoTopSeam(g, cx, baseY, lo, hi, lo, hi, extrudeH, !connSW, !connSE, cyanStripe);

                    // 3. Near arms: SW and SE (draw outer face solidly so standalone previews never look hollow;
                    //    when tiled side-by-side, the neighbor tile cleanly occludes the shared end face!)
                    if (connSW)
                        DrawWallSegmentNoTopSeam(g, cx, baseY, 0.0f, lo, lo, hi, extrudeH, true, true, cyanStripe);
                    if (connSE)
                        DrawWallSegmentNoTopSeam(g, cx, baseY, lo, hi, 0.0f, lo, extrudeH, true, true, cyanStripe);

                    // 4. Unified continuous Top Cap polygon (eliminates all internal seams between core & arms!)
                    List<PointF> topLoop = BuildWallTopLoop(cx, baseY, lo, hi, extrudeH, connNE, connSE, connSW, connNW);
                    PointF[] topPoly = topLoop.ToArray();
                    using (LinearGradientBrush br = new LinearGradientBrush(
                        IsoMath.Project(cx, baseY, 0f, 1f, extrudeH),
                        IsoMath.Project(cx, baseY, 1f, 0f, extrudeH),
                        IsoMath.ScaleColor(IsoPalette.WallTop, 1.12f),
                        IsoMath.ScaleColor(IsoPalette.WallTop, 0.88f)))
                    {
                        g.FillPolygon(br, topPoly);
                    }

                    // Inner recessed parapet groove along connected axes
                    DrawWallTopInset(g, cx, baseY, lo, hi, extrudeH, connNE, connSE, connSW, connNW);

                    // Crisp outer rim highlight on camera-facing top edges, dark bevel on far edges
                    DrawWallTopOutline(g, topPoly, cx, baseY, extrudeH, connNE, connSE, connSW, connNW);

                    // 5. Continuous face detailing (armor rib seams, waist trim, cyan stripe, louvers/glass/end-cap)
                    DrawModularWallFaceDetails(g, cx, baseY, lo, hi, extrudeH, connNE, connSE, connSW, connNW, cyanStripe, detailMode);
                }
            }
            IsoMath.ApplySubtleGrain(bmp, 300 + mask * 13 + (int)extrudeH + detailMode * 31, 3);
            return bmp;
        }

        private static void DrawWallSegmentNoTopSeam(
            Graphics g, float cx, float baseY,
            float a0, float a1, float b0, float b1, float zH,
            bool drawSwFace, bool drawSeFace, bool cyanStripe)
        {
            if (drawSwFace)
            {
                PointF[] sw = IsoMath.SwFaceQuad(cx, baseY, a0, b0, b1, 0f, zH);
                using (LinearGradientBrush br = new LinearGradientBrush(sw[0], sw[3],
                    IsoMath.ScaleColor(IsoPalette.WallFaceBase, 1.16f),
                    IsoMath.ScaleColor(IsoPalette.WallFaceBase, 0.96f)))
                {
                    g.FillPolygon(br, sw);
                }
                // Mid horizontal architectural trim band
                float midZ0 = zH * 0.44f;
                float midZ1 = zH * 0.56f;
                using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.WallMidTrim, 130)))
                {
                    g.FillPolygon(sb, IsoMath.SwFaceQuad(cx, baseY, a0, b0, b1, midZ0, midZ1));
                }
                if (cyanStripe)
                {
                    float cz0 = zH * 0.72f;
                    float cz1 = zH * 0.81f;
                    using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.NeonCyan, 200)))
                    {
                        g.FillPolygon(sb, IsoMath.SwFaceQuad(cx, baseY, a0, b0, b1, cz0, cz1));
                    }
                    using (SolidBrush core = new SolidBrush(IsoMath.WithAlpha(IsoPalette.CyanCore, 120)))
                    {
                        g.FillPolygon(core, IsoMath.SwFaceQuad(cx, baseY, a0, b0, b1, cz0 + 1.5f, cz1 - 1.5f));
                    }
                }
                // Bottom skirting shadow
                using (SolidBrush sk = new SolidBrush(IsoMath.WithAlpha(IsoPalette.WallSkirt, 215)))
                {
                    g.FillPolygon(sk, IsoMath.SwFaceQuad(cx, baseY, a0, b0, b1, 0f, 5.5f));
                }
                using (Pen pBot = new Pen(IsoPalette.WallEdgeDark, 1.5f))
                {
                    g.DrawLine(pBot, sw[3], sw[2]);
                }
            }

            if (drawSeFace)
            {
                PointF[] se = IsoMath.SeFaceQuad(cx, baseY, a0, a1, b0, 0f, zH);
                using (LinearGradientBrush br = new LinearGradientBrush(se[0], se[3],
                    IsoMath.ScaleColor(IsoPalette.WallFaceBase, 0.76f),
                    IsoMath.ScaleColor(IsoPalette.WallFaceBase, 0.60f)))
                {
                    g.FillPolygon(br, se);
                }
                float midZ0 = zH * 0.44f;
                float midZ1 = zH * 0.56f;
                using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoMath.ScaleColor(IsoPalette.WallMidTrim, 0.68f), 130)))
                {
                    g.FillPolygon(sb, IsoMath.SeFaceQuad(cx, baseY, a0, a1, b0, midZ0, midZ1));
                }
                if (cyanStripe)
                {
                    float cz0 = zH * 0.72f;
                    float cz1 = zH * 0.81f;
                    using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoMath.ScaleColor(IsoPalette.NeonCyan, 0.66f), 195)))
                    {
                        g.FillPolygon(sb, IsoMath.SeFaceQuad(cx, baseY, a0, a1, b0, cz0, cz1));
                    }
                }
                using (SolidBrush sk = new SolidBrush(IsoMath.WithAlpha(IsoPalette.WallSkirt, 230)))
                {
                    g.FillPolygon(sk, IsoMath.SeFaceQuad(cx, baseY, a0, a1, b0, 0f, 5.5f));
                }
                using (Pen pBot = new Pen(IsoPalette.WallEdgeDark, 1.5f))
                {
                    g.DrawLine(pBot, se[3], se[2]);
                }
            }
        }

        private static List<PointF> BuildWallTopLoop(
            float cx, float baseY, float lo, float hi, float zH,
            bool connNE, bool connSE, bool connSW, bool connNW)
        {
            // Trace perimeter clockwise in (a,b) plane starting at (hi, hi) corner
            // (a goes NE, b goes NW):
            //   NW arm: a in [lo,hi], b in [hi,1]
            //   NE arm: a in [hi,1], b in [lo,hi]
            //   SE arm: a in [lo,hi], b in [0,lo]
            //   SW arm: a in [0,lo], b in [lo,hi]
            List<PointF> pts = new List<PointF>();
            Action<float, float> add = delegate(float a, float b)
            {
                PointF p = IsoMath.Project(cx, baseY, a, b, zH);
                if (pts.Count == 0 || Math.Abs(pts[pts.Count - 1].X - p.X) > 0.1f || Math.Abs(pts[pts.Count - 1].Y - p.Y) > 0.1f)
                {
                    pts.Add(p);
                }
            };

            // 1. North-East edge (going from NW corner towards NE)
            if (connNW)
            {
                add(lo, 1f);
                add(hi, 1f);
            }
            add(hi, hi);

            // 2. NE arm
            if (connNE)
            {
                add(1f, hi);
                add(1f, lo);
            }
            add(hi, lo);

            // 3. SE arm
            if (connSE)
            {
                add(hi, 0f);
                add(lo, 0f);
            }
            add(lo, lo);

            // 4. SW arm
            if (connSW)
            {
                add(0f, lo);
                add(0f, hi);
            }
            add(lo, hi);

            return pts;
        }

        private static void DrawWallTopInset(
            Graphics g, float cx, float baseY, float lo, float hi, float zH,
            bool connNE, bool connSE, bool connSW, bool connNW)
        {
            const float pLo = 0.28f;
            const float pHi = 0.72f;
            List<PointF> innerLoop = BuildWallTopLoop(cx, baseY, pLo, pHi, zH, connNE, connSE, connSW, connNW);
            PointF[] inner = innerLoop.ToArray();
            using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.WallTopInner, 185)))
            {
                g.FillPolygon(sb, inner);
            }
            using (Pen pDark = new Pen(IsoMath.WithAlpha(IsoPalette.WallEdgeDark, 155), 1.3f))
            {
                g.DrawPolygon(pDark, inner);
            }
            // Corner cap bolts at center
            PointF cMid = IsoMath.Project(cx, baseY, 0.5f, 0.5f, zH);
            using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.WallTopRimLight, 95)))
            {
                g.FillEllipse(sb, cMid.X - 2.5f, cMid.Y - 1.5f, 5f, 3f);
            }
        }

        private static void DrawWallTopOutline(
            Graphics g, PointF[] poly, float cx, float baseY, float zH,
            bool connNE, bool connSE, bool connSW, bool connNW)
        {
            int n = poly.Length;
            for (int i = 0; i < n; i++)
            {
                PointF p1 = poly[i];
                PointF p2 = poly[(i + 1) % n];

                // Skip edges that lie exactly on a connected tile boundary (a=0, a=1, b=0, b=1)
                if (IsConnectedBoundaryEdge(p1, p2, cx, baseY, zH, connNE, connSE, connSW, connNW))
                {
                    continue;
                }

                // Determine if edge faces camera (south/lower half in screen Y -> highlight rim) or north (dark rim)
                // Edge normal pointing down-left or down-right gets rim highlight
                float dx = p2.X - p1.X;
                float dy = p2.Y - p1.Y;
                // Because polygon is traced CW in (a,b) which is CW in screen coords (N->E->S->W),
                // outward normal is (+dy, -dx) or (-dy, +dx). Let's check:
                // (hi,hi)->(hi,lo) goes SE (+dx, +dy); outward normal faces NE (up-right).
                // (hi,lo)->(lo,lo) goes SW (-dx, +dy); outward normal faces SE (down-right) -> camera-facing!
                // (lo,lo)->(lo,hi) goes NW (-dx, -dy); outward normal faces SW (down-left) -> camera-facing bright!
                bool isSwFacingEdge = (dx < -0.5f && dy < -0.5f);
                bool isSeFacingEdge = (dx < -0.5f && dy > 0.5f);

                if (isSwFacingEdge)
                {
                    using (Pen p = new Pen(IsoMath.WithAlpha(IsoPalette.WallTopRimLight, 195), 1.6f))
                    {
                        g.DrawLine(p, p1, p2);
                    }
                }
                else if (isSeFacingEdge)
                {
                    using (Pen p = new Pen(IsoMath.WithAlpha(IsoPalette.WallTopRimLight, 125), 1.4f))
                    {
                        g.DrawLine(p, p1, p2);
                    }
                }
                else
                {
                    using (Pen p = new Pen(IsoMath.WithAlpha(IsoPalette.WallEdgeDark, 215), 1.4f))
                    {
                        g.DrawLine(p, p1, p2);
                    }
                }
            }
        }

        private static bool IsConnectedBoundaryEdge(
            PointF p1, PointF p2, float cx, float baseY, float zH,
            bool connNE, bool connSE, bool connSW, bool connNW)
        {
            PointF mid = new PointF((p1.X + p2.X) * 0.5f, (p1.Y + p2.Y) * 0.5f);
            // Invert Project: a-b = (px-cx)/128, a+b = (baseY-zH-py)/64
            float diff = (mid.X - cx) / 128f;
            float sum = (baseY - zH - mid.Y) / 64f;
            float a = 0.5f * (sum + diff);
            float b = 0.5f * (sum - diff);
            const float eps = 0.02f;
            if (connNE && Math.Abs(a - 1f) < eps) return true;
            if (connSW && Math.Abs(a - 0f) < eps) return true;
            if (connNW && Math.Abs(b - 1f) < eps) return true;
            if (connSE && Math.Abs(b - 0f) < eps) return true;
            return false;
        }

        private static void DrawModularWallFaceDetails(
            Graphics g, float cx, float baseY, float lo, float hi, float zH,
            bool connNE, bool connSE, bool connSW, bool connNW, bool cyanStripe, int detailMode)
        {
            // Vertical panel rib seams & outer corner creases
            using (Pen pRibSW = new Pen(IsoMath.WithAlpha(IsoPalette.WallEdgeDark, 150), 1.2f))
            using (Pen pRibSE = new Pen(IsoMath.WithAlpha(IsoPalette.WallEdgeDark, 185), 1.2f))
            using (Pen pEdge = new Pen(IsoMath.WithAlpha(IsoPalette.WallEdgeDark, 225), 1.5f))
            {
                // Draw crisp outer silhouette verticals where wall terminates
                if (!connSW && !connSE)
                {
                    DrawVerticalLine(g, pEdge, cx, baseY, lo, lo, 0f, zH);
                }
                if (!connSW)
                {
                    DrawVerticalLine(g, pEdge, cx, baseY, lo, connNW ? 1f : hi, 0f, zH);
                }
                if (!connSE)
                {
                    DrawVerticalLine(g, pEdge, cx, baseY, connNE ? 1f : hi, lo, 0f, zH);
                }
                if (connSW)
                {
                    // Vertical rib along SE face at a=0.25, 0.50, 0.75
                    DrawVerticalLine(g, pRibSE, cx, baseY, 0.25f, lo, 5f, zH - 2f);
                    DrawVerticalLine(g, pRibSE, cx, baseY, 0.50f, lo, 5f, zH - 2f);
                    DrawVerticalLine(g, pRibSE, cx, baseY, 0.75f, lo, 5f, zH - 2f);
                }
                if (connNW && !connSW)
                {
                    DrawVerticalLine(g, pRibSW, cx, baseY, lo, 0.25f, 5f, zH - 2f);
                    DrawVerticalLine(g, pRibSW, cx, baseY, lo, 0.50f, 5f, zH - 2f);
                    DrawVerticalLine(g, pRibSW, cx, baseY, lo, 0.75f, 5f, zH - 2f);
                }
                if (connNE && !connSE)
                {
                    DrawVerticalLine(g, pRibSE, cx, baseY, 0.50f, lo, 5f, zH - 2f);
                    DrawVerticalLine(g, pRibSE, cx, baseY, 0.75f, lo, 5f, zH - 2f);
                }
                if (connSE)
                {
                    DrawVerticalLine(g, pRibSW, cx, baseY, lo, 0.25f, 5f, zH - 2f);
                    DrawVerticalLine(g, pRibSW, cx, baseY, lo, 0.50f, 5f, zH - 2f);
                    DrawVerticalLine(g, pEdge, cx, baseY, hi, 0f, 0f, zH);
                    DrawVerticalLine(g, pEdge, cx, baseY, lo, 0f, 0f, zH);
                }
            }

            // Detail Mode 1: Recessed Service Louver Panel on Straight Full Walls
            if (detailMode == 1)
            {
                if (connNE && connSW) // SE face exposed (a: 0..1 at b=lo)
                {
                    GraphicsState st = g.Save();
                    using (Matrix m = IsoMath.MakeSeFaceMatrix(cx, baseY, 0.16f, 0.84f, lo, 18f, zH - 18f, 100f, 100f))
                    {
                        g.Transform = m;
                        DrawWallServicePanel2D(g, false);
                    }
                    g.Restore(st);
                }
                else if (connNW && connSE) // SW face exposed (b: 0..1 at a=lo)
                {
                    GraphicsState st = g.Save();
                    using (Matrix m = IsoMath.MakeSwFaceMatrix(cx, baseY, lo, 0.16f, 0.84f, 18f, zH - 18f, 100f, 100f))
                    {
                        g.Transform = m;
                        DrawWallServicePanel2D(g, true);
                    }
                    g.Restore(st);
                }
            }
            // Detail Mode 2: Reinforced Observation Glass Strip on Low Walls
            else if (detailMode == 2)
            {
                if (connNE && connSW)
                {
                    GraphicsState st = g.Save();
                    using (Matrix m = IsoMath.MakeSeFaceMatrix(cx, baseY, 0.12f, 0.88f, lo, 28f, zH - 14f, 100f, 40f))
                    {
                        g.Transform = m;
                        DrawWallGlassInset2D(g, false);
                    }
                    g.Restore(st);
                }
                else if (connNW && connSE)
                {
                    GraphicsState st = g.Save();
                    using (Matrix m = IsoMath.MakeSwFaceMatrix(cx, baseY, lo, 0.12f, 0.88f, 28f, zH - 14f, 100f, 40f))
                    {
                        g.Transform = m;
                        DrawWallGlassInset2D(g, true);
                    }
                    g.Restore(st);
                }
            }
            // Detail Mode 3: Reinforced End-Cap Bumper with Amber Caution Marks
            else if (detailMode == 3)
            {
                if (!connSW && connNE) // SW end exposed at a=lo
                {
                    GraphicsState st = g.Save();
                    using (Matrix m = IsoMath.MakeSwFaceMatrix(cx, baseY, lo, lo + 0.08f, hi - 0.08f, 14f, zH - 14f, 100f, 100f))
                    {
                        g.Transform = m;
                        DrawWallEndBumper2D(g, true);
                    }
                    g.Restore(st);
                }
                else if (!connSE && connNW) // SE end exposed at b=lo
                {
                    GraphicsState st = g.Save();
                    using (Matrix m = IsoMath.MakeSeFaceMatrix(cx, baseY, lo + 0.08f, hi - 0.08f, lo, 14f, zH - 14f, 100f, 100f))
                    {
                        g.Transform = m;
                        DrawWallEndBumper2D(g, false);
                    }
                    g.Restore(st);
                }
            }
        }

        private static void DrawWallSurfaceDecorations(
            Graphics g, float cx, float baseY,
            float a0, float a1, float b0, float b1, float zH,
            bool hasSw, bool hasSe, bool cyanStripe, int mode)
        {
            // Mid trim & vertical architectural panel seams matching IsometricPrototype pillar/low wall
            if (hasSw)
            {
                using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.WallMidTrim, 130)))
                {
                    g.FillPolygon(sb, IsoMath.SwFaceQuad(cx, baseY, a0, b0, b1, zH * 0.44f, zH * 0.55f));
                }
                if (cyanStripe)
                {
                    using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.NeonCyan, 205)))
                    {
                        g.FillPolygon(sb, IsoMath.SwFaceQuad(cx, baseY, a0, b0, b1, zH * 0.72f, zH * 0.81f));
                    }
                }
                using (Pen pRib = new Pen(IsoMath.WithAlpha(IsoPalette.WallEdgeDark, 155), 1.3f))
                {
                    DrawVerticalLine(g, pRib, cx, baseY, a0, 0.25f, 5f, zH - 1f);
                    DrawVerticalLine(g, pRib, cx, baseY, a0, 0.55f, 5f, zH - 1f);
                    DrawVerticalLine(g, pRib, cx, baseY, a0, 0.82f, 5f, zH - 1f);
                }
            }
            if (hasSe)
            {
                using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoMath.ScaleColor(IsoPalette.WallMidTrim, 0.68f), 130)))
                {
                    g.FillPolygon(sb, IsoMath.SeFaceQuad(cx, baseY, a0, a1, b0, zH * 0.44f, zH * 0.55f));
                }
                if (cyanStripe)
                {
                    using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoMath.ScaleColor(IsoPalette.NeonCyan, 0.66f), 195)))
                    {
                        g.FillPolygon(sb, IsoMath.SeFaceQuad(cx, baseY, a0, a1, b0, zH * 0.72f, zH * 0.81f));
                    }
                }
                using (Pen pRib = new Pen(IsoMath.WithAlpha(IsoPalette.WallEdgeDark, 190), 1.3f))
                {
                    DrawVerticalLine(g, pRib, cx, baseY, 0.25f, b0, 5f, zH - 1f);
                    DrawVerticalLine(g, pRib, cx, baseY, 0.55f, b0, 5f, zH - 1f);
                    DrawVerticalLine(g, pRib, cx, baseY, 0.82f, b0, 5f, zH - 1f);
                }
            }
        }

        private static void DrawWallServicePanel2D(Graphics g, bool isBrightSide)
        {
            float mul = isBrightSide ? 1.0f : 0.72f;
            using (SolidBrush bg = new SolidBrush(IsoMath.ScaleColor(IsoPalette.MetalRecess, mul)))
            {
                g.FillRectangle(bg, 4f, 4f, 92f, 92f);
            }
            using (SolidBrush plate = new SolidBrush(IsoMath.ScaleColor(IsoPalette.WallFaceBase, mul * 1.08f)))
            {
                g.FillRectangle(plate, 10f, 10f, 80f, 80f);
            }
            // Louver vents
            using (SolidBrush vent = new SolidBrush(IsoPalette.WallEdgeDark))
            {
                for (float y = 22f; y <= 58f; y += 10f)
                {
                    g.FillRectangle(vent, 18f, y, 64f, 5f);
                }
            }
            // Status micro-LED + service latch
            IsoMath.DrawGlowLed(g, 24f, 76f, 3.2f, IsoMath.ScaleColor(IsoPalette.NeonCyan, mul), IsoPalette.CyanCore, true);
            using (SolidBrush latch = new SolidBrush(IsoMath.ScaleColor(IsoPalette.BoltSilver, mul)))
            {
                g.FillRectangle(latch, 56f, 72f, 24f, 8f);
            }
            using (Pen rim = new Pen(IsoPalette.WallEdgeDark, 2.2f))
            {
                g.DrawRectangle(rim, 4f, 4f, 92f, 92f);
            }
        }

        private static void DrawWallGlassInset2D(Graphics g, bool isBrightSide)
        {
            float mul = isBrightSide ? 1.0f : 0.74f;
            using (SolidBrush frame = new SolidBrush(IsoPalette.MetalRecess))
            {
                g.FillRectangle(frame, 0f, 0f, 100f, 40f);
            }
            using (LinearGradientBrush glass = new LinearGradientBrush(
                new PointF(0, 0), new PointF(100, 40),
                IsoMath.ScaleColor(IsoPalette.ScreenBgCyan, mul * 1.4f),
                IsoMath.ScaleColor(IsoPalette.ScreenBgBlue, mul * 0.8f)))
            {
                g.FillRectangle(glass, 5f, 5f, 90f, 30f);
            }
            // Specular diagonal reflection streak
            using (SolidBrush spec = new SolidBrush(IsoMath.WithAlpha(IsoPalette.IceWhite, isBrightSide ? 75 : 42)))
            {
                PointF[] streak = new PointF[]
                {
                    new PointF(22f, 5f), new PointF(38f, 5f), new PointF(26f, 35f), new PointF(10f, 35f)
                };
                g.FillPolygon(spec, streak);
                PointF[] streak2 = new PointF[]
                {
                    new PointF(44f, 5f), new PointF(50f, 5f), new PointF(38f, 35f), new PointF(32f, 35f)
                };
                g.FillPolygon(spec, streak2);
            }
            using (Pen p = new Pen(IsoMath.WithAlpha(IsoPalette.NeonCyan, isBrightSide ? 150 : 95), 2f))
            {
                g.DrawRectangle(p, 5f, 5f, 90f, 30f);
            }
        }

        private static void DrawWallEndBumper2D(Graphics g, bool isBrightSide)
        {
            float mul = isBrightSide ? 1.0f : 0.72f;
            using (SolidBrush plate = new SolidBrush(IsoMath.ScaleColor(IsoPalette.ConduitShell, mul)))
            {
                g.FillRectangle(plate, 10f, 6f, 80f, 88f);
            }
            IsoMath.DrawHazardStripes(g, new RectangleF(16f, 70f, 68f, 16f), 10f,
                IsoMath.ScaleColor(IsoPalette.Amber, mul), IsoPalette.MetalRecess);
            using (Pen p = new Pen(IsoPalette.WallEdgeDark, 2.5f))
            {
                g.DrawRectangle(p, 10f, 6f, 80f, 88f);
            }
        }

        private static void DrawVerticalLine(Graphics g, Pen pen, float cx, float baseY, float a, float b, float z0, float z1)
        {
            g.DrawLine(pen, IsoMath.Project(cx, baseY, a, b, z0), IsoMath.Project(cx, baseY, a, b, z1));
        }

        // =========================================================================
        // 3. ISOMETRIC FIBER CONDUITS (16-State Online/Offline + Extras)
        // =========================================================================
        private static void GenerateConduits(string texDir, string indivDir)
        {
            using (Bitmap sheetOn = IsoMath.CreateCanvas(1024, 512))
            using (Bitmap sheetOff = IsoMath.CreateCanvas(1024, 512))
            {
                for (int mask = 0; mask < 16; mask++)
                {
                    int col = mask % 4;
                    int row = mask / 4;
                    using (Bitmap cOn = RenderConduitTile(mask, true))
                    using (Bitmap cOff = RenderConduitTile(mask, false))
                    {
                        IsoMath.BlitCell(sheetOn, cOn, col, row, 256, 128);
                        IsoMath.BlitCell(sheetOff, cOff, col, row, 256, 128);
                        IsoMath.SavePng(cOn, Path.Combine(indivDir, string.Format("iso_conduit_online_{0:D2}.png", mask)));
                        IsoMath.SavePng(cOff, Path.Combine(indivDir, string.Format("iso_conduit_offline_{0:D2}.png", mask)));
                    }
                }
                IsoMath.SavePng(sheetOn, Path.Combine(texDir, "iso_conduits_online.png"));
                IsoMath.SavePng(sheetOff, Path.Combine(texDir, "iso_conduits_offline.png"));
            }

            // Extras (1024x512, 4x2 of 256x256)
            using (Bitmap sheetEx = IsoMath.CreateCanvas(1024, 512))
            {
                for (int i = 0; i < 8; i++)
                {
                    using (Bitmap cell = RenderConduitExtra(i))
                    {
                        IsoMath.BlitCell(sheetEx, cell, i % 4, i / 4, 256, 256);
                        IsoMath.SavePng(cell, Path.Combine(indivDir, ConduitExtraNames[i] + ".png"));
                    }
                }
                IsoMath.SavePng(sheetEx, Path.Combine(texDir, "iso_conduits_extras.png"));
            }
        }

        /// <summary>
        /// Renders a 2:1 isometric floor fiber conduit tile (256x128).
        /// mask bits: bit0=NE(+u), bit1=SE(+v), bit2=SW(-u), bit3=NW(-v).
        /// </summary>
        public static Bitmap RenderConduitTile(int mask, bool online)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 128);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                PointF[] diamond = IsoMath.FloorDiamond(128f, 128f, 0f);
                using (GraphicsPath clip = new GraphicsPath())
                {
                    clip.AddPolygon(diamond);
                    g.SetClip(clip);

                    GraphicsState st = g.Save();
                    using (Matrix m = IsoMath.MakeFloorPlaneMatrix(128f, 128f, 0f, 1f, 0f, 1f, 0f, 256f, 256f))
                    {
                        g.Transform = m;
                        DrawConduit2D(g, mask, online);
                    }
                    g.Restore(st);
                }
            }
            return bmp;
        }

        private static void DrawConduit2D(Graphics g, int mask, bool online)
        {
            bool ne = (mask & 1) != 0;
            bool se = (mask & 2) != 0;
            bool sw = (mask & 4) != 0;
            bool nw = (mask & 8) != 0;

            PointF center = new PointF(128f, 128f);
            List<PointF> arms = new List<PointF>();
            if (ne) arms.Add(new PointF(262f, 128f));
            if (se) arms.Add(new PointF(128f, 262f));
            if (sw) arms.Add(new PointF(-6f, 128f));
            if (nw) arms.Add(new PointF(128f, -6f));

            // 1. Metallic outer channel shell (width 42px in 256x256 floor space)
            using (Pen pOuter = new Pen(IsoPalette.FloorSeam, 48f))
            using (Pen pShell = new Pen(IsoPalette.ConduitShell, 40f))
            using (Pen pRim = new Pen(IsoPalette.ConduitRim, 32f))
            using (Pen pTrench = new Pen(IsoPalette.ConduitTrench, 24f))
            {
                pOuter.StartCap = pOuter.EndCap = LineCap.Flat;
                pShell.StartCap = pShell.EndCap = LineCap.Flat;
                pRim.StartCap = pRim.EndCap = LineCap.Flat;
                pTrench.StartCap = pTrench.EndCap = LineCap.Flat;

                foreach (PointF end in arms)
                {
                    g.DrawLine(pOuter, center, end);
                }
                // Center hub
                if (arms.Count != 2 || !((ne && sw) || (nw && se)))
                {
                    PointF[] hubOuter = ChamferRect(98f, 98f, 60f, 60f, 12f);
                    using (SolidBrush sb = new SolidBrush(IsoPalette.FloorSeam)) g.FillPolygon(sb, hubOuter);
                }
                foreach (PointF end in arms)
                {
                    g.DrawLine(pShell, center, end);
                }
                if (arms.Count != 2 || !((ne && sw) || (nw && se)))
                {
                    PointF[] hub = ChamferRect(102f, 102f, 52f, 52f, 10f);
                    using (SolidBrush sb = new SolidBrush(IsoPalette.ConduitShell)) g.FillPolygon(sb, hub);
                    using (Pen pr = new Pen(IsoPalette.ConduitRim, 2.5f)) g.DrawPolygon(pr, hub);
                }
                foreach (PointF end in arms)
                {
                    g.DrawLine(pRim, center, end);
                }
                foreach (PointF end in arms)
                {
                    g.DrawLine(pTrench, center, end);
                }
                if (arms.Count != 2 || !((ne && sw) || (nw && se)))
                {
                    using (SolidBrush sb = new SolidBrush(IsoPalette.ConduitTrench))
                    {
                        g.FillEllipse(sb, 110f, 110f, 36f, 36f);
                    }
                }
            }

            // 2. Fiber optic core (Glowing Cyan when online, Dark Steel when offline)
            if (online)
            {
                foreach (PointF end in arms)
                {
                    IsoMath.DrawGlowLine(g, center, end, 4.5f, IsoPalette.NeonCyan, IsoPalette.CyanCore);
                }
                if (arms.Count == 0 || arms.Count != 2 || !((ne && sw) || (nw && se)))
                {
                    IsoMath.DrawGlowLed(g, 128f, 128f, 8.5f, IsoPalette.NeonCyan, IsoPalette.CyanCore, true);
                }
            }
            else
            {
                using (Pen pOff = new Pen(IsoPalette.FiberOffline, 9f))
                using (Pen pHi = new Pen(IsoPalette.FiberOffRim, 3f))
                {
                    foreach (PointF end in arms)
                    {
                        g.DrawLine(pOff, center, end);
                        g.DrawLine(pHi, center, end);
                    }
                }
                if (arms.Count == 0 || arms.Count != 2 || !((ne && sw) || (nw && se)))
                {
                    IsoMath.DrawGlowLed(g, 128f, 128f, 7.5f, IsoPalette.FiberOffline, IsoPalette.FiberOffRim, false);
                }
            }

            // 3. Protective steel clamp bars across straight arms
            using (SolidBrush clamp = new SolidBrush(IsoPalette.ConduitRim))
            using (Pen cEdge = new Pen(IsoPalette.FloorSeam, 2f))
            {
                if (ne) DrawClampBar(g, clamp, cEdge, 198f, 128f, true);
                if (sw) DrawClampBar(g, clamp, cEdge, 58f, 128f, true);
                if (se) DrawClampBar(g, clamp, cEdge, 128f, 198f, false);
                if (nw) DrawClampBar(g, clamp, cEdge, 128f, 58f, false);
            }
        }

        private static void DrawClampBar(Graphics g, Brush fill, Pen edge, float x, float y, bool verticalBar)
        {
            RectangleF r = verticalBar ? new RectangleF(x - 6f, y - 22f, 12f, 44f) : new RectangleF(x - 22f, y - 6f, 44f, 12f);
            g.FillRectangle(fill, r);
            g.DrawRectangle(edge, r.X, r.Y, r.Width, r.Height);
            // Center translucent slot so fiber stays visible
            RectangleF slot = verticalBar ? new RectangleF(x - 4f, y - 7f, 8f, 14f) : new RectangleF(x - 7f, y - 4f, 14f, 8f);
            using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.ConduitTrench, 175)))
            {
                g.FillRectangle(sb, slot);
            }
        }

        private static Bitmap RenderConduitExtra(int index)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 256);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                const float cx = 128f;
                const float baseY = 256f;

                switch (index)
                {
                    case 0: // Cut Isolator NE-SW
                    case 1: // Cut Isolator NW-SE
                        bool isNesw = (index == 0);
                        // Stub offline conduits on floor
                        GraphicsState st0 = g.Save();
                        using (Matrix m = IsoMath.MakeFloorPlaneMatrix(cx, baseY, 0f, 1f, 0f, 1f, 0f, 256f, 256f))
                        {
                            g.Transform = m;
                            DrawConduit2D(g, isNesw ? (1 | 4) : (2 | 8), false);
                        }
                        g.Restore(st0);
                        // Raised amber-black armored isolation box straddling cut point
                        IsoMath.DrawFloorContactShadow(g, cx, baseY, 0.25f, 0.75f, 0.25f, 0.75f, 100);
                        IsoMath.DrawIsoBox(g, cx, baseY, 0.30f, 0.70f, 0.30f, 0.70f, 0f, 28f,
                            IsoPalette.ConduitShell, IsoPalette.MetalSW, IsoPalette.Amber, true, 1.5f, false);
                        // Hazard top plate + twin amber warning LEDs
                        GraphicsState stTop = g.Save();
                        using (Matrix mt = IsoMath.MakeFloorPlaneMatrix(cx, baseY, 0.34f, 0.66f, 0.34f, 0.66f, 28.5f, 100f, 100f))
                        {
                            g.Transform = mt;
                            IsoMath.DrawHazardStripes(g, new RectangleF(4f, 4f, 92f, 92f), 16f, IsoPalette.Amber, IsoPalette.MetalRecess);
                            using (SolidBrush mid = new SolidBrush(IsoPalette.MetalDark))
                            {
                                g.FillRectangle(mid, 22f, 22f, 56f, 56f);
                            }
                            using (Pen xPen = new Pen(IsoPalette.Amber, 8f))
                            {
                                g.DrawLine(xPen, 34f, 34f, 66f, 66f);
                                g.DrawLine(xPen, 66f, 34f, 34f, 66f);
                            }
                        }
                        g.Restore(stTop);
                        break;

                    case 2: // Wall Riser SW (Online) - sits at SW wall face a=0.14 climbing z=0..112
                    case 3: // Wall Riser SW (Offline)
                        DrawWallConduitRiser(g, cx, baseY, true, index == 2);
                        break;

                    case 4: // Wall Riser SE (Online) - sits at SE wall face b=0.14 climbing z=0..112
                    case 5: // Wall Riser SE (Offline)
                        DrawWallConduitRiser(g, cx, baseY, false, index == 4);
                        break;

                    case 6: // Floor Device Node Port (Online)
                    case 7: // Floor Device Node Port (Offline)
                        DrawFloorNodePort(g, cx, baseY, index == 6);
                        break;
                }
            }
            return bmp;
        }

        private static void DrawWallConduitRiser(Graphics g, float cx, float baseY, bool isSwWall, bool online)
        {
            // Floor lead-in stub from front edge to wall foot
            GraphicsState stF = g.Save();
            using (Matrix mf = IsoMath.MakeFloorPlaneMatrix(cx, baseY, 0f, 1f, 0f, 1f, 0f, 256f, 256f))
            {
                g.Transform = mf;
                DrawConduit2D(g, isSwWall ? 4 : 2, online);
            }
            g.Restore(stF);

            // Vertical armored riser tube climbing up wall face
            float a0 = isSwWall ? 0.42f : 0.43f;
            float a1 = isSwWall ? 0.56f : 0.57f;
            float b0 = isSwWall ? 0.43f : 0.42f;
            float b1 = isSwWall ? 0.57f : 0.56f;

            IsoMath.DrawIsoBox(g, cx, baseY, a0, a1, b0, b1, 0f, 108f,
                IsoPalette.ConduitShell, IsoPalette.MetalSW, IsoPalette.ConduitRim, false, 1.3f, false);

            // Glowing fiber channel along visible face
            GraphicsState stW = g.Save();
            using (Matrix mw = isSwWall
                ? IsoMath.MakeSwFaceMatrix(cx, baseY, a0, b0, b1, 4f, 104f, 40f, 200f)
                : IsoMath.MakeSeFaceMatrix(cx, baseY, a0, a1, b0, 4f, 104f, 40f, 200f))
            {
                g.Transform = mw;
                using (SolidBrush trench = new SolidBrush(IsoPalette.ConduitTrench))
                {
                    g.FillRectangle(trench, 11f, 0f, 18f, 200f);
                }
                if (online)
                {
                    Color glow = isSwWall ? IsoPalette.NeonCyan : IsoMath.ScaleColor(IsoPalette.NeonCyan, 0.78f);
                    IsoMath.DrawGlowLine(g, new PointF(20f, 4f), new PointF(20f, 196f), 4f, glow, IsoPalette.CyanCore);
                }
                else
                {
                    using (Pen pOff = new Pen(IsoPalette.FiberOffline, 7f))
                    {
                        g.DrawLine(pOff, 20f, 4f, 20f, 196f);
                    }
                }
                // Wall mounting clamps
                using (SolidBrush cl = new SolidBrush(IsoPalette.ConduitRim))
                {
                    g.FillRectangle(cl, 2f, 38f, 36f, 12f);
                    g.FillRectangle(cl, 2f, 108f, 36f, 12f);
                    g.FillRectangle(cl, 2f, 168f, 36f, 12f);
                }
            }
            g.Restore(stW);

            // Top junction cap
            IsoMath.DrawIsoBox(g, cx, baseY, a0 - 0.03f, a1 + 0.03f, b0 - 0.03f, b1 + 0.03f, 104f, 116f,
                IsoPalette.MetalTop, IsoPalette.MetalSW, IsoPalette.BoltSilver, false, 1.3f, false);
        }

        private static void DrawFloorNodePort(Graphics g, float cx, float baseY, bool online)
        {
            // Raised octagonal flange plate at center of diamond
            IsoMath.DrawFloorContactShadow(g, cx, baseY, 0.22f, 0.78f, 0.22f, 0.78f, 95);
            GraphicsState st = g.Save();
            using (Matrix m = IsoMath.MakeFloorPlaneMatrix(cx, baseY, 0.20f, 0.80f, 0.20f, 0.80f, 2f, 160f, 160f))
            {
                g.Transform = m;
                PointF[] oct = ChamferRect(10f, 10f, 140f, 140f, 36f);
                using (SolidBrush sb = new SolidBrush(IsoPalette.ConduitShell)) g.FillPolygon(sb, oct);
                using (Pen pr = new Pen(IsoPalette.ConduitRim, 4f)) g.DrawPolygon(pr, oct);
                using (SolidBrush pit = new SolidBrush(IsoPalette.ConduitTrench)) g.FillEllipse(pit, 32f, 32f, 96f, 96f);

                if (online)
                {
                    using (Pen g1 = new Pen(IsoMath.WithAlpha(IsoPalette.NeonCyan, 70), 12f)) g.DrawEllipse(g1, 44f, 44f, 72f, 72f);
                    using (Pen r1 = new Pen(IsoPalette.NeonCyan, 5f)) g.DrawEllipse(r1, 44f, 44f, 72f, 72f);
                    IsoMath.DrawGlowLed(g, 80f, 80f, 14f, IsoPalette.NeonCyan, IsoPalette.CyanCore, true);
                }
                else
                {
                    using (Pen r1 = new Pen(IsoPalette.FiberOffline, 5f)) g.DrawEllipse(r1, 44f, 44f, 72f, 72f);
                    IsoMath.DrawGlowLed(g, 80f, 80f, 12f, IsoPalette.FiberOffline, IsoPalette.FiberOffRim, false);
                }

                // 6 flange bolts
                for (int k = 0; k < 6; k++)
                {
                    double ang = k * Math.PI / 3.0;
                    float bx = 80f + (float)Math.Cos(ang) * 56f;
                    float by = 80f + (float)Math.Sin(ang) * 56f;
                    using (SolidBrush b = new SolidBrush(IsoPalette.BoltSilver))
                    {
                        g.FillEllipse(b, bx - 4.5f, by - 4.5f, 9f, 9f);
                    }
                }
            }
            g.Restore(st);
        }

        // =========================================================================
        // 4. ISOMETRIC FLOOR DECALS (1024x384, 4x3 of 256x128)
        // =========================================================================
        private static void GenerateDecals(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(1024, 384))
            {
                for (int i = 0; i < 12; i++)
                {
                    using (Bitmap cell = RenderDecalTile(i))
                    {
                        IsoMath.BlitCell(sheet, cell, i % 4, i / 4, 256, 128);
                        IsoMath.SavePng(cell, Path.Combine(indivDir, DecalNames[i] + ".png"));
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_floor_decals.png"));
            }
        }

        public static Bitmap RenderDecalTile(int index)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 128);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                GraphicsState st = g.Save();
                using (Matrix m = IsoMath.MakeFloorPlaneMatrix(128f, 128f, 0.05f, 0.95f, 0.05f, 0.95f, 0f, 256f, 256f))
                {
                    g.Transform = m;
                    DrawDecal2D(g, index);
                }
                g.Restore(st);
            }
            return bmp;
        }

        private static void DrawDecal2D(Graphics g, int index)
        {
            switch (index)
            {
                case 0: // Arrow NE (+u)
                case 1: // Arrow SE (+v)
                case 2: // Arrow SW (-u)
                case 3: // Arrow NW (-v)
                    GraphicsState stA = g.Save();
                    g.TranslateTransform(128f, 128f);
                    g.RotateTransform(index * 90f); // 0=+u(NE), 90=+v(SE), 180=-u(SW), 270=-v(NW)
                    g.TranslateTransform(-128f, -128f);
                    Color arrowCol = (index % 2 == 0) ? IsoPalette.NeonCyan : IsoPalette.Amber;
                    // Segmented stencil arrow pointing right (+u)
                    using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(arrowCol, 215)))
                    {
                        g.FillRectangle(sb, 34f, 98f, 22f, 60f);
                        g.FillRectangle(sb, 68f, 98f, 30f, 60f);
                        PointF[] head = new PointF[]
                        {
                            new PointF(112f, 52f), new PointF(224f, 128f), new PointF(112f, 204f),
                            new PointF(112f, 162f), new PointF(162f, 128f), new PointF(112f, 94f)
                        };
                        g.FillPolygon(sb, head);
                    }
                    // Side guide ticks
                    using (Pen pTick = new Pen(IsoMath.WithAlpha(arrowCol, 120), 4f))
                    {
                        g.DrawLine(pTick, 36f, 68f, 96f, 68f);
                        g.DrawLine(pTick, 36f, 188f, 96f, 188f);
                    }
                    g.Restore(stA);
                    break;

                case 4: // Hazard Stripe Plate
                    using (SolidBrush frame = new SolidBrush(IsoPalette.ConduitShell))
                    {
                        g.FillPolygon(frame, ChamferRect(20f, 74f, 216f, 108f, 16f));
                    }
                    IsoMath.DrawHazardStripes(g, new RectangleF(34f, 88f, 188f, 80f), 20f, IsoPalette.Amber, IsoPalette.MetalRecess);
                    using (Pen pr = new Pen(IsoPalette.ConduitRim, 3.5f))
                    {
                        g.DrawPolygon(pr, ChamferRect(20f, 74f, 216f, 108f, 16f));
                    }
                    break;

                case 5: // Maintenance Zone Bracket Frame (Cyan)
                    DrawCornerBrackets2D(g, 24f, 24f, 208f, 208f, 44f, IsoPalette.NeonCyan);
                    using (Pen dash = new Pen(IsoMath.WithAlpha(IsoPalette.NeonCyan, 95), 3f))
                    {
                        dash.DashStyle = DashStyle.Dash;
                        g.DrawRectangle(dash, 44f, 44f, 168f, 168f);
                    }
                    using (Pen cross = new Pen(IsoMath.WithAlpha(IsoPalette.NeonCyan, 160), 4f))
                    {
                        g.DrawLine(cross, 114f, 128f, 142f, 128f);
                        g.DrawLine(cross, 128f, 114f, 128f, 142f);
                    }
                    break;

                case 6: // Robot Dock Cross Pad
                    PointF[] octDock = ChamferRect(28f, 28f, 200f, 200f, 46f);
                    using (SolidBrush sb = new SolidBrush(IsoPalette.ConduitShell)) g.FillPolygon(sb, octDock);
                    using (Pen pr = new Pen(IsoPalette.ConduitRim, 4f)) g.DrawPolygon(pr, octDock);
                    using (SolidBrush core = new SolidBrush(IsoPalette.MetalRecess)) g.FillEllipse(core, 52f, 52f, 152f, 152f);
                    using (SolidBrush seg = new SolidBrush(IsoPalette.IceWhite))
                    {
                        g.FillRectangle(seg, 116f, 60f, 24f, 42f);
                        g.FillRectangle(seg, 116f, 154f, 24f, 42f);
                        g.FillRectangle(seg, 60f, 116f, 42f, 24f);
                        g.FillRectangle(seg, 154f, 116f, 42f, 24f);
                    }
                    IsoMath.DrawGlowLed(g, 128f, 128f, 16f, IsoPalette.NeonCyan, IsoPalette.CyanCore, true);
                    break;

                case 7: // Checkpoint Diamond Pad
                    PointF[] outerD = new PointF[] { new PointF(128, 22), new PointF(234, 128), new PointF(128, 234), new PointF(22, 128) };
                    PointF[] innerD = new PointF[] { new PointF(128, 56), new PointF(200, 128), new PointF(128, 200), new PointF(56, 128) };
                    PointF[] coreD  = new PointF[] { new PointF(128, 86), new PointF(170, 128), new PointF(128, 170), new PointF(86, 128) };
                    using (SolidBrush sb = new SolidBrush(IsoPalette.ConduitShell)) g.FillPolygon(sb, outerD);
                    using (Pen pr = new Pen(IsoPalette.ConduitRim, 4f)) g.DrawPolygon(pr, outerD);
                    using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.NeonCyan, 110))) g.FillPolygon(sb, innerD);
                    using (Pen pc = new Pen(IsoPalette.NeonCyan, 5f)) g.DrawPolygon(pc, innerD);
                    using (SolidBrush sb = new SolidBrush(IsoPalette.CyanCore)) g.FillPolygon(sb, coreD);
                    break;

                case 8: // Power Socket Pad (Amber Lightning)
                    PointF[] octPow = ChamferRect(28f, 28f, 200f, 200f, 34f);
                    using (SolidBrush sb = new SolidBrush(IsoPalette.ConduitShell)) g.FillPolygon(sb, octPow);
                    using (Pen pr = new Pen(IsoPalette.Amber, 5f)) g.DrawPolygon(pr, octPow);
                    using (SolidBrush pit = new SolidBrush(IsoPalette.MetalRecess)) g.FillPolygon(pit, ChamferRect(44f, 44f, 168f, 168f, 24f));
                    PointF[] bolt = new PointF[]
                    {
                        new PointF(142f, 54f), new PointF(82f, 134f), new PointF(124f, 134f),
                        new PointF(108f, 202f), new PointF(174f, 116f), new PointF(132f, 116f)
                    };
                    using (SolidBrush sb = new SolidBrush(IsoPalette.Amber)) g.FillPolygon(sb, bolt);
                    break;

                case 9: // Noise Workpoint Pad (Amber Concentric Acoustic Rings)
                    using (SolidBrush sb = new SolidBrush(IsoPalette.ConduitShell)) g.FillEllipse(sb, 76f, 76f, 104f, 104f);
                    using (SolidBrush core = new SolidBrush(IsoPalette.MetalRecess)) g.FillEllipse(core, 92f, 92f, 72f, 72f);
                    using (Pen wave1 = new Pen(IsoMath.WithAlpha(IsoPalette.Amber, 220), 6f))
                    using (Pen wave2 = new Pen(IsoMath.WithAlpha(IsoPalette.Amber, 140), 5f))
                    {
                        for (int a = 0; a < 4; a++)
                        {
                            g.DrawArc(wave1, 56f, 56f, 144f, 144f, a * 90 + 14, 62);
                            g.DrawArc(wave2, 26f, 26f, 204f, 204f, a * 90 + 18, 54);
                        }
                    }
                    // Audio eq bars in center
                    using (SolidBrush sb = new SolidBrush(IsoPalette.Amber))
                    {
                        g.FillRectangle(sb, 108f, 118f, 8f, 20f);
                        g.FillRectangle(sb, 124f, 106f, 8f, 44f);
                        g.FillRectangle(sb, 140f, 118f, 8f, 20f);
                    }
                    break;

                case 10: // Safe Alcove Ice-White Corner Frame
                    DrawCornerBrackets2D(g, 18f, 18f, 220f, 220f, 48f, IsoPalette.IceWhite);
                    using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.IceWhite, 150)))
                    {
                        for (int k = 0; k < 5; k++)
                        {
                            g.FillRectangle(sb, 96f + k * 14f, 24f, 8f, 6f);
                            g.FillRectangle(sb, 96f + k * 14f, 226f, 8f, 6f);
                        }
                    }
                    break;

                case 11: // Exit Triple Chevron (Neon Cyan)
                    Color[] cols = new Color[]
                    {
                        IsoMath.WithAlpha(IsoPalette.NeonCyan, 120),
                        IsoMath.WithAlpha(IsoPalette.NeonCyan, 195),
                        IsoPalette.CyanCore
                    };
                    for (int k = 0; k < 3; k++)
                    {
                        float ox = 36f + k * 48f;
                        PointF[] chev = new PointF[]
                        {
                            new PointF(ox, 44f), new PointF(ox + 34f, 44f), new PointF(ox + 92f, 128f),
                            new PointF(ox + 34f, 212f), new PointF(ox, 212f), new PointF(ox + 58f, 128f)
                        };
                        using (SolidBrush sb = new SolidBrush(cols[k])) g.FillPolygon(sb, chev);
                    }
                    break;
            }
        }

        private static void DrawCornerBrackets2D(Graphics g, float x, float y, float w, float h, float len, Color color)
        {
            using (Pen p = new Pen(IsoMath.WithAlpha(color, 215), 8f))
            {
                p.LineJoin = LineJoin.Miter;
                // TL
                g.DrawLines(p, new PointF[] { new PointF(x, y + len), new PointF(x, y), new PointF(x + len, y) });
                // TR
                g.DrawLines(p, new PointF[] { new PointF(x + w - len, y), new PointF(x + w, y), new PointF(x + w, y + len) });
                // BR
                g.DrawLines(p, new PointF[] { new PointF(x + w, y + h - len), new PointF(x + w, y + h), new PointF(x + w - len, y + h) });
                // BL
                g.DrawLines(p, new PointF[] { new PointF(x + len, y + h), new PointF(x, y + h), new PointF(x, y + h - len) });
            }
        }

        // =========================================================================
        // 5. SIGNAL PULSE (1024x128, 4x1 of 256x128) & SHADOWS (512x128, 4x1 of 128x64)
        // =========================================================================
        private static void GenerateSignalPulse(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(1024, 128))
            {
                for (int f = 0; f < 4; f++)
                {
                    using (Bitmap cell = RenderSignalPulseFrame(f))
                    {
                        IsoMath.BlitCell(sheet, cell, f, 0, 256, 128);
                        IsoMath.SavePng(cell, Path.Combine(indivDir, string.Format("iso_signal_pulse_{0}.png", f)));
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_signal_pulse.png"));
            }
        }

        public static Bitmap RenderSignalPulseFrame(int frame)
        {
            Bitmap bmp = IsoMath.CreateCanvas(256, 128);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                float cx = 128f, cy = 64f;
                float[] rxOuter = new float[] { 28f, 52f, 84f, 108f };
                float[] rxCore  = new float[] { 12f, 20f, 15f, 8f };
                int[] ringAlpha = new int[] { 200, 230, 175, 85 };
                int[] glowAlpha = new int[] { 150, 210, 140, 60 };

                float rx = rxOuter[frame];
                float ry = rx * 0.5f;

                // Soft isometric radial bloom
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
                    using (PathGradientBrush pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = IsoMath.WithAlpha(IsoPalette.AlertRed, glowAlpha[frame]);
                        pgb.SurroundColors = new Color[] { Color.Transparent };
                        g.FillPath(pgb, gp);
                    }
                }

                // Sharp expanding isometric ripple rings
                using (Pen p1 = new Pen(IsoMath.WithAlpha(IsoPalette.AlertRed, ringAlpha[frame]), frame == 1 ? 3.5f : 2.5f))
                {
                    g.DrawEllipse(p1, cx - rx * 0.78f, cy - ry * 0.78f, rx * 1.56f, ry * 1.56f);
                }
                if (frame >= 2)
                {
                    using (Pen p2 = new Pen(IsoMath.WithAlpha(IsoPalette.AlertRed, ringAlpha[frame] / 2), 1.8f))
                    {
                        g.DrawEllipse(p2, cx - rx * 0.96f, cy - ry * 0.96f, rx * 1.92f, ry * 1.92f);
                    }
                }

                // Bright center pulse diamond/orb
                float crx = rxCore[frame];
                float cry = crx * 0.5f;
                using (SolidBrush sb = new SolidBrush(IsoMath.WithAlpha(IsoPalette.AlertRed, frame == 3 ? 130 : 235)))
                {
                    g.FillEllipse(sb, cx - crx, cy - cry, crx * 2f, cry * 2f);
                }
                using (SolidBrush sbCore = new SolidBrush(IsoMath.WithAlpha(IsoPalette.PulseCore, frame == 3 ? 120 : 255)))
                {
                    g.FillEllipse(sbCore, cx - crx * 0.5f, cy - cry * 0.5f, crx, cry);
                }
            }
            return bmp;
        }

        private static void GenerateShadows(string texDir, string indivDir)
        {
            using (Bitmap sheet = IsoMath.CreateCanvas(512, 64))
            {
                for (int i = 0; i < 4; i++)
                {
                    using (Bitmap cell = RenderShadow(i))
                    {
                        IsoMath.BlitCell(sheet, cell, i, 0, 128, 64);
                        IsoMath.SavePng(cell, Path.Combine(indivDir, ShadowNames[i] + ".png"));
                    }
                }
                IsoMath.SavePng(sheet, Path.Combine(texDir, "iso_shadows.png"));
            }
        }

        public static Bitmap RenderShadow(int index)
        {
            Bitmap bmp = IsoMath.CreateCanvas(128, 64);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IsoMath.ConfigureGraphics(g);
                switch (index)
                {
                    case 0: // Character oval shadow
                        IsoMath.DrawSoftEllipseShadow(g, 64f, 32f, 48f, 22f, 125);
                        break;
                    case 1: // Small device oval shadow
                        IsoMath.DrawSoftEllipseShadow(g, 64f, 32f, 54f, 26f, 135);
                        break;
                    case 2: // Large rack diamond shadow
                        g.ScaleTransform(0.5f, 0.5f);
                        IsoMath.DrawFloorContactShadow(g, 128f, 128f, 0.08f, 0.92f, 0.08f, 0.92f, 145);
                        break;
                    case 3: // Wall base AO shadow
                        g.ScaleTransform(0.5f, 0.5f);
                        IsoMath.DrawFloorContactShadow(g, 128f, 128f, 0.0f, 1.0f, 0.0f, 1.0f, 120);
                        break;
                }
            }
            return bmp;
        }
    }
}
