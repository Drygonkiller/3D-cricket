using System;
using UnityEngine;

namespace RealGroundCricket.MatchLogic
{
    /// <summary>
    /// Timing grade for a single batting shot.
    /// Perfect = within +/- perfectWindowMs of the ideal contact time.
    /// Good    = within +/- goodWindowMs of the ideal contact time.
    /// Early   = more than goodWindowMs before the ideal contact time.
    /// Late    = more than goodWindowMs after the ideal contact time.
    /// Missed  = no swing was registered before the ball passed the bat.
    /// </summary>
    public enum ShotTimingGrade
    {
        Perfect = 0,
        Good = 1,
        Early = 2,
        Late = 3,
        Missed = 4
    }

    /// <summary>
    /// The type of shot the batter is attempting. Shot type modifies run value,
    /// boundary probability and the direction the ball leaves the bat.
    /// </summary>
    public enum ShotType
    {
        Defensive = 0,
        StraightDrive = 1,
        CoverDrive = 2,
        Pull = 3,
        Cut = 4,
        Lofted = 5,
        Sweep = 6
    }

    /// <summary>
    /// Tunable values for the batting system. Defaults encode the design rules:
    /// Perfect +/-80 ms, Good +/-180 ms, with run and wicket probabilities per grade.
    /// </summary>
    [Serializable]
    public struct BattingTuning
    {
        [Tooltip("Half-width of the Perfect timing window in milliseconds. Default 80 ms.")]
        public float perfectWindowMs;

        [Tooltip("Half-width of the Good timing window in milliseconds. Default 180 ms.")]
        public float goodWindowMs;

        [Tooltip("Extra grace in milliseconds after the Good window before an un-swung delivery is auto-resolved as Missed.")]
        public float missGraceMs;

        [Tooltip("Chance a Perfect Lofted shot becomes a six. Non-lofted Perfect shots use half of this value.")]
        public float perfectSixChance;

        [Tooltip("Chance a Perfect shot becomes a four when it is not a six.")]
        public float perfectFourChance;

        [Tooltip("Chance a Good shot becomes a four when it is not a six.")]
        public float goodBoundaryChance;

        [Tooltip("Chance a Good Lofted shot becomes a six.")]
        public float goodSixChance;

        [Tooltip("Chance an Early shot results in a wicket.")]
        public float earlyWicketChance;

        [Tooltip("Chance a Late shot results in a wicket.")]
        public float lateWicketChance;

        [Tooltip("Chance a Good shot results in a wicket.")]
        public float goodWicketChance;

        [Tooltip("Chance a Perfect shot results in a wicket.")]
        public float perfectWicketChance;

        [Tooltip("Chance a missed delivery bowls/LBWs the batter when the ball is on the stumps.")]
        public float missedWicketChanceOnStumps;

        [Tooltip("Chance a missed delivery results in a wicket when the ball is off the stumps.")]
        public float missedWicketChanceOffStumps;

        /// <summary>
        /// The default tuning used by the realistic cricket rules:
        /// Perfect +/-80 ms, Good +/-180 ms, and grade-based run/wicket tables.
        /// </summary>
        public static BattingTuning Default()
        {
            return new BattingTuning
            {
                perfectWindowMs = 80f,
                goodWindowMs = 180f,
                missGraceMs = 260f,

                perfectSixChance = 0.34f,
                perfectFourChance = 0.86f,
                goodBoundaryChance = 0.14f,
                goodSixChance = 0.03f,

                earlyWicketChance = 0.18f,
                lateWicketChance = 0.16f,
                goodWicketChance = 0.06f,
                perfectWicketChance = 0.02f,

                missedWicketChanceOnStumps = 0.65f,
                missedWicketChanceOffStumps = 0.25f
            };
        }
    }

    /// <summary>
    /// The result of one resolved delivery. Returned by <see cref="Batting.Swing"/>,
    /// <see cref="Batting.ForceMiss"/> and delivered through <see cref="Batting.OnSwingResolved"/>.
    /// </summary>
    [Serializable]
    public struct SwingResult
    {
        public ShotTimingGrade grade;
        public ShotType shotType;

        /// <summary>
        /// Signed timing error in milliseconds.
        /// Negative = swung early, Positive = swung late, 0 = ideal contact time.
        /// </summary>
        public float timingErrorMs;

        public int runs;
        public bool isBoundary;
        public bool isSix;
        public bool isWicket;

        /// <summary>0..1 shot power derived from the timing grade.</summary>
        public float power01;

        /// <summary>
        /// Launch direction in degrees clockwise from straight down the ground.
        /// Positive = off side for a right-handed batter, negative = leg side.
        /// </summary>
        public float directionDegrees;

        /// <summary>Game time in seconds at which the swing (or miss) was resolved.</summary>
        public float contactTimeSec;

        /// <summary>False when the delivery was not in an awaiting-swing state.</summary>
        public bool resolved;
    }

    /// <summary>
    /// Core batting evaluator. Begins a delivery with the ideal contact time, accepts a swing
    /// with a swing timestamp and shot type, grades the timing with the exact rules
    /// (Perfect +/-80 ms, Good +/-180 ms, otherwise Early/Late, no swing = Missed) and computes
    /// runs, boundary and wicket outcomes per grade.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Batting : MonoBehaviour
    {
        private enum DeliveryState
        {
            Idle = 0,
            AwaitingSwing = 1
        }

        [Header("Tuning")]
        [SerializeField] private BattingTuning tuning = BattingTuning.Default();

        [Header("Resolution")]
        [Tooltip("When enabled, an un-swung delivery is auto-resolved as Missed after the Good window plus grace.")]
        [SerializeField] private bool autoResolveMissed = true;

        [Header("Randomness")]
        [Tooltip("Use a fixed seed so outcomes are reproducible for tests and replays.")]
        [SerializeField] private bool useDeterministicSeed = false;
        [SerializeField] private int deterministicSeed = 12345;

        private DeliveryState _state = DeliveryState.Idle;
        private float _idealContactTimeSec;
        private bool _stumpsThreatened = true;
        private System.Random _rng;

        private int _ballsFaced;
        private int _totalRuns;
        private int _fours;
        private int _sixes;
        private int _wickets;
        private int _perfectCount;
        private int _goodCount;
        private int _earlyCount;
        private int _lateCount;
        private int _missedCount;

        /// <summary>Raised when a delivery begins. Args: ideal contact time (s), whether stumps are threatened.</summary>
        public event Action<float, bool> OnDeliveryStarted;

        /// <summary>Raised when a delivery is resolved (swing or miss).</summary>
        public event Action<SwingResult> OnSwingResolved;

        public BattingTuning Tuning
        {
            get { return tuning; }
            set { tuning = value; }
        }

        public bool IsAwaitingSwing { get { return _state == DeliveryState.AwaitingSwing; } }
        public float IdealContactTimeSec { get { return _idealContactTimeSec; } }
        public float TimeToIdealContactSec { get { return _idealContactTimeSec - Time.time; } }

        public int BallsFaced { get { return _ballsFaced; } }
        public int TotalRuns { get { return _totalRuns; } }
        public int Fours { get { return _fours; } }
        public int Sixes { get { return _sixes; } }
        public int Wickets { get { return _wickets; } }
        public int PerfectCount { get { return _perfectCount; } }
        public int GoodCount { get { return _goodCount; } }
        public int EarlyCount { get { return _earlyCount; } }
        public int LateCount { get { return _lateCount; } }
        public int MissedCount { get { return _missedCount; } }

        private void Awake()
        {
            if (tuning.perfectWindowMs <= 0f || tuning.goodWindowMs <= 0f)
            {
                tuning = BattingTuning.Default();
            }
            EnsureRng();
        }

        private void Update()
        {
            if (!autoResolveMissed) return;
            if (_state != DeliveryState.AwaitingSwing) return;

            float deadline = _idealContactTimeSec + (tuning.goodWindowMs + tuning.missGraceMs) / 1000f;
            if (Time.time >= deadline)
            {
                ForceMiss(Time.time);
            }
        }

        /// <summary>
        /// Starts a delivery. The batter must swing around <paramref name="idealContactTimeSec"/>
        /// (in game seconds, matching the clock used by <see cref="Swing"/>).
        /// </summary>
        public void BeginDelivery(float idealContactTimeSec, bool stumpsThreatened = true)
        {
            EnsureRng();
            _idealContactTimeSec = idealContactTimeSec;
            _stumpsThreatened = stumpsThreatened;
            _state = DeliveryState.AwaitingSwing;

            Action<float, bool> handler = OnDeliveryStarted;
            if (handler != null) handler(idealContactTimeSec, stumpsThreatened);
        }

        /// <summary>
        /// Resolves a swing using the current Time.time as the swing timestamp.
        /// </summary>
        public SwingResult Swing(ShotType shotType)
        {
            return Swing(Time.time, shotType);
        }

        /// <summary>
        /// Resolves a swing at an explicit game time in seconds.
        /// The timing error is (swingTimeSec - idealContactTimeSec) * 1000 ms.
        /// </summary>
        public SwingResult Swing(float swingTimeSec, ShotType shotType)
        {
            if (_state != DeliveryState.AwaitingSwing)
            {
                return new SwingResult { resolved = false };
            }

            float errorMs = (swingTimeSec - _idealContactTimeSec) * 1000f;
            ShotTimingGrade grade = GradeFor(errorMs, tuning.perfectWindowMs, tuning.goodWindowMs);
            SwingResult result = BuildResult(grade, shotType, errorMs, swingTimeSec);

            _state = DeliveryState.Idle;
            RecordStats(result);

            Action<SwingResult> handler = OnSwingResolved;
            if (handler != null) handler(result);

            return result;
        }

        /// <summary>
        /// Forces the current delivery to resolve as Missed at the given time.
        /// Safe to call even if the delivery was already resolved (returns resolved=false).
        /// </summary>
        public SwingResult ForceMiss(float timeSec)
        {
            if (_state != DeliveryState.AwaitingSwing)
            {
                return new SwingResult { resolved = false };
            }

            float errorMs = (timeSec - _idealContactTimeSec) * 1000f;
            SwingResult result = BuildResult(ShotTimingGrade.Missed, ShotType.Defensive, errorMs, timeSec);

            _state = DeliveryState.Idle;
            RecordStats(result);

            Action<SwingResult> handler = OnSwingResolved;
            if (handler != null) handler(result);

            return result;
        }

        /// <summary>Aborts the current delivery without scoring it.</summary>
        public void CancelDelivery()
        {
            _state = DeliveryState.Idle;
        }

        /// <summary>Clears innings statistics.</summary>
        public void ResetStats()
        {
            _ballsFaced = 0;
            _totalRuns = 0;
            _fours = 0;
            _sixes = 0;
            _wickets = 0;
            _perfectCount = 0;
            _goodCount = 0;
            _earlyCount = 0;
            _lateCount = 0;
            _missedCount = 0;
        }

        /// <summary>
        /// Grades a signed timing error in milliseconds.
        /// |error| &lt;= perfectWindowMs  -> Perfect
        /// |error| &lt;= goodWindowMs     -> Good
        /// error &lt; 0 (beyond Good)    -> Early
        /// error &gt; 0 (beyond Good)    -> Late
        /// </summary>
        public static ShotTimingGrade GradeFor(float errorMs, float perfectWindowMs, float goodWindowMs)
        {
            float abs = errorMs < 0f ? -errorMs : errorMs;
            if (abs <= perfectWindowMs) return ShotTimingGrade.Perfect;
            if (abs <= goodWindowMs) return ShotTimingGrade.Good;
            return errorMs < 0f ? ShotTimingGrade.Early : ShotTimingGrade.Late;
        }

        /// <summary>
        /// Convenience overload that grades against the default windows (Perfect +/-80 ms, Good +/-180 ms).
        /// </summary>
        public static ShotTimingGrade GradeFor(float errorMs)
        {
            return GradeFor(errorMs, 80f, 180f);
        }

        /// <summary>Returns the signed timing error in milliseconds for a swing at a given time.</summary>
        public static float SignedErrorMs(float swingTimeSec, float idealContactTimeSec)
        {
            return (swingTimeSec - idealContactTimeSec) * 1000f;
        }

        /// <summary>True when a swing at the given time would fall inside the Good window (i.e. not Early/Late).</summary>
        public bool IsSwingInGoodWindow(float swingTimeSec)
        {
            float errorMs = (swingTimeSec - _idealContactTimeSec) * 1000f;
            float abs = errorMs < 0f ? -errorMs : errorMs;
            return abs <= tuning.goodWindowMs;
        }

        private SwingResult BuildResult(ShotTimingGrade grade, ShotType shotType, float errorMs, float swingTimeSec)
        {
            SwingResult r = new SwingResult
            {
                grade = grade,
                shotType = shotType,
                timingErrorMs = errorMs,
                contactTimeSec = swingTimeSec,
                resolved = true
            };

            r.power01 = PowerForGrade(grade);

            if (grade == ShotTimingGrade.Missed)
            {
                r.directionDegrees = 0f;
                r.runs = 0;
                r.isBoundary = false;
                r.isSix = false;
                float missWicketChance = _stumpsThreatened
                    ? tuning.missedWicketChanceOnStumps
                    : tuning.missedWicketChanceOffStumps;
                r.isWicket = Roll(missWicketChance);
                return r;
            }

            float direction = BaseDirectionForShot(shotType);
            direction += (Rand01() - 0.5f) * 24f;
            r.directionDegrees = direction;

            int runs = 0;
            bool four = false;
            bool six = false;
            float wicketChance = 0f;

            switch (grade)
            {
                case ShotTimingGrade.Perfect:
                    wicketChance = tuning.perfectWicketChance;
                    if (shotType == ShotType.Lofted)
                    {
                        if (Roll(tuning.perfectSixChance + 0.14f)) six = true;
                        else if (Roll(tuning.perfectFourChance)) four = true;
                        else runs = RandRange(2, 4);
                    }
                    else
                    {
                        if (Roll(tuning.perfectSixChance * 0.5f)) six = true;
                        else if (Roll(tuning.perfectFourChance)) four = true;
                        else runs = RandRange(2, 4);
                    }
                    break;

                case ShotTimingGrade.Good:
                    wicketChance = tuning.goodWicketChance;
                    if (shotType == ShotType.Lofted && Roll(tuning.goodSixChance + 0.05f)) six = true;
                    else if (Roll(tuning.goodBoundaryChance)) four = true;
                    else runs = RandRange(1, 3);
                    break;

                case ShotTimingGrade.Early:
                    wicketChance = tuning.earlyWicketChance;
                    {
                        float p = Rand01();
                        if (p < 0.35f) runs = 0;
                        else if (p < 0.90f) runs = 1;
                        else runs = 2;
                    }
                    break;

                case ShotTimingGrade.Late:
                    wicketChance = tuning.lateWicketChance;
                    {
                        float p = Rand01();
                        if (p < 0.40f) runs = 0;
                        else if (p < 0.95f) runs = 1;
                        else runs = 2;
                    }
                    break;
            }

            if (shotType == ShotType.Defensive)
            {
                six = false;
                four = false;
                if (runs > 1) runs = 1;
                wicketChance *= 0.6f;
            }

            if (six)
            {
                runs = 6;
                four = false;
            }
            else if (four)
            {
                runs = 4;
            }

            bool wicket = Roll(wicketChance);
            if (wicket)
            {
                runs = 0;
                four = false;
                six = false;
            }

            r.runs = runs;
            r.isBoundary = four || six;
            r.isSix = six;
            r.isWicket = wicket;
            return r;
        }

        private void RecordStats(SwingResult r)
        {
            if (!r.resolved) return;

            _ballsFaced++;
            _totalRuns += r.runs;

            if (r.isSix) _sixes++;
            else if (r.isBoundary) _fours++;

            if (r.isWicket) _wickets++;

            switch (r.grade)
            {
                case ShotTimingGrade.Perfect: _perfectCount++; break;
                case ShotTimingGrade.Good: _goodCount++; break;
                case ShotTimingGrade.Early: _earlyCount++; break;
                case ShotTimingGrade.Late: _lateCount++; break;
                case ShotTimingGrade.Missed: _missedCount++; break;
            }
        }

        private static float PowerForGrade(ShotTimingGrade grade)
        {
            switch (grade)
            {
                case ShotTimingGrade.Perfect: return 0.95f;
                case ShotTimingGrade.Good: return 0.72f;
                case ShotTimingGrade.Early: return 0.50f;
                case ShotTimingGrade.Late: return 0.48f;
                default: return 0f;
            }
        }

        private static float BaseDirectionForShot(ShotType shotType)
        {
            switch (shotType)
            {
                case ShotType.Defensive: return 0f;
                case ShotType.StraightDrive: return 0f;
                case ShotType.CoverDrive: return 55f;
                case ShotType.Pull: return -65f;
                case ShotType.Cut: return 70f;
                case ShotType.Lofted: return 5f;
                case ShotType.Sweep: return -45f;
                default: return 0f;
            }
        }

        private void EnsureRng()
        {
            if (_rng != null) return;
            if (useDeterministicSeed)
            {
                _rng = new System.Random(deterministicSeed);
            }
            else
            {
                _rng = new System.Random(unchecked(Environment.TickCount * 397));
            }
        }

        private float Rand01()
        {
            EnsureRng();
            return (float)_rng.NextDouble();
        }

        private bool Roll(float probability)
        {
            if (probability <= 0f) return false;
            if (probability >= 1f) return true;
            return Rand01() < probability;
        }

        private int RandRange(int minInclusive, int maxExclusive)
        {
            EnsureRng();
            if (maxExclusive <= minInclusive) return minInclusive;
            return _rng.Next(minInclusive, maxExclusive);
        }
    }
}
