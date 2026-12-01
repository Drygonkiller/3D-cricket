using System;
using System.Collections.Generic;

namespace RealGroundCricket.MatchLogic
{
    public static class Ground
    {
        public const float PitchLength = 20.12f;
        public const float PitchWidth = 3.05f;
        public const float CreaseOffset = 1.22f;
        public const float Stumps = PitchLength / 2;
        public const float StumpHeight = .7112f;
        public const float WicketWidth = .2286f;
        public const float Bat = 8.55f;
        public const float StraightBoundary = 62f;
        public const float SquareBoundary = 58f;

        public static bool BeyondRope(V position) =>
            position.X * position.X / (SquareBoundary * SquareBoundary) +
            position.Z * position.Z / (StraightBoundary * StraightBoundary) >= 1;
    }

    public readonly struct V
    {
        public readonly float X, Y, Z;

        public V(float x, float y, float z) { X = x; Y = y; Z = z; }
        public float Length => MathF.Sqrt(X * X + Y * Y + Z * Z);
        public float Planar => MathF.Sqrt(X * X + Z * Z);
        public V Unit => Length > 0.00001f ? this * (1 / Length) : default;
        public V Flat => new V(X, 0, Z);
        public static V operator +(V a, V b) => new V(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V operator -(V a, V b) => new V(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V operator *(V a, float b) => new V(a.X * b, a.Y * b, a.Z * b);
        public static V Lerp(V a, V b, float t) => a + (b - a) * t;
    }

    public struct SeededRandom
    {
        private uint state;

        public SeededRandom(uint seed) { state = seed; }

        public uint Next()
        {
            // Every uint, including zero, is a valid independent delivery seed.
            unchecked
            {
                uint value = state += 0x9e3779b9u;
                value = (value ^ (value >> 16)) * 0x85ebca6bu;
                value = (value ^ (value >> 13)) * 0xc2b2ae35u;
                return value ^ (value >> 16);
            }
        }

        public float Unit() => (Next() >> 8) * (1f / 16777216f);
        public float Between(float min, float max) => min + (max - min) * Unit();
    }

    public enum Line { Off, Middle, Leg }
    public enum Length { Yorker, Full, Good, Short }
    public enum DeliveryType { Pace, Inswing, Outswing, LegSpin, OffSpin, Slower, Yorker }

    public readonly struct Delivery
    {
        public readonly uint Seed;
        public readonly Line Line;
        public readonly Length Length;
        public readonly float Kph, AtBatX, BounceZ, Swing, Spin;
        public readonly DeliveryType Type;
        public readonly float? LandingX;
        public readonly bool NoBall;

        public Delivery(uint seed, Line line, Length length, float kph, float atBatX,
            float bounceZ, float swing = 0, float spin = 0, bool noBall = false,
            DeliveryType type = DeliveryType.Pace, float? landingX = null)
        {
            Seed = seed; Line = line; Length = length; Kph = kph; AtBatX = atBatX;
            BounceZ = bounceZ; Swing = swing; Spin = spin; NoBall = noBall;
            Type = type; LandingX = landingX;
        }

        public static Delivery FromSeed(uint seed, bool allowSpin = false)
        {
            var rng = new SeededRandom(seed);
            float lineRoll = rng.Unit();
            var line = lineRoll < .48f ? Line.Off : lineRoll < .79f ? Line.Middle : Line.Leg;
            float lengthRoll = rng.Unit();
            var length = lengthRoll < .15f ? Length.Yorker : lengthRoll < .37f ? Length.Full :
                lengthRoll < .84f ? Length.Good : Length.Short;
            float[] bounce = { 9.05f, 5.25f, 2.1f, -1.7f };
            float[] lines = { -.34f, 0f, .27f };
            float x = lines[(int)line] + rng.Between(-.17f, .17f);
            if (rng.Unit() < .07f) x = (line == Line.Leg ? 1 : -1) * rng.Between(.91f, 1.18f);
            float pace = rng.Between(115, 145);
            float landing = bounce[(int)length] + rng.Between(-.23f, .23f);
            float swing = rng.Between(-4.2f, 4.2f);
            bool noBall = rng.Unit() < .024f;
            if (allowSpin && rng.Unit() < .42f)
            {
                var type = rng.Unit() < .5f ? DeliveryType.LegSpin : DeliveryType.OffSpin;
                float turn = rng.Between(1.2f, 2.4f) * (type == DeliveryType.LegSpin ? -1 : 1);
                return new Delivery(seed, line, length, rng.Between(70, 95), x, landing, spin: turn, noBall: noBall, type: type);
            }
            return new Delivery(seed, line, length, pace, x, landing, swing, noBall: noBall);
        }

        public bool SamePlan(Delivery other) => Type == other.Type && Line == other.Line && Length == other.Length &&
            MathF.Round(Kph) == MathF.Round(other.Kph) && MathF.Round(Swing * 4) == MathF.Round(other.Swing * 4);
    }

    public readonly struct Ball
    {
        public readonly V Position, Velocity;
        public readonly int Bounces;
        public readonly bool Rolling;

        public Ball(V position, V velocity, int bounces = 0, bool rolling = false)
        { Position = position; Velocity = velocity; Bounces = bounces; Rolling = rolling; }
    }

    public static class BallPhysics
    {
        public const float Radius = .036f;
        public const float Step = 1f / 240;
        public const float Gravity = 9.81f;
        public const float AirDrag = .0063f;
        public const float Restitution = .53f;
        public const float PitchSlide = .89f;
        public const float GrassDeceleration = 3.40f;
        public static readonly V Release = new V(-.33f, 2.2f, -Ground.Stumps + .5f);

        public static Ball Advance(Ball ball, float swing = 0, float spin = 0, bool offBat = false)
        {
            if (ball.Rolling)
            {
                V velocity = ball.Velocity.Unit * MathF.Max(0, ball.Velocity.Length - GrassDeceleration * Step);
                return new Ball(ball.Position + (velocity + ball.Velocity) * (.5f * Step), velocity, ball.Bounces, true);
            }

            float lateral = ball.Bounces == 0 ? swing : swing * .11f;
            V acceleration = new V(lateral, -Gravity, 0) - ball.Velocity * (AirDrag * ball.Velocity.Length);
            V endVelocity = ball.Velocity + acceleration * Step;
            V end = ball.Position + (ball.Velocity + endVelocity) * (.5f * Step);
            if (end.Y > Radius) return new Ball(end, endVelocity, ball.Bounces);

            float part = Math.Clamp((ball.Position.Y - Radius) / MathF.Max(.00001f, ball.Position.Y - end.Y), 0, 1);
            V impact = V.Lerp(ball.Position, end, part);
            impact = new V(impact.X, Radius, impact.Z);
            V velocityAtImpact = V.Lerp(ball.Velocity, endVelocity, part);
            float bounce = -velocityAtImpact.Y * (offBat ? .37f : Restitution);
            float friction = offBat ? .69f : PitchSlide;
            bool roll = bounce < (offBat ? 1.8f : .28f);
            V rebounded = new V(velocityAtImpact.X * friction + (offBat ? 0 : spin),
                roll ? 0 : bounce, velocityAtImpact.Z * friction);
            return new Ball(impact + rebounded * (Step * (1 - part)), rebounded, ball.Bounces + 1, roll);
        }

        private static Ball ReleaseBall(float speed, float lateral, float vertical)
        {
            float forward = MathF.Sqrt(MathF.Max(1, speed * speed - lateral * lateral - vertical * vertical));
            return new Ball(Release, new V(lateral, vertical, forward));
        }

        public static PitchFlight Bowl(Delivery delivery)
        {
            float speed = delivery.Kph / 3.6f;
            float lateral = delivery.LandingX.HasValue
                ? (delivery.LandingX.Value - Release.X) * speed / (delivery.BounceZ - Release.Z)
                : (delivery.AtBatX - Release.X) * speed / (Ground.Bat - Release.Z);
            float vertical = -4;
            // Calibrate the release angle against the simulated landing point, including drag.
            for (int correction = 0; correction < 3; correction++)
            {
                float low = -18, high = 5;
                for (int i = 0; i < 16; i++)
                {
                    vertical = (low + high) * .5f;
                    Ball ball = ReleaseBall(speed, lateral, vertical);
                    for (int step = 0; step < 255 && ball.Bounces == 0; step++)
                        ball = Advance(ball, delivery.Swing, delivery.Spin);
                    if (ball.Position.Z < delivery.BounceZ) low = vertical;
                    else high = vertical;
                }

                if (correction == 2) break;
                Ball atBat = ReleaseBall(speed, lateral, vertical);
                if (delivery.LandingX.HasValue)
                {
                    int step = 0;
                    while (step < 255 && atBat.Bounces == 0)
                    {
                        atBat = Advance(atBat, delivery.Swing, delivery.Spin);
                        step++;
                    }
                    lateral += (delivery.LandingX.Value - atBat.Position.X) / MathF.Max(.1f, step * Step) * 1.1f;
                    continue;
                }
                for (int step = 0; step < 255 && atBat.Position.Z < Ground.Bat; step++)
                    atBat = Advance(atBat, delivery.Swing, delivery.Spin);
                lateral += (delivery.AtBatX - atBat.Position.X) * 1.8f;
            }

            var samples = new List<Ball>(170) { ReleaseBall(speed, lateral, vertical) };
            int contactIndex = 0;
            while (samples.Count < 550 && samples[samples.Count - 1].Position.Z < 12.8f)
            {
                var ball = Advance(samples[samples.Count - 1], delivery.Swing, delivery.Spin);
                samples.Add(ball);
                if (contactIndex == 0 && ball.Position.Z >= Ground.Bat) contactIndex = samples.Count - 1;
            }
            return new PitchFlight(delivery, samples.ToArray(), contactIndex);
        }
    }

    public sealed class PitchFlight
    {
        public Delivery Delivery { get; }
        public IReadOnlyList<Ball> Samples { get; }
        public int ContactIndex { get; }
        public float ContactSeconds { get; }
        public Ball AtBat { get; }

        internal PitchFlight(Delivery delivery, Ball[] samples, int contactIndex)
        {
            Delivery = delivery; Samples = samples; ContactIndex = contactIndex;
            var before = samples[contactIndex - 1];
            var after = samples[contactIndex];
            float fraction = (Ground.Bat - before.Position.Z) / (after.Position.Z - before.Position.Z);
            ContactSeconds = (contactIndex - 1 + fraction) * BallPhysics.Step;
            AtBat = new Ball(V.Lerp(before.Position, after.Position, fraction),
                V.Lerp(before.Velocity, after.Velocity, fraction), after.Bounces);
        }

        public bool HitsStumps(out bool pitchedInLine)
        {
            pitchedInLine = true;
            for (int i = 1; i < Samples.Count; i++)
            {
                Ball a = Samples[i - 1], b = Samples[i];
                if (a.Bounces == 0 && b.Bounces > 0) pitchedInLine = MathF.Abs(b.Position.X) <= Ground.WicketWidth / 2 + BallPhysics.Radius;
                if (b.Position.Z < Ground.Stumps) continue;
                float fraction = (Ground.Stumps - a.Position.Z) / (b.Position.Z - a.Position.Z);
                V position = V.Lerp(a.Position, b.Position, fraction);
                return MathF.Abs(position.X) < Ground.WicketWidth / 2 + BallPhysics.Radius &&
                    position.Y <= Ground.StumpHeight + BallPhysics.Radius;
            }
            return false;
        }
    }
}
