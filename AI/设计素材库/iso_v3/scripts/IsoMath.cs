using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace IsoArtV3
{
    public static class IsoPalette
    {
        // Cold Slate-Blue Industrial Data Center Palette (Aligned with IsometricPrototype + ui_v2)
        public static readonly Color FloorMain        = Color.FromArgb(255, 61, 69, 82);     // #3D4552
        public static readonly Color FloorMainAlt     = Color.FromArgb(255, 56, 64, 77);     // #38404D
        public static readonly Color FloorSeam        = Color.FromArgb(255, 34, 40, 50);     // #222832
        public static readonly Color FloorHighlight   = Color.FromArgb(255, 84, 96, 115);    // #546073
        public static readonly Color FloorSafeFill    = Color.FromArgb(255, 48, 72, 86);     // #304856
        public static readonly Color FloorSafeEdge    = Color.FromArgb(255, 61, 211, 224);   // #3DD3E0
        public static readonly Color FloorMonitor     = Color.FromArgb(255, 50, 59, 72);     // #323B48
        public static readonly Color FloorVentDark    = Color.FromArgb(255, 22, 27, 36);     // #161B24
        public static readonly Color FloorVentBar     = Color.FromArgb(255, 76, 88, 105);    // #4C5869
        public static readonly Color FloorHatch       = Color.FromArgb(255, 58, 67, 81);     // #3A4351

        // Wall & Structural Chassis (Top-left key light: SW=1.12x bright, SE=0.72x dark)
        public static readonly Color WallTop          = Color.FromArgb(255, 30, 36, 46);     // #1E242E
        public static readonly Color WallTopInner     = Color.FromArgb(255, 37, 44, 56);     // #252C38
        public static readonly Color WallTopRimLight  = Color.FromArgb(255, 82, 98, 120);    // #526278
        public static readonly Color WallEdgeDark     = Color.FromArgb(255, 18, 22, 30);     // #12161E
        public static readonly Color WallFaceBase     = Color.FromArgb(255, 48, 56, 70);     // #303846
        public static readonly Color WallFaceSW       = Color.FromArgb(255, 56, 66, 82);     // ~1.15x
        public static readonly Color WallFaceSE       = Color.FromArgb(255, 34, 41, 52);     // ~0.72x
        public static readonly Color WallMidTrim      = Color.FromArgb(255, 74, 88, 108);    // #4A586C
        public static readonly Color WallSkirt        = Color.FromArgb(255, 20, 25, 33);     // #141921

        // Device Chassis Metals
        public static readonly Color MetalTop         = Color.FromArgb(255, 68, 79, 96);     // #444F60
        public static readonly Color MetalLight       = Color.FromArgb(255, 92, 106, 128);   // #5C6A80
        public static readonly Color MetalSW          = Color.FromArgb(255, 78, 90, 109);    // #4E5A6D
        public static readonly Color MetalSE          = Color.FromArgb(255, 47, 55, 69);     // #2F3745
        public static readonly Color MetalDark        = Color.FromArgb(255, 25, 31, 40);     // #191F28
        public static readonly Color MetalRecess      = Color.FromArgb(255, 17, 22, 30);     // #11161E
        public static readonly Color BoltSilver       = Color.FromArgb(255, 140, 158, 180);  // #8C9EB4

        // Conduit / Fiber Optics
        public static readonly Color ConduitShell     = Color.FromArgb(255, 35, 42, 53);     // #232A35
        public static readonly Color ConduitRim       = Color.FromArgb(255, 72, 85, 104);    // #485568
        public static readonly Color ConduitTrench    = Color.FromArgb(255, 18, 23, 31);     // #12171F
        public static readonly Color FiberOffline     = Color.FromArgb(255, 46, 56, 68);     // #2E3844
        public static readonly Color FiberOffRim      = Color.FromArgb(255, 66, 78, 94);     // #424E5E

        // Semantic Accent Colors (100% aligned with GDD 10.2 & ui_v2)
        public static readonly Color NeonCyan         = Color.FromArgb(255, 38, 230, 242);   // #26E6F2
        public static readonly Color CyanCore         = Color.FromArgb(255, 184, 250, 255);  // #B8FAFF
        public static readonly Color CyanDim          = Color.FromArgb(255, 24, 128, 144);   // #188090
        public static readonly Color ElectricBlue     = Color.FromArgb(255, 43, 140, 255);   // #2B8CFF
        public static readonly Color BlueCore         = Color.FromArgb(255, 165, 214, 255);  // #A5D6FF
        public static readonly Color Amber            = Color.FromArgb(255, 245, 184, 46);   // #F5B82E
        public static readonly Color AmberDark        = Color.FromArgb(255, 138, 94, 18);    // #8A5E12
        public static readonly Color AlertRed         = Color.FromArgb(255, 255, 77, 79);    // #FF4D4F
        public static readonly Color AlertRedDark     = Color.FromArgb(255, 132, 28, 34);    // #841C22
        public static readonly Color PulseCore        = Color.FromArgb(255, 255, 226, 226);  // #FFE2E2
        public static readonly Color OfflineGray      = Color.FromArgb(255, 90, 102, 115);   // #5A6673
        public static readonly Color IceWhite         = Color.FromArgb(255, 216, 236, 245);  // #D8ECF5
        public static readonly Color ScreenBgCyan     = Color.FromArgb(255, 14, 56, 68);     // #0E3844
        public static readonly Color ScreenBgBlue     = Color.FromArgb(255, 16, 46, 86);     // #102E56
        public static readonly Color ScreenBgRed      = Color.FromArgb(255, 76, 18, 24);     // #4C1218
        public static readonly Color ScreenBgOff      = Color.FromArgb(255, 22, 26, 33);     // #161A21
        public static readonly Color ShadowBlack      = Color.FromArgb(255, 7, 11, 17);      // #070B11
    }

    public static class IsoMath
    {
        public const int TileW = 256;
        public const int FloorH = 128;
        public const int BlockH = 256;
        public const int TallH = 320;
        public const float FullWallZ = 128f;
        public const float LowWallZ = 72f;

        /// <summary>
        /// Projects local isometric coordinates (a in [0,1] NE, b in [0,1] NW, z upward in px)
        /// into top-left canvas pixel coordinates where (a=0,b=0,z=0) is the South diamond tip (cx, baseBottomY).
        /// </summary>
        public static PointF Project(float cx, float baseBottomY, float a, float b, float z)
        {
            return new PointF(
                cx + (a - b) * 128f,
                baseBottomY - (a + b) * 64f - z);
        }

        public static PointF[] FloorDiamond(float cx, float baseBottomY, float inset = 0f)
        {
            float a0 = inset;
            float a1 = 1f - inset;
            return new PointF[]
            {
                Project(cx, baseBottomY, a1, a1, 0f), // N (Top)
                Project(cx, baseBottomY, a1, a0, 0f), // E (Right)
                Project(cx, baseBottomY, a0, a0, 0f), // S (Bottom)
                Project(cx, baseBottomY, a0, a1, 0f)  // W (Left)
            };
        }

        public static PointF[] HorizontalQuad(float cx, float baseBottomY, float a0, float a1, float b0, float b1, float z)
        {
            return new PointF[]
            {
                Project(cx, baseBottomY, a1, b1, z), // N
                Project(cx, baseBottomY, a1, b0, z), // E
                Project(cx, baseBottomY, a0, b0, z), // S
                Project(cx, baseBottomY, a0, b1, z)  // W
            };
        }

        public static PointF[] SwFaceQuad(float cx, float baseBottomY, float a, float b0, float b1, float z0, float z1)
        {
            return new PointF[]
            {
                Project(cx, baseBottomY, a, b1, z1), // TL
                Project(cx, baseBottomY, a, b0, z1), // TR
                Project(cx, baseBottomY, a, b0, z0), // BR
                Project(cx, baseBottomY, a, b1, z0)  // BL
            };
        }

        public static PointF[] SeFaceQuad(float cx, float baseBottomY, float a0, float a1, float b, float z0, float z1)
        {
            return new PointF[]
            {
                Project(cx, baseBottomY, a0, b, z1), // TL
                Project(cx, baseBottomY, a1, b, z1), // TR
                Project(cx, baseBottomY, a1, b, z0), // BR
                Project(cx, baseBottomY, a0, b, z0)  // BL
            };
        }

        /// <summary>
        /// Builds an exact affine Matrix mapping a 2D rectangle [0,w]x[0,h] onto the parallelogram (tl, tr, bl).
        /// </summary>
        public static Matrix MakePlaneMatrix(PointF tl, PointF tr, PointF bl, float w, float h)
        {
            float m11 = (tr.X - tl.X) / w;
            float m12 = (tr.Y - tl.Y) / w;
            float m21 = (bl.X - tl.X) / h;
            float m22 = (bl.Y - tl.Y) / h;
            return new Matrix(m11, m12, m21, m22, tl.X, tl.Y);
        }

        /// <summary>
        /// Maps a 2D plane [0,w]x[0,h] onto a horizontal isometric quad at height z.
        /// u=0..w maps along +a (SW->NE) or +b depending on orientation; default u along +a, v along -b (N->S).
        /// Here TL=(a0, b1), TR=(a1, b1), BL=(a0, b0) so +u goes NE and +v goes SE.
        /// </summary>
        public static Matrix MakeFloorPlaneMatrix(float cx, float baseBottomY, float a0, float a1, float b0, float b1, float z, float w, float h)
        {
            PointF tl = Project(cx, baseBottomY, a0, b1, z); // West-ish corner
            PointF tr = Project(cx, baseBottomY, a1, b1, z); // North corner
            PointF bl = Project(cx, baseBottomY, a0, b0, z); // South corner
            return MakePlaneMatrix(tl, tr, bl, w, h);
        }

        public static Matrix MakeSwFaceMatrix(float cx, float baseBottomY, float a, float b0, float b1, float z0, float z1, float w, float h)
        {
            PointF tl = Project(cx, baseBottomY, a, b1, z1);
            PointF tr = Project(cx, baseBottomY, a, b0, z1);
            PointF bl = Project(cx, baseBottomY, a, b1, z0);
            return MakePlaneMatrix(tl, tr, bl, w, h);
        }

        public static Matrix MakeSeFaceMatrix(float cx, float baseBottomY, float a0, float a1, float b, float z0, float z1, float w, float h)
        {
            PointF tl = Project(cx, baseBottomY, a0, b, z1);
            PointF tr = Project(cx, baseBottomY, a1, b, z1);
            PointF bl = Project(cx, baseBottomY, a0, b, z0);
            return MakePlaneMatrix(tl, tr, bl, w, h);
        }

        public static Color ScaleColor(Color c, float factor, int alpha = -1)
        {
            int r = ClampByte((int)Math.Round(c.R * factor));
            int g = ClampByte((int)Math.Round(c.G * factor));
            int b = ClampByte((int)Math.Round(c.B * factor));
            int a = alpha >= 0 ? ClampByte(alpha) : c.A;
            return Color.FromArgb(a, r, g, b);
        }

        public static Color LerpColor(Color a, Color b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return Color.FromArgb(
                ClampByte((int)Math.Round(a.A + (b.A - a.A) * t)),
                ClampByte((int)Math.Round(a.R + (b.R - a.R) * t)),
                ClampByte((int)Math.Round(a.G + (b.G - a.G) * t)),
                ClampByte((int)Math.Round(a.B + (b.B - a.B) * t)));
        }

        public static Color WithAlpha(Color c, int alpha)
        {
            return Color.FromArgb(ClampByte(alpha), c.R, c.G, c.B);
        }

        public static int ClampByte(int v)
        {
            if (v < 0) return 0;
            if (v > 255) return 255;
            return v;
        }

        public static Bitmap CreateCanvas(int width, int height)
        {
            Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
            }
            return bmp;
        }

        public static void ConfigureGraphics(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
        }

        public static void SavePng(Bitmap bmp, string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            bmp.Save(path, ImageFormat.Png);
        }

        /// <summary>
        /// Draws a crisp 2:1 isometric prism with top-left key light shading (SW bright 1.12x, SE dark 0.72x),
        /// top rim highlight, vertical bevel seams, and bottom skirting shadow.
        /// </summary>
        public static void DrawIsoBox(
            Graphics g,
            float cx,
            float baseBottomY,
            float a0, float a1,
            float b0, float b1,
            float z0, float z1,
            Color topColor,
            Color faceBaseColor,
            Color? rimHighlight = null,
            bool drawBottomSkirt = true,
            float outlineWidth = 1.4f,
            bool drawTopInnerPanel = false)
        {
            Color swTop = ScaleColor(faceBaseColor, 1.15f);
            Color swBot = ScaleColor(faceBaseColor, 0.96f);
            Color seTop = ScaleColor(faceBaseColor, 0.76f);
            Color seBot = ScaleColor(faceBaseColor, 0.60f);
            Color topBright = ScaleColor(topColor, 1.12f);
            Color topDark = ScaleColor(topColor, 0.90f);
            Color rim = rimHighlight.HasValue ? rimHighlight.Value : IsoPalette.WallTopRimLight;

            PointF[] swPts = SwFaceQuad(cx, baseBottomY, a0, b0, b1, z0, z1);
            PointF[] sePts = SeFaceQuad(cx, baseBottomY, a0, a1, b0, z0, z1);
            PointF[] topPts = HorizontalQuad(cx, baseBottomY, a0, a1, b0, b1, z1);

            // 1. SW Face (Left visible face - bright)
            if (z1 > z0 + 0.1f && b1 > b0 + 0.001f)
            {
                using (LinearGradientBrush br = new LinearGradientBrush(swPts[0], swPts[3], swTop, swBot))
                {
                    g.FillPolygon(br, swPts);
                }
                if (drawBottomSkirt && (z1 - z0) >= 12f)
                {
                    float skirtH = Math.Min(4.5f, (z1 - z0) * 0.12f);
                    PointF[] skirtSw = SwFaceQuad(cx, baseBottomY, a0, b0, b1, z0, z0 + skirtH);
                    using (SolidBrush sb = new SolidBrush(WithAlpha(IsoPalette.WallEdgeDark, 185)))
                    {
                        g.FillPolygon(sb, skirtSw);
                    }
                }
            }

            // 2. SE Face (Right visible face - dark)
            if (z1 > z0 + 0.1f && a1 > a0 + 0.001f)
            {
                using (LinearGradientBrush br = new LinearGradientBrush(sePts[0], sePts[3], seTop, seBot))
                {
                    g.FillPolygon(br, sePts);
                }
                if (drawBottomSkirt && (z1 - z0) >= 12f)
                {
                    float skirtH = Math.Min(4.5f, (z1 - z0) * 0.12f);
                    PointF[] skirtSe = SeFaceQuad(cx, baseBottomY, a0, a1, b0, z0, z0 + skirtH);
                    using (SolidBrush sb = new SolidBrush(WithAlpha(IsoPalette.WallEdgeDark, 210)))
                    {
                        g.FillPolygon(sb, skirtSe);
                    }
                }
            }

            // 3. Top Cap
            if (a1 > a0 + 0.001f && b1 > b0 + 0.001f)
            {
                using (LinearGradientBrush br = new LinearGradientBrush(topPts[3], topPts[1], topBright, topDark))
                {
                    g.FillPolygon(br, topPts);
                }

                if (drawTopInnerPanel && (a1 - a0) >= 0.25f && (b1 - b0) >= 0.25f)
                {
                    float padA = (a1 - a0) * 0.14f;
                    float padB = (b1 - b0) * 0.14f;
                    PointF[] inner = HorizontalQuad(cx, baseBottomY, a0 + padA, a1 - padA, b0 + padB, b1 - padB, z1);
                    using (SolidBrush sb = new SolidBrush(WithAlpha(ScaleColor(topColor, 1.18f), 170)))
                    {
                        g.FillPolygon(sb, inner);
                    }
                    using (Pen p = new Pen(WithAlpha(IsoPalette.WallEdgeDark, 175), 1.2f))
                    {
                        g.DrawPolygon(p, inner);
                    }
                    // Subtle SW/SE specular inner edge
                    using (Pen p = new Pen(WithAlpha(rim, 85), 1.0f))
                    {
                        g.DrawLine(p, inner[3], inner[2]);
                        g.DrawLine(p, inner[2], inner[1]);
                    }
                }
            }

            // 4. Crisp Rim Highlights & Structural Edge Seams
            if (outlineWidth > 0f)
            {
                // Front-facing top rim highlights (W->S bright, S->E medium)
                using (Pen pBright = new Pen(WithAlpha(rim, 185), 1.5f))
                {
                    g.DrawLine(pBright, topPts[3], topPts[2]);
                }
                using (Pen pMed = new Pen(WithAlpha(rim, 115), 1.3f))
                {
                    g.DrawLine(pMed, topPts[2], topPts[1]);
                }

                // Vertical spine & outer silhouette dark bevels
                using (Pen pDark = new Pen(WithAlpha(IsoPalette.WallEdgeDark, 225), outlineWidth))
                {
                    pDark.LineJoin = LineJoin.Round;
                    // Back top edges (W->N->E)
                    g.DrawLine(pDark, topPts[3], topPts[0]);
                    g.DrawLine(pDark, topPts[0], topPts[1]);
                    // Outer verticals & bottom edges
                    g.DrawLine(pDark, swPts[0], swPts[3]);
                    g.DrawLine(pDark, sePts[1], sePts[2]);
                    g.DrawLine(pDark, swPts[3], swPts[2]);
                    g.DrawLine(pDark, sePts[3], sePts[2]);
                }

                // Center vertical corner crease
                using (Pen pCrease = new Pen(WithAlpha(IsoPalette.WallEdgeDark, 195), Math.Max(1.0f, outlineWidth * 0.9f)))
                {
                    g.DrawLine(pCrease, topPts[2], Project(cx, baseBottomY, a0, b0, z0));
                }
            }
        }

        /// <summary>
        /// Draws a soft ambient occlusion / contact shadow diamond or ellipse on the floor plane.
        /// </summary>
        public static void DrawFloorContactShadow(Graphics g, float cx, float baseBottomY, float a0, float a1, float b0, float b1, int maxAlpha = 115)
        {
            PointF[] quad = HorizontalQuad(cx, baseBottomY, a0, a1, b0, b1, 0f);
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddPolygon(quad);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = WithAlpha(IsoPalette.ShadowBlack, maxAlpha);
                    pgb.SurroundColors = new Color[] { Color.Transparent, Color.Transparent, Color.Transparent, Color.Transparent };
                    pgb.FocusScales = new PointF(0.45f, 0.45f);
                    g.FillPath(pgb, gp);
                }
            }
        }

        public static void DrawSoftEllipseShadow(Graphics g, float centerX, float centerY, float rx, float ry, int maxAlpha = 125)
        {
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(centerX - rx, centerY - ry, rx * 2f, ry * 2f);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = WithAlpha(IsoPalette.ShadowBlack, maxAlpha);
                    pgb.SurroundColors = new Color[] { Color.Transparent };
                    pgb.FocusScales = new PointF(0.28f, 0.28f);
                    g.FillPath(pgb, gp);
                }
            }
        }

        /// <summary>
        /// Draws a glowing emissive dot/LED with soft halo in current Graphics transform space.
        /// </summary>
        public static void DrawGlowLed(Graphics g, float x, float y, float radius, Color glowColor, Color coreColor, bool active = true)
        {
            if (!active)
            {
                using (SolidBrush sb = new SolidBrush(IsoPalette.MetalRecess))
                {
                    g.FillEllipse(sb, x - radius, y - radius, radius * 2f, radius * 2f);
                }
                using (SolidBrush sb = new SolidBrush(IsoPalette.OfflineGray))
                {
                    g.FillEllipse(sb, x - radius * 0.65f, y - radius * 0.65f, radius * 1.3f, radius * 1.3f);
                }
                return;
            }

            float haloR = radius * 2.6f;
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(x - haloR, y - haloR, haloR * 2f, haloR * 2f);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = WithAlpha(glowColor, 165);
                    pgb.SurroundColors = new Color[] { Color.Transparent };
                    g.FillPath(pgb, gp);
                }
            }
            using (SolidBrush sb = new SolidBrush(glowColor))
            {
                g.FillEllipse(sb, x - radius, y - radius, radius * 2f, radius * 2f);
            }
            using (SolidBrush sb = new SolidBrush(coreColor))
            {
                g.FillEllipse(sb, x - radius * 0.5f, y - radius * 0.5f, radius, radius);
            }
        }

        /// <summary>
        /// Draws an emissive line/bar with multi-pass bloom in current Graphics space.
        /// </summary>
        public static void DrawGlowLine(Graphics g, PointF p1, PointF p2, float coreWidth, Color glowColor, Color coreColor)
        {
            using (Pen pOuter = new Pen(WithAlpha(glowColor, 55), coreWidth * 3.4f))
            {
                pOuter.StartCap = LineCap.Round;
                pOuter.EndCap = LineCap.Round;
                g.DrawLine(pOuter, p1, p2);
            }
            using (Pen pMid = new Pen(WithAlpha(glowColor, 150), coreWidth * 1.8f))
            {
                pMid.StartCap = LineCap.Round;
                pMid.EndCap = LineCap.Round;
                g.DrawLine(pMid, p1, p2);
            }
            using (Pen pCore = new Pen(coreColor, coreWidth))
            {
                pCore.StartCap = LineCap.Round;
                pCore.EndCap = LineCap.Round;
                g.DrawLine(pCore, p1, p2);
            }
        }

        /// <summary>
        /// Draws industrial amber/dark-slate diagonal hazard stripes clipped to a rectangle in local plane space.
        /// </summary>
        public static void DrawHazardStripes(Graphics g, RectangleF rect, float stripeStep, Color amber, Color dark)
        {
            GraphicsState st = g.Save();
            g.SetClip(rect, CombineMode.Intersect);
            using (SolidBrush bg = new SolidBrush(dark))
            {
                g.FillRectangle(bg, rect);
            }
            using (SolidBrush ab = new SolidBrush(amber))
            {
                float span = rect.Width + rect.Height + stripeStep * 2f;
                for (float d = -rect.Height - stripeStep; d < span; d += stripeStep * 2f)
                {
                    PointF[] poly = new PointF[]
                    {
                        new PointF(rect.X + d, rect.Y),
                        new PointF(rect.X + d + stripeStep, rect.Y),
                        new PointF(rect.X + d + stripeStep - rect.Height, rect.Y + rect.Height),
                        new PointF(rect.X + d - rect.Height, rect.Y + rect.Height)
                    };
                    g.FillPolygon(ab, poly);
                }
            }
            g.Restore(st);
        }

        /// <summary>
        /// Applies deterministic subtle matte industrial micro-grain inside non-transparent pixels.
        /// </summary>
        public static void ApplySubtleGrain(Bitmap bmp, int seed, int amplitude = 4)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int bytes = Math.Abs(data.Stride) * h;
                byte[] buf = new byte[bytes];
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0, buf, 0, bytes);
                int stride = data.Stride;
                for (int y = 0; y < h; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        int idx = row + x * 4;
                        byte a = buf[idx + 3];
                        if (a < 220) continue;
                        uint hash = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                        hash = (hash ^ (hash >> 13)) * 1274126177U;
                        int n = (int)((hash >> 24) & 0xFF) - 128;
                        int delta = (n * amplitude) / 128;
                        buf[idx + 0] = (byte)ClampByte(buf[idx + 0] + delta);
                        buf[idx + 1] = (byte)ClampByte(buf[idx + 1] + delta);
                        buf[idx + 2] = (byte)ClampByte(buf[idx + 2] + delta);
                    }
                }
                System.Runtime.InteropServices.Marshal.Copy(buf, 0, data.Scan0, bytes);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        public static void BlitCell(Bitmap sheet, Bitmap cell, int col, int row, int cellW, int cellH)
        {
            using (Graphics g = Graphics.FromImage(sheet))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(cell, new Rectangle(col * cellW, row * cellH, cellW, cellH), new Rectangle(0, 0, cellW, cellH), GraphicsUnit.Pixel);
            }
        }

        public static Bitmap ExtractCell(Bitmap sheet, int col, int row, int cellW, int cellH)
        {
            Bitmap dst = CreateCanvas(cellW, cellH);
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(sheet, new Rectangle(0, 0, cellW, cellH), new Rectangle(col * cellW, row * cellH, cellW, cellH), GraphicsUnit.Pixel);
            }
            return dst;
        }
    }
}
