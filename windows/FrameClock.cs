// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

sealed class FrameClock
{
    const double ShortestStep = 12, IdleStep = 100, BlockedAtLeast = 1;

    readonly Control owner;
    readonly Action tick;
    readonly Stopwatch watch = Stopwatch.StartNew();
    volatile bool running = true;
    volatile bool idle;
    int queued;

    public FrameClock(Control owner, Action tick)
    {
        this.owner = owner;
        this.tick = tick;
        new Thread(Loop) { IsBackground = true, Name = "FrameClock" }.Start();
    }

    public bool Idle { set { idle = value; } }

    public void Stop() { running = false; }

    void Loop()
    {
        double last = 0;
        while (running)
        {
            if (idle) Thread.Sleep((int)IdleStep);
            else WaitForScreen();
            double now = watch.Elapsed.TotalMilliseconds;
            if (now - last < ShortestStep || Interlocked.CompareExchange(ref queued, 1, 0) != 0) continue;
            last = now;
            try { owner.BeginInvoke((Action)Run); }
            catch (InvalidOperationException)
            {
                if (owner.IsDisposed) return;
                Interlocked.Exchange(ref queued, 0);
                Thread.Sleep((int)IdleStep);
            }
        }
    }

    void WaitForScreen()
    {
        double before = watch.Elapsed.TotalMilliseconds;
        bool synced = DwmFlush() == 0;
        if (!synced || watch.Elapsed.TotalMilliseconds - before < BlockedAtLeast) Thread.Sleep(10);
    }

    void Run()
    {
        Interlocked.Exchange(ref queued, 0);
        if (running) tick();
    }

    [DllImport("dwmapi.dll")] static extern int DwmFlush();
}
