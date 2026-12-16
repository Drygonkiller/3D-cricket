using NUnit.Framework;
using UnityEngine;
using RealGroundCricket.MatchLogic;

namespace RealGroundCricket.Tests.EditMode
{
    /// <summary>
    /// EditMode unit tests for <see cref="Batting"/>.
    ///
    /// Covers:
    /// - The static timing-grade helper <see cref="Batting.GradeFor(float)"/> with the
    ///   exact rule: Perfect for |error| <= 80 ms, Good for |error| <= 180 ms,
    ///   Early for error < -180 ms, Late for error > +180 ms.
    /// - The stateful delivery/swing flow: <see cref="Batting.BeginDelivery(float, bool)"/>,
    ///   <see cref="Batting.Swing(float, ShotType)"/>, <see cref="Batting.ForceMiss(float)"/>.
    /// - Safety behaviour: swinging without an active delivery returns resolved == false.
    ///
    /// Run via Window > General > Test Runner > EditMode.
    /// </summary>
    public class BattingTests
    {
        private const float IDEAL_TIME = 10f;
        private const float PERFECT_WINDOW_MS = 80f;
        private const float GOOD_WINDOW_MS = 180f;

        private GameObject _go;
        private Batting _batting;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("Batting_Test");
            _batting = _go.AddComponent<Batting>();

            // Wicket chances are zeroed so the run-range assertion for Perfect is deterministic.
            // The timing grade itself is never affected by these probabilities.
            BattingTuning t = BattingTuning.Default();
            t.perfectWicketChance = 0f;
            t.goodWicketChance = 0f;
            t.earlyWicketChance = 0f;
            t.lateWicketChance = 0f;
            t.missedWicketChanceOnStumps = 0f;
            t.missedWicketChanceOffStumps = 0f;
            _batting.Tuning = t;
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
            {
                Object.DestroyImmediate(_go);
                _go = null;
                _batting = null;
            }
        }

        // ==================== GradeFor: Perfect window (+/-80 ms) ====================

        [Test]
        public void GradeFor_AtZeroMilliseconds_ReturnsPerfect()
        {
            Assert.AreEqual(ShotTimingGrade.Perfect, Batting.GradeFor(0f));
        }

        [Test]
        public void GradeFor_AtPlusPerfectWindow_ReturnsPerfect()
        {
            Assert.AreEqual(ShotTimingGrade.Perfect, Batting.GradeFor(PERFECT_WINDOW_MS));
        }

        [Test]
        public void GradeFor_AtMinusPerfectWindow_ReturnsPerfect()
        {
            Assert.AreEqual(ShotTimingGrade.Perfect, Batting.GradeFor(-PERFECT_WINDOW_MS));
        }

        // ==================== GradeFor: Good window (+/-180 ms) ====================

        [Test]
        public void GradeFor_JustOutsidePerfectOnLateSide_ReturnsGood()
        {
            Assert.AreEqual(ShotTimingGrade.Good, Batting.GradeFor(PERFECT_WINDOW_MS + 1f));
        }

        [Test]
        public void GradeFor_JustOutsidePerfectOnEarlySide_ReturnsGood()
        {
            Assert.AreEqual(ShotTimingGrade.Good, Batting.GradeFor(-PERFECT_WINDOW_MS - 1f));
        }

        [Test]
        public void GradeFor_AtPlusGoodWindow_ReturnsGood()
        {
            Assert.AreEqual(ShotTimingGrade.Good, Batting.GradeFor(GOOD_WINDOW_MS));
        }

        [Test]
        public void GradeFor_AtMinusGoodWindow_ReturnsGood()
        {
            Assert.AreEqual(ShotTimingGrade.Good, Batting.GradeFor(-GOOD_WINDOW_MS));
        }

        // ==================== GradeFor: Early / Late ====================

        [Test]
        public void GradeFor_BeyondGoodOnEarlySide_ReturnsEarly()
        {
            Assert.AreEqual(ShotTimingGrade.Early, Batting.GradeFor(-200f));
        }

        [Test]
        public void GradeFor_BeyondGoodOnLateSide_ReturnsLate()
        {
            Assert.AreEqual(ShotTimingGrade.Late, Batting.GradeFor(200f));
        }

        // ==================== Swing: timing-based grading ====================

        [Test]
        public void Swing_AtIdealTime_ReturnsPerfectAndResolved()
        {
            _batting.BeginDelivery(IDEAL_TIME);

            SwingResult r = _batting.Swing(IDEAL_TIME, ShotType.StraightDrive);

            Assert.IsTrue(r.resolved, "Swing should resolve when a delivery is in progress.");
            Assert.AreEqual(ShotTimingGrade.Perfect, r.grade);
            Assert.IsFalse(r.isWicket, "Perfect grade should not be a wicket when wicket chance is zeroed.");
            // A Perfect shot yields 2, 3, 4 or 6 runs: 2/3 from the run table, 4 from the
            // boundary roll, 6 from the six roll. It is never 0, 1 or 5.
            Assert.IsTrue(
                r.runs == 2 || r.runs == 3 || r.runs == 4 || r.runs == 6,
                "Perfect shot runs should be 2, 3, 4 or 6, but was " + r.runs);
        }

        [Test]
        public void Swing_100MillisecondsEarly_ReturnsGood()
        {
            _batting.BeginDelivery(IDEAL_TIME);

            SwingResult r = _batting.Swing(IDEAL_TIME - 0.100f, ShotType.StraightDrive);

            Assert.IsTrue(r.resolved);
            Assert.AreEqual(ShotTimingGrade.Good, r.grade);
        }

        [Test]
        public void Swing_250MillisecondsEarly_ReturnsEarly()
        {
            _batting.BeginDelivery(IDEAL_TIME);

            SwingResult r = _batting.Swing(IDEAL_TIME - 0.250f, ShotType.StraightDrive);

            Assert.IsTrue(r.resolved);
            Assert.AreEqual(ShotTimingGrade.Early, r.grade);
        }

        // ==================== ForceMiss ====================

        [Test]
        public void ForceMiss_ReturnsMissedAndResolved()
        {
            _batting.BeginDelivery(IDEAL_TIME);

            SwingResult r = _batting.ForceMiss(IDEAL_TIME + 1f);

            Assert.IsTrue(r.resolved);
            Assert.AreEqual(ShotTimingGrade.Missed, r.grade);
        }

        // ==================== No-delivery safety ====================

        [Test]
        public void Swing_WithNoDeliveryStarted_ReturnsNotResolved()
        {
            // Deliberately do NOT call BeginDelivery.

            SwingResult r = _batting.Swing(IDEAL_TIME, ShotType.StraightDrive);

            Assert.IsFalse(r.resolved, "Swing without an active delivery must return resolved=false.");
        }
    }
}
