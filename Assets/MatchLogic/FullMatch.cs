using System;
using System.Collections.Generic;

namespace RealGroundCricket.MatchLogic
{
    public readonly struct TossDecision
    {
        public readonly uint MatchSeed;
        public readonly bool PlayerWon, OppositionBatsFirst;

        public TossDecision(uint seed, bool calledHeads)
        {
            var random = new SeededRandom(seed);
            MatchSeed = random.Next();
            PlayerWon = ((random.Next() & 1) == 0) == calledHeads;
            OppositionBatsFirst = (random.Next() & 1) == 0;
        }
    }

    public sealed partial class MatchSession
    {
        private readonly bool playerBatsFirst;
        private readonly int[] bowlerOvers = new int[PlayerBowling.Bowlers.Count];
        private readonly List<Delivery> overDeliveries = new List<Delivery>(8);
        private int selectedForOver = -1;

        public bool IsFullMatch { get; }
        public bool PlayerBatsFirst => playerBatsFirst;
        public int Overs { get; } = 5;
        public int InningsNumber { get; private set; } = 1;
        public bool IsBowling => IsFullMatch && (InningsNumber == 1 ? !playerBatsFirst : playerBatsFirst);
        public Innings Active => IsBowling ? Opposition : Player;
        public bool BetweenInnings => IsFullMatch && InningsNumber == 1 && Active.Complete;
        public int ChaseTarget => InningsNumber == 2 ? Active.Target : BetweenInnings ? Active.Runs + 1 : 0;
        public FieldPreset Field { get; private set; }
        public int BowlerIndex { get; private set; } = -1;
        public int BowlerLimit => Overs / PlayerBowling.Bowlers.Count;
        public bool RequiresBowler => IsBowling && !Active.Complete && selectedForOver != Active.Balls / 6;
        public MatchResult Result
        {
            get
            {
                if (!IsFullMatch) return Player.Result;
                if (InningsNumber != 2 || !Active.Complete) return MatchResult.Playing;
                if (Player.Runs == Opposition.Runs) return MatchResult.Tie;
                return Player.Runs > Opposition.Runs ? MatchResult.Win : MatchResult.Loss;
            }
        }

        public MatchSession(uint seed, int overs, bool playerBatsFirst)
        {
            Seed = seed;
            Overs = overs;
            this.playerBatsFirst = playerBatsFirst;
            IsFullMatch = true;
            deliveries = new SeededRandom(seed);
            Player = new Innings(overs: overs);
            Opposition = new Innings(overs: overs);
        }

        public void StartSecondInnings()
        {
            if (!BetweenInnings || Current != null) throw new InvalidOperationException("Finish the first innings before starting the chase.");
            int target = ChaseTarget;
            if (playerBatsFirst) Opposition = new Innings(target, overs: Overs);
            else Player = new Innings(target, overs: Overs);
            InningsNumber = 2;
            previous = null;
            Field = FieldPreset.Powerplay;
            overDeliveries.Clear();
        }

        public int OversBowled(int bowler) => bowlerOvers[bowler];

        public bool CanBowl(int bowler) => bowler >= 0 && bowler < bowlerOvers.Length &&
            bowlerOvers[bowler] < BowlerLimit;

        public void SelectOver(int bowler, FieldPreset field)
        {
            if (!RequiresBowler || Current != null || !CanBowl(bowler))
                throw new InvalidOperationException("Choose an eligible bowler at the start of an over.");
            Field = field;
            BowlerIndex = bowler;
            selectedForOver = Active.Balls / 6;
            bowlerOvers[bowler]++;
        }

        public PitchFlight Release(BowlingAim aim, int errorMs, out Swipe aiSwipe, out bool read)
        {
            if (!IsBowling || Active.Complete || RequiresBowler || Current != null)
                throw new InvalidOperationException("Select a bowler and finish the current ball before releasing.");
            var plan = PlayerBowling.Release(deliveries.Next(), aim, errorMs, PlayerBowling.Bowlers[BowlerIndex]);
            read = AiBatting.IsRead(plan, overDeliveries);
            overDeliveries.Add(plan);
            Current = BallPhysics.Bowl(plan);
            aiSwipe = AiBatting.Choose(Current, PlayerBowling.Grade(errorMs), read);
            return Current;
        }
    }
}
