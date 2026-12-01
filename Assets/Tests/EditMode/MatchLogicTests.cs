using System.Linq;
using NUnit.Framework;
using RealGroundCricket.MatchLogic;

namespace RealGroundCricket.Tests
{
    public sealed class MatchLogicTests
    {
        private static void Apply(Innings innings, ScoreBall ball) =>
            innings.Apply(new DeliveryRecord(0, default, ball));

        [Test]
        public void LegalBallsCountOversAndMoveBattersBetweenEnds()
        {
            var innings = new Innings(99);
            Apply(innings, new ScoreBall(1));
            Assert.That(innings.Striker, Is.EqualTo(1));
            for (int i = 0; i < 5; i++) Apply(innings, new ScoreBall(2));
            Assert.That(innings.Striker, Is.EqualTo(0));
            Assert.That(innings.Runs, Is.EqualTo(11));
            Assert.That(innings.Overs, Is.EqualTo("1.0"));
            Assert.That(innings.OverRuns[0], Is.EqualTo(11));
            Assert.That(innings.BallsLeft, Is.EqualTo(24));
        }

        [Test]
        public void WideAndNoBallAreRebowledAndOnlyLegalBallClearsFreeHit()
        {
            var innings = new Innings();
            Apply(innings, new ScoreBall(4, Extra.NoBall, Dismissal.Bowled, 4));
            Apply(innings, new ScoreBall(extra: Extra.Wide));
            Assert.That(innings.Runs, Is.EqualTo(6));
            Assert.That(innings.Balls, Is.Zero);
            Assert.That(innings.Wickets, Is.Zero);
            Assert.That(innings.FreeHit, Is.True);
            Apply(innings, new ScoreBall(wicket: Dismissal.Caught));
            Assert.That(innings.Wickets, Is.Zero);
            Assert.That(innings.FreeHit, Is.False);
            Apply(innings, new ScoreBall(wicket: Dismissal.Bowled));
            Assert.That(innings.Wickets, Is.EqualTo(1));
            Assert.That(innings.Striker, Is.EqualTo(2));
        }

        [Test]
        public void RunOutIsPossibleOnNoBallAndCountsCompletedRuns()
        {
            var innings = new Innings();
            Apply(innings, new ScoreBall(1, Extra.NoBall, Dismissal.RunOut, attemptedRuns: 2));
            Assert.That(innings.Wickets, Is.EqualTo(1));
            Assert.That(innings.Runs, Is.EqualTo(2));
            Assert.That(innings.Balls, Is.Zero);
            Assert.That(innings.Striker, Is.EqualTo(1));
            Assert.That(innings.NonStriker, Is.EqualTo(2));
        }

        [TestCase(5, MatchResult.Win)]
        [TestCase(4, MatchResult.Tie)]
        [TestCase(3, MatchResult.Loss)]
        public void ChaseHasThreeDistinctResults(int runs, MatchResult result)
        {
            var innings = new Innings(5);
            Apply(innings, new ScoreBall(runs));
            while (!innings.Complete) Apply(innings, new ScoreBall());
            Assert.That(innings.Result, Is.EqualTo(result));
            Assert.That(innings.Balls, Is.EqualTo(result == MatchResult.Win ? 1 : 30));
        }

        [Test]
        public void TenWicketsCloseAChaseButNetsContinue()
        {
            var innings = new Innings(50);
            var nets = new Innings(nets: true);
            var wicket = new ScoreBall(wicket: Dismissal.Bowled);
            for (int i = 0; i < 10; i++) { Apply(innings, wicket); Apply(nets, wicket); }
            Assert.That(innings.Result, Is.EqualTo(MatchResult.Loss));
            Assert.That(nets.Complete, Is.False);
            Apply(nets, wicket);
            Assert.That(nets.Wickets, Is.EqualTo(11));
        }

        [Test]
        public void SeedAndSwipeReplayTheSameTrajectoryAndScore()
        {
            var swipe = new Swipe(-.4f, .54f, .21f, 22);
            var a = Batting.Resolve(BallPhysics.Bowl(Delivery.FromSeed(123)), swipe);
            var b = Batting.Resolve(BallPhysics.Bowl(Delivery.FromSeed(123)), swipe);
            Assert.That(a.Score, Is.EqualTo(b.Score));
            Assert.That(a.Stroke.Shot, Is.EqualTo(b.Stroke.Shot));
            Assert.That(a.AfterBat.Count, Is.GreaterThan(0));
            Assert.That(a.AfterBat, Is.EqualTo(b.AfterBat));
        }

        [Test]
        public void TimingInsideABucketDoesNotChangeShotResult()
        {
            var flight = BallPhysics.Bowl(Delivery.FromSeed(123));
            var a = Batting.Resolve(flight, new Swipe(-.4f, .54f, .21f, -22));
            var b = Batting.Resolve(flight, new Swipe(-.4f, .54f, .21f, 19));
            Assert.That(a.Score, Is.EqualTo(b.Score));
            Assert.That(a.AfterBat, Is.EqualTo(b.AfterBat));
        }

        [Test]
        public void BattingTimingWindowsIncludeTheirBoundaryOnBothSides()
        {
            Timing At(int ms) => Stroke.Read(new Swipe(-.4f, -.55f, .20f, ms)).Timing;

            Assert.That(At(-80), Is.EqualTo(Timing.Perfect));
            Assert.That(At(80), Is.EqualTo(Timing.Perfect));
            Assert.That(At(-81), Is.EqualTo(Timing.Good));
            Assert.That(At(81), Is.EqualTo(Timing.Good));
            Assert.That(At(-180), Is.EqualTo(Timing.Good));
            Assert.That(At(180), Is.EqualTo(Timing.Good));
            Assert.That(At(-181), Is.EqualTo(Timing.Early));
            Assert.That(At(181), Is.EqualTo(Timing.Late));
            Assert.That(At(-300), Is.EqualTo(Timing.Early));
            Assert.That(At(300), Is.EqualTo(Timing.Late));
            Assert.That(At(-301), Is.EqualTo(Timing.Miss));
            Assert.That(At(301), Is.EqualTo(Timing.Miss));
        }

        [Test]
        public void GoodLengthAt135BouncesOnceAndReachesBatAtRealisticPace()
        {
            var flight = BallPhysics.Bowl(new Delivery(1, Line.Middle, Length.Good, 135, 0, 2.1f));
            Assert.That(flight.Samples[0].Velocity.Length * 3.6f, Is.EqualTo(135).Within(.01f));
            Assert.That(flight.AtBat.Bounces, Is.EqualTo(1));
            Assert.That(flight.AtBat.Position.Y, Is.InRange(.47f, .88f));
            Assert.That(flight.AtBat.Velocity.Length * 3.6f, Is.InRange(94f, 118f));
        }

        [Test]
        public void YorkerReachesBatWithoutBouncingBeforeTheContactPlane()
        {
            var flight = BallPhysics.Bowl(new Delivery(1, Line.Middle, Length.Yorker, 135, 0, 9.05f));
            Assert.That(flight.AtBat.Bounces, Is.Zero);
            Assert.That(flight.AtBat.Position.Y, Is.InRange(.036f, .2f));
        }

        [Test]
        public void SwingCurvesInThePlannedDirectionAndSpinTurnsAtBounce()
        {
            var initial = new Ball(new V(0, 2.2f, -9.5f), new V(0, -4, 38));
            Assert.That(BallPhysics.Advance(initial, swing: 4).Position.X, Is.GreaterThan(0));
            Assert.That(BallPhysics.Advance(initial, swing: -4).Position.X, Is.LessThan(0));
            var nearBounce = new Ball(new V(0, .041f, 0), new V(0, -4, 20));
            Assert.That(BallPhysics.Advance(nearBounce, spin: 3).Velocity.X, Is.GreaterThan(2));
        }

        [Test]
        public void WidesAndNoBallsResolveWithCorrectPrecedence()
        {
            var wide = BallPhysics.Bowl(new Delivery(8, Line.Off, Length.Good, 135, -1.3f, 2.1f));
            var overstep = BallPhysics.Bowl(new Delivery(8, Line.Off, Length.Good, 135, -1.3f, 2.1f, noBall: true));
            Assert.That(Batting.Resolve(wide, default).Score.Extra, Is.EqualTo(Extra.Wide));
            Assert.That(Batting.Resolve(overstep, default).Score.Extra, Is.EqualTo(Extra.NoBall));
        }

        [Test]
        public void DeliveryPitchingOutsideLegIsNotLbwEvenIfItWouldHitStumps()
        {
            var delivery = new Delivery(1, Line.Leg, Length.Good, 115, -.12f, 3.5f, swing: 4.2f);
            var flight = BallPhysics.Bowl(delivery);
            var bounce = flight.Samples.First(sample => sample.Bounces > 0);
            var lateSwipe = new Swipe(-.4f, -.55f, .20f, Normal.GoodMs + 1);

            Assert.That(bounce.Position.X, Is.LessThan(-Ground.WicketWidth));
            Assert.That(flight.HitsStumps(out bool pitchedInLine), Is.True);
            Assert.That(Batting.Resolve(flight, lateSwipe).Score.Wicket, Is.EqualTo(Dismissal.None));
            Assert.That(pitchedInLine, Is.False);
        }

        [Test]
        public void RiskySecondRunCanEndWithARunOut()
        {
            var flight = BallPhysics.Bowl(Delivery.FromSeed(6));
            var swipe = new Swipe(-.22f,-.50f,.27f,-Normal.PerfectMs-1);
            var ball = Batting.Resolve(flight,swipe).Score;
            Assert.That(ball.Wicket, Is.EqualTo(Dismissal.RunOut));
            Assert.That(ball.AttemptedRuns, Is.EqualTo(ball.BatRuns + 1));
            Assert.That(ball.AttemptedRuns, Is.InRange(2,3));
            var winning = Batting.Resolve(flight,swipe,runsNeeded: 1).Score;
            Assert.That(winning.Wicket, Is.EqualTo(Dismissal.None));
            Assert.That(winning.BatRuns, Is.EqualTo(1));
        }

        [Test]
        public void RopeCrossingScoresFourAfterABounceAndSixOnTheFull()
        {
            var flight = BallPhysics.Bowl(Delivery.FromSeed(0));
            var four = Batting.Resolve(flight,new Swipe(-.16f,-.5f,.18f,-Normal.PerfectMs-1));
            var six = Batting.Resolve(flight,new Swipe(-.63f,.5f,.18f,-Normal.PerfectMs-1));
            var fourAtRope = four.AfterBat.Last();
            var sixAtRope = six.AfterBat.Last();
            Assert.That(four.Score.Boundary, Is.EqualTo(4));
            Assert.That(six.Score.Boundary, Is.EqualTo(6));
            Assert.That(Ground.BeyondRope(fourAtRope.Position) && Ground.BeyondRope(sixAtRope.Position), Is.True);
            Assert.That(fourAtRope.Bounces, Is.GreaterThan(0));
            Assert.That(sixAtRope.Bounces, Is.Zero);
        }

        [Test]
        public void PowerplayContainsAllNamedPositionsInsideTheRope()
        {
            string[] expected = { "Slip", "Point", "Cover", "Mid-Off", "Mid-On", "Mid-Wicket", "Square Leg",
                "Fine Leg", "Third Man", "Keeper" };
            Assert.That(Powerplay.Positions.Select(p => p.Name), Is.EqualTo(expected));
            Assert.That(Powerplay.Positions.All(p => !Ground.BeyondRope(p.Start)), Is.True);
        }

        [Test]
        public void SeededOppositionFinishesFairlyAndPlansDoNotRepeat()
        {
            var match = new MatchSession(789);
            Assert.That(match.Opposition.Complete, Is.True);
            Assert.That(match.Player.Target, Is.EqualTo(match.Opposition.Runs + 1));
            Delivery previous = default;
            for (int i = 0; i < 12 && !match.Player.Complete; i++)
            {
                var plan = match.Next().Delivery;
                Assert.That(plan.Kph, Is.InRange(115f, 145f));
                if (i > 0) Assert.That(plan.SamePlan(previous), Is.False);
                previous = plan;
                var swipe = new Swipe(.1f, -.35f, .22f, 42);
                match.Finish(swipe, match.Play(swipe));
            }
        }
    }
}
