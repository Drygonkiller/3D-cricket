using System;
using NUnit.Framework;
using RealGroundCricket.MatchLogic;

namespace RealGroundCricket.Tests
{
    public sealed class BattingTrustTests
    {
        [Test]
        public void FiftyFlicksAreConsumedOnceAcrossSeparateDeliveries()
        {
            for (int delivery = 0; delivery < 50; delivery++)
            {
                var buffer = new BattingInput();
                var input = new Swipe(.09f,-.05f,.037f,45);
                double time = delivery * 3;
                Assert.That(buffer.Offer(input,time),Is.True);
                Assert.That(buffer.Offer(default,time+.03),Is.False);
                Assert.That(buffer.TryConsume(time+.12,out var actual,out double at),Is.True);
                Assert.That(actual,Is.EqualTo(input));
                Assert.That(at,Is.EqualTo(time));
                Assert.That(buffer.TryConsume(time+.13,out _,out _),Is.False);
                Assert.That(buffer.Offer(input,time+.14),Is.False);
            }
        }

        [Test]
        public void ExpiredInputDoesNotBlockTheNextEligibleSwipe()
        {
            var buffer = new BattingInput();
            var input = new Swipe(.06f,-.03f,.032f,0);
            Assert.That(buffer.Offer(input,10),Is.True);
            Assert.That(buffer.TryConsume(10.151,out _,out _),Is.False);
            Assert.That(buffer.Offer(input,10.152),Is.True);
            Assert.That(buffer.TryConsume(10.200,out _,out _),Is.True);
        }

        [Test]
        public void DefaultDifficultyProducesTheNewPlayerOutcomeSpread()
        {
            var random = new SeededRandom(0xca7b4701u);
            var stats = new BattingSpread();
            var dismissals = new int[Enum.GetValues(typeof(Dismissal)).Length];
            // Broad aim, timing jitter, fast flicks and a mix of lofted and ground shots.
            for (int i = 0; i < 4096; i++)
            {
                var flight = BallPhysics.Bowl(Delivery.FromSeed(random.Next()));
                float angle = random.Between(-77,77) * (float)Math.PI / 180;
                float travel = random.Between(.043f,.112f);
                bool loft = random.Unit() < .31f;
                int jitter = (int)(random.Between(-200,200) + random.Between(-145,145) + 27);
                var swipe = new Swipe((float)Math.Sin(angle)*travel,(float)Math.Cos(angle)*travel*(loft ? 1 : -1),
                    random.Between(.023f,.080f),jitter);
                var score = Batting.Resolve(flight,swipe,playerBatting:true).Score;
                stats.Add(score);
                if (score.Legal) dismissals[(int)score.Wicket]++;
            }
            string sample = $"legal={stats.Total} dots={stats.Dots} singles_doubles={stats.OneOrTwo} boundaries={stats.Boundaries} wickets={stats.Wickets}";
            Console.WriteLine("RGC_SIMULATION " + sample + " dismissals=" + string.Join(",",dismissals));
            Assert.That(stats.Total,Is.GreaterThan(3600),sample);
            Assert.That(stats.Dots/(float)stats.Total,Is.InRange(.35f,.45f),sample);
            Assert.That(stats.OneOrTwo/(float)stats.Total,Is.InRange(.30f,.35f),sample);
            Assert.That(stats.Boundaries/(float)stats.Total,Is.InRange(.15f,.20f),sample);
            Assert.That(stats.Wickets/(float)stats.Total,Is.LessThanOrEqualTo(.05f),sample);
        }
    }
}
