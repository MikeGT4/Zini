// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Collections.Generic;
using System.Drawing;

struct Edge
{
    public IntPtr Window;
    public int Left, Right, Y;
}

sealed class Floor
{
    public bool IsBar;
    public Edge Edge;
    public int Y;
    public double X;
}

struct FallStep
{
    public double Y, Vy;
}

static class Edges
{
    public const int MinLength = 120;

    public static List<Edge> Visible(IList<Rectangle> windowsTopToBottom, IList<IntPtr> handles, Rectangle workArea)
    {
        List<Edge> result = new List<Edge>();
        for (int i = 0; i < windowsTopToBottom.Count; i++)
        {
            Rectangle r = windowsTopToBottom[i];
            int y = r.Top;
            if (y <= workArea.Top || y >= workArea.Bottom) continue;
            List<int[]> pieces = new List<int[]> { new int[] { Math.Max(r.Left, workArea.Left), Math.Min(r.Right, workArea.Right) } };
            for (int j = 0; j < i && pieces.Count > 0; j++)
            {
                Rectangle upper = windowsTopToBottom[j];
                if (y < upper.Top || y >= upper.Bottom) continue;
                pieces = Subtract(pieces, upper.Left, upper.Right);
            }
            foreach (int[] p in pieces)
                if (p[1] - p[0] >= MinLength)
                    result.Add(new Edge { Window = handles[i], Left = p[0], Right = p[1], Y = y });
        }
        return result;
    }

    static List<int[]> Subtract(List<int[]> pieces, int left, int right)
    {
        List<int[]> rest = new List<int[]>();
        foreach (int[] p in pieces)
        {
            if (right <= p[0] || left >= p[1]) { rest.Add(p); continue; }
            if (left > p[0]) rest.Add(new int[] { p[0], left });
            if (right < p[1]) rest.Add(new int[] { right, p[1] });
        }
        return rest;
    }
}

static class Floors
{
    public const int SideMargin = 120;
    public const int EdgeFoothold = 40;

    public static double ClampX(double x, Rectangle workArea)
    {
        return Math.Max(workArea.Left + SideMargin, Math.Min(workArea.Right - SideMargin, x));
    }

    public static Floor Below(double x, double y, List<Edge> edges, Rectangle workArea)
    {
        x = ClampX(x, workArea);
        Floor best = null;
        foreach (Edge e in edges)
        {
            if (x < e.Left + EdgeFoothold || x > e.Right - EdgeFoothold || e.Y < y) continue;
            if (best == null || e.Y < best.Y) best = new Floor { Edge = e, Y = e.Y, X = x };
        }
        return best ?? new Floor { IsBar = true, Y = workArea.Bottom, X = x };
    }

    public static bool Supports(Floor f, double x, List<Edge> edges)
    {
        if (f.IsBar) return true;
        foreach (Edge e in edges)
            if (e.Window == f.Edge.Window && e.Y == f.Y && x >= e.Left + EdgeFoothold / 2 && x <= e.Right - EdgeFoothold / 2) return true;
        return false;
    }
}

static class Physics
{
    public const double Gravity = 2400;
    public const double MaxFallSpeed = 1600;

    public static FallStep Step(double y, double vy, double dt)
    {
        vy = Math.Min(MaxFallSpeed, vy + Gravity * dt);
        return new FallStep { Y = y + vy * dt, Vy = vy };
    }
}

static class Drag
{
    public const double Threshold = 4;

    public static bool IsDrag(Point down, Point now)
    {
        double dx = now.X - down.X, dy = now.Y - down.Y;
        return Math.Sqrt(dx * dx + dy * dy) > Threshold;
    }
}
