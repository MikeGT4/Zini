// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;

sealed class ToyWindow : Form
{
    const int Box = 80, Ground = 70;
    readonly Frame[] mouseFrames;
    readonly Bitmap yarn, bowl;
    readonly Bitmap canvas = new Bitmap(Box, Box, PixelFormat.Format32bppArgb);
    IntPtr memoryDc, currentBitmap, oldBitmap;
    double runTime;
    bool shown;
    Toy toy;
    public Action<Point> Clicked;

    public ToyWindow(Frame[] mouseFrames)
    {
        this.mouseFrames = mouseFrames;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Text = "";
        Cursor = Cursors.Hand;
        Bounds = new Rectangle(-200, -200, Box, Box);
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("yarn.png")) yarn = s != null ? new Bitmap(s) : null;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("bowl.png")) bowl = s != null ? new Bitmap(s) : null;
        MouseUp += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left && Clicked != null) Clicked(Cursor.Position); };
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
        if (t.Kind == ToyKind.Bowl) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        runTime += dt;
        Draw();
        Native.POINT target = new Native.POINT((int)Math.Round(t.X) - Box / 2, (int)Math.Round(t.Y) - Ground);
        Native.SIZE size = new Native.SIZE(Box, Box);
        Native.POINT source = new Native.POINT(0, 0);
        Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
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
            if (toy.State != ToyState.Falling)
            if (toy.Kind != ToyKind.Bowl)
            {
                float sw = toy.Kind == ToyKind.Yarn ? 22 : 26;
                using (Brush shadow = new SolidBrush(Color.FromArgb(72, 0, 0, 0))) g.FillEllipse(shadow, cx - sw / 2, Ground - 3, sw, 6);
            }
            if (toy.Kind == ToyKind.Yarn && yarn != null)
            {
                g.TranslateTransform(cx, Ground - (float)Toy.YarnRadius);
                g.RotateTransform((float)toy.Angle);
                g.DrawImage(yarn, -yarn.Width / 2f, -yarn.Height / 2f, yarn.Width, yarn.Height);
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
