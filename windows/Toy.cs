// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Collections.Generic;
using System.Drawing;

enum ToyKind { Yarn, Mouse, Bowl, Laser, Butterfly, Cup, Box }

enum ToyState { Rolling, Resting, Falling, Running, Gone, Flying }

enum Game { YarnRollIn, YarnFound, YarnDrop, Mouse, Feed, Laser, Butterfly, Cup, Box }

sealed class Toy
{
    public const double YarnRadius = 12;
    public const double RollFriction = 220;
    public const double MouseSpeed = 210;
    public const double FleeSpeed = 300;
    const double Offscreen = 60;

    public readonly ToyKind Kind;
    public double X, Y, Vx, Vy, Angle, RestingTime;
    public Floor Floor;
    public ToyState State;
    public bool Hidden;
    public double Slip, Lift;
    public const double MaxLift = 50;
    bool aimed;
    public const double SlipDistance = 150, SlipFade = 0.8;
    public const double CupRadius = 11, CupSpin = 420, FadeTime = 0.6;
    public double Opacity = 1;
    public bool Mirrored, Fallen;
    double targetX, targetY, cruise, flightTime, slideStop = double.NaN, vanishIn = double.NaN;
    bool settling, leaving;

    public Toy(ToyKind kind, double x, Floor floor, Rectangle workArea)
    {
        Kind = kind;
        X = x;
        Floor = floor;
        Y = GroundY(floor, workArea);
        State = ToyState.Resting;
    }

    public bool FacingRight { get { return Vx >= 0; } }

    public double BobX { get { return 3 * Math.Sin(flightTime * 6.1) * BobShare(); } }

    public double BobY { get { return (5 * Math.Sin(flightTime * 9.7) + 3 * Math.Sin(flightTime * 15.3)) * BobShare(); } }

    double BobShare() { return settling ? Math.Min(1, TargetDistance() / 80) : 1; }

    double TargetDistance() { return Math.Sqrt((targetX - X) * (targetX - X) + (targetY - Y) * (targetY - Y)); }

    public bool Arrived { get { return State == ToyState.Flying && TargetDistance() < (settling ? 1.5 : 25); } }

    public void FlyTo(double tx, double ty, double speed, bool settle)
    {
        targetX = tx;
        targetY = ty;
        cruise = speed;
        settling = settle;
        State = ToyState.Flying;
    }

    public void FlyAway(double tx, double ty, double speed)
    {
        FlyTo(tx, ty, speed, false);
        leaving = true;
    }

    public void SlideTo(double x)
    {
        slideStop = x;
        Kick(x >= X ? 1 : -1, SpeedToTravel(x - X));
    }

    public void Vanish(double delay) { if (double.IsNaN(vanishIn)) vanishIn = delay; }

    void FlightStep(double dt, Rectangle workArea)
    {
        flightTime += dt;
        double distance = TargetDistance();
        double speed = Math.Min(cruise, Math.Max(settling ? 12 : 30, distance * 2.2));
        double share = Math.Min(1, dt * 5);
        double wantX = distance > 0.01 ? (targetX - X) / distance * speed : 0, wantY = distance > 0.01 ? (targetY - Y) / distance * speed : 0;
        Vx += (wantX - Vx) * share;
        Vy += (wantY - Vy) * share;
        if (settling && distance < Math.Max(1.5, speed * dt)) { X = targetX; Y = targetY; Vx = Vy = 0; }
        else { X += Vx * dt; Y += Vy * dt; }
        if (Math.Abs(Vx) > 15) Mirrored = Vx < 0;
        if (leaving && Y < workArea.Top - 40) State = ToyState.Gone;
    }

    bool Supported(List<Edge> edges)
    {
        if (Kind != ToyKind.Cup || Floor.IsBar) return Floors.Supports(Floor, X, edges);
        foreach (Edge e in edges)
            if (e.Window == Floor.Edge.Window && e.Y == Floor.Y && X >= e.Left - 2 && X <= e.Right + 2) return true;
        return false;
    }

    static double GroundY(Floor f, Rectangle workArea) { return f.IsBar ? workArea.Bottom + 1 : f.Y; }

    public static double SpeedToTravel(double distance) { return Math.Sqrt(2 * RollFriction * Math.Abs(distance)); }

    public void Kick(int direction, double speed)
    {
        if (State == ToyState.Gone) return;
        Vx = direction * speed;
        RestingTime = 0;
        if (State != ToyState.Falling) State = ToyState.Rolling;
    }

    public void Run(int direction)
    {
        Vx = direction * MouseSpeed;
        State = ToyState.Running;
    }

    public void Flee()
    {
        Vx = (Vx >= 0 ? -1 : 1) * FleeSpeed;
        State = ToyState.Running;
    }

    public void Drop(double fromY, double newX)
    {
        X = newX;
        Y = fromY;
        Vy = 0;
        State = ToyState.Falling;
    }

    public void Aim(double pointerX, double left, double right, double dt)
    {
        Slip *= Math.Exp(-dt / SlipFade);
        double target = Math.Max(left, Math.Min(right, pointerX + Slip));
        double keep = Math.Pow(0.8, dt / 0.033);
        Vx = aimed && dt > 0 ? Vx * keep + (target - X) / dt * (1 - keep) : 0;
        aimed = true;
        X = target;
    }

    public void Raise(double pointerY, double floorY) { Lift = Math.Max(0, Math.Min(MaxLift, floorY - pointerY)); }

    public void SlipAway(int direction) { Slip += direction * SlipDistance; }

    public void Tick(double dt, Rectangle workArea, List<Edge> edges)
    {
        if (Kind == ToyKind.Laser) return;
        if (!double.IsNaN(vanishIn) && State != ToyState.Gone)
        {
            vanishIn -= dt;
            if (vanishIn <= 0) Opacity = Math.Max(0, 1 + vanishIn / FadeTime);
            if (Opacity <= 0) { State = ToyState.Gone; return; }
        }
        switch (State)
        {
            case ToyState.Gone: return;
            case ToyState.Flying: FlightStep(dt, workArea); return;
            case ToyState.Resting:
                RestingTime += dt;
                if (!Supported(edges)) Fall();
                return;
            case ToyState.Falling: FallStep(dt, workArea, edges); return;
        }
        double before = X;
        if (State == ToyState.Rolling)
        {
            double slowed = Math.Max(0, Math.Abs(Vx) - RollFriction * dt);
            X += (Vx >= 0 ? 1 : -1) * (Math.Abs(Vx) + slowed) / 2 * dt;
            Vx = (Vx >= 0 ? 1 : -1) * slowed;
        }
        else X += Vx * dt;
        if (Kind == ToyKind.Yarn) Angle += (X - before) / YarnRadius * 180 / Math.PI;
        if (Kind == ToyKind.Cup && Fallen) Angle += (X - before) / CupRadius * 180 / Math.PI;
        if (LeftScreen(workArea)) { State = ToyState.Gone; return; }
        if (!Floor.IsBar && !Supported(edges)) { Fall(); return; }
        if (State == ToyState.Rolling && Vx == 0) 
        {
            if (!double.IsNaN(slideStop)) { X = slideStop; slideStop = double.NaN; }
            State = ToyState.Resting;
            RestingTime = 0;
        }
    }

    bool LeftScreen(Rectangle workArea) { double margin = Kind == ToyKind.Box ? Offscreen * 2 : Offscreen; return X < workArea.Left - margin || X > workArea.Right + margin; }

    void Fall()
    {
        State = ToyState.Falling;
        Vy = 0;
        Fallen = true;
    }

    void FallStep(double dt, Rectangle workArea, List<Edge> edges)
    {
        double before = Y;
        FallStep s = Physics.Step(Y, Vy, dt);
        Vy = s.Vy;
        double moved = X + Vx * dt;
        if (Kind == ToyKind.Yarn) Angle += (moved - X) / YarnRadius * 180 / Math.PI;
        if (Kind == ToyKind.Cup) Angle += (Vx >= 0 ? 1 : -1) * CupSpin * dt;
        X = moved;
        if (LeftScreen(workArea)) { State = ToyState.Gone; return; }
        Floor target = Floors.Below(X, before, edges, workArea);
        double targetY = GroundY(target, workArea);
        if (s.Y >= targetY)
        {
            Y = targetY;
            Floor = target;
            Vy = 0;
            if (Kind == ToyKind.Mouse) State = ToyState.Running;
            else { State = Vx == 0 ? ToyState.Resting : ToyState.Rolling; RestingTime = 0; }
        }
        else Y = s.Y;
    }
}

sealed class Playtime
{
    public const double IntervalMin = 600, IntervalMax = 1200, FirstMin = 120, FirstMax = 240;
    public double NextAt;

    public void Schedule(double now, Random random) { NextAt = now + IntervalMin + random.NextDouble() * (IntervalMax - IntervalMin); }

    public bool Due(double now) { return now >= NextAt; }

    public static Game Pick(Random random)
    {
        int w = random.Next(100);
        if (w < 20) return Game.YarnRollIn;
        if (w < 40) return Game.YarnFound;
        if (w < 60) return Game.YarnDrop;
        return Game.Mouse;
    }

    public static bool IsCritter(Game g) { return g == Game.Mouse || g == Game.Butterfly; }

    public static Game Next(Game? last, Game? lastCritter, Random random)
    {
        if (last == null) return random.Next(2) == 0 ? Game.Butterfly : Pick(random);
        if (IsCritter(last.Value)) return Game.Feed;
        if (last.Value == Game.Feed) return random.Next(10) < 3 ? Game.Box : (Game)random.Next(3);
        if (lastCritter == null) return random.Next(2) == 0 ? Game.Butterfly : Game.Mouse;
        return lastCritter.Value == Game.Mouse ? Game.Butterfly : Game.Mouse;
    }
}

static class CupSpot
{
    public const double MinSpan = 260, FromEnd = 24, ScreenMargin = 120;

    public static bool Find(Floor floor, double x, Rectangle workArea, out double cupX, out int direction)
    {
        cupX = 0;
        direction = 0;
        if (floor.IsBar || floor.Edge.Right - floor.Edge.Left < MinSpan) return false;
        bool left = floor.Edge.Left >= workArea.Left + ScreenMargin, right = floor.Edge.Right <= workArea.Right - ScreenMargin;
        if (!left && !right) return false;
        bool nearerRight = floor.Edge.Right - x < x - floor.Edge.Left;
        direction = right && (nearerRight || !left) ? 1 : -1;
        cupX = direction > 0 ? floor.Edge.Right - FromEnd : floor.Edge.Left + FromEnd;
        return true;
    }
}
