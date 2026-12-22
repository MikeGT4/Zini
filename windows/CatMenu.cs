// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

enum MenuIcon { None, Header, Play, Feed, Yarn, Mouse, Laser, Butterfly, Box, Cup, Surprise, Paw, Update, Install, Sleep, Quit }

sealed class CatMenu : ContextMenuStrip
{
    public CatMenu()
    {
        MenuLook.Dress(this);
        Items.Add(MenuLook.Item(MenuIcon.Header, "Zini", null));
        Items[0].Enabled = false;
    }
}

static class MenuLook
{
    public static readonly Color Petrol = Color.FromArgb(27, 90, 99), DeepPetrol = Color.FromArgb(21, 70, 77);
    public static readonly Color Paper = Color.FromArgb(240, 246, 247), Line = Color.FromArgb(207, 222, 225), Ink = Color.FromArgb(17, 22, 19);
    public static readonly Color Muted = Color.FromArgb(92, 102, 96), Peach = Color.FromArgb(255, 214, 178);
    const int RowHeight = 36, HeaderHeight = 66, IconBox = 28, IconLeft = 15, TextLeft = 54, RightRoom = 44, Inset = 6;

    static readonly PrivateFontCollection fonts = new PrivateFontCollection();
    static readonly Dictionary<MenuIcon, Bitmap> pictures = new Dictionary<MenuIcon, Bitmap>();
    public static readonly float Scale = ScreenScale();
    public static readonly Font Text = Load(15.5f), Title = Load(23f);

    static float ScreenScale() { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }

    static Font Load(float size)
    {
        if (fonts.Families.Length == 0)
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("fredoka-medium.ttf"))
                if (s != null)
                {
                    byte[] data = new byte[s.Length];
                    s.Read(data, 0, data.Length);
                    IntPtr memory = Marshal.AllocCoTaskMem(data.Length);
                    Marshal.Copy(data, 0, memory, data.Length);
                    fonts.AddMemoryFont(memory, data.Length);
                }
        return fonts.Families.Length > 0 ? new Font(fonts.Families[0], size * Scale, FontStyle.Regular, GraphicsUnit.Pixel) : new Font("Segoe UI", size * Scale, FontStyle.Regular, GraphicsUnit.Pixel);
    }

    public static int Px(double v) { return (int)Math.Round(v * Scale); }

    public static ToolStripMenuItem Item(MenuIcon icon, string text, Action action)
    {
        ToolStripMenuItem item = new ToolStripMenuItem(text) { Tag = icon, AutoSize = false };
        if (action != null) item.Click += delegate { action(); };
        Fit(item);
        item.TextChanged += delegate { Fit(item); };
        return item;
    }

    public static ToolStripSeparator Divider() { return new ToolStripSeparator { AutoSize = false, Height = Px(11) }; }

    static void Fit(ToolStripMenuItem item)
    {
        bool header = (MenuIcon)item.Tag == MenuIcon.Header;
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            item.Size = new Size(Px(TextLeft + RightRoom) + (int)g.MeasureString(item.Text, Text).Width, Px(header ? HeaderHeight : RowHeight));
        if (item.Owner != null) Level(item.Owner);
    }

    static void Level(ToolStrip strip)
    {
        int widest = Px(236);
        foreach (ToolStripItem i in strip.Items) if (i is ToolStripMenuItem && i.Available) widest = Math.Max(widest, Needed(i));
        foreach (ToolStripItem i in strip.Items) if (i.Width != widest) i.Width = widest;
        strip.MinimumSize = new Size(widest, 0);
    }

    static int Needed(ToolStripItem item)
    {
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return Px(TextLeft + RightRoom) + (int)g.MeasureString(item.Text, Text).Width;
    }

    public static void Dress(ToolStripDropDown strip)
    {
        strip.Renderer = new CatMenuRenderer();
        strip.Font = Text;
        strip.BackColor = Paper;
        strip.Padding = new Padding(0, Px(6), 0, Px(6));
        strip.DropShadowEnabled = true;
        ToolStripDropDownMenu menu = strip as ToolStripDropDownMenu;
        if (menu != null) { menu.ShowImageMargin = false; menu.ShowCheckMargin = false; }
        strip.HandleCreated += delegate { RoundCorners(strip.Handle); };
        strip.Opening += delegate { Level(strip); };
    }

    public static bool RoundedByWindows;

    static void RoundCorners(IntPtr handle)
    {
        int round = 2, edge = Petrol.R | Petrol.G << 8 | Petrol.B << 16;
        try
        {
            RoundedByWindows = DwmSetWindowAttribute(handle, 33, ref round, 4) == 0;
            DwmSetWindowAttribute(handle, 34, ref edge, 4);
        }
        catch (Exception) { }
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static Bitmap Picture(MenuIcon icon)
    {
        Bitmap b;
        if (pictures.TryGetValue(icon, out b)) return b;
        switch (icon)
        {
            case MenuIcon.Play:
            case MenuIcon.Yarn: b = ToyWindow.Still("yarn.png"); break;
            case MenuIcon.Feed: b = ToyWindow.Still("bowl.png"); break;
            case MenuIcon.Box: b = ToyWindow.Still("box.png"); break;
            case MenuIcon.Cup: b = ToyWindow.Still("cup.png"); break;
            case MenuIcon.Mouse: b = Cut(19, 20); break;
            case MenuIcon.Butterfly: b = Cut(28, 6); break;
            case MenuIcon.Header: b = Cut(26, 38); break;
        }
        pictures[icon] = b;
        return b;
    }

    static Bitmap Cut(int clip, int frame)
    {
        int[] d = ClipData.Frames[clip];
        int k = Math.Min(frame, d.Length / 6 - 1) * 6;
        using (Bitmap atlas = ToyWindow.Still(ClipData.Names[clip] + ".png")) return atlas == null ? null : atlas.Clone(new Rectangle(d[k], d[k + 1], d[k + 2], d[k + 3]), atlas.PixelFormat);
    }

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        GraphicsPath p = new GraphicsPath();
        float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Paint(Graphics g, ToolStripItem item)
    {
        MenuIcon icon = item.Tag is MenuIcon ? (MenuIcon)item.Tag : MenuIcon.None;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        if (icon == MenuIcon.Header) { PaintHeader(g, item); return; }
        ToolStripMenuItem menuItem = item as ToolStripMenuItem;
        bool open = menuItem != null && menuItem.HasDropDownItems && menuItem.DropDown.Visible;
        bool lit = item.Enabled && (item.Selected || open);
        if (lit)
            using (GraphicsPath pill = Rounded(new RectangleF(Px(Inset), Px(1), item.Width - 2 * Px(Inset), item.Height - Px(2)), Px(12)))
            using (Brush fill = new SolidBrush(Petrol)) g.FillPath(fill, pill);
        Color ink = !item.Enabled ? Color.FromArgb(150, Muted) : lit ? Color.White : Ink;
        float size = Px(IconBox) * (lit ? 1.12f : 1f);
        PaintIcon(g, icon, new RectangleF(Px(IconLeft) + (Px(IconBox) - size) / 2, (item.Height - size) / 2, size, size), lit ? Color.White : item.Enabled ? Petrol : Color.FromArgb(110, Petrol), menuItem != null && menuItem.Checked, item.Enabled);
        using (Brush brush = new SolidBrush(ink))
        using (StringFormat format = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            g.DrawString(item.Text, Text, brush, new RectangleF(Px(TextLeft), Px(1), item.Width - Px(TextLeft), item.Height), format);
        if (menuItem != null && menuItem.HasDropDownItems) PaintChevron(g, item.Width - Px(20), item.Height / 2f, lit ? Color.White : Petrol);
        else if (icon == MenuIcon.Laser && menuItem.Checked) PaintPaw(g, new RectangleF(item.Width - Px(32), (item.Height - Px(18)) / 2f, Px(18), Px(18)), lit ? Color.White : Petrol);
    }

    static void PaintHeader(Graphics g, ToolStripItem item)
    {
        RectangleF band = new RectangleF(Px(Inset), Px(16), item.Width - 2 * Px(Inset), item.Height - Px(22));
        using (GraphicsPath shape = Rounded(band, Px(13)))
        using (Brush fill = new SolidBrush(Petrol)) g.FillPath(fill, shape);
        using (Brush white = new SolidBrush(Color.White)) g.DrawString(item.Text, Title, white, Px(20), band.Top + (band.Height - Title.GetHeight(g)) / 2);
        Bitmap cat = Picture(MenuIcon.Header);
        if (cat == null) return;
        float h = Px(56), w = h * cat.Width / cat.Height;
        Region before = g.Clip;
        g.SetClip(new RectangleF(0, 0, item.Width, band.Bottom), CombineMode.Intersect);
        g.DrawImage(cat, item.Width - w - Px(18), band.Bottom - h, w, h);
        g.Clip = before;
    }

    static void PaintIcon(Graphics g, MenuIcon icon, RectangleF r, Color color, bool on, bool enabled)
    {
        Bitmap picture = Picture(icon);
        if (picture != null)
        {
            float f = Math.Min(r.Width / picture.Width, r.Height / picture.Height);
            RectangleF target = new RectangleF(r.X + (r.Width - picture.Width * f) / 2, r.Y + (r.Height - picture.Height * f) / 2, picture.Width * f, picture.Height * f);
            using (System.Drawing.Imaging.ImageAttributes look = new System.Drawing.Imaging.ImageAttributes())
            {
                System.Drawing.Imaging.ColorMatrix m = new System.Drawing.Imaging.ColorMatrix();
                m.Matrix33 = enabled ? 1f : 0.4f;
                look.SetColorMatrix(m);
                g.DrawImage(picture, new PointF[] { target.Location, new PointF(target.Right, target.Top), new PointF(target.Left, target.Bottom) }, new RectangleF(0, 0, picture.Width, picture.Height), GraphicsUnit.Pixel, look);
            }
            return;
        }
        float u = r.Width / 28f, cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        using (Pen pen = new Pen(color, 2.4f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        using (Brush brush = new SolidBrush(color))
            switch (icon)
            {
                case MenuIcon.Laser:
                    using (GraphicsPath halo = new GraphicsPath())
                    {
                        halo.AddEllipse(cx - 12 * u, cy - 12 * u, 24 * u, 24 * u);
                        using (PathGradientBrush glow = new PathGradientBrush(halo) { CenterColor = Color.FromArgb(enabled ? 190 : 80, 255, 40, 40), SurroundColors = new[] { Color.FromArgb(0, 255, 40, 40) } }) g.FillPath(glow, halo);
                    }
                    using (Brush red = new SolidBrush(Color.FromArgb(enabled ? 255 : 110, 255, 40, 40))) g.FillEllipse(red, cx - 4.5f * u, cy - 4.5f * u, 9 * u, 9 * u);
                    break;
                case MenuIcon.Surprise:
                    using (GraphicsPath star = new GraphicsPath())
                    {
                        PointF[] p = new PointF[10];
                        for (int i = 0; i < 10; i++)
                        {
                            double a = -Math.PI / 2 + i * Math.PI / 5, d = (i % 2 == 0 ? 11.5 : 5.6) * u;
                            p[i] = new PointF(cx + (float)(Math.Cos(a) * d), cy + (float)(Math.Sin(a) * d));
                        }
                        star.AddPolygon(p);
                        using (Brush gold = new SolidBrush(Color.FromArgb(enabled ? 255 : 110, 255, 196, 61))) g.FillPath(gold, star);
                        using (Pen rim = new Pen(DeepPetrol, 1.8f * u) { LineJoin = LineJoin.Round }) g.DrawPath(rim, star);
                    }
                    break;
                case MenuIcon.Paw: PaintPaw(g, new RectangleF(cx - 10 * u, cy - 10 * u, 20 * u, 20 * u), on ? color : Color.FromArgb(60, color)); break;
                case MenuIcon.Update:
                    g.DrawArc(pen, cx - 8 * u, cy - 8 * u, 16 * u, 16 * u, 10, 275);
                    g.FillPolygon(brush, new[] { new PointF(cx + 8.6f * u, cy - 5.4f * u), new PointF(cx + 0.6f * u, cy - 3.6f * u), new PointF(cx + 4.2f * u, cy - 12.4f * u) });
                    break;
                case MenuIcon.Install:
                    g.DrawLine(pen, cx, cy - 9 * u, cx, cy + 3 * u);
                    g.DrawLines(pen, new[] { new PointF(cx - 5 * u, cy - 1.5f * u), new PointF(cx, cy + 3.5f * u), new PointF(cx + 5 * u, cy - 1.5f * u) });
                    g.DrawLine(pen, cx - 8 * u, cy + 9 * u, cx + 8 * u, cy + 9 * u);
                    break;
                case MenuIcon.Sleep:
                    g.DrawLines(pen, new[] { new PointF(cx - 8 * u, cy - 1 * u), new PointF(cx + 1 * u, cy - 1 * u), new PointF(cx - 8 * u, cy + 9 * u), new PointF(cx + 1 * u, cy + 9 * u) });
                    g.DrawLines(pen, new[] { new PointF(cx + 3 * u, cy - 9 * u), new PointF(cx + 9 * u, cy - 9 * u), new PointF(cx + 3 * u, cy - 2.5f * u), new PointF(cx + 9 * u, cy - 2.5f * u) });
                    break;
                case MenuIcon.Quit:
                    g.DrawLine(pen, cx - 6 * u, cy - 6 * u, cx + 6 * u, cy + 6 * u);
                    g.DrawLine(pen, cx + 6 * u, cy - 6 * u, cx - 6 * u, cy + 6 * u);
                    break;
            }
    }

    public static void PaintPaw(Graphics g, RectangleF r, Color color)
    {
        float w = r.Width;
        using (GraphicsPath paw = new GraphicsPath { FillMode = FillMode.Winding })
        using (Brush brush = new SolidBrush(color))
        {
            paw.AddEllipse(r.X, r.Y + w * 0.34f, w * 0.24f, w * 0.3f);
            paw.AddEllipse(r.X + w * 0.22f, r.Y + w * 0.06f, w * 0.25f, w * 0.33f);
            paw.AddEllipse(r.X + w * 0.53f, r.Y + w * 0.06f, w * 0.25f, w * 0.33f);
            paw.AddEllipse(r.X + w * 0.76f, r.Y + w * 0.34f, w * 0.24f, w * 0.3f);
            paw.AddClosedCurve(new[] { new PointF(r.X + w * 0.5f, r.Y + w * 0.44f), new PointF(r.X + w * 0.74f, r.Y + w * 0.66f), new PointF(r.X + w * 0.76f, r.Y + w * 0.88f), new PointF(r.X + w * 0.5f, r.Y + w * 0.86f), new PointF(r.X + w * 0.24f, r.Y + w * 0.88f), new PointF(r.X + w * 0.26f, r.Y + w * 0.66f) }, 0.6f);
            g.FillPath(brush, paw);
        }
    }

    static void PaintChevron(Graphics g, float x, float y, Color color)
    {
        using (Pen pen = new Pen(color, Px(2.2)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            g.DrawLines(pen, new[] { new PointF(x, y - Px(4.5)), new PointF(x + Px(4.5), y), new PointF(x, y + Px(4.5)) });
    }
}

sealed class CatMenuRenderer : ToolStripRenderer
{
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(MenuLook.Paper); }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (MenuLook.RoundedByWindows) return;
        using (Pen pen = new Pen(MenuLook.Petrol)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { MenuLook.Paint(e.Graphics, e.Item); }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using (Pen pen = new Pen(MenuLook.Line, MenuLook.Px(1.5))) e.Graphics.DrawLine(pen, MenuLook.Px(12), e.Item.Height / 2, e.Item.Width - MenuLook.Px(12), e.Item.Height / 2);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }
    protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e) { }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { }
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
}
