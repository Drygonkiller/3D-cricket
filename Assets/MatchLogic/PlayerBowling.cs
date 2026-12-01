using System;
using System.Collections.Generic;

namespace RealGroundCricket.MatchLogic
{
    public enum ReleaseQuality { Perfect, Good, Early, Late, NoBall }
    public enum FieldPreset { Powerplay, Middle, Death }

    public readonly struct BowlingAim
    {
        public readonly DeliveryType Type;
        public readonly float X, Z, Kph;
        public BowlingAim(DeliveryType type, float x, float z, float kph)
        {
            Type = type;
            X = Math.Clamp(x, -1.35f, 1.35f);
            Z = type == DeliveryType.Yorker ? 8.93f : Math.Clamp(z, -3f, 9.62f);
            Kph = PlayerBowling.IsSpin(type) ? Math.Clamp(kph, 70, 95) :
                type == DeliveryType.Slower ? Math.Clamp(kph, 95, 114) : Math.Clamp(kph, 115, 150);
        }
    }

    public readonly struct Bowler
    {
        public readonly string Name;
        public readonly float Control;
        internal Bowler(string name, float control) { Name = name; Control = control; }
    }

    public static class PlayerBowling
    {
        public const int PerfectMs = 36;
        public const int GoodMs = 92;
        public const int OverstepMs = 160;
        public static IReadOnlyList<Bowler> Bowlers { get; } = Array.AsReadOnly(new[]
        {
            new Bowler("J. Marlow", 1f), new Bowler("F. Lorne", .94f),
            new Bowler("K. North", .88f), new Bowler("M. Wood", .79f), new Bowler("P. Wells", .66f)
        });

        public static ReleaseQuality Grade(int errorMs)
        {
            if (errorMs > OverstepMs) return ReleaseQuality.NoBall;
            float error = MathF.Abs((float)errorMs);
            if (error <= PerfectMs) return ReleaseQuality.Perfect;
            if (error <= GoodMs) return ReleaseQuality.Good;
            return errorMs < 0 ? ReleaseQuality.Early : ReleaseQuality.Late;
        }

        public static bool IsSpin(DeliveryType type) => type == DeliveryType.LegSpin || type == DeliveryType.OffSpin;

        public static Delivery Release(uint seed, BowlingAim aim, int errorMs, Bowler bowler)
        {
            var quality = Grade(errorMs);
            float signed = Math.Clamp(errorMs / 180f, -1.5f, 1.5f);
            float error = quality == ReleaseQuality.Perfect ? 0 : signed / Math.Clamp(bowler.Control, .6f, 1f);
            float x = aim.X + .44f * error;
            float z = Math.Clamp(aim.Z - 1.95f * error, -6f, 11.9f);
            float movement = quality == ReleaseQuality.Perfect ? 1 : Math.Clamp(1 - MathF.Abs(error) * .42f, .31f, 1);
            float swing = aim.Type == DeliveryType.Inswing ? 4.2f : aim.Type == DeliveryType.Outswing ? -4.2f : 0;
            float spin = aim.Type == DeliveryType.LegSpin ? -2.15f : aim.Type == DeliveryType.OffSpin ? 2.15f : 0;
            Line line = x < -.19f ? Line.Off : x > .19f ? Line.Leg : Line.Middle;
            Length length = z >= 7.8f ? Length.Yorker : z >= 4.3f ? Length.Full : z >= .1f ? Length.Good : Length.Short;
            return new Delivery(seed, line, length, aim.Kph, x, z, swing * movement, spin * movement,
                quality == ReleaseQuality.NoBall, aim.Type, x);
        }
    }

    public static class Fields
    {
        private static readonly IReadOnlyList<Fielder> middle = Create(new[]
        {
            (-5f,15f), (-26f,9f), (-29f,-8f), (-13f,-22f), (12f,-22f),
            (28f,-13f), (34f,12f), (25f,41f), (-26f,39f), (0f,12.3f)
        });
        private static readonly IReadOnlyList<Fielder> death = Create(new[]
        {
            (-9f,19f), (-39f,13f), (-40f,-17f), (-19f,-46f), (16f,-47f),
            (37f,-27f), (47f,9f), (27f,48f), (-29f,46f), (0f,12.3f)
        });

        private static IReadOnlyList<Fielder> Create((float X, float Z)[] points)
        {
            var positions = new Fielder[points.Length];
            for (int i = 0; i < points.Length; i++)
                positions[i] = new Fielder(Powerplay.Positions[i].Name, points[i].X, points[i].Z);
            return Array.AsReadOnly(positions);
        }

        public static IReadOnlyList<Fielder> Positions(FieldPreset preset) =>
            preset == FieldPreset.Middle ? middle : preset == FieldPreset.Death ? death : Powerplay.Positions;

        public static FieldPreset ForOver(int over, int limit) =>
            over < (limit == 10 ? 3 : 2) ? FieldPreset.Powerplay :
            over >= limit - (limit == 10 ? 2 : 1) ? FieldPreset.Death : FieldPreset.Middle;
    }

    public static class AiBatting
    {
        public enum BallDifficulty { Threat, Normal, Loose }
        public readonly struct Probabilities
        {
            public readonly float Miss, Mistime, Attack;
            internal Probabilities(float miss, float mistime, float attack) { Miss = miss; Mistime = mistime; Attack = attack; }
        }

        // Conditional probabilities for timing and choice to attack, before the pattern adjustment.
        public static IReadOnlyList<Probabilities> SkillTable { get; } = Array.AsReadOnly(new[]
        {
            new Probabilities(.21f, .33f, .18f),
            new Probabilities(.09f, .22f, .44f),
            new Probabilities(.03f, .10f, .82f)
        });

        public static BallDifficulty Difficulty(PitchFlight flight, ReleaseQuality quality)
        {
            var ball = flight.Delivery;
            var atBat = flight.AtBat.Position;
            if (MathF.Abs(atBat.X) > .51f || (flight.AtBat.Bounces == 0 && atBat.Y > .38f) ||
                ball.BounceZ < -.9f || quality == ReleaseQuality.NoBall) return BallDifficulty.Loose;
            if (quality == ReleaseQuality.Perfect &&
                (ball.Length == Length.Yorker || ball.Type == DeliveryType.Slower ||
                 ball.Kph >= 143 && ball.Length == Length.Good && MathF.Abs(atBat.X) < .27f ||
                 PlayerBowling.IsSpin(ball.Type) && MathF.Abs(atBat.X) < .27f))
                return BallDifficulty.Threat;
            return BallDifficulty.Normal;
        }

        public static bool IsRead(Delivery next, IReadOnlyList<Delivery> thisOver)
        {
            int similar = 0;
            for (int i = 0; i < thisOver.Count; i++)
            {
                Delivery previous = thisOver[i];
                if (next.Type == previous.Type && MathF.Abs(next.AtBatX - previous.AtBatX) <= .30f &&
                    MathF.Abs(next.BounceZ - previous.BounceZ) <= 1.2f && MathF.Abs(next.Kph - previous.Kph) <= 10)
                    similar++;
            }
            return similar >= 3;
        }

        public static Swipe Choose(PitchFlight flight, ReleaseQuality quality, bool read)
        {
            var rng = new SeededRandom(flight.Delivery.Seed ^ 0xb2377a15u);
            var odds = SkillTable[(int)Difficulty(flight, quality)];
            float roll = rng.Unit();
            float miss = odds.Miss * (read ? .48f : 1);
            float mistime = odds.Mistime * (read ? .61f : 1);
            int timing = roll < miss ? Normal.ContactMs + 1 :
                roll < miss + mistime ? (rng.Unit() < .5f ? -1 : 1) * (Normal.GoodMs + 1) :
                roll < .77f && !read ? Normal.PerfectMs + 1 : 0;
            float attackChance = Math.Min(.96f, odds.Attack + (read ? .27f : 0));
            if (rng.Unit() >= attackChance)
                return new Swipe(0, -.24f, .22f, timing);

            var plan = flight.Delivery;
            float direction = plan.Line == Line.Off ? -1f : plan.Line == Line.Leg ? 1f : rng.Between(-.48f, .48f);
            float width = plan.Length == Length.Short ? .61f : .34f;
            float height = plan.Length == Length.Short ? .22f : .43f;
            bool lofted = rng.Unit() < (attackChance > .7f ? .58f : .31f);
            return new Swipe(direction * width, (lofted ? 1 : -1) * height, rng.Between(.14f, .28f), timing);
        }
    }
}
