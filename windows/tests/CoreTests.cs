// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Collections.Generic;
using System.Drawing;

static class CoreTests
{
    static int passed, failed;
    static readonly Rectangle Screen = new Rectangle(0, 0, 2560, 1392);

    static void Check(string name, bool ok, string detail)
    {
        if (ok) passed++;
        else { failed++; Console.WriteLine("FAIL " + name + ": " + detail); }
    }

    static List<Edge> EdgesOf(params Rectangle[] topToBottom)
    {
        List<IntPtr> handles = new List<IntPtr>();
        for (int i = 0; i < topToBottom.Length; i++) handles.Add(new IntPtr(i + 1));
        return Edges.Visible(topToBottom, handles, Screen);
    }

    static string Describe(List<Edge> edges)
    {
        List<string> parts = new List<string>();
        foreach (Edge e in edges) parts.Add(e.Window + ":[" + e.Left + "," + e.Right + ")@" + e.Y);
        return string.Join(" ", parts.ToArray());
    }

    static void VisibleEdgeSplitByUpperWindow()
    {
        Rectangle a = new Rectangle(100, 300, 1000, 500), b = new Rectangle(400, 200, 200, 400);
        List<Edge> edges = EdgesOf(b, a);
        bool ok = edges.Count == 3
            && edges.Exists(e => e.Window == new IntPtr(1) && e.Left == 400 && e.Right == 600 && e.Y == 200)
            && edges.Exists(e => e.Window == new IntPtr(2) && e.Left == 100 && e.Right == 400 && e.Y == 300)
            && edges.Exists(e => e.Window == new IntPtr(2) && e.Left == 600 && e.Right == 1100 && e.Y == 300);
        Check("VisibleEdgeSplitByUpperWindow", ok, Describe(edges));
    }

    static void EdgeAboveWorkAreaIgnored()
    {
        List<Edge> edges = EdgesOf(new Rectangle(0, 0, 1200, 900));
        Check("EdgeAboveWorkAreaIgnored", edges.Count == 0, Describe(edges));
    }

    static void EdgeOutsidePrimaryIgnored()
    {
        List<Edge> edges = EdgesOf(new Rectangle(2600, 300, 800, 600));
        Check("EdgeOutsidePrimaryIgnored", edges.Count == 0, Describe(edges));
    }

    static void FloorPicksHighestEdgeBelow()
    {
        List<Edge> edges = EdgesOf(new Rectangle(400, 200, 200, 400), new Rectangle(100, 300, 1000, 500));
        Floor f = Floors.Below(500, 100, edges, Screen);
        Check("FloorPicksHighestEdgeBelow", !f.IsBar && f.Y == 200 && f.Edge.Window == new IntPtr(1), f.IsBar + " " + f.Y);
    }

    static void FloorFallsToBarBesideEdges()
    {
        List<Edge> edges = EdgesOf(new Rectangle(100, 300, 1000, 500));
        Floor f = Floors.Below(1800, 100, edges, Screen);
        Check("FloorFallsToBarBesideEdges", f.IsBar && f.Y == Screen.Bottom, f.IsBar + " " + f.Y);
    }

    static void FloorClampsOutsideScreen()
    {
        Floor f = Floors.Below(-50, 100, new List<Edge>(), Screen);
        Check("FloorClampsOutsideScreen", f.IsBar && f.X == Screen.Left + 120, f.IsBar + " " + f.X);
    }

    static void FloorWithOddWorkArea()
    {
        Rectangle top = new Rectangle(0, 40, 2560, 1400);
        Floor f = Floors.Below(800, 600, new List<Edge>(), top);
        Check("FloorWithOddWorkArea", f.IsBar && f.Y == top.Bottom, f.IsBar + " " + f.Y);
    }

    static void PhysicsTerminalVelocity()
    {
        double y = 0, vy = 0;
        for (int i = 0; i < 60; i++) { FallStep s = Physics.Step(y, vy, 1.0 / 30); y = s.Y; vy = s.Vy; }
        Check("PhysicsTerminalVelocity", Math.Abs(vy - 1600) < 1e-9, vy.ToString());
    }

    static void DragThreshold()
    {
        bool a = Drag.IsDrag(new Point(0, 0), new Point(3, 2)), b = Drag.IsDrag(new Point(0, 0), new Point(4, 1));
        Check("DragThreshold", !a && b, a + " " + b);
    }

    static int Main()
    {
        VisibleEdgeSplitByUpperWindow();
        EdgeAboveWorkAreaIgnored();
        EdgeOutsidePrimaryIgnored();
        FloorPicksHighestEdgeBelow();
        FloorFallsToBarBesideEdges();
        FloorClampsOutsideScreen();
        FloorWithOddWorkArea();
        PhysicsTerminalVelocity();
        DragThreshold();
        SettingsTests.Run(Check);
        ToyTests.Run(Check);
        UpdateTests.Run(Check);
        InstallerTests.Run(Check);
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed;
    }
}
