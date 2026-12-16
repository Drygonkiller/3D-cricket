using System;
using UnityEngine;

namespace RealGroundCricket.MatchLogic
{
    /// <summary>
    /// The bowling style of the bowler. Style drives run-up duration, speed range
    /// and how much lateral movement (swing / spin) the delivery carries.
    /// </summary>
    public enum BowlStyle
    {
        Fast = 0,
        FastMedium = 1,
        Medium = 2,
        OffSpin = 3,
        LegSpin = 4
    }

    /// <summary>
    /// The line the bowler is aiming at, ordered from widest off side to widest leg side.
    /// </summary>
    public enum Line
    {
        WideOff = 0,
        OutsideOff = 1,
        OffStump = 2,
        Stumps = 3,
        MiddleLeg = 4,
        WideLeg = 5
    }

    /// <summary>
    /// The length the bowler is aiming at, ordered from fullest to shortest.
    /// Drives where the ball bounces relative to the batter.
    /// </summary>
    public enum Length
    {
        Yorker = 0,
        Full = 1,
        Good = 2,
        Short = 3,
        Bouncer = 4
    }

    /// <summary>
    /// Accuracy of the bowler's release. Uses the same 80 ms / 180 ms timing windows
    /// as the batting system so the two systems feel consistent.
    /// </summary>
    public enum ReleaseGrade
    {
        Perfect = 0,
        Good = 1,
        SlightlyOff = 2,
        Poor = 3
    }

    /// <summary>
    /// Tunable values for the bowling system. Defaults encode realistic cricket rules:
    /// Perfect +/-80 ms, Good +/-180 ms, SlightlyOff +/-400 ms, otherwise Poor.
    /// </summary>
    [Serializable]
    public struct BowlingTuning
    {
        [Tooltip("Half-width of the Perfect release window in milliseconds. Default 80 ms.")]
        public float perfectWindowMs;

        [Tooltip("Half-width of the Good release window in milliseconds. Default 180 ms.")]
        public float goodWindowMs;

        [Tooltip("Half-width of the SlightlyOff release window in milliseconds. Default 400 ms.")]
        public float slightlyOffWindowMs;

        [Tooltip("Run-up duration in seconds for a Fast bowler.")]
        public float fastRunUpSec;

        [Tooltip("Run-up duration in seconds for a FastMedium bowler.")]
        public float fastMediumRunUpSec;

        [Tooltip("Run-up duration in seconds for a Medium bowler.")]
        public float mediumRunUpSec;

        [Tooltip("Run-up duration in seconds for a spin bowler.")]
        public float spinRunUpSec;

        [Tooltip("Fraction of the run-up at which the ideal release occurs. Default 0.85.")]
        public float releaseFraction;

        [Tooltip("Minimum Fast bowler speed in km/h.")]
        public float fastMinKmh;

        [Tooltip("Maximum Fast bowler speed in km/h.")]
        public float fastMaxKmh;

        [Tooltip("Minimum FastMedium bowler speed in km/h.")]
        public float fastMediumMinKmh;

        [Tooltip("Maximum FastMedium bowler speed in km/h.")]
        public float fastMediumMaxKmh;

        [Tooltip("Minimum Medium bowler speed in km/h.")]
        public float mediumMinKmh;

        [Tooltip("Maximum Medium bowler speed in km/h.")]
        public float mediumMaxKmh;

        [Tooltip("Minimum spin bowler speed in km/h.")]
        public float spinMinKmh;

        [Tooltip("Maximum spin bowler speed in km/h.")]
        public float spinMaxKmh;

        [Tooltip("Chance a Good release shifts the aimed line or length by one step.")]
        public float goodJitter;

        [Tooltip("Chance a SlightlyOff release shifts the aimed line or length by one step.")]
        public float slightlyOffJitter;

        [Tooltip("Chance a Poor release shifts the aimed line or length by one step.")]
        public float poorJitter;

        [Tooltip("Distance in metres from the bowler's release point to the batter's contact point.")]
        public float releaseToBatterMeters;

        [Tooltip("How much the ball slows after pitching. 1 = no slowdown, 0.8 = 20% slower.")]
        public float postBounceSpeedFactor;

        [Tooltip("Maximum lateral movement in degrees for a Perfect spin delivery.")]
        public float perfectSpinDegrees;

        [Tooltip("Maximum lateral movement in degrees for a Perfect seam delivery.")]
        public float perfectSeamDegrees;

        /// <summary>
        /// Default tuning matching real cricket physics and the design rules.
        /// </summary>
        public static BowlingTuning Default()
        {
            return new BowlingTuning
            {
                perfectWindowMs = 80f,
                goodWindowMs = 180f,
                slightlyOffWindowMs = 400f,

                fastRunUpSec = 1.50f,
                fastMediumRunUpSec = 1.30f,
                mediumRunUpSec = 1.10f,
                spinRunUpSec = 0.95f,

                releaseFraction = 0.85f,

                fastMinKmh = 130f,
                fastMaxKmh = 145f,
                fastMediumMinKmh = 115f,
                fastMediumMaxKmh = 130f,
                mediumMinKmh = 100f,
                mediumMaxKmh = 115f,
                spinMinKmh = 75f,
                spinMaxKmh = 95f,

                goodJitter = 0.10f,
                slightlyOffJitter = 0.35f,
                poorJitter = 0.70f,

                releaseToBatterMeters = 20f,
                postBounceSpeedFactor = 0.85f,

                perfectSpinDegrees = 12f,
                perfectSeamDegrees = 6f
            };
        }
    }

    /// <summary>
    /// The result of one bowling release. Consumed by the match controller to spawn the ball
    /// and by the batting system as the ideal contact time for the batter.
    /// </summary>
    [Serializable]
    public struct DeliveryPlan
    {
        public BowlStyle style;
        public Line line;
        public Length length;
        public ReleaseGrade releaseGrade;

        public float speedKmh;
        public float bounceDistanceMeters;
        public float releaseTimeSec;
        public float idealContactTimeSec;

        public bool stumpsThreatened;
        public float lateralMovementDegrees;

        /// <summary>False when the plan was produced outside an active run-up.</summary>
        public bool resolved;
    }

    /// <summary>
    /// Bowling system. Runs the bowler's run-up, accepts a release input (or auto-releases
    /// for AI / when the player does not input), grades the release timing using the exact
    /// 80 ms / 180 ms windows and produces a <see cref="DeliveryPlan"/> describing the delivery
    /// for the match controller and the batting system.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Bowling : MonoBehaviour
    {
        private enum RunUpState
        {
            Idle = 0,
            Running = 1
        }

        [Header("Tuning")]
        [SerializeField] private BowlingTuning tuning = BowlingTuning.Default();

        [Header("Auto-release")]
        [Tooltip("When enabled, an active run-up auto-releases at the ideal point if the player does not tap.")]
        [SerializeField] private bool autoRelease = true;

        [Tooltip("When auto-releasing, the release grade applied to the auto-release.")]
        [SerializeField] private ReleaseGrade autoReleaseGrade = ReleaseGrade.Good;

        [Header("Randomness")]
        [SerializeField] private bool useDeterministicSeed = false;
        [SerializeField] private int deterministicSeed = 54321;

        private BowlStyle _selectedStyle = BowlStyle.FastMedium;
        private Line _selectedLine = Line.OffStump;
        private Length _selectedLength = Length.Good;

        private RunUpState _state = RunUpState.Idle;
        private float _runUpStartTime;
        private float _runUpDuration;
        private float _idealReleaseOffsetSec;

        private System.Random _rng;

        private int _deliveriesBowled;
        private int _perfectReleases;
        private int _goodReleases;
        private int _slightlyOffReleases;
        private int _poorReleases;

        /// <summary>Fired when a run-up begins. Args: ideal release time (s).</summary>
        public event Action<float> OnRunUpStarted;

        /// <summary>Fired when a run-up is resolved, whether by input or auto-release.</summary>
        public event Action<DeliveryPlan> OnDeliveryPlanGenerated;

        /// <summary>Fired when the run-up is cancelled without producing a plan.</summary>
        public event Action OnRunUpCancelled;

        public BowlingTuning Tuning
        {
            get { return tuning; }
            set { tuning = value; }
        }

        public BowlStyle SelectedStyle
        {
            get { return _selectedStyle; }
        }

        public Line SelectedLine
        {
            get { return _selectedLine; }
        }

        public Length SelectedLength
        {
            get { return _selectedLength; }
        }

        public bool IsRunUpActive { get { return _state == RunUpState.Running; } }
        public float RunUpDurationSec { get { return _runUpDuration; } }
        public float IdealReleaseTimeSec { get { return _runUpStartTime + _idealReleaseOffsetSec; } }

        /// <summary>Progress through the run-up in 0..1. Values above 1 mean the run-up is over.</summary>
        public float RunUpProgress01
        {
            get
            {
                if (_runUpDuration <= 0f) return 0f;
                return Mathf.Clamp01((Time.time - _runUpStartTime) / _runUpDuration);
            }
        }

        /// <summary>The ideal release progress in 0..1 (the centre of the Perfect window on the meter).</summary>
        public float IdealReleaseProgress01
        {
            get { return tuning.releaseFraction; }
        }

        public int DeliveriesBowled { get { return _deliveriesBowled; } }
        public int PerfectReleases { get { return _perfectReleases; } }
        public int GoodReleases { get { return _goodReleases; } }
        public int SlightlyOffReleases { get { return _slightlyOffReleases; } }
        public int PoorReleases { get { return _poorReleases; } }

        private void Awake()
        {
            if (tuning.perfectWindowMs <= 0f || tuning.goodWindowMs <= 0f ||
                tuning.slightlyOffWindowMs <= 0f || tuning.releaseToBatterMeters <= 0f)
            {
                tuning = BowlingTuning.Default();
            }
            EnsureRng();
        }

        private void Update()
        {
            if (!autoRelease) return;
            if (_state != RunUpState.Running) return;

            float idealTime = _runUpStartTime + _idealReleaseOffsetSec;
            if (Time.time >= idealTime)
            {
                Deliver(idealTime, autoReleaseGrade);
            }
        }

        /// <summary>
        /// Sets the delivery the bowler intends to bowl. May be called any time before release,
        /// including during the run-up.
        /// </summary>
        public void Configure(BowlStyle style, Line line, Length length)
        {
            _selectedStyle = style;
            _selectedLine = line;
            _selectedLength = length;
        }

        /// <summary>Begins a run-up. Any pending delivery state is discarded.</summary>
        public void StartRunUp()
        {
            EnsureRng();
            _runUpDuration = GetRunUpDuration(_selectedStyle);
            _runUpStartTime = Time.time;
            _idealReleaseOffsetSec = _runUpDuration * tuning.releaseFraction;
            _state = RunUpState.Running;

            Action<float> handler = OnRunUpStarted;
            if (handler != null) handler(IdealReleaseTimeSec);
        }

        /// <summary>
        /// Releases the ball using the current game time.
        /// </summary>
        public DeliveryPlan Release()
        {
            return ReleaseAt(Time.time);
        }

        /// <summary>
        /// Releases the ball at an explicit game time in seconds.
        /// Timing error is (releaseTimeSec - idealReleaseTimeSec) * 1000 ms.
        /// </summary>
        public DeliveryPlan ReleaseAt(float releaseTimeSec)
        {
            if (_state != RunUpState.Running)
            {
                return new DeliveryPlan { resolved = false };
            }

            float errorMs = (releaseTimeSec - IdealReleaseTimeSec) * 1000f;
            ReleaseGrade grade = GradeRelease(errorMs);
            return Deliver(releaseTimeSec, grade, errorMs);
        }

        /// <summary>Aborts the current run-up without producing a plan.</summary>
        public void CancelRunUp()
        {
            if (_state != RunUpState.Running) return;
            _state = RunUpState.Idle;

            Action handler = OnRunUpCancelled;
            if (handler != null) handler();
        }

        /// <summary>Clears bowling statistics.</summary>
        public void ResetStats()
        {
            _deliveriesBowled = 0;
            _perfectReleases = 0;
            _goodReleases = 0;
            _slightlyOffReleases = 0;
            _poorReleases = 0;
        }

        /// <summary>
        /// Grades a signed release timing error in milliseconds against the bowling windows.
        /// |error| &lt;= perfectWindowMs     -> Perfect
        /// |error| &lt;= goodWindowMs        -> Good
        /// |error| &lt;= slightlyOffWindowMs -> SlightlyOff
        /// else                           -> Poor
        /// </summary>
        public ReleaseGrade GradeRelease(float errorMs)
        {
            float abs = errorMs < 0f ? -errorMs : errorMs;
            if (abs <= tuning.perfectWindowMs) return ReleaseGrade.Perfect;
            if (abs <= tuning.goodWindowMs) return ReleaseGrade.Good;
            if (abs <= tuning.slightlyOffWindowMs) return ReleaseGrade.SlightlyOff;
            return ReleaseGrade.Poor;
        }

        /// <summary>
        /// The release grade if the bowler released right now. Useful for UI feedback.
        /// Returns Poor when no run-up is active.
        /// </summary>
        public ReleaseGrade GetCurrentReleaseGrade()
        {
            if (_state != RunUpState.Running) return ReleaseGrade.Poor;
            return GradeRelease(GetCurrentReleaseErrorMs());
        }

        /// <summary>Signed release error in ms if the bowler released right now.</summary>
        public float GetCurrentReleaseErrorMs()
        {
            if (_state != RunUpState.Running) return 0f;
            return (Time.time - IdealReleaseTimeSec) * 1000f;
        }

        /// <summary>Fraction of the Perfect window used by the meter at the current time, 0..1.</summary>
        public float MeterInPerfectWindow01()
        {
            if (_state != RunUpState.Running) return 0f;
            float abs = Mathf.Abs(GetCurrentReleaseErrorMs());
            if (abs >= tuning.perfectWindowMs) return 0f;
            return 1f - (abs / tuning.perfectWindowMs);
        }

        private DeliveryPlan Deliver(float releaseTimeSec, ReleaseGrade grade)
        {
            float errorMs = (releaseTimeSec - IdealReleaseTimeSec) * 1000f;
            return Deliver(releaseTimeSec, grade, errorMs);
        }

        private DeliveryPlan Deliver(float releaseTimeSec, ReleaseGrade grade, float errorMs)
        {
            _state = RunUpState.Idle;

            float speedKmh = GetSpeedForStyle(_selectedStyle, grade);
            Line actualLine = ApplyLineJitter(_selectedLine, grade);
            Length actualLength = ApplyLengthJitter(_selectedLength, grade);
            float bounceDistance = GetBounceDistance(actualLength);
            float flightTime = CalculateFlightTime(speedKmh, bounceDistance);
            float lateralMovement = CalculateLateralMovement(_selectedStyle, grade);

            bool stumpsThreatened =
                (actualLine == Line.Stumps || actualLine == Line.OffStump || actualLine == Line.MiddleLeg) &&
                (actualLength == Length.Yorker || actualLength == Length.Full || actualLength == Length.Good);

            DeliveryPlan plan = new DeliveryPlan
            {
                style = _selectedStyle,
                line = actualLine,
                length = actualLength,
                releaseGrade = grade,
                speedKmh = speedKmh,
                bounceDistanceMeters = bounceDistance,
                releaseTimeSec = releaseTimeSec,
                idealContactTimeSec = releaseTimeSec + flightTime,
                stumpsThreatened = stumpsThreatened,
                lateralMovementDegrees = lateralMovement,
                resolved = true
            };

            RecordStats(grade);

            Action<DeliveryPlan> handler = OnDeliveryPlanGenerated;
            if (handler != null) handler(plan);

            return plan;
        }

        private void RecordStats(ReleaseGrade grade)
        {
            _deliveriesBowled++;
            switch (grade)
            {
                case ReleaseGrade.Perfect: _perfectReleases++; break;
                case ReleaseGrade.Good: _goodReleases++; break;
                case ReleaseGrade.SlightlyOff: _slightlyOffReleases++; break;
                case ReleaseGrade.Poor: _poorReleases++; break;
            }
        }

        private float GetRunUpDuration(BowlStyle style)
        {
            switch (style)
            {
                case BowlStyle.Fast: return tuning.fastRunUpSec;
                case BowlStyle.FastMedium: return tuning.fastMediumRunUpSec;
                case BowlStyle.Medium: return tuning.mediumRunUpSec;
                case BowlStyle.OffSpin: return tuning.spinRunUpSec;
                case BowlStyle.LegSpin: return tuning.spinRunUpSec;
                default: return tuning.mediumRunUpSec;
            }
        }

        private float GetSpeedForStyle(BowlStyle style, ReleaseGrade grade)
        {
            float min, max;
            switch (style)
            {
                case BowlStyle.Fast:
                    min = tuning.fastMinKmh;
                    max = tuning.fastMaxKmh;
                    break;
                case BowlStyle.FastMedium:
                    min = tuning.fastMediumMinKmh;
                    max = tuning.fastMediumMaxKmh;
                    break;
                case BowlStyle.Medium:
                    min = tuning.mediumMinKmh;
                    max = tuning.mediumMaxKmh;
                    break;
                case BowlStyle.OffSpin:
                case BowlStyle.LegSpin:
                    min = tuning.spinMinKmh;
                    max = tuning.spinMaxKmh;
                    break;
                default:
                    min = 100f;
                    max = 120f;
                    break;
            }

            float t;
            switch (grade)
            {
                case ReleaseGrade.Perfect:
                    t = 0.85f + Rand01() * 0.15f;
                    break;
                case ReleaseGrade.Good:
                    t = 0.55f + Rand01() * 0.25f;
                    break;
                case ReleaseGrade.SlightlyOff:
                    t = 0.25f + Rand01() * 0.25f;
                    break;
                case ReleaseGrade.Poor:
                    t = Rand01() * 0.25f;
                    break;
                default:
                    t = 0.5f;
                    break;
            }

            return Mathf.Lerp(min, max, t);
        }

        private Line ApplyLineJitter(Line target, ReleaseGrade grade)
        {
            float jitter = GetJitter(grade);
            if (jitter <= 0f) return target;
            if (!Roll(jitter)) return target;

            int shift = Roll(0.5f) ? 1 : -1;
            if (grade == ReleaseGrade.Poor && Roll(0.30f))
            {
                shift *= 2;
            }
            int newLine = Mathf.Clamp((int)target + shift, 0, 5);
            return (Line)newLine;
        }

        private Length ApplyLengthJitter(Length target, ReleaseGrade grade)
        {
            float jitter = GetJitter(grade);
            if (jitter <= 0f) return target;
            if (!Roll(jitter)) return target;

            int shift = Roll(0.5f) ? 1 : -1;
            if (grade == ReleaseGrade.Poor && Roll(0.30f))
            {
                shift *= 2;
            }
            int newLength = Mathf.Clamp((int)target + shift, 0, 4);
            return (Length)newLength;
        }

        private float GetJitter(ReleaseGrade grade)
        {
            switch (grade)
            {
                case ReleaseGrade.Perfect: return 0f;
                case ReleaseGrade.Good: return tuning.goodJitter;
                case ReleaseGrade.SlightlyOff: return tuning.slightlyOffJitter;
                case ReleaseGrade.Poor: return tuning.poorJitter;
                default: return 0f;
            }
        }

        private float GetBounceDistance(Length length)
        {
            switch (length)
            {
                case Length.Yorker: return 18f;
                case Length.Full: return 14f;
                case Length.Good: return 10f;
                case Length.Short: return 7f;
                case Length.Bouncer: return 4f;
                default: return 10f;
            }
        }

        private float CalculateFlightTime(float speedKmh, float bounceDistance)
        {
            float speedMs = Mathf.Max(1f, speedKmh / 3.6f);
            float total = tuning.releaseToBatterMeters;
            float preBounceDist = Mathf.Clamp(bounceDistance, 0f, total);
            float postBounceDist = Mathf.Max(0f, total - bounceDistance);
            float factor = Mathf.Max(0.5f, tuning.postBounceSpeedFactor);
            float pre = preBounceDist / speedMs;
            float post = postBounceDist / (speedMs * factor);
            return pre + post;
        }

        private float CalculateLateralMovement(BowlStyle style, ReleaseGrade grade)
        {
            bool isSpin = style == BowlStyle.OffSpin || style == BowlStyle.LegSpin;
            float baseDegrees = isSpin ? tuning.perfectSpinDegrees : tuning.perfectSeamDegrees;

            float factor;
            switch (grade)
            {
                case ReleaseGrade.Perfect: factor = 0.85f + Rand01() * 0.15f; break;
                case ReleaseGrade.Good: factor = 0.55f + Rand01() * 0.25f; break;
                case ReleaseGrade.SlightlyOff: factor = 0.25f + Rand01() * 0.25f; break;
                default: factor = Rand01() * 0.20f; break;
            }

            float signed = baseDegrees * factor * (Rand01() < 0.5f ? -1f : 1f);
            return signed;
        }

        private void EnsureRng()
        {
            if (_rng != null) return;
            _rng = useDeterministicSeed
                ? new System.Random(deterministicSeed)
                : new System.Random(unchecked(Environment.TickCount * 7919));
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
    }
}
