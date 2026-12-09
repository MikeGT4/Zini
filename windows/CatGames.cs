// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Collections.Generic;
using System.Drawing;

enum GamePhase { None, Arriving, Approaching, Leaving, MouseChase }

sealed partial class CatWindow
{
    const int Swat = 15, CrouchRun = 16, RunPounce = 17, Sneak = 18, MouseRun = 19, Beg = 20, Eat = 21;
    const int BegRounds = 3;
    const double BowlAhead = 73;
    bool fed;
    const double ChaseMin = 4, ChaseMax = 8, ChasePauseMin = 180, ChasePauseMax = 300;
    const int CrouchEnd = 17;
    const double SwatHitFrame = 25, SwatReach = 120, SwatMin = 52, Paws = 82, StepLength = 51, YarnIdleLimit = 20;

    Toy toy;
    readonly Playtime playtime = new Playtime();
    Game? game;
    GamePhase gamePhase = GamePhase.None;
    int hitsLeft, approachTries;
    bool mouseFled, pouncedOnToy, swatDone;
    double leapDistance = PounceDistance;
    const double LandBefore = Paws;

    bool IsCrouching() { return current.Clip == Pounce && current.Hold; }

    double LandingLeap()
    {
        if (toy == null) return PounceDistance;
        double ahead = (toy.X - x) * (facingRight ? 1 : -1);
        return Math.Max(0, Math.Min(110, ahead - LandBefore));
    }

    List<Segment> GoShort(int clip, double target)
    {
        List<Segment> l = Go(clip, target);
        l[1].StopsShort = true;
        return l;
    }
    Point gameMouse;
    ToyWindow toyWindow;

    static double TrotSpeed { get { return ClipData.Speed[1]; } }

    bool IsFree() { return pending == null && ((current.Hold && pose == Pose.Standing) || IsWalking()); }

    double Dir() { return facingRight ? 1 : -1; }

    double FloorLeft() { return floor.IsBar ? workArea.Left : floor.Edge.Left; }

    double FloorRight() { return floor.IsBar ? workArea.Right : floor.Edge.Right; }

    Segment Crouch(int facing) { return new Segment { Clip = Pounce, From = 0, To = CrouchEnd, Facing = facing, EndPose = Pose.Standing }; }

    Segment HoldCrouch(double d) { return new Segment { Clip = Pounce, From = CrouchEnd - 1, To = CrouchEnd, Hold = true, Duration = d, EndPose = Pose.Standing }; }

    Segment Facing(Segment s, int facing) { s.Facing = facing; return s; }

    List<Segment> Tail(List<Segment> l) { l.RemoveAt(0); return l; }

    List<Segment> ChaseSequence(int mouseX)
    {
        int facing = mouseX >= x ? 1 : -1;
        Segment run = Whole(CrouchRun, Pose.Standing); run.Facing = facing; run.Moving = true;
        Segment chase = new Segment { Clip = Trot, From = ClipData.LoopFrom[Trot], To = ClipData.LoopTo[Trot], Loop = true, Speed = TrotSpeed, Facing = facing, Moving = true, FollowsMouse = true, EndPose = Pose.Standing };
        chase.Duration = ChaseMin + random.NextDouble() * (ChaseMax - ChaseMin);
        return new List<Segment> { Facing(HoldStanding(0.3), facing), Crouch(facing), run, chase, Whole(RunPounce, Pose.Standing), HoldStanding(1) };
    }

    double FollowMouse()
    {
        double dx = gameMouse.X - x;
        if (Math.Abs(dx) > 60 && (dx > 0) != facingRight) facingRight = !facingRight;
        return Math.Max(0.25, Math.Min(1, (Math.Abs(dx) - 90) / 120));
    }

    bool ChaseOver() { return segmentTime >= current.Duration || Math.Abs(gameMouse.X - x) < 150; }

    void MoveSpecial(double dt, double fps, double speed)
    {
        double frame = current.From + segmentTime * fps;
        if (current.Clip == Pounce || current.Clip == RunPounce)
        {
            double offset = PounceOffset(frame) * leapDistance / PounceDistance;
            if (current.Clip == RunPounce && frame < PounceTakeoff - 1) x += Dir() * TrotSpeed * dt;
            x += Dir() * (offset - pounceDone);
            pounceDone = offset;
        }
        else if (current.Clip == CrouchRun) x += Dir() * TrotSpeed * Math.Max(0, Math.Min(1, (frame - 16) / 8)) * dt;
        else if (speed > 0) x += Dir() * speed * (current.FollowsMouse ? FollowMouse() : current.FollowsToy ? FollowToy() : 1) * dt;
        if (current.Clip == Swat && !swatDone && frame >= SwatHitFrame) { swatDone = true; SwatHit(); }
        if (current.HitsOnLanding && !swatDone && frame >= PounceLanding - 1) { swatDone = true; SwatHit(); }
    }

    void TickToy(double dt)
    {
        if (toy == null) return;
        toy.Tick(dt, workArea, edges);
        if (toy.State == ToyState.Gone) EndGame();
    }

    void UpdateGame()
    {
        if (game == null)
        {
            if (playtime.Due(Now()) && IsFree() && !current.Asleep && mode == Mode.OnFloor) StartGame(NextGame());
            return;
        }
        if (game.Value == Game.Feed)
        {
            if (!current.Feed && pending == null) { EndGame(); return; }
            if (current.Clip == Beg && !fed && Hovering())
            {
                fed = true;
                Defer(FeedSequence);
            }
            return;
        }
        Toy t = toy;
        if (t == null) { EndGame(); return; }
        if (gamePhase == GamePhase.Arriving)
        {
            if (t.State != ToyState.Resting) return;
            if (Math.Abs(t.Y - y) > 1) { SendAway(t); return; }
            gamePhase = GamePhase.Approaching;
            bool last = hitsLeft <= 1;
            Defer(delegate { return ApproachSequence(last); });
        }
        else if (gamePhase == GamePhase.Approaching)
        {
            if (t.State != ToyState.Resting) return;
            if (current.ApproachEnd)
            {
                approachTries++;
                if (approachTries > 8) { SendAway(t); return; }
                double ahead = (t.X - x) * Dir();
                if (pouncedOnToy && ahead > SwatMin && ahead < SwatReach && Math.Abs(t.Y - y) < 2)
                    Defer(delegate { return new List<Segment> { Whole(Swat, Pose.Standing), HoldStanding(0.8) }; });
                else Defer(delegate { return ApproachSequence(hitsLeft <= 1); });
            }
            else if (t.RestingTime > YarnIdleLimit && IsFree())
            {
                t.RestingTime = 0;
                Defer(delegate { return ApproachSequence(hitsLeft <= 1); });
            }
        }
        else if (gamePhase == GamePhase.MouseChase)
        {
            if (!mouseFled && t.State == ToyState.Running && (t.X - x) * (t.Vx >= 0 ? -1 : 1) > 0 && Math.Abs(t.X - x) < MouseFleeDistance)
            {
                mouseFled = true;
                t.Flee();
            }
        }
    }

    Game? lastGame;

    Game NextGame()
    {
        Game pick = Playtime.Pick(random);
        if (lastGame == null) return pick;
        if (lastGame.Value == Game.Mouse) return Game.Feed;
        if (lastGame.Value != Game.Feed) return Game.Mouse;
        return pick == Game.Mouse ? (Game)random.Next(3) : pick;
    }

    public void PlayNow()
    {
        if (game != null || mode != Mode.OnFloor || !enabled) return;
        playtime.NextAt = Now();
        if (current.Asleep) Replace(new Segment[] { Whole(WakeUp, Pose.Standing), HoldStanding(0.5) });
        else if (pose == Pose.Sitting && current.Hold) Replace(new Segment[] { Whole(StandUp, Pose.Standing), HoldStanding(0.3) });
    }

    void StartGame(Game g)
    {
        game = g;
        lastGame = g;
        Game picked = g;
        double dropX = double.NaN;
        if (picked == Game.YarnDrop)
        {
            for (int i = 0; i < 12; i++)
            {
                double cx = SpanLeft() + 20 + random.NextDouble() * Math.Max(1, SpanRight() - SpanLeft() - 40);
                if (Math.Abs(cx - x) <= 150) continue;
                Floor f = Floors.Below(cx, workArea.Top + 10, edges, workArea);
                if (f.IsBar == floor.IsBar && f.Y == floor.Y) { dropX = cx; break; }
            }
            if (double.IsNaN(dropX)) picked = Game.YarnFound;
        }
        if (picked == Game.Feed)
        {
            fed = false;
            gamePhase = GamePhase.None;
            Defer(BegSequence);
        }
        else if (picked == Game.YarnRollIn)
        {
            bool fromLeft = x - FloorLeft() > FloorRight() - x;
            double start = floor.IsBar ? (fromLeft ? workArea.Left - 40 : workArea.Right + 40) : (fromLeft ? FloorLeft() + 22 : FloorRight() - 22);
            Floor tf = floor.IsBar ? new Floor { IsBar = true, Y = workArea.Bottom, X = start } : floor;
            toy = new Toy(ToyKind.Yarn, start, tf, workArea);
            double stop = x + (fromLeft ? -1 : 1) * (180 + random.NextDouble() * 100);
            toy.Kick(fromLeft ? 1 : -1, Toy.SpeedToTravel(Math.Max(30, Math.Abs(stop - start))));
            hitsLeft = 2;
            gamePhase = GamePhase.Arriving;
            int facing = fromLeft ? -1 : 1;
            Defer(delegate { return new List<Segment> { Facing(HoldStanding(0.4), facing), Crouch(facing), Facing(HoldCrouch(30), facing) }; });
        }
        else if (picked == Game.YarnFound)
        {
            double side = random.NextDouble() < 0.5 ? -1 : 1;
            double tx = x + side * (220 + random.NextDouble() * 120);
            if (tx < SpanLeft() + 20 || tx > SpanRight() - 20) tx = x - side * (220 + random.NextDouble() * 120);
            tx = Math.Max(SpanLeft() + 20, Math.Min(SpanRight() - 20, tx));
            toy = new Toy(ToyKind.Yarn, tx, floor, workArea);
            hitsLeft = 2 + random.Next(2);
            gamePhase = GamePhase.Arriving;
        }
        else if (picked == Game.YarnDrop)
        {
            toy = new Toy(ToyKind.Yarn, dropX, floor, workArea);
            toy.Drop(workArea.Top + 10, dropX);
            hitsLeft = 2 + random.Next(2);
            gamePhase = GamePhase.Arriving;
            int facing = dropX >= x ? 1 : -1;
            Defer(delegate { return new List<Segment> { Facing(HoldStanding(1.2), facing) }; });
        }
        else
        {
            bool fromLeft = x - FloorLeft() > FloorRight() - x;
            double start = floor.IsBar ? (fromLeft ? workArea.Left - 40 : workArea.Right + 40) : (fromLeft ? FloorLeft() + 25 : FloorRight() - 25);
            toy = new Toy(ToyKind.Mouse, start, floor.IsBar ? new Floor { IsBar = true, Y = workArea.Bottom, X = start } : floor, workArea);
            toy.Run(fromLeft ? 1 : -1);
            gamePhase = GamePhase.MouseChase;
            mouseFled = false;
            int facing = fromLeft ? -1 : 1;
            Defer(delegate { return MouseChaseSequence(facing); });
        }
    }

    const double StalkFrom = 560, StalkStop = 300, SneakStop = 180, MouseFleeDistance = 260, MouseChaseLimit = 12;

    List<Segment> StalkSequence(Toy t)
    {
        int facing = t.X >= x ? 1 : -1;
        double distance = Math.Abs(t.X - x);
        bool crouching = IsCrouching();
        if (distance < 95 && !crouching)
        {
            pouncedOnToy = true;
            return ApproachSequence(hitsLeft <= 1);
        }
        List<Segment> l = new List<Segment>();
        if (distance > StalkFrom && !crouching)
        {
            l.AddRange(GoShort(distance > 900 ? Trot : Walk, t.X - facing * StalkStop));
            Segment stop = HoldStanding(0.2);
            stop.ApproachEnd = true;
            l.Add(stop);
            return l;
        }
        if (!crouching)
        {
            l.Add(Facing(HoldStanding(0.6), facing));
            l.Add(Crouch(facing));
        }
        l.Add(Facing(HoldCrouch(0.7), facing));
        if (distance > SneakStop + 20) l.AddRange(GoShort(Sneak, t.X - facing * SneakStop));
        l.Add(new Segment { Clip = Pounce, From = CrouchEnd, To = Count(Pounce), Facing = facing, HitsOnLanding = true, EndPose = Pose.Standing });
        Segment end = HoldStanding(0.5);
        end.ApproachEnd = true;
        l.Add(end);
        return l;
    }

    List<Segment> ApproachSequence(bool lastHit)
    {
        List<Segment> l = new List<Segment>();
        if (toy == null) { l.Add(HoldStanding(0.5)); return l; }
        if (!pouncedOnToy) return StalkSequence(toy);
        int facing = toy.X >= x ? 1 : -1;
        double spot = toy.X - facing * Paws;
        double distance = Math.Abs(spot - x);
        double reach = Math.Abs(toy.X - x);
        if (!IsCrouching() && reach > SwatMin + 4 && reach < SwatReach - 4)
        {
            Segment stop = HoldStanding(0.25);
            stop.ApproachEnd = true;
            return new List<Segment> { Facing(HoldStanding(0.3), facing), stop };
        }
        if (IsCrouching())
        {
            Segment run = Whole(CrouchRun, Pose.Standing); run.Facing = facing; run.Moving = true;
            l.Add(run);
            l.AddRange(Tail(GoShort(Trot, spot)));
        }
        else if (distance > 230) l.AddRange(GoShort(distance > 400 ? Trot : Walk, spot));
        else if (distance > 25)
        {
            int steps = Math.Max(1, (int)Math.Round(distance / StepLength));
            for (int k = 0; k < steps; k++)
            {
                List<Segment> walk = Go(Walk, spot);
                l.Add(walk[0]);
                l.Add(walk[2]);
            }
        }
        else l.Add(Facing(HoldStanding(0.3), facing));
        Segment end = HoldStanding(0.25);
        end.ApproachEnd = true;
        l.Add(end);
        return l;
    }

    void SwatHit()
    {
        Toy t = toy;
        if (t == null || t.Kind != ToyKind.Yarn || (t.State != ToyState.Resting && t.State != ToyState.Rolling)) return;
        double ahead = (t.X - x) * Dir();
        if (ahead <= (current.HitsOnLanding ? 45 : 40) || ahead >= SwatReach + 20 || Math.Abs(t.Y - y) >= 2) return;
        pouncedOnToy = true;
        hitsLeft--;
        approachTries = 0;
        if (hitsLeft <= 0) SendAway(t);
        else
        {
            t.Kick(facingRight ? 1 : -1, Toy.SpeedToTravel(120 + random.NextDouble() * 120));
            gamePhase = GamePhase.Arriving;
        }
    }

    void SendAway(Toy t)
    {
        bool toRight = t.X >= x;
        double edge = toRight ? workArea.Right : workArea.Left;
        t.Kick(toRight ? 1 : -1, Toy.SpeedToTravel(Math.Abs(edge - t.X) + 200));
        gamePhase = GamePhase.Leaving;
    }

    List<Segment> MouseChaseSequence(int direction)
    {
        Segment run = Whole(CrouchRun, Pose.Standing); run.Facing = direction; run.Moving = true;
        Segment chase = new Segment { Clip = Trot, From = ClipData.LoopFrom[Trot], To = ClipData.LoopTo[Trot], Loop = true, Speed = TrotSpeed, Facing = direction, Moving = true, FollowsToy = true, Duration = MouseChaseLimit, EndPose = Pose.Standing };
        Segment stop = new Segment { Clip = Trot, From = ClipData.LoopTo[Trot], To = Count(Trot), Speed = TrotSpeed, Ramp = -1, EndPose = Pose.Standing };
        return new List<Segment> { Facing(HoldStanding(0.4), direction), Crouch(direction), run, chase, stop, Whole(SitDown, Pose.Sitting), HoldSitting(3), Whole(StandUp, Pose.Standing) };
    }

    double FollowToy()
    {
        if (toy == null || toy.State == ToyState.Gone) return 1;
        double dx = toy.X - x;
        if (Math.Abs(dx) > 40 && (dx > 0) != facingRight) facingRight = !facingRight;
        return 1;
    }

    bool ToyChaseOver() { return segmentTime >= current.Duration || toy == null || toy.State == ToyState.Gone || x <= SpanLeft() + 1 || x >= SpanRight() - 1; }

    bool Hovering()
    {
        return Math.Abs(gameMouse.X - x) < 80 && gameMouse.Y > y - 115 && gameMouse.Y < y + 15;
    }

    Segment Marked(Segment s) { s.Feed = true; return s; }

    List<Segment> BegSequence()
    {
        List<Segment> l = new List<Segment>();
        if (pose == Pose.Standing) l.Add(Marked(Whole(SitDown, Pose.Sitting)));
        for (int i = 0; i < BegRounds; i++) l.Add(Marked(Whole(Beg, Pose.Sitting)));
        l.Add(Marked(Whole(StandUp, Pose.Standing)));
        return l;
    }

    List<Segment> FeedSequence()
    {
        Segment serve = Marked(HoldStanding(0.5));
        serve.PlacesBowl = true;
        return new List<Segment> { Marked(Whole(StandUp, Pose.Standing)), serve, Marked(Whole(Eat, Pose.Standing)), Marked(Whole(Eat, Pose.Standing)), Marked(HoldStanding(0.8)) };
    }

    void ClickToy(Point p)
    {
        Toy t = toy;
        if (t == null || t.Kind != ToyKind.Yarn || (t.State != ToyState.Resting && t.State != ToyState.Rolling) || mode != Mode.OnFloor) return;
        double cy = t.Y - Toy.YarnRadius;
        if (Math.Abs(p.X - t.X) > Toy.YarnRadius * 1.6 || Math.Abs(p.Y - cy) > Toy.YarnRadius * 1.6) return;
        t.Kick(p.X <= t.X ? 1 : -1, Toy.SpeedToTravel(350));
        hitsLeft = Math.Max(hitsLeft, 1);
        gamePhase = GamePhase.Arriving;
        if (!current.Asleep)
        {
            double target = t.X + (t.Vx >= 0 ? 1 : -1) * 300;
            Defer(delegate { return Go(Trot, target); });
        }
    }

    void AbortGame()
    {
        if (game != null && game.Value == Game.Feed) { EndGame(); return; }
        if (toy == null) return;
        if (toy.Kind == ToyKind.Yarn) SendAway(toy);
        gamePhase = GamePhase.Leaving;
    }

    void EndGame()
    {
        toy = null;
        game = null;
        gamePhase = GamePhase.None;
        hitsLeft = 0;
        approachTries = 0;
        mouseFled = false;
        pouncedOnToy = false;
        fed = false;
        playtime.Schedule(Now(), random);
    }
}

sealed partial class CatWindow
{
    System.IO.StreamWriter playTrace;
    double playStart = -1;

    void ProbePlay()
    {
        double now = Now();
        if (playStart < 0)
        {
            playStart = now;
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zini-probe");
            System.IO.Directory.CreateDirectory(dir);
            playTrace = new System.IO.StreamWriter(System.IO.Path.Combine(dir, "play.txt"), false);
            playTrace.AutoFlush = true;
        }
        double t = now - playStart;
        double[] at = { 3, 60, 100, 170 };
        Game[] games = { Game.YarnRollIn, Game.Mouse, Game.YarnFound, Game.YarnDrop };
        for (int i = 0; i < at.Length; i++)
            if (t >= at[i] && game == null && mode == Mode.OnFloor && (i == at.Length - 1 || t < at[i + 1]) && playedIndex < i + 1) { playedIndex = i + 1; StartGame(games[i]); }
        string toyText = toy == null ? "-" : toy.Kind + " " + toy.State + " " + (int)toy.X + " " + (int)toy.Y;
        playTrace.WriteLine(t.ToString("0.00") + "\t" + ClipData.Names[current.Clip] + "\t" + (int)x + "\t" + (game.HasValue ? game.Value.ToString() : "-") + "\t" + toyText);
    }

    int playedIndex;

    System.IO.StreamWriter filmTrace;

    void ProbeFilm()
    {
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zini-probe");
        if (filmTrace == null)
        {
            System.IO.Directory.CreateDirectory(dir);
            filmTrace = new System.IO.StreamWriter(new System.IO.FileStream(System.IO.Path.Combine(dir, "film.txt"), System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.ReadWrite));
            filmTrace.AutoFlush = true;
        }
        string order = System.IO.Path.Combine(dir, "cmd.txt");
        if (System.IO.File.Exists(order) && mode == Mode.OnFloor)
        {
            string word = "";
            try { word = System.IO.File.ReadAllText(order).Trim(); System.IO.File.Delete(order); } catch (Exception) { }
            Game? wanted = word == "yarn" ? Game.YarnRollIn : word == "found" ? Game.YarnFound : word == "drop" ? Game.YarnDrop : word == "mouse" ? Game.Mouse : word == "feed" ? Game.Feed : (Game?)null;
            if (wanted != null)
            {
                if (game != null) AbortGame();
                if (game != null) EndGame();
                StartGame(wanted.Value);
            }
            else if (word == "nap") Replace(FallAsleepSequence());
        }
        filmTrace.WriteLine((int)x + "\t" + (int)y + "\t" + ClipData.Names[current.Clip] + "\t" + mode + "\t" + (game.HasValue ? game.Value.ToString() : "-") + "\t" + (current.Asleep ? 1 : 0) + "\t" + (facingRight ? 1 : 0));
    }
}
