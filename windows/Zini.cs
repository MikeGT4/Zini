// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    const string MutexName = "Local\\ZiniTaskbarCat";
    const string QuitEventName = "Local\\ZiniTaskbarCatQuit";
    public const string ToggleEventName = "Local\\ZiniTaskbarCatToggle";
    public const string UpdateEventName = "Local\\ZiniTaskbarCatUpdate";
    public static bool ProbeFilm;

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static int Main(string[] args)
    {
        bool toggle = false, off = false, probe = false, probeDrop = false, probePlay = false, afterUpdate = false, update = false, uninstall = false, install = false;
        foreach (string a in args)
        {
            string s = a.ToLowerInvariant();
            if (s.Contains("uninstall")) { uninstall = true; continue; }
            if (s.Contains("install")) { install = true; continue; }
            if (s.Contains("after-update")) { afterUpdate = true; continue; }
            if (s.Contains("update")) { update = true; continue; }
            if (s.Contains("probe-film")) { ProbeFilm = true; continue; }
            if (s.Contains("probe-play")) probePlay = true;
            else if (s.Contains("probe-drop")) probeDrop = true;
            else if (s.Contains("probe")) probe = true;
            if (s.Contains("toggle")) toggle = true;
            if (s.Contains("off")) off = true;
        }
        if (uninstall)
        {
            try { using (EventWaitHandle e = EventWaitHandle.OpenExisting(QuitEventName)) e.Set(); } catch (Exception) { }
            Thread.Sleep(1500);
            Installer.Uninstall();
            return 0;
        }
        bool created;
        Mutex m = new Mutex(true, MutexName, out created);
        for (int i = 0; afterUpdate && !created && i < 50; i++)
        {
            m.Dispose();
            Thread.Sleep(200);
            m = new Mutex(true, MutexName, out created);
        }
        for (int i = 0; i < (afterUpdate ? 20 : 1) && !UpdateCheck.RemoveOld(Application.ExecutablePath); i++) Thread.Sleep(150);
        using (m)
        {
            if (!created)
            {
                try { using (EventWaitHandle e = EventWaitHandle.OpenExisting(off ? QuitEventName : update ? UpdateEventName : ToggleEventName)) e.Set(); } catch (Exception) { }
                return 0;
            }
            if (off) return 0;
            SetProcessDPIAware();
            if (!probe && !probeDrop && !probePlay && !ProbeFilm && SetupAndRestart(install)) return 0;
            using (EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.ManualReset, QuitEventName))
            using (EventWaitHandle toggleEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ToggleEventName))
            {
                Application.EnableVisualStyles();
                Application.Run(new CatWindow(quit, toggleEvent, probe, probeDrop, probePlay, toggle));
            }
        }
        return 0;
    }

    static bool SetupAndRestart(bool silent)
    {
        string exe = Application.ExecutablePath;
        if (Installer.IsInstalledPath(exe)) { Installer.EnsureRegistered(); return false; }
        Settings s = Settings.Load(Settings.DefaultPath);
        if (s.InstallDeclined && !silent) return false;
        Application.EnableVisualStyles();
        if (!silent && MessageBox.Show(L10n.InstallQuestion, "Zini", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            s.InstallDeclined = true;
            try { s.Save(Settings.DefaultPath); } catch (Exception) { }
            return false;
        }
        string error = Installer.Install(exe);
        if (error != null) { MessageBox.Show(error, "Zini", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
        Process.Start(Installer.Target, "/after-update");
        return true;
    }
}

enum Pose { Standing, Sitting, Sleeping, Airborne }

enum Mode { OnFloor, Held, Falling }

sealed class Frame
{
    public Bitmap Right, Left;
    public int Dx, Dy, W, H;
}

sealed class Segment
{
    public int Clip;
    public int From, To;
    public bool Loop;
    public bool Hold;
    public double Duration = double.PositiveInfinity;
    public double TargetX = double.NaN;
    public double Speed;
    public int Ramp;
    public int Facing;
    public bool Asleep;
    public string Bubble;
    public double BubbleDuration = 2.5;
    public Pose EndPose;
    public bool Moving;
    public bool FollowsMouse;
    public bool FollowsToy;
    public bool HitsOnLanding;
    public bool StopsShort;
    public bool Feed;
    public bool PlacesBowl;
    public bool ApproachEnd;
    public double Shift;
    public bool SceneWait;
    public bool Drowsy;
}

sealed partial class CatWindow : Form
{
    const int Walk = 0, Trot = 1, SitDown = 2, StandUp = 3, Groom = 4, FallAsleep = 5, WakeUp = 6, Startle = 7, Pounce = 8;
    const int Hang = 9, Release = 10, Fall = 11, Land = 12, JumpOff = 13;
    const double MouseIdleUntilSleep = 180;
    const int SideMargin = 120, HeadRoom = 160;
    const double JumpOffSpeed = 150, EdgeRefresh = 0.1, MouseSampleTime = 0.033;

    readonly EventWaitHandle quit, toggleEvent;
    readonly EventWaitHandle updateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.UpdateEventName);
    Settings settings;
    Tray tray;
    bool enabled = true;
    readonly List<Frame[]> clips = new List<Frame[]>();
    readonly Random random = new Random();
    readonly Queue<Segment> plan = new Queue<Segment>();
    readonly FrameClock frameClock;
    readonly Stopwatch clock = Stopwatch.StartNew();
    SoundPlayer hiss, meow;
    double lastMeow = -MeowPause;
    const double MeowPause = 600;

    Bitmap canvas, mirrored;
    Frame mirroredFrame;
    int canvasWidth, canvasHeight, anchorX, anchorY, footRoom;
    Rectangle workArea;
    double x, y, vx, vy, lastTime, segmentTime, mouseIdle, mouseSample, huntPause = 20, checkTime = 99, edgeCheckTime = 99, sleepStart, bubbleUntil;
    double edgeLeaveAt, swingAngle, swingSpeed, lastHeldX, pounceDone;
    const double PounceDistance = 100, PounceTakeoff = 46, PounceLanding = 66;
    string bubbleText;
    bool facingRight = true, hidden, lapDone, pressed;
    Pose pose = Pose.Standing;
    Mode mode = Mode.OnFloor;
    Floor floor;
    Rectangle floorRect;
    List<Edge> edges = new List<Edge>();
    List<Rectangle> windowRects = new List<Rectangle>();
    List<IntPtr> windowHandles = new List<IntPtr>();
    Point lastMouse, downPoint;
    Segment current;
    Func<List<Segment>> pending;
    string lastKey = "";
    IntPtr memoryDc, currentBitmap, oldBitmap;

    bool probeDrop, probePlay;
    double probeStart;
    Point? probeCursor;
    Form probeWindow;
    string probeDir;
    double probeShot;
    StreamWriter probeTrace;

    public CatWindow(EventWaitHandle quit, EventWaitHandle toggleEvent, bool probe, bool probeDrop, bool probePlay, bool startEnabled)
    {
        this.quit = quit;
        this.toggleEvent = toggleEvent;
        this.probeDrop = probeDrop;
        this.probePlay = probePlay;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Text = "Zini";
        Cursor = Cursors.Hand;
        LoadClips();
        workArea = Screen.PrimaryScreen.WorkingArea;
        floor = new Floor { IsBar = true, Y = workArea.Bottom };
        x = workArea.Left + workArea.Width * (0.2 + 0.6 * random.NextDouble());
        y = BarY();
        lastMouse = Cursor.Position;
        Bounds = new Rectangle((int)x - anchorX, (int)y - anchorY, canvasWidth, canvasHeight);
        MouseDown += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; downPoint = Cursor.Position; } };
        MouseUp += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) MouseReleased(); else if (e.Button == MouseButtons.Right) OpenMenu(); };
        try
        {
            hiss = new SoundPlayer(Assembly.GetExecutingAssembly().GetManifestResourceStream("hiss.wav"));
            hiss.Load();
        }
        catch (Exception) { hiss = null; }
        try
        {
            meow = new SoundPlayer(Assembly.GetExecutingAssembly().GetManifestResourceStream("meow.wav"));
            meow.Load();
        }
        catch (Exception) { meow = null; }
        current = HoldStanding(1.5);
        playtime.NextAt = Playtime.FirstMin + random.NextDouble() * (Playtime.FirstMax - Playtime.FirstMin);
        toyWindow = new ToyWindow(clips[MouseRun], clips[ButterflyFly]);
        toyWindow.Clicked = ClickToy;
        if (probe)
        {
            hiss = null;
            meow = null;
            x = workArea.Left + 600;
            pose = Pose.Sleeping;
            Replace(new Segment[] { Sleeping() });
            System.Windows.Forms.Timer click = new System.Windows.Forms.Timer();
            click.Interval = 6000;
            click.Tick += delegate { click.Stop(); Clicked(); };
            click.Start();
        }
        if (probeDrop) StartProbeDrop();
        if (!probe && !probeDrop && !probePlay)
        {
            settings = Settings.Load(Settings.DefaultPath);
            if (startEnabled) settings.Enabled = true;
            enabled = settings.Enabled;
            tray = new Tray(settings, SetEnabled, delegate { quit.Set(); }, Choose, delegate { return LaserOn; }, delegate(Game g) { return enabled && CanStart(g) && !InBox() && current.Clip != JumpOff; });
        }
        CreateHandle();
        frameClock = new FrameClock(this, Tick);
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

    void LoadClips()
    {
        Assembly asm = Assembly.GetExecutingAssembly();
        int half = 0, high = 0, low = 0;
        for (int c = 0; c < ClipData.Names.Length; c++)
        {
            int[] d = ClipData.Frames[c];
            Frame[] frames = new Frame[d.Length / 6];
            using (Stream s = asm.GetManifestResourceStream(ClipData.Names[c] + ".png"))
            using (Bitmap atlas = new Bitmap(s))
            {
                BitmapData sheet = atlas.LockBits(new Rectangle(0, 0, atlas.Width, atlas.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                for (int i = 0; i < frames.Length; i++)
                {
                    int k = i * 6;
                    Frame b = new Frame { Dx = d[k + 4], Dy = d[k + 5], W = d[k + 2], H = d[k + 3] };
                    b.Right = Cut(sheet, new Rectangle(d[k], d[k + 1], b.W, b.H));
                    frames[i] = b;
                    if (c == MouseRun || c == ButterflyFly)
                    {
                        b.Left = (Bitmap)b.Right.Clone();
                        b.Left.RotateFlip(RotateFlipType.RotateNoneFlipX);
                        continue;
                    }
                    half = Math.Max(half, Math.Max(-b.Dx, b.Dx + b.W));
                    high = Math.Max(high, -b.Dy);
                    low = Math.Max(low, b.Dy + b.H);
                }
                atlas.UnlockBits(sheet);
            }
            clips.Add(frames);
        }
        footRoom = Math.Max(10, low + 40);
        canvasWidth = (half + SideMargin) * 2;
        canvasHeight = high + HeadRoom + footRoom;
        anchorX = canvasWidth / 2;
        anchorY = canvasHeight - footRoom;
        canvas = new Bitmap(canvasWidth, canvasHeight, PixelFormat.Format32bppArgb);
    }

    static Bitmap Cut(BitmapData sheet, Rectangle part)
    {
        Bitmap piece = new Bitmap(part.Width, part.Height, PixelFormat.Format32bppPArgb);
        BitmapData target = piece.LockBits(new Rectangle(0, 0, part.Width, part.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        byte[] row = new byte[part.Width * 4];
        for (int line = 0; line < part.Height; line++)
        {
            Marshal.Copy(IntPtr.Add(sheet.Scan0, (part.Y + line) * sheet.Stride + part.X * 4), row, 0, row.Length);
            Marshal.Copy(row, 0, IntPtr.Add(target.Scan0, line * target.Stride), row.Length);
        }
        piece.UnlockBits(target);
        return piece;
    }

    double BarY() { return workArea.Bottom + 1; }

    double FloorY(Floor f) { return f.IsBar ? BarY() : f.Y; }

    double Now() { return clock.Elapsed.TotalSeconds; }

    int Count(int clip) { return clips[clip].Length; }

    Segment HoldStanding(double duration) { return new Segment { Clip = Walk, From = 0, To = 1, Hold = true, Duration = duration, EndPose = Pose.Standing }; }

    Segment HoldSitting(double duration) { return new Segment { Clip = SitDown, From = Count(SitDown) - 1, To = Count(SitDown), Hold = true, Duration = duration, EndPose = Pose.Sitting }; }

    Segment Sleeping() { return new Segment { Clip = FallAsleep, From = Count(FallAsleep) - 1, To = Count(FallAsleep), Hold = true, Asleep = true, EndPose = Pose.Sleeping }; }

    Segment Whole(int clip, Pose endPose) { return new Segment { Clip = clip, From = 0, To = Count(clip), EndPose = endPose }; }

    Segment LoopOf(int clip, Pose endPose) { return new Segment { Clip = clip, From = ClipData.LoopFrom[clip], To = ClipData.LoopTo[clip], Loop = true, EndPose = endPose }; }

    Point MousePoint() { return probeCursor ?? Cursor.Position; }

    void Tick()
    {
        if (quit.WaitOne(0)) { Close(); return; }
        if (toggleEvent.WaitOne(0))
        {
            if (tray != null) tray.SetEnabled(!enabled);
            else SetEnabled(!enabled);
        }
        if (updateEvent.WaitOne(0) && tray != null) tray.InstallUpdate();
        frameClock.Idle = !enabled || hidden;
        if (!enabled) return;
        double now = Now();
        double dt = Math.Min(0.1, now - lastTime);
        lastTime = now;

        checkTime += dt;
        if (checkTime >= 1)
        {
            checkTime = 0;
            workArea = Screen.PrimaryScreen.WorkingArea;
            if (floor.IsBar && mode == Mode.OnFloor) y = BarY();
            bool fullscreen = FullscreenInForeground();
            if (fullscreen != hidden && mode != Mode.Held)
            {
                hidden = fullscreen;
                Native.ShowWindow(Handle, hidden ? 0 : 4);
            }
            if (!hidden && !MenuOpen()) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }
        if (probeDrop) ProbeStep(now);
        if (hidden) { toyWindow.Show(null, 0, Point.Empty); return; }

        Point mouse = MousePoint();
        bool mouseMoved = false;
        mouseSample += dt;
        if (mouseSample >= MouseSampleTime)
        {
            mouseSample = 0;
            mouseMoved = Math.Abs(mouse.X - lastMouse.X) + Math.Abs(mouse.Y - lastMouse.Y) > 2;
            lastMouse = mouse;
        }
        mouseIdle = mouseMoved ? 0 : mouseIdle + dt;
        huntPause -= dt;
        gameMouse = mouse;
        lastDt = dt;
        if (probePlay) ProbePlay();
        if (Program.ProbeFilm) ProbeFilm();

        if (pressed && mode != Mode.Held && Drag.IsDrag(downPoint, Cursor.Position)) StartHold();

        edgeCheckTime += dt;
        if (mode != Mode.Held && (edgeCheckTime >= EdgeRefresh && (mode == Mode.Falling || !floor.IsBar) || edgeCheckTime >= 1))
        {
            edgeCheckTime = 0;
            RefreshEdges();
            if (mode == Mode.OnFloor && !floor.IsBar) FollowWindow();
        }

        if (mode == Mode.Held) FollowCursor(mouse, dt);
        else if (mode == Mode.Falling) FallStepWith(dt);
        else { React(mouse, mouseMoved); UpdateGame(); }
        TickToy(dt);
        Advance(dt);
        Render(now);
        toyWindow.KeepBelowMenu = MenuOpen();
        toyWindow.Show(toy != null && toy.Hidden ? null : toy, dt, mouse);
        if (probeDrop) ProbeRecord(now);
    }

    void SetEnabled(bool on)
    {
        enabled = on;
        pressed = false;
        if (!on)
        {
            if (mode == Mode.Held) MouseReleased();
            Native.ShowWindow(Handle, 0);
            toyWindow.Show(null, 0, Point.Empty);
        }
        else
        {
            hidden = false;
            lastTime = Now();
            Native.ShowWindow(Handle, 4);
        }
    }

    protected override void SetVisibleCore(bool value)
    {
        base.SetVisibleCore(value && enabled);
    }

    void RefreshEdges()
    {
        WindowSource.Read(Handle, out windowRects, out windowHandles);
        edges = Edges.Visible(windowRects, windowHandles, workArea);
    }

    void FollowWindow()
    {
        int i = windowHandles.IndexOf(floor.Edge.Window);
        if (i < 0) { SuddenFall(); return; }
        Rectangle r = windowRects[i];
        x += r.Left - floorRect.Left;
        y = r.Top;
        floorRect = r;
        if (current.Clip == JumpOff) return;
        Floor f = Floors.Below(x, y, edges, workArea);
        if (f.IsBar || f.Edge.Window != floor.Edge.Window || f.Y != r.Top) { SuddenFall(); return; }
        floor = f;
    }

    void StartHold()
    {
        pressed = false;
        mode = Mode.Held;
        vx = vy = 0;
        swingAngle = swingSpeed = 0;
        lastHeldX = MousePoint().X;
        pending = null;
        AbortGame();
        plan.Clear();
        plan.Enqueue(LoopOf(Hang, Pose.Airborne));
        current = null;
        NextSegment();
        FollowCursor(MousePoint(), 0);
    }

    void FollowCursor(Point mouse, double dt)
    {
        int gx = ClipData.Grip[Hang][0] * (facingRight ? 1 : -1), gy = ClipData.Grip[Hang][1];
        x = mouse.X - gx;
        y = mouse.Y - gy;
        if (dt <= 0) return;
        double speed = (mouse.X - lastHeldX) / dt;
        lastHeldX = mouse.X;
        double target = Math.Max(-12, Math.Min(12, speed * 0.012));
        swingSpeed += ((target - swingAngle) * 40 - swingSpeed * 5) * dt;
        swingAngle = Math.Max(-14, Math.Min(14, swingAngle + swingSpeed * dt));
    }

    void MouseReleased()
    {
        pressed = false;
        if (mode == Mode.Held)
        {
            mode = Mode.Falling;
            vx = 0;
            vy = 0;
            swingAngle = swingSpeed = 0;
            Replace(new Segment[] { Whole(Release, Pose.Airborne), LoopOf(Fall, Pose.Airborne) });
            RefreshEdges();
        }
        else Clicked();
    }

    void SuddenFall()
    {
        if (InScene() && stage != SceneStage.Leaving) LeaveScene();
        mode = Mode.Falling;
        vx = 0;
        vy = 0;
        floor = new Floor { IsBar = true, Y = workArea.Bottom };
        Replace(new Segment[] { LoopOf(Fall, Pose.Airborne) });
    }

    void BeginFallFromJump()
    {
        mode = Mode.Falling;
        vx = (facingRight ? 1 : -1) * JumpOffSpeed;
        vy = 0;
    }

    void FallStepWith(double dt)
    {
        double before = y;
        FallStep s = Physics.Step(y, vy, dt);
        vy = s.Vy;
        x += vx * dt;
        x = Floors.ClampX(x, workArea);
        Floor target = Floors.Below(x, before, edges, workArea);
        double targetY = FloorY(target);
        if (s.Y >= targetY)
        {
            y = targetY;
            Landed(target);
        }
        else y = s.Y;
    }

    void Landed(Floor target)
    {
        mode = Mode.OnFloor;
        vx = vy = 0;
        floor = target;
        if (!target.IsBar)
        {
            int i = windowHandles.IndexOf(target.Edge.Window);
            floorRect = i >= 0 ? windowRects[i] : Rectangle.Empty;
            edgeLeaveAt = Now() + (probeDrop && Now() - probeStart < 10 ? 0.5 : 20 + random.NextDouble() * 40);
            cupAt = random.Next(10) < 6 ? Now() + 5 + random.NextDouble() * 6 : double.PositiveInfinity;
        }
        mouseIdle = 0;
        Replace(new Segment[] { Whole(Land, Pose.Standing), HoldStanding(0.8) });
    }

    bool IsWalking() { return current.Clip == Walk || current.Clip == Trot; }

    void React(Point mouse, bool mouseMoved)
    {
        if (current.Asleep)
        {
            if (mouseMoved && Now() - sleepStart > 150)
                Replace(new Segment[] { Whole(WakeUp, Pose.Standing), HoldStanding(1.5) });
            return;
        }
        if (pending != null || current.Clip == JumpOff) return;
        if (mouseIdle >= MouseIdleUntilSleep && current.Clip != FallAsleep && !current.Drowsy && !InScene())
        {
            Defer(FallAsleepSequence);
            return;
        }
        if (game != null || !IsFree() || huntPause > 0 || !mouseMoved) return;
        double ground = y;
        double dx = mouse.X - x;
        if (mouse.Y > ground - 160 && mouse.Y < ground + 80 && Math.Abs(dx) > 90 && Math.Abs(dx) < 600)
        {
            huntPause = ChasePauseMin + random.NextDouble() * (ChasePauseMax - ChasePauseMin);
            int mx = mouse.X;
            Defer(delegate { return ChaseSequence(mx); });
        }
    }

    void Defer(Func<List<Segment>> sequence)
    {
        if (current.Hold || current.Asleep) Replace(sequence());
        else pending = sequence;
    }

    void Replace(IEnumerable<Segment> sequence)
    {
        pending = null;
        plan.Clear();
        foreach (Segment a in sequence) plan.Enqueue(a);
        NextSegment();
    }

    bool SoundOn() { return settings == null || settings.Sound; }

    void PlayMeow() { if (meow != null && SoundOn()) meow.Play(); }

    void NextSegment()
    {
        int previousClip = current != null ? current.Clip : -1;
        if (current != null) pose = current.EndPose;
        if (pending != null && current != null && current.Loop)
        {
            plan.Clear();
            plan.Enqueue(new Segment { Clip = current.Clip, From = current.To, To = Count(current.Clip), Speed = current.Speed, Ramp = -1, EndPose = Pose.Standing });
        }
        else if (pending != null && (current == null || !current.Moving))
        {
            Func<List<Segment>> w = pending;
            pending = null;
            plan.Clear();
            foreach (Segment a in w()) plan.Enqueue(a);
        }
        if (plan.Count == 0) PlanNext();
        current = plan.Dequeue();
        segmentTime = 0;
        lapDone = false;
        pounceDone = 0;
        leapDistance = current.HitsOnLanding ? LandingLeap() : PounceDistance;
        if (current.Clip == Beg && previousClip != Beg && Now() - lastMeow >= MeowPause) { lastMeow = Now(); PlayMeow(); }
        if (toy != null && toy.Kind == ToyKind.Bowl) toy.Hidden = current.Clip == Eat;
        if (InScene() && toy != null) toy.Hidden = InBox() || current.Clip == Nose;
        if (current.PlacesBowl) toy = new Toy(ToyKind.Bowl, x + (facingRight ? 1 : -1) * BowlAhead, floor, workArea);
        swatDone = false;
        if (!double.IsNaN(current.TargetX)) current.TargetX = Math.Max(SpanLeft(), Math.Min(SpanRight(), current.TargetX));
        if (current.Facing != 0) facingRight = current.Facing > 0;
        if (current.Shift != 0) x += Dir() * current.Shift;
        if (current.Bubble != null) { bubbleText = current.Bubble; bubbleUntil = Now() + current.BubbleDuration; }
        if (current.Asleep) sleepStart = Now();
        if (current.Clip == Fall && mode == Mode.OnFloor) BeginFallFromJump();
    }

    double SpanLeft() { return floor.IsBar ? workArea.Left + SideMargin * 0.6 : floor.Edge.Left + Floors.EdgeFoothold; }

    double SpanRight() { return floor.IsBar ? workArea.Right - SideMargin * 0.6 : floor.Edge.Right - Floors.EdgeFoothold; }

    double SegmentLength(Segment a) { return (a.To - a.From) / ClipData.Fps[a.Clip]; }

    void Advance(double dt)
    {
        segmentTime += dt;
        double fps = ClipData.Fps[current.Clip];
        int frameIndex = (int)(segmentTime * fps);
        bool done;
        if (current.Hold) done = segmentTime >= (current.SceneWait && !ScenePlays() ? 0.5 : current.Duration);
        else if (current.Loop)
        {
            int length = current.To - current.From;
            int lap = frameIndex / length;
            if (lap > 0 && lap != (int)((segmentTime - dt) * fps) / length) lapDone = true;
            bool arrived = current.FollowsMouse ? ChaseOver() : current.FollowsToy ? ToyChaseOver() : double.IsNaN(current.TargetX) ? segmentTime >= current.Duration : TargetReached();
            done = lapDone && (arrived || pending != null);
            if (lapDone && !done) lapDone = false;
        }
        else done = frameIndex >= current.To - current.From;

        if (mode == Mode.OnFloor)
        {
            double speed = current.Speed;
            if (current.Ramp != 0)
            {
                double share = Math.Min(1, segmentTime / Math.Max(0.05, SegmentLength(current)));
                speed *= current.Ramp > 0 ? share : 1 - share;
            }
            MoveSpecial(dt, fps, speed);
            if (current.Clip != JumpOff) x = Math.Max(SpanLeft(), Math.Min(SpanRight(), x));
            else x = Floors.ClampX(x, workArea);
        }
        if (done) NextSegment();
    }

    static double PounceOffset(double frame)
    {
        double t = Math.Max(0, Math.Min(1, (frame - PounceTakeoff) / (PounceLanding - PounceTakeoff)));
        return PounceDistance * t * t * (3 - 2 * t);
    }

    bool TargetReached()
    {
        double remaining = (current.TargetX - x) * (facingRight ? 1 : -1);
        if (remaining <= 0) return true;
        if (current.StopsShort)
        {
            double fps = ClipData.Fps[current.Clip];
            double lap = (current.To - current.From) / fps * current.Speed;
            double outro = (Count(current.Clip) - current.To) / fps * current.Speed / 2;
            if (remaining <= lap + outro) return true;
        }
        return x <= SpanLeft() + 1 || x >= SpanRight() - 1;
    }

    double PickTarget(double minDistance, double maxDistance)
    {
        double left = floor.IsBar ? workArea.Left + SideMargin * 2 : SpanLeft() + 40;
        double right = floor.IsBar ? workArea.Right - SideMargin * 2 : SpanRight() - 40;
        if (right <= left) return (SpanLeft() + SpanRight()) / 2;
        for (int i = 0; i < 10; i++)
        {
            double away = (minDistance + random.NextDouble() * (maxDistance - minDistance)) * (random.Next(2) == 0 ? -1 : 1);
            double target = x + away;
            if (target >= left && target <= right) return target;
        }
        return x < (left + right) / 2 ? Math.Min(right, x + maxDistance) : Math.Max(left, x - maxDistance);
    }

    List<Segment> Go(int clip, double target)
    {
        int facing = target >= x ? 1 : -1;
        double v = ClipData.Speed[clip];
        int from = ClipData.LoopFrom[clip], to = ClipData.LoopTo[clip];
        return new List<Segment>
        {
            new Segment { Clip = clip, From = 0, To = from, Speed = v, Ramp = 1, Facing = facing, EndPose = Pose.Standing, Moving = true },
            new Segment { Clip = clip, From = from, To = to, Loop = true, Speed = v, TargetX = target, Facing = facing, EndPose = Pose.Standing, Moving = true },
            new Segment { Clip = clip, From = to, To = Count(clip), Speed = v, Ramp = -1, Facing = facing, EndPose = Pose.Standing }
        };
    }

    List<Segment> FallAsleepSequence()
    {
        List<Segment> l = new List<Segment>();
        if (pose == Pose.Standing) l.Add(Whole(SitDown, Pose.Sitting));
        if (pose != Pose.Sleeping)
        {
            l.Add(new Segment { Clip = SitDown, From = Count(SitDown) - 1, To = Count(SitDown), Hold = true, Drowsy = true, Duration = 1.5, EndPose = Pose.Sitting });
            l.Add(Whole(FallAsleep, Pose.Sleeping));
        }
        l.Add(Sleeping());
        return l;
    }

    List<Segment> LeaveEdgeSequence()
    {
        List<Segment> l = new List<Segment>();
        bool toRight = SpanRight() - x < x - SpanLeft();
        double end = toRight ? SpanRight() : SpanLeft();
        if (Math.Abs(end - x) > 30) l.AddRange(Go(Walk, end));
        Segment jump = Whole(JumpOff, Pose.Airborne);
        jump.Facing = toRight ? 1 : -1;
        jump.Speed = JumpOffSpeed;
        jump.Ramp = 1;
        l.Add(jump);
        l.Add(LoopOf(Fall, Pose.Airborne));
        return l;
    }

    void Enqueue(IEnumerable<Segment> segments) { foreach (Segment a in segments) plan.Enqueue(a); }

    void PlanNext()
    {
        if (pose == Pose.Airborne) { plan.Enqueue(LoopOf(Fall, Pose.Airborne)); return; }
        if (pose == Pose.Sleeping) { plan.Enqueue(Whole(WakeUp, Pose.Standing)); return; }
        if (pose == Pose.Sitting) { plan.Enqueue(Whole(StandUp, Pose.Standing)); plan.Enqueue(HoldStanding(0.6)); return; }
        if (LaserOn)
        {
            Segment wait = HoldStanding(0.2);
            wait.ApproachEnd = true;
            plan.Enqueue(wait);
            return;
        }
        if (!floor.IsBar && !InScene() && (Now() >= edgeLeaveAt || SpanRight() - SpanLeft() < 60)) { Enqueue(LeaveEdgeSequence()); return; }
        int w = random.Next(100);
        if (w < 72) Enqueue(Go(Walk, PickTarget(300, 1800)));
        else if (w < 80) Enqueue(Go(Trot, PickTarget(600, 2200)));
        else if (w < 92)
        {
            plan.Enqueue(Whole(SitDown, Pose.Sitting));
            plan.Enqueue(HoldSitting(2 + random.Next(3)));
            if (random.Next(10) < 5)
            {
                plan.Enqueue(Whole(Groom, Pose.Sitting));
                plan.Enqueue(HoldSitting(1 + random.Next(2)));
            }
            plan.Enqueue(Whole(StandUp, Pose.Standing));
        }
        else if (w < 98) plan.Enqueue(HoldStanding(1 + random.NextDouble() * 1.5));
        else
        {
            plan.Enqueue(Whole(Pounce, Pose.Standing));
            plan.Enqueue(HoldStanding(1));
        }
        if (w >= 92 && w < 98 && random.Next(2) == 0) facingRight = !facingRight;
    }

    bool MenuOpen() { return tray != null && tray.MenuOpen; }

    void OpenMenu()
    {
        if (tray == null || mode != Mode.OnFloor) return;
        if (game == null && !current.Asleep && pending == null && (IsFree() || current.Hold && pose == Pose.Sitting))
        {
            if (pose == Pose.Sitting && current.Hold) current.Duration = Math.Max(current.Duration, segmentTime + 6);
            else Defer(delegate { return new List<Segment> { HoldStanding(6) }; });
        }
        IntPtr previous = Native.GetForegroundWindow();
        Native.SetForegroundWindow(Handle);
        tray.ShowMenu(Cursor.Position, delegate { if (Native.GetForegroundWindow() == Handle) Native.SetForegroundWindow(previous); });
    }

    void Clicked()
    {
        if (mode != Mode.OnFloor || current.Clip == Startle) return;
        if (current.Asleep || current.Clip == FallAsleep)
        {
            if (hiss != null && SoundOn()) hiss.Play();
            huntPause = Math.Max(huntPause, 30);
            mouseIdle = 0;
            Segment startle = Whole(Startle, Pose.Standing);
            startle.Bubble = "FFFHHH!";
            startle.BubbleDuration = 2.4;
            List<Segment> l = new List<Segment> { startle };
            List<Segment> away = Go(Walk, x + (random.Next(2) == 0 ? -1 : 1) * 500);
            away[0].Bubble = "Grrr...";
            away[0].BubbleDuration = 3;
            l.AddRange(away);
            l.Add(HoldStanding(1));
            Replace(l);
        }
        else
        {
            bubbleText = "Meow?";
            bubbleUntil = Now() + 2.2;
            PlayMeow();
        }
    }

    Frame CurrentFrame()
    {
        int n = current.To - current.From;
        int i = current.Hold ? 0 : (int)(segmentTime * ClipData.Fps[current.Clip]);
        i = current.Loop ? i % n : Math.Min(n - 1, i);
        return clips[current.Clip][current.From + i];
    }

    Bitmap Turned(Frame b)
    {
        if (facingRight) return b.Right;
        if (mirroredFrame == b) return mirrored;
        if (mirrored != null) mirrored.Dispose();
        mirrored = (Bitmap)b.Right.Clone();
        mirrored.RotateFlip(RotateFlipType.RotateNoneFlipX);
        mirroredFrame = b;
        return mirrored;
    }

    void Render(double now)
    {
        Frame b = CurrentFrame();
        int breath = 0, zStep = -1;
        if (current.Asleep)
        {
            breath = (int)Math.Round((Math.Sin(now * Math.PI * 2 / 3.2) + 1) * 2);
            zStep = (int)((now - sleepStart) * 12) % 48;
        }
        string bubble = bubbleText != null && now < bubbleUntil ? bubbleText : null;
        int angle = mode == Mode.Held ? (int)Math.Round(swingAngle * 2) : 0;
        string key = b.GetHashCode() + (facingRight ? "R" : "L") + breath + ":" + zStep + ":" + bubble + ":" + angle + ":" + (int)mode;
        if (key != lastKey)
        {
            lastKey = key;
            int left = facingRight ? anchorX + b.Dx : anchorX - b.Dx - b.W;
            int top = anchorY + b.Dy;
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (InBox()) DrawBoxShadows(g);
                else if (mode == Mode.OnFloor)
                {
                    double lift = Math.Max(0, -(b.Dy + b.H));
                    int shadowAlpha = (int)(85 * Math.Max(0.35, 1 - lift / 70));
                    float sw = b.W * 0.72f;
                    using (Brush shadow = new SolidBrush(Color.FromArgb(shadowAlpha, 0, 0, 0)))
                        g.FillEllipse(shadow, left + b.W / 2f - sw / 2, anchorY - 4, sw, 8);
                }
                GraphicsState unrotated = g.Save();
                if (angle != 0)
                {
                    float px = anchorX + ClipData.Grip[Hang][0] * (facingRight ? 1 : -1), py = anchorY + ClipData.Grip[Hang][1];
                    g.TranslateTransform(px, py);
                    g.RotateTransform(angle / 2f);
                    g.TranslateTransform(-px, -py);
                }
                int h = breath > 0 ? (int)Math.Round(b.H * (1 + 0.006 * breath)) : b.H;
                g.DrawImage(Turned(b), new Rectangle(left, top + b.H - h, b.W, h));
                g.Restore(unrotated);
                int headX = left + (int)(b.W * (facingRight ? 0.78 : 0.22));
                if (zStep >= 0) DrawZzz(g, headX, top, zStep);
                if (bubble != null) DrawBubble(g, headX, top, bubble);
            }
            NewBitmap();
        }
        Present();
    }

    void StartProbeDrop()
    {
        hiss = null;
        probeStart = Now();
        probeDir = Path.Combine(Path.GetTempPath(), "zini-probe");
        if (Directory.Exists(probeDir)) Directory.Delete(probeDir, true);
        Directory.CreateDirectory(probeDir);
        probeTrace = new StreamWriter(Path.Combine(probeDir, "trace.txt"));
        probeWindow = new Form { Text = "Zini probe", StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, TopMost = true };
        probeWindow.Bounds = new Rectangle(workArea.Left + workArea.Width / 2 - 400, workArea.Top + workArea.Height / 2 - 100, 800, 400);
        probeWindow.Show();
    }

    void ProbeStep(double now)
    {
        double t = now - probeStart;
        Rectangle w = probeWindow != null && !probeWindow.IsDisposed ? probeWindow.Bounds : Rectangle.Empty;
        if (mode != Mode.Held && (t >= 2 && t < 2.1 || t >= 20 && t < 20.1))
        {
            probeCursor = new Point(w.Left + 250, w.Top - 220);
            StartHold();
        }
        if (mode == Mode.Held && probeCursor.HasValue)
        {
            double h = t < 10 ? t - 2 : t - 20;
            probeCursor = new Point(w.Left + 250 + (int)(h * 120), w.Top - 220);
            if (h >= 1.5) { MouseReleased(); probeCursor = null; }
        }
        if (t >= 27 && t < 27.1 && w.Width > 0) probeWindow.Left = w.Left + 300;
        if (t >= 32 && probeWindow != null && !probeWindow.IsDisposed) probeWindow.Close();
        if (t >= 40) { probeTrace.Close(); Close(); }
    }

    void ProbeRecord(double now)
    {
        if (probeTrace == null || probeTrace.BaseStream == null) return;
        double t = now - probeStart;
        probeTrace.WriteLine("{0:F2}\t{1}\t{2}\t{3:F0}\t{4:F0}\t{5}\t{6}", t, mode, ClipData.Names[current.Clip], x, y, floor.IsBar ? "bar" : "edge@" + floor.Y, probeWindow != null && !probeWindow.IsDisposed ? probeWindow.Bounds.ToString() : "-");
        if (t >= probeShot)
        {
            probeShot += 0.5;
            canvas.Save(Path.Combine(probeDir, string.Format("{0:000.0}_{1:F0}_{2:F0}.png", t, x - anchorX, y - anchorY)));
        }
    }

    void DrawZzz(Graphics g, int headX, int headY, int step)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int direction = facingRight ? 1 : -1;
        for (int k = 0; k < 3; k++)
        {
            double t = ((step + k * 16) % 48) / 48.0;
            float size = (float)(12 + 16 * t);
            int alpha = (int)(255 * (t < 0.12 ? t / 0.12 : (t > 0.8 ? (1 - t) / 0.2 : 1)));
            float px = headX + direction * (float)(4 + 34 * t) + (float)(Math.Sin(t * 7) * 5);
            float py = headY - (float)(8 + 95 * t);
            GraphicsState state = g.Save();
            g.TranslateTransform(px, py);
            g.RotateTransform((float)(-12 + 20 * Math.Sin(t * 5 + k)));
            using (GraphicsPath path = new GraphicsPath())
            using (FontFamily family = new FontFamily("Arial Black"))
            {
                path.AddString("Z", family, (int)FontStyle.Italic, size, new PointF(-size / 3, -size / 2), StringFormat.GenericDefault);
                using (Pen border = new Pen(Color.FromArgb(alpha, 20, 20, 30), size / 5f) { LineJoin = LineJoin.Round })
                using (Brush fill = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
                {
                    g.DrawPath(border, path);
                    g.FillPath(fill, path);
                }
            }
            g.Restore(state);
        }
    }

    readonly Dictionary<string, Bitmap> bubbles = new Dictionary<string, Bitmap>();

    Bitmap BubbleImage(string text)
    {
        string name = text.StartsWith("F") ? "bubble_hiss.png" : text.StartsWith("G") ? "bubble_grr.png" : "bubble_meow.png";
        Bitmap b;
        if (bubbles.TryGetValue(name, out b)) return b;
        b = ToyWindow.Still(name);
        bubbles[name] = b;
        return b;
    }

    void DrawBubble(Graphics g, int headX, int headY, string text)
    {
        Bitmap image = BubbleImage(text);
        if (image != null)
        {
            float w = image.Width / 2f, h = image.Height / 2f;
            float left = Math.Max(4, Math.Min(canvasWidth - w - 4, headX + (facingRight ? 12 : -12) - w / 2));
            float top = Math.Max(4, headY - 2 - h);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(image, left, top, w, h);
            return;
        }
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool shout = text.StartsWith("F");
        using (GraphicsPath textPath = new GraphicsPath())
        using (FontFamily family = new FontFamily(shout ? "Impact" : "Comic Sans MS"))
        {
            textPath.AddString(text, family, shout ? (int)FontStyle.Regular : (int)FontStyle.Bold, shout ? 24f : 19f, new PointF(0, 0), StringFormat.GenericDefault);
            RectangleF bounds = textPath.GetBounds();
            float rx = bounds.Width / 2 + (shout ? 30 : 20), ry = bounds.Height / 2 + (shout ? 24 : 14);
            float cx = Math.Max(rx + 6, Math.Min(canvasWidth - rx - 6, headX + (facingRight ? 10 : -10)));
            float cy = Math.Max(ry + 6, headY - ry - 26);
            using (GraphicsPath shape = new GraphicsPath())
            {
                shape.FillMode = FillMode.Winding;
                if (shout)
                {
                    int spikes = 16;
                    PointF[] p = new PointF[spikes * 2];
                    for (int i = 0; i < spikes * 2; i++)
                    {
                        double w = Math.PI * 2 * i / (spikes * 2) - Math.PI / 2;
                        double f = i % 2 == 0 ? 1.0 + 0.12 * ((i * 7) % 5) / 4.0 : 0.72;
                        p[i] = new PointF(cx + (float)(Math.Cos(w) * rx * f), cy + (float)(Math.Sin(w) * ry * f));
                    }
                    shape.AddPolygon(p);
                }
                else
                {
                    shape.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
                    float sx = Math.Max(cx - rx * 0.5f, Math.Min(cx + rx * 0.5f, headX));
                    float tipX = headX + (headX >= cx ? 6 : -6);
                    shape.AddPolygon(new PointF[] { new PointF(sx - 9, cy + ry * 0.7f), new PointF(sx + 9, cy + ry * 0.7f), new PointF(tipX, headY - 4) });
                }
                using (Matrix offset = new Matrix())
                using (GraphicsPath shadow = (GraphicsPath)shape.Clone())
                {
                    offset.Translate(4, 4);
                    shadow.Transform(offset);
                    using (Pen shadowPen = new Pen(Color.FromArgb(150, 0, 0, 0), 6f) { LineJoin = LineJoin.Round })
                    using (Brush shadowBrush = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                    {
                        g.DrawPath(shadowPen, shadow);
                        g.FillPath(shadowBrush, shadow);
                    }
                }
                using (Pen border = new Pen(Color.FromArgb(255, 15, 15, 20), 6f) { LineJoin = LineJoin.Round })
                    g.DrawPath(border, shape);
                using (Brush fill = shout
                    ? (Brush)new LinearGradientBrush(new PointF(cx, cy - ry), new PointF(cx, cy + ry), Color.FromArgb(255, 255, 236, 90), Color.FromArgb(255, 255, 176, 30))
                    : new SolidBrush(Color.White))
                    g.FillPath(fill, shape);
            }
            GraphicsState state = g.Save();
            g.TranslateTransform(cx, cy);
            if (shout) g.RotateTransform(-7);
            using (Matrix m = new Matrix())
            {
                m.Translate(-bounds.X - bounds.Width / 2, -bounds.Y - bounds.Height / 2);
                textPath.Transform(m);
            }
            if (shout)
            {
                using (Pen outline = new Pen(Color.FromArgb(255, 15, 15, 20), 5f) { LineJoin = LineJoin.Round })
                    g.DrawPath(outline, textPath);
                using (Brush red = new LinearGradientBrush(new PointF(0, -bounds.Height / 2), new PointF(0, bounds.Height / 2), Color.FromArgb(255, 255, 70, 40), Color.FromArgb(255, 190, 10, 10)))
                    g.FillPath(red, textPath);
            }
            else
            {
                using (Brush black = new SolidBrush(Color.FromArgb(255, 20, 20, 30)))
                    g.FillPath(black, textPath);
            }
            g.Restore(state);
        }
    }

    void NewBitmap()
    {
        IntPtr screen = Native.GetDC(IntPtr.Zero);
        if (memoryDc == IntPtr.Zero) memoryDc = Native.CreateCompatibleDC(screen);
        IntPtr created = canvas.GetHbitmap(Color.FromArgb(0));
        IntPtr previous = Native.SelectObject(memoryDc, created);
        if (currentBitmap == IntPtr.Zero) oldBitmap = previous; else Native.DeleteObject(currentBitmap);
        currentBitmap = created;
        Native.ReleaseDC(IntPtr.Zero, screen);
    }

    void Present()
    {
        Native.POINT target = new Native.POINT((int)Math.Round(x) - anchorX, (int)Math.Round(y) - anchorY);
        Native.SIZE size = new Native.SIZE(canvasWidth, canvasHeight);
        Native.POINT source = new Native.POINT(0, 0);
        Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
        IntPtr screen = Native.GetDC(IntPtr.Zero);
        Native.UpdateLayeredWindow(Handle, screen, ref target, ref size, memoryDc, ref source, 0, ref blend, 2);
        Native.ReleaseDC(IntPtr.Zero, screen);
    }

    bool FullscreenInForeground()
    {
        IntPtr fg = Native.GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == Handle) return false;
        StringBuilder className = new StringBuilder(64);
        Native.GetClassName(fg, className, className.Capacity);
        string k = className.ToString();
        if (k == "Progman" || k == "WorkerW" || k == "Shell_TrayWnd" || k == "Shell_SecondaryTrayWnd") return false;
        Native.RECT r;
        if (!Native.GetWindowRect(fg, out r)) return false;
        Rectangle s = Screen.FromHandle(fg).Bounds;
        return r.Left <= s.Left && r.Top <= s.Top && r.Right >= s.Right && r.Bottom >= s.Bottom;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        frameClock.Stop();
        if (tray != null) tray.Dispose();
        if (memoryDc != IntPtr.Zero)
        {
            Native.SelectObject(memoryDc, oldBitmap);
            if (currentBitmap != IntPtr.Zero) Native.DeleteObject(currentBitmap);
            Native.DeleteDC(memoryDc);
        }
        base.OnFormClosed(e);
    }
}

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int Cx, Cy; public SIZE(int cx, int cy) { Cx = cx; Cy = cy; } }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hDc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hDc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hDc, IntPtr obj);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int index);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int index, int value);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
}
