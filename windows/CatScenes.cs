// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

enum SceneStage { None, Arrive, Watch, Invite, Swat, Sit, Land, Nose, CupWalk, CupPush, BoxWait, BoxSlide, BoxPlay, Leaving }

sealed partial class CatWindow
{
    const int SwatUp = 22, Watching = 23, Nose = 24, BoxIn = 25, BoxPeek = 26, BoxOut = 27, ButterflyFly = 28;
    const double SceneLimit = 90, LeaveLimit = 15, PlayRoom = 240;
    const double NoseX = 56, NoseY = -85, PlayX = 62, PlayY = -132;
    const int SwatUpHit = 17, BoxDucked = 12, BoxLeap = 10;
    const double BoxAhead = 138, BoxInShift = 137, BoxOutShift = 136, BoxRoom = 420, BoxWalkOn = 320;

    SceneStage stage = SceneStage.None;
    double sceneEnds, cupAt = double.PositiveInfinity;
    int rounds, pushes, sceneSide;
    bool dodged;
    Game? lastCritter;

    bool InScene() { return game != null && game.Value >= Game.Butterfly; }

    bool InBox() { return current.Clip == BoxIn || current.Clip == BoxPeek || current.Clip == BoxOut; }

    public bool CanStart(Game g)
    {
        if (mode != Mode.OnFloor) return false;
        if (g == Game.Butterfly) return y - workArea.Top > PlayRoom;
        if (g == Game.Box) return floor.IsBar && (BoxFits(1) || BoxFits(-1));
        double cupX;
        int direction;
        return g != Game.Cup || CupSpot.Find(floor, x, workArea, out cupX, out direction);
    }

    bool BoxFits(int side) { return x + side * BoxRoom <= SpanRight() && x + side * BoxRoom >= SpanLeft(); }

    bool ScenePlays() { return InScene() && stage != SceneStage.Leaving; }

    Segment Waiting(Segment s) { s.ApproachEnd = s.SceneWait = true; return s; }

    Segment Shifted(Segment s, double shift) { s.Shift = shift; return s; }

    double Frame() { return current.From + segmentTime * ClipData.Fps[current.Clip]; }

    void StartScene(Game g)
    {
        sceneEnds = Now() + SceneLimit;
        dodged = false;
        pushes = 0;
        if (g == Game.Butterfly) StartButterfly();
        else if (g == Game.Cup) StartCup();
        else
        {
            sceneSide = facingRight ? 1 : -1;
            if (!BoxFits(sceneSide)) sceneSide = -sceneSide;
            stage = SceneStage.BoxWait;
            int side = sceneSide;
            Defer(delegate { return new List<Segment> { Facing(Waiting(HoldStanding(60)), side) }; });
        }
    }

    void StartButterfly()
    {
        sceneSide = random.Next(2) == 0 ? 1 : -1;
        if (x + sceneSide * 420 > workArea.Right || x + sceneSide * 420 < workArea.Left) sceneSide = -sceneSide;
        rounds = 2 + random.Next(2);
        toy = new Toy(ToyKind.Butterfly, x + sceneSide * (250 + random.NextDouble() * 170), floor, workArea);
        toy.Y = workArea.Top - 30;
        toy.FlyTo(x + sceneSide * 150, Math.Max(workArea.Top + 30, y - 200), 300, false);
        stage = SceneStage.Arrive;
        int side = sceneSide;
        Defer(delegate { return new List<Segment> { Facing(HoldStanding(0.6), side), Whole(SitDown, Pose.Sitting), Waiting(HoldSitting(60)) }; });
    }

    void StartCup()
    {
        double cupX;
        cupAt = double.PositiveInfinity;
        if (!CupSpot.Find(floor, x, workArea, out cupX, out sceneSide)) { EndGame(); return; }
        toy = new Toy(ToyKind.Cup, cupX, floor, workArea);
        toy.Mirrored = sceneSide < 0;
        stage = SceneStage.CupWalk;
        int side = sceneSide;
        Defer(delegate { return new List<Segment> { Facing(HoldStanding(0.8), side), Waiting(HoldStanding(60)) }; });
    }

    List<Segment> WalkExactly(double target)
    {
        List<Segment> l = new List<Segment>();
        double distance = Math.Abs(target - x);
        if (distance > 260) l.AddRange(GoShort(distance > 700 ? Trot : Walk, target));
        else
        {
            int steps = Math.Max(1, (int)Math.Round(distance / StepLength));
            for (int k = 0; k < steps; k++)
            {
                List<Segment> walk = Go(Walk, target);
                walk[0].Speed = walk[2].Speed = walk[0].Speed * distance / (steps * StepLength);
                l.Add(walk[0]);
                l.Add(walk[2]);
            }
        }
        l.Add(Waiting(HoldStanding(60)));
        return l;
    }

    void SceneStep()
    {
        if (stage == SceneStage.Leaving) return;
        if (Now() > sceneEnds && !InBox() && current.Clip != Nose) { LeaveScene(); return; }
        if (game.Value == Game.Butterfly) ButterflyStep();
        else if (game.Value == Game.Cup) CupStep();
        else BoxStep();
    }

    void ButterflyStep()
    {
        Toy t = toy;
        bool waits = current.ApproachEnd;
        switch (stage)
        {
            case SceneStage.Arrive:
                if (!waits || !t.Arrived) return;
                Replace(new Segment[] { Whole(Watching, Pose.Sitting), Waiting(HoldSitting(60)) });
                stage = SceneStage.Watch;
                return;
            case SceneStage.Watch:
                if (current.Clip == Watching)
                {
                    double height = Math.Max(workArea.Top + 30, y - 190);
                    if (segmentTime > 2.4) t.FlyTo(x + Dir() * 160, height + 40, 150, false);
                    else if (segmentTime > 0.7) t.FlyTo(x + Dir() * 35, height, 130, false);
                    return;
                }
                if (waits) Invite(new Segment[] { Whole(StandUp, Pose.Standing), Waiting(HoldStanding(60)) });
                return;
            case SceneStage.Invite:
                t.FlyTo(x + Dir() * PlayX, y + PlayY, 170, false);
                if (!waits || !t.Arrived) return;
                dodged = false;
                Replace(new Segment[] { Whole(SwatUp, Pose.Standing), Waiting(HoldStanding(60)) });
                stage = SceneStage.Swat;
                return;
            case SceneStage.Swat:
                if (current.Clip == SwatUp && !dodged && Frame() >= SwatUpHit) Dodge(t);
                if (!waits) return;
                if (rounds > 0) Invite(FollowButterfly(t));
                else
                {
                    Replace(new Segment[] { Facing(HoldStanding(0.4), t.X >= x ? 1 : -1), Whole(SitDown, Pose.Sitting), Waiting(HoldSitting(60)) });
                    stage = SceneStage.Sit;
                }
                return;
            case SceneStage.Sit:
                if (!waits) return;
                t.FlyTo(x + Dir() * NoseX, y + NoseY, 110, true);
                stage = SceneStage.Land;
                return;
            case SceneStage.Land:
                if (Math.Abs(t.X - x - Dir() * NoseX) < 40) t.Mirrored = facingRight;
                if (!waits || !t.Arrived) return;
                Replace(new Segment[] { Whole(Nose, Pose.Sitting), Waiting(HoldSitting(60)) });
                stage = SceneStage.Nose;
                return;
            case SceneStage.Nose:
                if (waits) LeaveScene();
                return;
        }
    }

    void Invite(IEnumerable<Segment> sequence)
    {
        Replace(sequence);
        stage = SceneStage.Invite;
    }

    void Dodge(Toy t)
    {
        dodged = true;
        rounds--;
        int side = random.Next(3) == 0 ? -(int)Dir() : (int)Dir();
        double away = 220 + random.NextDouble() * 160;
        if (x + side * away > SpanRight() - 60 || x + side * away < SpanLeft() + 60) side = -side;
        double target = Math.Max(SpanLeft() + 60, Math.Min(SpanRight() - 60, x + side * away));
        t.FlyTo(target, Math.Max(workArea.Top + 30, y - 185), 420, false);
    }

    List<Segment> FollowButterfly(Toy t)
    {
        int facing = t.X >= x ? 1 : -1;
        double target = Math.Max(SpanLeft(), Math.Min(SpanRight(), t.X - facing * PlayX));
        List<Segment> l = new List<Segment> { Facing(HoldStanding(0.3), facing) };
        if ((target - x) * facing > 60) l.AddRange(GoShort(Math.Abs(target - x) > 250 ? Trot : Walk, target));
        l.Add(Waiting(HoldStanding(60)));
        return l;
    }

    void CupStep()
    {
        Toy t = toy;
        if (stage == SceneStage.CupWalk)
        {
            if (t.Fallen) { LeaveScene(); return; }
            if (!current.ApproachEnd) return;
            double spot = t.X - sceneSide * Paws;
            if (Math.Abs(spot - x) > 8) { Replace(WalkExactly(spot)); return; }
            Replace(new Segment[]
            {
                Facing(HoldStanding(0.7), sceneSide), Whole(Swat, Pose.Standing), HoldStanding(0.7), Whole(Swat, Pose.Standing), HoldStanding(0.4),
                Facing(HoldStanding(0.9), -sceneSide), Facing(HoldStanding(0.5), sceneSide), Whole(Swat, Pose.Standing), HoldStanding(1.4),
                Whole(SitDown, Pose.Sitting), HoldSitting(2.5), Waiting(Whole(StandUp, Pose.Standing))
            });
            stage = SceneStage.CupPush;
        }
        else if (current.ApproachEnd) LeaveScene();
    }

    void PushCup(Toy t)
    {
        if (stage != SceneStage.CupPush || t.Fallen || t.State == ToyState.Falling) return;
        pushes++;
        t.Kick(sceneSide, Toy.SpeedToTravel(pushes < 3 ? 4 : 110));
    }

    void BoxStep()
    {
        int side = sceneSide;
        if (stage == SceneStage.BoxWait)
        {
            if (!current.ApproachEnd) return;
            if (!BoxFits(side))
            {
                side = sceneSide = -side;
                facingRight = side > 0;
                if (!BoxFits(side)) { LeaveScene(); return; }
            }
            double start = side > 0 ? workArea.Right + 90 : workArea.Left - 90;
            toy = new Toy(ToyKind.Box, start, floor, workArea);
            toy.SlideTo(x + side * BoxAhead);
            stage = SceneStage.BoxSlide;
        }
        else if (stage == SceneStage.BoxSlide)
        {
            if (toy.State != ToyState.Resting || !current.ApproachEnd) return;
            List<Segment> l = new List<Segment> { Facing(Whole(BoxIn, Pose.Standing), side) };
            int peeks = 1 + random.Next(2);
            for (int k = 0; k < peeks; k++) l.Add(Shifted(Whole(BoxPeek, Pose.Standing), k == 0 ? BoxInShift : 0));
            l.Add(new Segment { Clip = BoxPeek, From = 0, To = BoxDucked, EndPose = Pose.Standing });
            l.Add(Shifted(new Segment { Clip = BoxOut, From = BoxLeap, To = Count(BoxOut), EndPose = Pose.Standing }, BoxOutShift));
            l.Add(HoldStanding(0.4));
            double landing = x + side * (BoxInShift + BoxOutShift);
            double onward = Math.Max(SpanLeft(), Math.Min(SpanRight(), landing + side * BoxWalkOn));
            if (Math.Abs(onward - landing) > 80) l.AddRange(Go(Walk, onward));
            l.Add(Waiting(HoldStanding(0.6)));
            Replace(l);
            stage = SceneStage.BoxPlay;
        }
        else if (current.ApproachEnd) LeaveScene();
    }

    void DrawBoxShadows(Graphics g)
    {
        double box = current.Clip == BoxIn ? BoxAhead : current.Clip == BoxOut ? -BoxOutShift : 0;
        bool standing = current.Clip == BoxIn && Frame() < 14 || current.Clip == BoxOut && Frame() > 28;
        using (Brush shadow = new SolidBrush(Color.FromArgb(72, 0, 0, 0)))
        {
            g.FillEllipse(shadow, anchorX + (float)(Dir() * box) - 52, anchorY - 4, 104, 8);
            if (standing) g.FillEllipse(shadow, anchorX - 44, anchorY - 4, 88, 8);
        }
    }

    void LeaveScene()
    {
        stage = SceneStage.Leaving;
        sceneEnds = Now();
        if (toy == null) { EndGame(); return; }
        toy.Hidden = false;
        if (toy.Kind == ToyKind.Butterfly)
        {
            toy.FlyAway(toy.X + Dir() * 380, workArea.Top - 90, 280);
            if (mode == Mode.OnFloor && current.ApproachEnd && pose == Pose.Sitting)
                Replace(new Segment[] { Whole(Watching, Pose.Sitting), HoldSitting(1), Whole(StandUp, Pose.Standing), HoldStanding(0.5) });
        }
        else toy.Vanish(3);
    }

    void SceneTick()
    {
        if (!InScene()) return;
        if (stage == SceneStage.Leaving && Now() > sceneEnds + LeaveLimit) EndGame();
    }

    Form probeLedge;

    void ProbeScene(string word)
    {
        if (word == "grab" && mode == Mode.OnFloor)
        {
            probeCursor = new Point((int)x, (int)y - 200);
            StartHold();
        }
        if (word == "release") { MouseReleased(); probeCursor = null; }
        if (word == "close" && probeLedge != null) probeLedge.Hide();
        if (word == "idle") mouseIdle = MouseIdleUntilSleep;
        if (word != "ledge") return;
        if (game != null) EndGame();
        if (probeLedge != null) probeLedge.Dispose();
        probeLedge = new Form { Text = "Zini probe", StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, TopMost = true, BackColor = Color.SlateGray };
        probeLedge.Bounds = new Rectangle(workArea.Left + workArea.Width / 2 - 350, workArea.Bottom - 420, 700, 300);
        probeLedge.Show();
        mode = Mode.Falling;
        x = probeLedge.Left + 200 + random.Next(300);
        y = probeLedge.Top - 120;
        vx = vy = 0;
        Replace(new Segment[] { LoopOf(Fall, Pose.Airborne) });
        RefreshEdges();
    }

    int probeFrame;

    void ProbePicture(string directory)
    {
        if (InScene() && probeFrame++ % 4 == 0)
            using (Bitmap picture = new Bitmap(900, 420))
            {
                using (Graphics g = Graphics.FromImage(picture))
                {
                    g.Clear(Color.SlateGray);
                    int left = (int)x - 450, top = (int)y - 380;
                    g.DrawImageUnscaled(canvas, (int)Math.Round(x) - anchorX - left, (int)Math.Round(y) - anchorY - top);
                    toyWindow.DrawOnto(g, toy, left, top);
                }
                picture.Save(Path.Combine(directory, string.Format("{0}_{1:0000.00}_{2}.png", game.Value, Now(), stage)));
            }
    }
}
