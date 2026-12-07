using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ToothVibe
{
    // Icônes dessinees en GDI+ (aucune ressource externe, rendu net a toute taille).
    public static class Icons
    {
        public static void Paint(Graphics g, string name, Rectangle rect, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(rect.Width, rect.Height) / 24f;
            float ox = rect.X + (rect.Width - 24f * s) / 2f;
            float oy = rect.Y + (rect.Height - 24f * s) / 2f;
            using (Pen pen = new Pen(color, Math.Max(1.6f, 2.0f * s)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                using (SolidBrush brush = new SolidBrush(color))
                {
                    PaintIcon(g, name, ox, oy, s, pen, brush);
                }
            }
        }

        private static void PaintIcon(Graphics g, string name, float ox, float oy, float s, Pen pen, SolidBrush brush)
        {
            Func<float, float> X = delegate(float v) { return ox + v * s; };
            Func<float, float> Y = delegate(float v) { return oy + v * s; };
            Func<float, float> L = delegate(float v) { return v * s; };

            switch (name)
            {
                case "tooth":
                    {
                        GraphicsPath p = new GraphicsPath();
                        p.AddArc(X(4), Y(2), L(16), L(10), 180, 180);
                        p.AddLine(X(20), Y(7), X(16), Y(20));
                        p.AddLine(X(16), Y(20), X(13), Y(11));
                        p.AddLine(X(13), Y(11), X(11), Y(11));
                        p.AddLine(X(11), Y(11), X(8), Y(20));
                        p.AddLine(X(8), Y(20), X(4), Y(7));
                        p.CloseFigure();
                        g.FillPath(brush, p);
                        p.Dispose();
                        break;
                    }
                case "users":
                    g.FillEllipse(brush, X(6), Y(3), L(8), L(8));
                    using (GraphicsPath p = new GraphicsPath())
                    {
                        p.AddArc(X(2), Y(12), L(16), L(14), 180, 180);
                        p.CloseFigure();
                        g.FillPath(brush, p);
                    }
                    break;
                case "image":
                    g.DrawRectangle(pen, X(3), Y(4), L(18), L(16));
                    g.FillEllipse(brush, X(7), Y(8), L(3), L(3));
                    pen.Color = brush.Color;
                    g.DrawLine(pen, X(5), Y(18), X(11), Y(12));
                    g.DrawLine(pen, X(11), Y(12), X(15), Y(16));
                    g.DrawLine(pen, X(15), Y(16), X(19), Y(13));
                    break;
                case "cube":
                    PointF[] front = new PointF[] { new PointF(X(4), Y(7)), new PointF(X(12), Y(11)), new PointF(X(12), Y(21)), new PointF(X(4), Y(17)) };
                    PointF[] top = new PointF[] { new PointF(X(4), Y(7)), new PointF(X(12), Y(11)), new PointF(X(20), Y(7)), new PointF(X(12), Y(3)) };
                    PointF[] right = new PointF[] { new PointF(X(20), Y(7)), new PointF(X(12), Y(11)), new PointF(X(12), Y(21)), new PointF(X(20), Y(17)) };
                    Color baseC = brush.Color;
                    Color light = ControlPaint.LightLight(baseC);
                    Color dark = ControlPaint.Dark(baseC, 0.15f);
                    using (SolidBrush l = new SolidBrush(light)) g.FillPolygon(l, top);
                    using (SolidBrush d = new SolidBrush(dark)) g.FillPolygon(d, right);
                    g.FillPolygon(brush, front);
                    break;
                case "box":
                    g.DrawRectangle(pen, X(3), Y(8), L(18), L(13));
                    g.DrawLine(pen, X(3), Y(8), X(6), Y(4));
                    g.DrawLine(pen, X(6), Y(4), X(21), Y(4));
                    g.DrawLine(pen, X(21), Y(4), X(21), Y(8));
                    g.DrawLine(pen, X(12), Y(8), X(12), Y(21));
                    break;
                case "truck":
                    g.DrawRectangle(pen, X(1), Y(6), L(13), L(10));
                    g.DrawLine(pen, X(14), Y(9), X(19), Y(9));
                    g.DrawLine(pen, X(19), Y(9), X(22), Y(12));
                    g.DrawLine(pen, X(22), Y(12), X(22), Y(16));
                    g.DrawLine(pen, X(22), Y(16), X(19), Y(16));
                    g.FillEllipse(brush, X(4), Y(16), L(4), L(4));
                    g.FillEllipse(brush, X(15), Y(16), L(4), L(4));
                    break;
                case "quote":
                    g.DrawRectangle(pen, X(4), Y(3), L(16), L(18));
                    g.DrawLine(pen, X(8), Y(8), X(16), Y(8));
                    g.DrawLine(pen, X(8), Y(12), X(16), Y(12));
                    g.DrawLine(pen, X(8), Y(16), X(12), Y(16));
                    break;
                case "euro":
                    g.DrawArc(pen, X(6), Y(4), L(13), L(16), -70, 320);
                    g.DrawLine(pen, X(5), Y(10), X(18), Y(10));
                    g.DrawLine(pen, X(6), Y(14), X(18), Y(14));
                    break;
                case "calendar":
                    g.DrawRectangle(pen, X(3), Y(4), L(18), L(17));
                    g.DrawLine(pen, X(3), Y(9), X(21), Y(9));
                    g.DrawLine(pen, X(8), Y(4), X(8), Y(2));
                    g.DrawLine(pen, X(16), Y(4), X(16), Y(2));
                    pen.Color = brush.Color;
                    g.FillRectangle(brush, X(6), Y(12), L(3), L(2));
                    g.FillRectangle(brush, X(11), Y(12), L(3), L(2));
                    g.FillRectangle(brush, X(6), Y(16), L(3), L(2));
                    break;
                case "gear":
                    g.DrawEllipse(pen, X(7), Y(7), L(10), L(10));
                    g.FillEllipse(brush, X(10.5f), Y(10.5f), L(3), L(3));
                    float cx = X(12), cy = Y(12);
                    for (int i = 0; i < 8; i++)
                    {
                        double ang = i * Math.PI / 4;
                        g.DrawLine(pen, (float)(cx + Math.Cos(ang) * 7 * s), (float)(cy + Math.Sin(ang) * 7 * s),
                                   (float)(cx + Math.Cos(ang) * 10 * s), (float)(cy + Math.Sin(ang) * 10 * s));
                    }
                    break;
                case "help":
                    g.DrawEllipse(pen, X(3), Y(3), L(18), L(18));
                    using (Font f = new Font("Segoe UI", 12f, FontStyle.Bold))
                    {
                        TextRenderer.DrawText(g, "?", f, new Rectangle((int)X(3), (int)Y(3), (int)L(18), (int)L(18)), brush.Color,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                    break;
                case "plus":
                    g.DrawLine(pen, X(12), Y(4), X(12), Y(20));
                    g.DrawLine(pen, X(4), Y(12), X(20), Y(12));
                    break;
                case "trash":
                    g.DrawRectangle(pen, X(5), Y(7), L(14), L(14));
                    g.DrawLine(pen, X(3), Y(7), X(21), Y(7));
                    g.DrawLine(pen, X(9), Y(4), X(15), Y(4));
                    g.DrawLine(pen, X(10), Y(10), X(10), Y(18));
                    g.DrawLine(pen, X(14), Y(10), X(14), Y(18));
                    break;
                case "edit":
                    g.DrawLine(pen, X(4), Y(20), X(6), Y(15));
                    g.DrawLine(pen, X(6), Y(15), X(17), Y(4));
                    g.DrawLine(pen, X(17), Y(4), X(20), Y(7));
                    g.DrawLine(pen, X(20), Y(7), X(9), Y(18));
                    g.DrawLine(pen, X(9), Y(18), X(4), Y(20));
                    break;
                case "download":
                    g.DrawLine(pen, X(12), Y(3), X(12), Y(14));
                    g.DrawLine(pen, X(7), Y(10), X(12), Y(15));
                    g.DrawLine(pen, X(12), Y(15), X(17), Y(10));
                    g.DrawLine(pen, X(4), Y(19), X(20), Y(19));
                    break;
                case "upload":
                    g.DrawLine(pen, X(12), Y(15), X(12), Y(4));
                    g.DrawLine(pen, X(7), Y(9), X(12), Y(4));
                    g.DrawLine(pen, X(12), Y(4), X(17), Y(9));
                    g.DrawLine(pen, X(4), Y(19), X(20), Y(19));
                    break;
                case "print":
                    g.DrawRectangle(pen, X(6), Y(2), L(12), L(6));
                    g.DrawRectangle(pen, X(3), Y(8), L(18), L(8));
                    g.DrawRectangle(pen, X(7), Y(13), L(10), L(9));
                    break;
                case "x":
                    g.DrawLine(pen, X(5), Y(5), X(19), Y(19));
                    g.DrawLine(pen, X(19), Y(5), X(5), Y(19));
                    break;
                case "check":
                    g.DrawLine(pen, X(4), Y(13), X(10), Y(19));
                    g.DrawLine(pen, X(10), Y(19), X(20), Y(6));
                    break;
                case "search":
                    g.DrawEllipse(pen, X(3), Y(3), L(14), L(14));
                    g.DrawLine(pen, X(14.5f), Y(14.5f), X(21), Y(21));
                    break;
                case "copy":
                    g.DrawRectangle(pen, X(3), Y(3), L(13), L(13));
                    g.DrawRectangle(pen, X(8), Y(8), L(13), L(13));
                    break;
                case "refresh":
                    g.DrawArc(pen, X(3), Y(3), L(18), L(18), 200, 280);
                    g.FillPolygon(brush, new PointF[] { new PointF(X(19), Y(3)), new PointF(X(23), Y(7)), new PointF(X(17), Y(8)) });
                    break;
                case "lock":
                    g.DrawRectangle(pen, X(4), Y(10), L(16), L(11));
                    g.DrawArc(pen, X(7), Y(2), L(10), L(12), 180, 180);
                    g.FillEllipse(brush, X(11), Y(14), L(2.5f), L(2.5f));
                    break;
                case "ruler":
                    g.DrawPolygon(pen, new PointF[] { new PointF(X(2), Y(15)), new PointF(X(15), Y(2)), new PointF(X(22), Y(9)), new PointF(X(9), Y(22)) });
                    g.DrawLine(pen, X(7), Y(13), X(9), Y(15));
                    g.DrawLine(pen, X(11), Y(9), X(13), Y(11));
                    g.DrawLine(pen, X(14), Y(6), X(16), Y(8));
                    break;
                case "eye":
                    using (GraphicsPath p = new GraphicsPath())
                    {
                        p.AddEllipse(X(2), Y(7), L(20), L(10));
                        g.DrawPath(pen, p);
                    }
                    g.FillEllipse(brush, X(9), Y(9), L(6), L(6));
                    break;
                case "alert":
                    g.DrawPolygon(pen, new PointF[] { new PointF(X(12), Y(3)), new PointF(X(22), Y(20)), new PointF(X(2), Y(20)) });
                    g.FillEllipse(brush, X(11), Y(9), L(2), L(5));
                    g.FillEllipse(brush, X(11), Y(16), L(2), L(2));
                    break;
                case "sparkle":
                    g.FillPolygon(brush, StarPoints(ox, oy, s, 12, 12, 10, 4));
                    g.FillPolygon(brush, StarPoints(ox, oy, s, 19, 5, 4, 4));
                    g.FillPolygon(brush, StarPoints(ox, oy, s, 5, 5, 3, 4));
                    break;
                case "back":
                    g.DrawLine(pen, X(19), Y(12), X(5), Y(12));
                    g.DrawLine(pen, X(10), Y(7), X(5), Y(12));
                    g.DrawLine(pen, X(5), Y(12), X(10), Y(17));
                    break;
                case "split":
                    g.DrawRectangle(pen, X(3), Y(4), L(18), L(16));
                    g.DrawLine(pen, X(12), Y(4), X(12), Y(20));
                    break;
                case "save":
                    g.DrawRectangle(pen, X(4), Y(4), L(16), L(16));
                    g.FillRectangle(brush, X(8), Y(4), L(8), L(6));
                    g.DrawRectangle(pen, X(8), Y(13), L(8), L(7));
                    break;
                case "userplus":
                    g.FillEllipse(brush, X(3), Y(3), L(8), L(8));
                    using (GraphicsPath p = new GraphicsPath())
                    {
                        p.AddArc(X(0), Y(12), L(14), L(12), 180, 180);
                        p.CloseFigure();
                        g.FillPath(brush, p);
                    }
                    g.DrawLine(pen, X(17), Y(12), X(17), Y(21));
                    g.DrawLine(pen, X(13.5f), Y(16.5f), X(20.5f), Y(16.5f));
                    break;
                case "info":
                    g.DrawEllipse(pen, X(3), Y(3), L(18), L(18));
                    g.FillEllipse(brush, X(11), Y(7), L(2), L(2));
                    g.DrawLine(pen, X(12), Y(11), X(12), Y(17));
                    break;
                default:
                    g.FillEllipse(brush, X(8), Y(8), L(8), L(8));
                    break;
            }
        }

        private static PointF[] StarPoints(float ox, float oy, float s, float cx, float cy, float outer, int points)
        {
            PointF[] pts = new PointF[points * 2];
            for (int i = 0; i < points * 2; i++)
            {
                double ang = -Math.PI / 2 + i * Math.PI / points;
                double r = (i % 2 == 0) ? outer : outer * 0.38;
                pts[i] = new PointF((float)(ox + (cx + Math.Cos(ang) * r) * s), (float)(oy + (cy + Math.Sin(ang) * r) * s));
            }
            return pts;
        }
    }

    // Petit controle affichant une icône du jeu Icons.
    public class IconBox : Control
    {
        public string IconName = "info";
        private Color _color = Theme.Muted;

        public IconBox(string name, int size, Color color)
        {
            IconName = name;
            _color = color;
            Size = new Size(size, size);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        public Color IconColor { get { return _color; } set { _color = value; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Icons.Paint(e.Graphics, IconName, new Rectangle(0, 0, Width, Height), _color);
        }
    }
}
