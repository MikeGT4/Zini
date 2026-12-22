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

    static void SceneToys(Action<string, bool, string> check)
    {
        Toy f = new Toy(ToyKind.Butterfly, 1300, Bar(1300), Screen);
        f.Y = -30;
        f.FlyTo(1000, 1200, 300, false);
        Run(f, 12, None);
        check("ButterflyArrivesAndHovers", f.Arrived && f.State == ToyState.Flying, f.X + " " + f.Y);
        f.FlyTo(1056, 1308, 70, true);
        Run(f, 8, None);
        check("ButterflyLandsExactly", f.Arrived && f.X == 1056 && f.Y == 1308 && Math.Abs(f.BobX) + Math.Abs(f.BobY) < 0.01, f.X + " " + f.Y);
        f.FlyAway(1400, -80, 260);
        Run(f, 14, None);
        check("ButterflyLeaves", f.State == ToyState.Gone, f.State + " " + f.Y);

        Toy box = new Toy(ToyKind.Box, Screen.Right + 90, Bar(0), Screen);
        box.SlideTo(1138);
        Run(box, 8, None);
        check("BoxStopsExactly", box.State == ToyState.Resting && box.X == 1138, box.State + " " + box.X);
        box.Vanish(1);
        Run(box, 0.9, None);
        bool solid = box.Opacity == 1;
        Run(box, 0.4, None);
        bool fading = box.Opacity > 0 && box.Opacity < 1;
        Run(box, 0.5, None);
        check("BoxFadesOut", solid && fading && box.State == ToyState.Gone, box.Opacity.ToString());

        List<Edge> edges = Edges.Visible(new Rectangle[] { new Rectangle(800, 600, 500, 400) }, new List<IntPtr> { new IntPtr(5) }, Screen);
        Floor top = Floors.Below(1000, 0, edges, Screen);
        double cupX;
        int direction;
        bool found = CupSpot.Find(top, 1200, Screen, out cupX, out direction);
        check("CupStandsAtNearerEnd", found && direction == 1 && cupX == 1300 - CupSpot.FromEnd, cupX.ToString());
        Toy cup = new Toy(ToyKind.Cup, cupX, top, Screen);
        cup.Kick(1, Toy.SpeedToTravel(4));
        Run(cup, 1, edges);
        bool stays = cup.State == ToyState.Resting && cup.Angle == 0;
        cup.Kick(1, Toy.SpeedToTravel(90));
        double fellAt = double.NaN;
        for (int i = 0; i < 800; i++) { cup.Tick(0.01, Screen, edges); if (double.IsNaN(fellAt) && cup.State == ToyState.Falling) fellAt = cup.X; }
        check("CupFallsBeyondTheCorner", stays && fellAt > 1300 && cup.Floor.IsBar && cup.State == ToyState.Resting && cup.Angle != 0, fellAt + " " + cup.State);
        Toy orphan = new Toy(ToyKind.Cup, cupX, top, Screen);
        Run(orphan, 3, None);
        check("CupFallsWhenWindowCloses", orphan.Fallen && orphan.Floor.IsBar, orphan.State.ToString());
        check("CupNeedsRoom", !CupSpot.Find(Bar(1000), 1000, Screen, out cupX, out direction)
            && !CupSpot.Find(new Floor { Y = 600, Edge = new Edge { Left = 900, Right = 1100, Y = 600 } }, 1000, Screen, out cupX, out direction)
            && !CupSpot.Find(new Floor { Y = 600, Edge = new Edge { Left = 0, Right = 2560, Y = 600 } }, 1000, Screen, out cupX, out direction), "");

        Random r = new Random(9);
        Game? last = null, critter = null;
        Dictionary<Game, int> seen = new Dictionary<Game, int>();
        bool alternates = true;
        for (int i = 0; i < 900; i++)
        {
            Game g = Playtime.Next(last, critter, r);
            if (Playtime.IsCritter(g)) { if (critter == g) alternates = false; critter = g; }
            int n;
            seen.TryGetValue(g, out n);
            seen[g] = n + 1;
            last = g;
        }
        check("RotationAlternatesCritters", alternates && seen.ContainsKey(Game.Box) && !seen.ContainsKey(Game.Cup) && !seen.ContainsKey(Game.Laser) && Math.Abs(seen[Game.Butterfly] - seen[Game.Mouse]) <= 2, "");
    }

    public static void Run(Action<string, bool, string> check)
    {
        Toy laser = new Toy(ToyKind.Laser, 1000, Bar(1000), Screen);
        laser.SlipAway(1);
        laser.Aim(1000, 0, 2560, 0.01);
        bool slipped = laser.X > 1100;
        for (double s = 0; s < 5; s += 0.01) laser.Aim(1000, 0, 2560, 0.01);
        check("LaserSlipDecays", slipped && Math.Abs(laser.X - 1000) < 2, laser.X.ToString());
        laser.Aim(9000, 0, 2560, 0.01);
        check("LaserClampedToFloor", laser.X <= 2560, laser.X.ToString());
        laser.Raise(1363, 1393);
        bool liftFollows = Math.Abs(laser.Lift - 30) < 0.1;
        laser.Raise(800, 1393);
        bool liftCapped = Math.Abs(laser.Lift - Toy.MaxLift) < 0.1;
        laser.Raise(1420, 1393);
        check("LaserLiftsWithPointer", liftFollows && liftCapped && laser.Lift == 0, laser.Lift.ToString());
        Random pickRandom = new Random(3);
        bool laserPicked = false;
        for (int i = 0; i < 2000; i++) if (Playtime.Pick(pickRandom) == Game.Laser) laserPicked = true;
        check("LaserNeverPickedAutomatically", !laserPicked, "");

        SceneToys(check);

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
