// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;

sealed class ToyWindow : Form
{
    const int Box = 180, Ground = 130;
    readonly Frame[] mouseFrames, butterflyFrames;
    readonly Bitmap yarn, bowl, cup, box;
    readonly Bitmap canvas = new Bitmap(Box, Box, PixelFormat.Format32bppArgb);
    IntPtr memoryDc, currentBitmap, oldBitmap;
    double runTime;
    bool shown, clickThrough;
    Toy toy;
    public Action<Point> Clicked;
    public bool KeepBelowMenu;

    public ToyWindow(Frame[] mouseFrames, Frame[] butterflyFrames)
    {
        this.mouseFrames = mouseFrames;
        this.butterflyFrames = butterflyFrames;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Text = "";
        Cursor = Cursors.Hand;
        Bounds = new Rectangle(-200, -200, Box, Box);
        yarn = Still("yarn.png");
        bowl = Still("bowl.png");
        cup = Still("cup.png");
        box = Still("box.png");
        MouseUp += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left && Clicked != null) Clicked(Cursor.Position); };
    }

    public static Bitmap Still(string name)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        {
            if (s == null) return null;
            using (Bitmap streamBound = new Bitmap(s)) return new Bitmap(streamBound);
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x80000 | 0x80 | 0x8000000 | 0x8;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    public void Show(Toy t, double dt, Point mouse)
    {
        toy = t;
        if (t == null || t.State == ToyState.Gone)
        {
            if (shown) { Native.ShowWindow(Handle, 0); shown = false; }
            return;
        }
        if (!shown) { Native.ShowWindow(Handle, 4); shown = true; }
        bool passThrough = t.Kind >= ToyKind.Laser;
        if (passThrough != clickThrough)
        {
            clickThrough = passThrough;
            int style = Native.GetWindowLong(Handle, -20);
            Native.SetWindowLong(Handle, -20, passThrough ? style | 0x20 : style & ~0x20);
            Cursor = passThrough ? Cursors.Default : Cursors.Hand;
        }
        if (!KeepBelowMenu && (t.Kind == ToyKind.Bowl || t.Kind == ToyKind.Butterfly)) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        runTime += dt;
        Draw();
        Native.POINT target = new Native.POINT((int)Math.Round(t.X) - Box / 2, (int)Math.Round(t.Y) - Ground);
        Native.SIZE size = new Native.SIZE(Box, Box);
        Native.POINT source = new Native.POINT(0, 0);
        Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = (byte)Math.Round(255 * t.Opacity), AlphaFormat = 1 };
        IntPtr screen = Native.GetDC(IntPtr.Zero);
        if (memoryDc == IntPtr.Zero) memoryDc = Native.CreateCompatibleDC(screen);
        IntPtr created = canvas.GetHbitmap(Color.FromArgb(0));
        IntPtr previous = Native.SelectObject(memoryDc, created);
        if (currentBitmap == IntPtr.Zero) oldBitmap = previous; else Native.DeleteObject(currentBitmap);
        currentBitmap = created;
        Native.UpdateLayeredWindow(Handle, screen, ref target, ref size, memoryDc, ref source, 0, ref blend, 2);
        Native.ReleaseDC(IntPtr.Zero, screen);
    }

    void Draw()
    {
        using (Graphics g = Graphics.FromImage(canvas))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float cx = Box / 2f;
            if (toy.Kind == ToyKind.Laser)
            {
                float gy = Ground - 3 - (float)toy.Lift;
                using (GraphicsPath glowPath = new GraphicsPath())
                {
                    glowPath.AddEllipse(cx - 11, gy - 11, 22, 22);
                    using (PathGradientBrush glow = new PathGradientBrush(glowPath) { CenterColor = Color.FromArgb(140, 255, 40, 40), SurroundColors = new[] { Color.FromArgb(0, 255, 40, 40) } })
                        g.FillPath(glow, glowPath);
                }
                using (Brush core = new SolidBrush(Color.FromArgb(255, 255, 40, 40))) g.FillEllipse(core, cx - 3.5f, gy - 3.5f, 7, 7);
                using (Brush shine = new SolidBrush(Color.FromArgb(230, 255, 218, 218))) g.FillEllipse(shine, cx - 1.2f, gy - 1.6f, 2.4f, 2.4f);
                return;
            }
            if (toy.Kind == ToyKind.Butterfly) { DrawButterfly(g, cx); return; }
            if (toy.State != ToyState.Falling)
            if (toy.Kind != ToyKind.Bowl)
            {
                float sw = toy.Kind == ToyKind.Yarn ? 22 : toy.Kind == ToyKind.Box ? 104 : 26;
                using (Brush shadow = new SolidBrush(Color.FromArgb(72, 0, 0, 0))) g.FillEllipse(shadow, cx - sw / 2, Ground - 3, sw, 6);
            }
            if (toy.Kind == ToyKind.Yarn && yarn != null)
            {
                g.TranslateTransform(cx, Ground - (float)Toy.YarnRadius);
                g.RotateTransform((float)toy.Angle);
                g.DrawImage(yarn, -yarn.Width / 2f, -yarn.Height / 2f, yarn.Width, yarn.Height);
                g.ResetTransform();
            }
            else if (toy.Kind == ToyKind.Box && box != null) g.DrawImage(box, cx - box.Width / 2f, Ground - box.Height + 1, box.Width, box.Height);
            else if (toy.Kind == ToyKind.Cup && cup != null)
            {
                g.TranslateTransform(cx, Ground - cup.Height / 2f + 1);
                g.RotateTransform((float)toy.Angle);
                if (toy.Mirrored) g.ScaleTransform(-1, 1);
                g.DrawImage(cup, -cup.Width / 2f, -cup.Height / 2f, cup.Width, cup.Height);
                g.ResetTransform();
            }
            else if (toy.Kind == ToyKind.Bowl && bowl != null) g.DrawImage(bowl, cx - bowl.Width / 2f, Ground - bowl.Height + 1, bowl.Width, bowl.Height);
            else if (toy.Kind == ToyKind.Mouse && mouseFrames.Length > 0)
            {
                int from = Math.Max(0, ClipData.LoopFrom[19]), to = Math.Max(from + 1, ClipData.LoopTo[19]);
                double rate = ClipData.Fps[19] * Toy.MouseSpeed / Math.Max(1, ClipData.Speed[19]);
                Frame f = mouseFrames[Math.Min(mouseFrames.Length - 1, from + (int)(runTime * rate) % (to - from))];
                bool right = toy.FacingRight;
                int left = right ? (int)cx + f.Dx : (int)cx - f.Dx - f.W;
                g.DrawImage(right ? f.Right : f.Left, new Rectangle(left, Ground + f.Dy, f.W, f.H));
            }
        }
    }

    void DrawButterfly(Graphics g, float cx)
    {
        int from = Math.Max(0, ClipData.LoopFrom[28]), to = Math.Max(from + 1, ClipData.LoopTo[28]);
        Frame f = butterflyFrames[Math.Min(butterflyFrames.Length - 1, from + (int)(runTime * ClipData.Fps[28] * 1.7) % (to - from))];
        float left = toy.Mirrored ? cx - f.Dx - f.W : cx + f.Dx;
        g.DrawImage(toy.Mirrored ? f.Left : f.Right, (int)Math.Round(left + toy.BobX), (int)Math.Round(Ground + f.Dy + toy.BobY), f.W, f.H);
    }

    public void DrawOnto(Graphics g, Toy t, int left, int top)
    {
        if (t == null || t.Hidden || t.State == ToyState.Gone || toy != t) return;
        g.DrawImageUnscaled(canvas, (int)Math.Round(t.X) - Box / 2 - left, (int)Math.Round(t.Y) - Ground - top);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (memoryDc != IntPtr.Zero)
        {
            Native.SelectObject(memoryDc, oldBitmap);
            if (currentBitmap != IntPtr.Zero) Native.DeleteObject(currentBitmap);
            Native.DeleteDC(memoryDc);
        }
        base.OnFormClosed(e);
    }
}
