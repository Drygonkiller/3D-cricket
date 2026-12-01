using System;
using System.Collections.Generic;

namespace RealGroundCricket.MatchLogic
{
    public enum Shot { Leave, Defence, StraightDrive, CoverDrive, Cut, OnDrive, Pull, Glance }
    public enum Timing { Perfect, Good, Early, Late, Miss }
    public enum Dismissal { None, Bowled, Lbw, Caught, RunOut }
    public enum Extra { None, Wide, NoBall }

    public static class Normal
    {
        public const int PerfectMs = 80;
        public const int GoodMs = 180;
        public const int ContactMs = 300;
        public const double SwipeBufferSeconds = .150;
        public const float MinimumSwipe = .035f;
        public const float FullPowerPerSecond = 2.2f;
        public const float RunSeconds = 2.7f;
        public const float FielderSpeed = 6.8f;
    }

    public struct BattingInput
    {
        private Swipe buffered;
        private double captured;
        private bool pending;
        public bool Consumed { get; private set; }

        public bool Offer(Swipe swipe,double at)
        {
            if (Consumed || pending && at - captured <= Normal.SwipeBufferSeconds) return false;
            buffered = swipe;
            captured = at;
            pending = true;
            return true;
        }

        public bool TryConsume(double now, out Swipe swipe, out double at)
        {
            swipe = buffered;
            at = captured;
            if (!pending || Consumed) return false;
            pending = false;
            if (now - captured > Normal.SwipeBufferSeconds) return false;
            Consumed = true;
            return true;
        }
    }

    public readonly struct Swipe
    {
        public readonly float X, Y, Seconds;
        public readonly int TimingMs;
        public Swipe(float x, float y, float seconds, int timingMs)
        { X = x; Y = y; Seconds = seconds; TimingMs = timingMs; }
    }

    public readonly struct Stroke
    {
        public readonly Shot Shot;
        public readonly Timing Timing;
        public readonly float Power;
        public readonly bool Lofted;
        public Stroke(Shot shot, Timing timing, float power, bool lofted)
        { Shot = shot; Timing = timing; Power = power; Lofted = lofted; }

        public static Stroke Read(Swipe swipe)
        {
            float distance = MathF.Sqrt(swipe.X * swipe.X + swipe.Y * swipe.Y);
            int ms = swipe.TimingMs;
            float absolute = MathF.Abs((float)ms);
            var timing = absolute <= Normal.PerfectMs ? Timing.Perfect : absolute <= Normal.GoodMs ? Timing.Good :
                absolute > Normal.ContactMs ? Timing.Miss : ms < 0 ? Timing.Early : Timing.Late;
            if (distance < Normal.MinimumSwipe) return new Stroke(Shot.Leave, Timing.Miss, 0, false);
            float angle = MathF.Atan2(MathF.Abs(swipe.X), MathF.Abs(swipe.Y)) * (180 / MathF.PI);
            bool lofted = swipe.Y > 0;
            Shot shot;
            if (angle < 11 && !lofted) shot = Shot.Defence;
            else if (angle < 29) shot = Shot.StraightDrive;
            else if (angle < 56) shot = swipe.X < 0 ? Shot.CoverDrive : Shot.OnDrive;
            else if (angle < 78) shot = swipe.X < 0 ? Shot.Cut : Shot.Pull;
            else shot = Shot.Glance;
            float power = Math.Clamp(distance / MathF.Max(.025f, swipe.Seconds) / Normal.FullPowerPerSecond, .12f, 1);
            return new Stroke(shot, timing, power, lofted);
        }

        public float Direction
        {
            get
            {
                switch (Shot)
                {
                    case Shot.StraightDrive: return 6;
                    case Shot.CoverDrive: return -48;
                    case Shot.Cut: return -92;
                    case Shot.OnDrive: return 44;
                    case Shot.Pull: return 95;
                    case Shot.Glance: return 143;
                    default: return -12;
                }
            }
        }
    }

    public readonly struct Fielder
    {
        public readonly string Name;
        public readonly V Start;
        public Fielder(string name, float x, float z) { Name = name; Start = new V(x, 0, z); }
    }

    public static class Powerplay
    {
        public static IReadOnlyList<Fielder> Positions { get; } = Array.AsReadOnly(new[]
        {
            new Fielder("Slip", -3.4f, 13.4f), new Fielder("Point", -20, 8),
            new Fielder("Cover", -20, -8), new Fielder("Mid-Off", -9, -18),
            new Fielder("Mid-On", 9, -18), new Fielder("Mid-Wicket", 21, -7),
            new Fielder("Square Leg", 25, 9), new Fielder("Fine Leg", 19, 29),
            new Fielder("Third Man", -19, 29), new Fielder("Keeper", 0, 12.3f)
        });
    }

    public readonly struct ScoreBall
    {
        public readonly int BatRuns;
        // Completed runs can be fewer than attempted runs, including on a run-out.
        public readonly int AttemptedRuns;
        public readonly Extra Extra;
        public readonly Dismissal Wicket;
        public readonly int Boundary;
        public int Total => BatRuns + (Extra == Extra.None ? 0 : 1);
        public bool Legal => Extra == Extra.None;

        public ScoreBall(int batRuns = 0, Extra extra = Extra.None, Dismissal wicket = Dismissal.None,
            int boundary = 0, int attemptedRuns = 0)
        { BatRuns = batRuns; Extra = extra; Wicket = wicket; Boundary = boundary; AttemptedRuns = attemptedRuns; }
    }

    public struct BattingSpread
    {
        public int Total, Dots, OneOrTwo, Boundaries, Wickets;

        public void Add(ScoreBall score)
        {
            if (!score.Legal) return;
            Total++;
            if (score.Wicket != Dismissal.None) Wickets++;
            else if (score.Boundary > 0) Boundaries++;
            else if (score.BatRuns == 0) Dots++;
            else if (score.BatRuns <= 2) OneOrTwo++;
        }
    }

    public sealed class Resolution
    {
        public ScoreBall Score { get; }
        public Stroke Stroke { get; }
        public IReadOnlyList<Ball> AfterBat { get; }
        public int Chaser { get; }
        public float Angle { get; }
        public V FieldingPoint { get; }
        public float FieldingSeconds { get; }
        public float Duration { get; }
        public bool Edge { get; }

        internal Resolution(ScoreBall score, Stroke stroke, IReadOnlyList<Ball> path = null, int chaser = -1,
            float angle = 0, V point = default, float fieldingSeconds = 0, float duration = 0, bool edge = false)
        {
            Score = score; Stroke = stroke; AfterBat = path ?? Array.Empty<Ball>();
            Chaser = chaser; Angle = angle; FieldingPoint = point; FieldingSeconds = fieldingSeconds;
            Duration = duration;
            Edge = edge;
        }
    }

    public static class Batting
    {
        public static Resolution Resolve(PitchFlight flight, Swipe swipe, bool freeHit = false, int runsNeeded = int.MaxValue,
            FieldPreset preset = FieldPreset.Powerplay, bool playerBatting = false)
        {
            var stroke = Stroke.Read(swipe);
            V contact = flight.AtBat.Position;
            bool protectedBall = flight.Delivery.NoBall || freeHit;
            var extra = flight.Delivery.NoBall ? Extra.NoBall : Extra.None;
            bool swinging = stroke.Timing != Timing.Miss;
            bool reachable = MathF.Abs(contact.X) < .87f && contact.Y <= 1.62f;
            bool inLine = MathF.Abs(contact.X) <= Ground.WicketWidth / 2 + BallPhysics.Radius;
            bool stumps = flight.HitsStumps(out bool pitchedInLine);
            bool pad = swinging && reachable && inLine && contact.Y < .64f &&
                (stroke.Timing == Timing.Late || (stroke.Timing == Timing.Early && stroke.Shot == Shot.Defence));

            if (pad || !swinging || !reachable)
            {
                if (extra == Extra.None && !reachable && (MathF.Abs(contact.X) > .89f || contact.Y > 1.82f)) extra = Extra.Wide;
                Dismissal wicket = Dismissal.None;
                if (!protectedBall && extra == Extra.None && stumps)
                    wicket = pad ? (pitchedInLine ? Dismissal.Lbw : Dismissal.None) : Dismissal.Bowled;
                return new Resolution(new ScoreBall(extra: extra, wicket: wicket), stroke);
            }

            bool mistimed = stroke.Timing == Timing.Early || stroke.Timing == Timing.Late;
            bool edge = mistimed && MathF.Abs(contact.X) > .29f && stroke.Shot != Shot.Defence;
            float angle = edge ? (stroke.Timing == Timing.Late ? -151 : 153) : stroke.Direction;
            bool suitable = IsSuitable(flight.Delivery, stroke.Shot);
            float quality = stroke.Timing == Timing.Perfect ? 1 : stroke.Timing == Timing.Good ? .78f : .51f;
            float speed = (10 + 32 * stroke.Power) * quality * (suitable ? 1 : .84f);
            float elevation = stroke.Lofted ? (mistimed ? 54 : 31 + 7 * stroke.Power) :
                (mistimed ? 8 : 2 + 2 * stroke.Power);
            bool loftedContact = stroke.Lofted;
            if (playerBatting && !edge && stroke.Shot != Shot.Defence)
            {
                // Only committed lofts carry high. Other swings keep a low strike through the field.
                loftedContact = stroke.Lofted && !mistimed && stroke.Power >= (stroke.Timing == Timing.Perfect ? .62f : .78f);
                if (!loftedContact)
                {
                    elevation = mistimed ? 5 : 8;
                    speed *= 1.08f;
                }
                else if (stroke.Timing == Timing.Good) elevation = 22;
            }
            if (stroke.Shot == Shot.Defence) { speed = 2 + 5 * stroke.Power; elevation = 0; }
            if (edge)
            {
                speed = 8 + 4 * stroke.Power;
                elevation = playerBatting ? (stroke.Power >= .84f ? 7 : -12) : 20;
            }
            var horizontal = DirectionVector(angle);
            float pitch = elevation * MathF.PI / 180;
            var velocity = horizontal * (MathF.Cos(pitch) * speed) + new V(0, MathF.Sin(pitch) * speed, 0);
            return Field(new Ball(contact, velocity), stroke, extra, protectedBall, angle, edge,
                runsNeeded, Fields.Positions(preset),loftedContact,playerBatting);
        }

        private static bool IsSuitable(Delivery delivery, Shot shot)
        {
            switch (shot)
            {
                case Shot.CoverDrive: return delivery.Line != Line.Leg && delivery.Length != Length.Short;
                case Shot.Cut: return delivery.Line == Line.Off && delivery.Length >= Length.Good;
                case Shot.Pull: return delivery.Length == Length.Short;
                case Shot.OnDrive: return delivery.Line != Line.Off && delivery.Length != Length.Short;
                case Shot.Glance: return delivery.Line == Line.Leg;
                default: return true;
            }
        }

        private static V DirectionVector(float angle)
        { float r = angle * MathF.PI / 180; return new V(MathF.Sin(r), 0, -MathF.Cos(r)); }

        private static Resolution Field(Ball ball, Stroke stroke, Extra extra, bool protectedBall, float angle, bool edge,
            int runsNeeded, IReadOnlyList<Fielder> fielders, bool loftedContact, bool playerBatting)
        {
            var path = new List<Ball>(480) { ball };
            for (int i = 1; i <= 2400; i++)
            {
                ball = BallPhysics.Advance(ball, offBat: true);
                path.Add(ball);
                float time = i * BallPhysics.Step;
                if (Ground.BeyondRope(ball.Position))
                {
                    int boundary = ball.Bounces == 0 ? 6 : 4;
                    return new Resolution(new ScoreBall(boundary, extra, boundary: boundary), stroke, path,
                        angle: angle, duration: time, edge: edge);
                }

                if (i % 4 != 0 || time < .33f || ball.Position.Y > 2.15f) continue;
                int fielder = Closest(ball.Position, out float distance, fielders);
                float reaction = fielder == fielders.Count - 1 && edge ? .13f : .42f;
                if (distance > MathF.Max(0, time - reaction) * Normal.FielderSpeed + .55f) continue;
                bool catchable = ball.Bounces == 0 && (loftedContact || edge) &&
                    (!playerBatting || edge || stroke.Timing == Timing.Good) &&
                    (edge || ball.Velocity.Y < 0);
                if (catchable && !protectedBall)
                    return new Resolution(new ScoreBall(extra: extra, wicket: Dismissal.Caught), stroke,
                        path, fielder, angle, ball.Position, time, time, edge);

                float returnSeconds = time + .46f + MathF.Min(
                    (ball.Position.Flat - new V(0, 0, Ground.Stumps)).Length,
                    (ball.Position.Flat - new V(0, 0, -Ground.Stumps)).Length) / 24;
                float start = playerBatting && !edge && stroke.Shot != Shot.Defence && stroke.Timing <= Timing.Good ? .60f : 0;
                float available = returnSeconds + start;
                int runs = Math.Clamp((int)(available / Normal.RunSeconds), 0, 3);
                float overrun = available - runs * Normal.RunSeconds;
                bool runOut = (runs == 1 || runs == 2) && overrun > Normal.RunSeconds - .53f &&
                    stroke.Timing != Timing.Perfect && stroke.Power > (playerBatting ? .9f : .66f);
                int winningRuns = Math.Max(0, runsNeeded - (extra == Extra.NoBall ? 1 : 0));
                if (runs >= winningRuns) { runs = winningRuns; runOut = false; }
                int attempted = runs + (runOut ? 1 : 0);
                return new Resolution(new ScoreBall(runs, extra, runOut ? Dismissal.RunOut : Dismissal.None,
                    attemptedRuns: attempted), stroke, path, fielder, angle, ball.Position, time,
                    MathF.Max(time, MathF.Max(attempted * Normal.RunSeconds, returnSeconds)),edge);
            }
            return new Resolution(new ScoreBall(3, extra, attemptedRuns: 3), stroke, path, angle: angle, duration: 10, edge: edge);
        }

        public static int Closest(V position, out float distance) => Closest(position, out distance, Powerplay.Positions);
        public static int Closest(V position, FieldPreset field, out float distance) => Closest(position, out distance, Fields.Positions(field));

        private static int Closest(V position, out float distance, IReadOnlyList<Fielder> fielders)
        {
            int closest = 0;
            distance = float.MaxValue;
            for (int i = 0; i < fielders.Count; i++)
            {
                float candidate = (fielders[i].Start - position).Planar;
                if (candidate >= distance) continue;
                closest = i;
                distance = candidate;
            }
            return closest;
        }
    }
}
