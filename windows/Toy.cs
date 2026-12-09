// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Collections.Generic;
using System.Drawing;

enum ToyKind { Yarn, Mouse, Bowl }

enum ToyState { Rolling, Resting, Falling, Running, Gone }

enum Game { YarnRollIn, YarnFound, YarnDrop, Mouse, Feed }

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

    public Toy(ToyKind kind, double x, Floor floor, Rectangle workArea)
    {
        Kind = kind;
        X = x;
        Floor = floor;
        Y = GroundY(floor, workArea);
        State = ToyState.Resting;
    }

    public bool FacingRight { get { return Vx >= 0; } }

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

    public void Tick(double dt, Rectangle workArea, List<Edge> edges)
    {
        switch (State)
        {
            case ToyState.Gone: return;
            case ToyState.Resting:
                RestingTime += dt;
                if (!Floors.Supports(Floor, X, edges)) Fall();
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
        if (LeftScreen(workArea)) { State = ToyState.Gone; return; }
        if (!Floor.IsBar && !Floors.Supports(Floor, X, edges)) { Fall(); return; }
        if (State == ToyState.Rolling && Vx == 0) { State = ToyState.Resting; RestingTime = 0; }
    }

    bool LeftScreen(Rectangle workArea) { return X < workArea.Left - Offscreen || X > workArea.Right + Offscreen; }

    void Fall()
    {
        State = ToyState.Falling;
        Vy = 0;
    }

    void FallStep(double dt, Rectangle workArea, List<Edge> edges)
    {
        double before = Y;
        FallStep s = Physics.Step(Y, Vy, dt);
        Vy = s.Vy;
        double moved = X + Vx * dt;
        if (Kind == ToyKind.Yarn) Angle += (moved - X) / YarnRadius * 180 / Math.PI;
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
}
