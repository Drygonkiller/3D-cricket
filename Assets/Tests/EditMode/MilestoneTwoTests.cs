using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RealGroundCricket.MatchLogic;

namespace RealGroundCricket.Tests
{
    public sealed class MilestoneTwoTests
    {
        [TestCase(0, ReleaseQuality.Perfect)]
        [TestCase(-36, ReleaseQuality.Perfect)]
        [TestCase(36, ReleaseQuality.Perfect)]
        [TestCase(-37, ReleaseQuality.Good)]
        [TestCase(92, ReleaseQuality.Good)]
        [TestCase(-93, ReleaseQuality.Early)]
        [TestCase(93, ReleaseQuality.Late)]
        [TestCase(160, ReleaseQuality.Late)]
        [TestCase(161, ReleaseQuality.NoBall)]
        public void ReleaseThresholds(int milliseconds, ReleaseQuality quality) =>
            Assert.That(PlayerBowling.Grade(milliseconds), Is.EqualTo(quality));

        [Test]
        public void PerfectAimsLandWithinThirtyCentimetresAndReleaseNoBallIsDeterministic()
        {
            foreach (DeliveryType type in Enum.GetValues(typeof(DeliveryType)))
            foreach (float line in new[] { -1.25f, -.15f, 1.25f })
            foreach (float length in new[] { -2.6f, 2.7f, 9.40f })
            {
                var aim = new BowlingAim(type, line, length, PlayerBowling.IsSpin(type) ? 70 : 150);
                var delivery = PlayerBowling.Release(15, aim, 0, PlayerBowling.Bowlers[4]);
                var flight = BallPhysics.Bowl(delivery);
                var landing = flight.Samples.First(ball => ball.Bounces > 0).Position;
                Assert.That((landing - new V(aim.X, 0, aim.Z)).Planar, Is.LessThan(.30f));
                var late = PlayerBowling.Release(15, aim, 190, PlayerBowling.Bowlers[4]);
                var repeat = PlayerBowling.Release(15, aim, 190, PlayerBowling.Bowlers[4]);
                Assert.That(late.NoBall, Is.True);
                Assert.That(late.BounceZ, Is.EqualTo(repeat.BounceZ));
                Assert.That(late.AtBatX, Is.EqualTo(repeat.AtBatX));
            }
        }

        [Test]
        public void PartTimeBowlerHasGreaterMissDistance()
        {
            var aim = new BowlingAim(DeliveryType.Pace, 0, 3, 130);
            var expert = PlayerBowling.Release(1, aim, 140, PlayerBowling.Bowlers[0]);
            var partTimer = PlayerBowling.Release(1, aim, 140, PlayerBowling.Bowlers[4]);
            Assert.That(Math.Abs(partTimer.BounceZ - aim.Z), Is.GreaterThan(Math.Abs(expert.BounceZ - aim.Z)));
        }

        [Test]
        public void AiShotAndOutcomeAreDeterministic()
        {
            var aim = new BowlingAim(DeliveryType.Slower, 0, 6.7f, 102);
            var plan = PlayerBowling.Release(66, aim, 3, PlayerBowling.Bowlers[0]);
            var first = BallPhysics.Bowl(plan);
            var second = BallPhysics.Bowl(plan);
            var a = AiBatting.Choose(first, ReleaseQuality.Perfect, false);
            var b = AiBatting.Choose(second, ReleaseQuality.Perfect, false);
            Assert.That(a, Is.EqualTo(b));
            Assert.That(Batting.Resolve(first,a).Score, Is.EqualTo(Batting.Resolve(second,b).Score));
        }

        [Test]
        public void ThreeSimilarPriorBallsTriggerAnObservablePatternPenalty()
        {
            var aim = new BowlingAim(DeliveryType.Yorker, 0, 9, 138);
            var plan = PlayerBowling.Release(1, aim, 0, PlayerBowling.Bowlers[0]);
            var past = new List<Delivery> { plan, plan };
            Assert.That(AiBatting.IsRead(plan,past), Is.False);
            past.Add(PlayerBowling.Release(2,new BowlingAim(DeliveryType.OffSpin,0,9,80),0,PlayerBowling.Bowlers[0]));
            Assert.That(AiBatting.IsRead(plan,past), Is.False);
            past.Add(plan);
            Assert.That(AiBatting.IsRead(plan,past), Is.True);
            int unreadMisses = 0, readMisses = 0, wickets = 0;
            for (uint seed = 0; seed < 80; seed++)
            {
                var flight = BallPhysics.Bowl(PlayerBowling.Release(seed,aim,0,PlayerBowling.Bowlers[0]));
                var unread = AiBatting.Choose(flight,ReleaseQuality.Perfect,false);
                if (Stroke.Read(unread).Timing == Timing.Miss) unreadMisses++;
                if (Stroke.Read(AiBatting.Choose(flight,ReleaseQuality.Perfect,true)).Timing == Timing.Miss) readMisses++;
                if (Batting.Resolve(flight,unread).Score.Wicket != Dismissal.None) wickets++;
            }
            Assert.That(unreadMisses, Is.GreaterThan(readMisses));
            Assert.That(wickets, Is.GreaterThan(0));
        }

        [TestCase(5, 1)]
        [TestCase(10, 2)]
        public void BowlingQuotaCountsSelectedOversAndExtrasDoNotCloseThem(int overs, int quota)
        {
            var match = new MatchSession(19,overs,playerBatsFirst:false);
            Assert.That(match.BowlerLimit, Is.EqualTo(quota));
            match.SelectOver(0,FieldPreset.Middle);
            var aim = new BowlingAim(DeliveryType.Pace, 0, 2, 130);
            match.Release(aim, 180, out var swipe, out _);
            match.Finish(swipe, match.Play(swipe));
            Assert.That(match.Active.Balls, Is.Zero);
            Assert.That(match.RequiresBowler, Is.False);
            for (int over = 0; over < quota; over++)
            {
                if (over > 0) match.SelectOver(0,FieldPreset.Death);
                for (int ball = 0; ball < 6; ball++)
                    match.Active.Apply(new DeliveryRecord(0,default,new ScoreBall()));
            }
            Assert.That(match.RequiresBowler, Is.True);
            Assert.That(match.CanBowl(0), Is.False);
            bool denied = false;
            try { match.SelectOver(0,FieldPreset.Powerplay); }
            catch (InvalidOperationException) { denied = true; }
            Assert.That(denied, Is.True);
        }

        [Test]
        public void ThreeFieldsUseTheSameNamesAndStayInsideRope()
        {
            foreach (FieldPreset field in Enum.GetValues(typeof(FieldPreset)))
            {
                var positions = Fields.Positions(field);
                Assert.That(positions.Select(p => p.Name), Is.EqualTo(Powerplay.Positions.Select(p => p.Name)));
                Assert.That(positions.All(p => !Ground.BeyondRope(p.Start)), Is.True);
            }
            Assert.That(Fields.ForOver(1,5), Is.EqualTo(FieldPreset.Powerplay));
            Assert.That(Fields.ForOver(2,5), Is.EqualTo(FieldPreset.Middle));
            Assert.That(Fields.ForOver(4,5), Is.EqualTo(FieldPreset.Death));
            Assert.That(Fields.ForOver(2,10), Is.EqualTo(FieldPreset.Powerplay));
            Assert.That(Fields.ForOver(3,10), Is.EqualTo(FieldPreset.Middle));
            Assert.That(Fields.ForOver(8,10), Is.EqualTo(FieldPreset.Death));
        }

        [TestCase(false, 5)]
        [TestCase(true, 10)]
        public void FullMatchFinishesBothInningsAndReturnsThePlayerResult(bool batsFirst, int overs)
        {
            var match = new MatchSession(404,overs,batsFirst);
            var aim = new BowlingAim(DeliveryType.Inswing, .1f, 4, 130);
            for (int delivered = 0; delivered < 400 && match.Result == MatchResult.Playing; delivered++)
            {
                if (match.BetweenInnings)
                {
                    int target = match.Active.Runs + 1;
                    match.StartSecondInnings();
                    Assert.That(match.Active.Target, Is.EqualTo(target));
                }
                Swipe swipe;
                if (match.IsBowling)
                {
                    if (match.RequiresBowler)
                        match.SelectOver(Enumerable.Range(0,PlayerBowling.Bowlers.Count).First(match.CanBowl),Fields.ForOver(match.Active.Balls / 6,overs));
                    match.Release(aim,(delivered % 3) * 21,out swipe,out _);
                }
                else
                {
                    match.Next();
                    swipe = new Swipe(.26f,-.44f,.21f,38);
                }
                match.Finish(swipe,match.Play(swipe));
            }
            Assert.That(match.InningsNumber, Is.EqualTo(2));
            Assert.That(match.Player.Complete && match.Opposition.Complete, Is.True);
            var expected = match.Player.Runs == match.Opposition.Runs ? MatchResult.Tie :
                match.Player.Runs > match.Opposition.Runs ? MatchResult.Win : MatchResult.Loss;
            Assert.That(match.Result, Is.EqualTo(expected));
        }

        [Test]
        public void SeededMiddleOverSpinTurnsAfterPitching()
        {
            var plan = Enumerable.Range(0,100).Select(i => Delivery.FromSeed((uint)i, true))
                .First(ball => PlayerBowling.IsSpin(ball.Type) && ball.Length != Length.Yorker);
            Assert.That(plan.Kph, Is.InRange(70f,95f));
            Assert.That(Math.Abs(plan.Spin), Is.GreaterThan(0));
            var path = BallPhysics.Bowl(plan).Samples;
            int impact = Enumerable.Range(1,path.Count-1).First(i => path[i].Bounces > 0);
            float addedTurn = (path[impact].Velocity.X - path[impact-1].Velocity.X * BallPhysics.PitchSlide) * Math.Sign(plan.Spin);
            Assert.That(addedTurn, Is.GreaterThan(1f));
        }
    }
}
