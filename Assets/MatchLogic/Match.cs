using System;
using System.Collections.Generic;

namespace RealGroundCricket.MatchLogic
{
    public enum MatchResult { Playing, Win, Loss, Tie }

    public sealed class Innings
    {
        private readonly int[] battingRuns = new int[11];
        private readonly int[] overRuns;
        private readonly List<DeliveryRecord> records = new List<DeliveryRecord>(36);
        public bool Nets { get; }
        public int Target { get; }
        public int OverLimit { get; }
        public int Runs { get; private set; }
        public int Wickets { get; private set; }
        public int Balls { get; private set; }
        public int Striker { get; private set; }
        public int NonStriker { get; private set; } = 1;
        public bool FreeHit { get; private set; }
        public int BallsLeft => Math.Max(0, OverLimit * 6 - Balls);
        public int Needed => Math.Max(0, Target - Runs);
        public string Overs => $"{Balls / 6}.{Balls % 6}";
        public bool Complete => !Nets && (BallsLeft == 0 || Wickets >= 10 || (Target > 0 && Runs >= Target));
        public IReadOnlyList<int> BattingRuns => battingRuns;
        public IReadOnlyList<int> OverRuns => overRuns;
        public IReadOnlyList<DeliveryRecord> Records => records;
        public MatchResult Result => !Complete || Target == 0 ? MatchResult.Playing : Runs >= Target ? MatchResult.Win :
            Runs == Target - 1 ? MatchResult.Tie : MatchResult.Loss;

        public Innings(int target = 0, bool nets = false, int overs = 5)
        {
            if (overs != 5 && overs != 10) throw new ArgumentOutOfRangeException(nameof(overs));
            Target = target;
            Nets = nets;
            OverLimit = overs;
            overRuns = new int[overs];
        }

        public void Apply(DeliveryRecord record)
        {
            if (Complete) throw new InvalidOperationException("The innings is complete.");
            ScoreBall ball = record.Score;
            bool wicket = ball.Wicket == Dismissal.RunOut || (ball.Wicket != Dismissal.None && !FreeHit && ball.Legal);
            records.Add(record);
            battingRuns[Striker] += ball.BatRuns;
            overRuns[Math.Min(Balls / 6, OverLimit - 1)] += ball.Total;
            Runs += ball.Total;
            if (ball.Legal) Balls++;
            if (ball.Extra == Extra.NoBall) FreeHit = true;
            if (ball.Legal) FreeHit = false;
            bool swapped = (ball.BatRuns & 1) != 0;
            if (swapped) ChangeEnds();
            if (wicket)
            {
                Wickets++;
                int next = Wickets + 1;
                if (next <= 10 || Nets)
                {
                    next %= 11;
                    if (ball.Wicket == Dismissal.RunOut && swapped) NonStriker = next;
                    else Striker = next;
                }
            }
            if (ball.Legal && Balls % 6 == 0) ChangeEnds();
        }

        private void ChangeEnds() { int batter = Striker; Striker = NonStriker; NonStriker = batter; }

        public int TopBatter()
        {
            int top = 0;
            for (int i = 1; i < battingRuns.Length; i++) if (battingRuns[i] > battingRuns[top]) top = i;
            return top;
        }
    }

    public readonly struct DeliveryRecord
    {
        public readonly uint Seed;
        public readonly Swipe Swipe;
        public readonly ScoreBall Score;
        public readonly float Speed, Direction;
        public readonly bool FreeHit;
        public DeliveryRecord(uint seed, Swipe swipe, ScoreBall score, float speed = 0, float direction = 0, bool freeHit = false)
        { Seed = seed; Swipe = swipe; Score = score; Speed = speed; Direction = direction; FreeHit = freeHit; }
    }

    public sealed partial class MatchSession
    {
        private SeededRandom deliveries;
        private Delivery? previous;
        public uint Seed { get; }
        public Innings Opposition { get; private set; }
        public Innings Player { get; private set; }
        public PitchFlight Current { get; private set; }

        public MatchSession(uint seed, bool nets = false)
        {
            Seed = seed;
            deliveries = new SeededRandom(seed);
            if (!nets) Opposition = SimulateOpposition(deliveries.Next());
            Player = new Innings(nets ? 0 : Opposition.Runs + 1, nets);
        }

        public PitchFlight Next()
        {
            if (IsFullMatch && (IsBowling || BetweenInnings || Result != MatchResult.Playing))
                throw new InvalidOperationException("There is no AI delivery to start.");
            if (Current != null || Player.Complete) throw new InvalidOperationException("Finish the current ball before bowling.");
            Delivery plan;
            if (IsFullMatch) Field = Fields.ForOver(Player.Balls / 6, Overs);
            do { plan = Delivery.FromSeed(deliveries.Next(), IsFullMatch && Field == FieldPreset.Middle); }
            while (previous.HasValue && plan.SamePlan(previous.Value));
            previous = plan;
            Current = BallPhysics.Bowl(plan);
            return Current;
        }

        public Resolution Play(Swipe swipe)
        {
            if (Current == null) throw new InvalidOperationException("No delivery is in play.");
            var batting = Active;
            int needed = batting.Nets || batting.Target == 0 ? int.MaxValue : batting.Needed;
            return Batting.Resolve(Current, swipe, batting.FreeHit, needed, Field,playerBatting:!IsBowling);
        }

        public void Finish(Swipe swipe, Resolution result)
        {
            if (Current == null) throw new InvalidOperationException("No delivery is in play.");
            var batting = Active;
            batting.Apply(new DeliveryRecord(Current.Delivery.Seed, swipe, result.Score, Current.Delivery.Kph, result.Angle, batting.FreeHit));
            Current = null;
            if (IsFullMatch && IsBowling && result.Score.Legal && batting.Balls % 6 == 0) overDeliveries.Clear();
        }

        private static Innings SimulateOpposition(uint seed)
        {
            var rng = new SeededRandom(seed);
            var innings = new Innings();
            Delivery? previous = null;
            while (!innings.Complete)
            {
                Delivery plan;
                do { plan = Delivery.FromSeed(rng.Next()); }
                while (previous.HasValue && plan.SamePlan(previous.Value));
                previous = plan;
                float timing = rng.Unit();
                float direction = plan.Line == Line.Off ? -.56f : plan.Line == Line.Leg ? .56f : .31f;
                float y = timing > .84f ? .68f : -.68f;
                // Preserve the early bucket in the seeded opposition innings.
                int ms = timing < .10f ? Normal.ContactMs + 1 : timing < .27f ? -(Normal.GoodMs + 1) : timing < .81f ? Normal.PerfectMs + 1 : 11;
                var swipe = new Swipe(direction * .28f, y * .28f, rng.Between(.09f, .23f), ms);
                Resolution outcome = Batting.Resolve(BallPhysics.Bowl(plan), swipe, innings.FreeHit);
                innings.Apply(new DeliveryRecord(plan.Seed, swipe, outcome.Score, plan.Kph, outcome.Angle, innings.FreeHit));
            }
            return innings;
        }
    }
}
