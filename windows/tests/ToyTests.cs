// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Collections.Generic;
using System.Drawing;

static class ToyTests
{
    static readonly Rectangle Screen = new Rectangle(0, 0, 2560, 1392);
    static readonly List<Edge> None = new List<Edge>();

    static Floor Bar(double x) { return new Floor { IsBar = true, Y = Screen.Bottom, X = x }; }

    static void Run(Toy t, double seconds, List<Edge> edges)
    {
        for (double s = 0; s < seconds; s += 0.01) t.Tick(0.01, Screen, edges);
    }

    public static void Run(Action<string, bool, string> check)
    {
        Toy a = new Toy(ToyKind.Yarn, 1000, Bar(1000), Screen);
        a.Kick(1, 300);
        Run(a, 300 / Toy.RollFriction - 0.1, None);
        bool stillRolling = a.State == ToyState.Rolling;
        Run(a, 0.2, None);
        double expected = 300.0 * 300 / (2 * Toy.RollFriction);
        check("YarnSlowsAndStops", stillRolling && a.State == ToyState.Resting && Math.Abs(a.X - 1000 - expected) < 4, a.State + " " + a.X);
        check("YarnAngleFollowsDistance", Math.Abs(a.Angle - (a.X - 1000) / Toy.YarnRadius * 180 / Math.PI) < 1, a.Angle.ToString());

        Toy b = new Toy(ToyKind.Yarn, 2300, Bar(2300), Screen);
        b.Kick(1, Toy.SpeedToTravel(600));
        Run(b, 6, None);
        check("YarnLeavesScreen", b.State == ToyState.Gone, b.State.ToString());

        List<Edge> edges = Edges.Visible(new Rectangle[] { new Rectangle(800, 600, 400, 400) }, new List<IntPtr> { new IntPtr(5) }, Screen);
        Toy c = new Toy(ToyKind.Yarn, 1000, Floors.Below(1000, 0, edges, Screen), Screen);
        c.Kick(1, 500);
        bool fell = false;
        for (int i = 0; i < 600; i++) { c.Tick(0.01, Screen, edges); if (c.State == ToyState.Falling) fell = true; }
        check("YarnFallsOffEdge", fell && c.Floor.IsBar && c.Y == Screen.Bottom + 1, c.State + " " + c.Y);

        Toy d = new Toy(ToyKind.Yarn, 1000, Floors.Below(1000, 0, edges, Screen), Screen);
        d.Tick(0.01, Screen, None);
        check("YarnFallsWhenWindowCloses", d.State == ToyState.Falling, d.State.ToString());

        Toy m = new Toy(ToyKind.Mouse, -20, Bar(0), Screen);
        m.Run(1);
        bool rested = false;
        for (int i = 0; i < 2000 && m.State != ToyState.Gone; i++) { m.Tick(0.01, Screen, None); if (m.State == ToyState.Resting) rested = true; }
        check("MouseRunsOut", !rested && m.State == ToyState.Gone && m.X > Screen.Right, m.State + " " + m.X);

        Random r = new Random(5);
        Playtime p = new Playtime();
        int yarn = 0;
        bool inRange = true;
        for (int i = 0; i < 1000; i++)
        {
            p.Schedule(100, r);
            if (p.NextAt < 100 + Playtime.IntervalMin || p.NextAt > 100 + Playtime.IntervalMax) inRange = false;
            if (Playtime.Pick(r) != Game.Mouse) yarn++;
        }
        check("PlaytimeInterval", inRange && Math.Abs(yarn / 10.0 - 60) <= 5 && !p.Due(100) && p.Due(100 + Playtime.IntervalMax), yarn.ToString());
    }
}
