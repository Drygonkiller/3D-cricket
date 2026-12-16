using System;
using UnityEngine;

namespace RealGroundCricket.MatchLogic
{
    /// <summary>
    /// Top-level match state.
    /// </summary>
    public enum MatchPhase
    {
        NotStarted = 0,
        Batting = 1,
        InningsBreak = 2,
        Completed = 3
    }

    /// <summary>
    /// Score of a single innings. Tracks runs, wickets, balls faced, and boundaries.
    /// Overs are derived from the ball count so the display is always consistent.
    /// </summary>
    [Serializable]
    public struct InningsScore
    {
        public string battingTeam;
        public int runs;
        public int wickets;
        public int ballsFaced;
        public int fours;
        public int sixes;

        public int OversCompleted { get { return ballsFaced / 6; } }
        public int BallsInCurrentOver { get { return ballsFaced % 6; } }

        public string OversDisplay
        {
            get { return OversCompleted + "." + BallsInCurrentOver; }
        }

        public string ScoreDisplay
        {
            get { return runs + "/" + wickets; }
        }
    }

    /// <summary>
    /// Top-level match orchestrator. Wires <see cref="Bowling"/> and <see cref="Batting"/> together,
    /// tracks innings-level score, overs, and strike rotation, and drives the delivery loop:
    ///
    ///   run-up  -->  release plan  -->  batting timing  -->  score resolution
    ///           -->  over / innings transitions  -->  next ball
    ///
    /// A realistic 3D ball flight and shot animation should be driven by subscribing to
    /// <see cref="Bowling.OnDeliveryPlanGenerated"/> (release point, speed, lateral movement,
    /// bounce distance) and <see cref="OnBallResolved"/> (contact outcome, direction, power).
    /// This controller does not itself instantiate the ball — it only produces and consumes
    /// the plans and results, so the visual layer can live in a separate script.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MatchController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Bowling bowling;
        [SerializeField] private Batting batting;

        [Header("Match Configuration")]
        [SerializeField] private string homeTeamName = "Home XI";
        [SerializeField] private string awayTeamName = "Away XI";
        [SerializeField] private int maxOvers = 5;
        [SerializeField] private int maxWickets = 10;
        [SerializeField] private bool autoStartNextBall = true;
        [SerializeField] private float autoNextBallDelaySec = 2.0f;
        [SerializeField] private float inningsBreakDelaySec = 3.0f;

        [Header("Player Input")]
        [Tooltip("When enabled, this controller reads tap input for release and swing. Keep OFF: SwipeInput owns all input, otherwise every touch fires a straight-drive tap on press-down before a swipe can be recognised.")]
        [SerializeField] private bool handlePlayerInput = false;

        [Tooltip("Shot type submitted on a tap swing. Default StraightDrive.")]
        [SerializeField] private ShotType tapShotType = ShotType.StraightDrive;

        private MatchPhase _phase = MatchPhase.NotStarted;
        private int _inningsIndex = 0;
        private InningsScore _currentInnings;
        private InningsScore _firstInnings;
        private InningsScore _secondInnings;

        private DeliveryPlan _activeDelivery;
        private bool _awaitingRelease;
        private bool _awaitingSwing;
        private bool _ballAlreadyResolved;
        private float _nextBallAtSec = -1f;
        private float _secondInningsAtSec = -1f;

        private bool _strikeIndicator = true;

        private int _totalDeliveries;

        public event Action<MatchPhase> OnPhaseChanged;
        public event Action<InningsScore> OnScoreChanged;
        public event Action<SwingResult> OnBallResolved;
        public event Action<int> OnWicket;
        public event Action OnOverComplete;
        public event Action<InningsScore> OnInningsComplete;
        public event Action OnMatchComplete;

        public MatchPhase Phase { get { return _phase; } }
        public InningsScore CurrentInnings { get { return _currentInnings; } }
        public InningsScore FirstInnings { get { return _firstInnings; } }
        public InningsScore SecondInnings { get { return _secondInnings; } }
        public int InningsIndex { get { return _inningsIndex; } }
        public int MaxOvers { get { return maxOvers; } }
        public int MaxWickets { get { return maxWickets; } }
        public Bowling BowlingRef { get { return bowling; } }
        public Batting BattingRef { get { return batting; } }
        public bool IsAwaitingRelease { get { return _awaitingRelease; } }
        public bool IsAwaitingSwing { get { return _awaitingSwing; } }
        public DeliveryPlan ActiveDelivery { get { return _activeDelivery; } }
        public int TotalDeliveries { get { return _totalDeliveries; } }
        public bool StrikeIndicator { get { return _strikeIndicator; } }

        private void Awake()
        {
            if (bowling == null) bowling = FindFirstObjectByType<Bowling>();
            if (batting == null) batting = FindFirstObjectByType<Batting>();

            if (bowling == null)
            {
                Debug.LogError("[MatchController] No Bowling component found in scene.");
            }
            if (batting == null)
            {
                Debug.LogError("[MatchController] No Batting component found in scene.");
            }

            if (maxOvers <= 0) maxOvers = 5;
            if (maxWickets <= 0) maxWickets = 10;
            if (autoNextBallDelaySec < 0f) autoNextBallDelaySec = 0f;
        }

        private void OnEnable()
        {
            if (bowling != null)
            {
                bowling.OnRunUpStarted += HandleRunUpStarted;
                bowling.OnDeliveryPlanGenerated += HandleDeliveryPlanGenerated;
                bowling.OnRunUpCancelled += HandleRunUpCancelled;
            }
            if (batting != null)
            {
                batting.OnSwingResolved += HandleSwingResolved;
            }
        }

        private void OnDisable()
        {
            if (bowling != null)
            {
                bowling.OnRunUpStarted -= HandleRunUpStarted;
                bowling.OnDeliveryPlanGenerated -= HandleDeliveryPlanGenerated;
                bowling.OnRunUpCancelled -= HandleRunUpCancelled;
            }
            if (batting != null)
            {
                batting.OnSwingResolved -= HandleSwingResolved;
            }
        }

        private void Update()
        {
            // First innings done: start the chase automatically after a short break.
            if (_phase == MatchPhase.InningsBreak && _secondInningsAtSec > 0f && Time.time >= _secondInningsAtSec)
            {
                _secondInningsAtSec = -1f;
                StartSecondInnings();
                return;
            }

            if (_phase != MatchPhase.Batting) return;

            if (_nextBallAtSec > 0f && Time.time >= _nextBallAtSec)
            {
                _nextBallAtSec = -1f;
                if (autoStartNextBall && CanDeliverNextBall())
                {
                    RequestNextBall();
                }
            }

            if (handlePlayerInput)
            {
                bool tapped = Input.GetMouseButtonDown(0);
                if (!tapped) return;

                if (_awaitingRelease)
                {
                    RequestRelease();
                }
                else if (_awaitingSwing)
                {
                    RequestSwing(tapShotType);
                }
            }
        }

        /// <summary>Starts the first innings. Schedules the first ball if autoStartNextBall is set.</summary>
        public void StartMatch()
        {
            _inningsIndex = 0;
            _firstInnings = new InningsScore { battingTeam = homeTeamName };
            _secondInnings = new InningsScore { battingTeam = awayTeamName };
            _currentInnings = _firstInnings;
            _totalDeliveries = 0;
            _activeDelivery = default;
            _awaitingRelease = false;
            _awaitingSwing = false;
            _ballAlreadyResolved = false;
            _nextBallAtSec = -1f;
            _secondInningsAtSec = -1f;
            _strikeIndicator = true;

            SetPhase(MatchPhase.Batting);
            FireScoreChanged();

            if (autoStartNextBall)
            {
                _nextBallAtSec = Time.time + autoNextBallDelaySec;
            }
        }

        /// <summary>Starts the second innings once the first innings has finished.</summary>
        public void StartSecondInnings()
        {
            if (_phase != MatchPhase.InningsBreak) return;

            _inningsIndex = 1;
            _currentInnings = new InningsScore { battingTeam = awayTeamName };
            _activeDelivery = default;
            _awaitingRelease = false;
            _awaitingSwing = false;
            _ballAlreadyResolved = false;
            _nextBallAtSec = -1f;
            _secondInningsAtSec = -1f;
            _strikeIndicator = true;

            SetPhase(MatchPhase.Batting);
            FireScoreChanged();

            if (autoStartNextBall)
            {
                _nextBallAtSec = Time.time + autoNextBallDelaySec;
            }
        }

        /// <summary>True when the match is in a state that can accept the next delivery.</summary>
        public bool CanDeliverNextBall()
        {
            if (_phase != MatchPhase.Batting) return false;
            if (_currentInnings.wickets >= maxWickets) return false;
            if (_currentInnings.ballsFaced >= maxOvers * 6) return false;
            if (_awaitingRelease || _awaitingSwing) return false;
            if (bowling == null) return false;
            return true;
        }

        /// <summary>
        /// Configures the bowler for the next ball and starts the run-up.
        /// The delivery plan is delivered asynchronously through Bowling.OnDeliveryPlanGenerated.
        /// </summary>
        public void RequestNextBall()
        {
            if (!CanDeliverNextBall()) return;

            BowlStyle style = PickBowlStyle();
            Line line = (Line)UnityEngine.Random.Range(0, 6);
            Length length = (Length)UnityEngine.Random.Range(0, 5);

            bowling.Configure(style, line, length);

            _awaitingRelease = true;
            _awaitingSwing = false;
            _ballAlreadyResolved = false;
            _activeDelivery = default;

            bowling.StartRunUp();
        }

        /// <summary>Releases the ball at the current game time (player tap-to-release).</summary>
        public void RequestRelease()
        {
            if (!_awaitingRelease) return;
            if (bowling == null) return;
            bowling.Release();
        }

        /// <summary>Submits a swing at the current game time (player tap-to-swing).</summary>
        public void RequestSwing(ShotType shotType)
        {
            if (!_awaitingSwing) return;
            if (_ballAlreadyResolved) return;
            if (batting == null) return;

            batting.Swing(Time.time, shotType);
        }

        private BowlStyle PickBowlStyle()
        {
            int ballInOver = _currentInnings.ballsFaced % 6;
            switch (ballInOver)
            {
                case 0: return BowlStyle.FastMedium;
                case 1: return BowlStyle.FastMedium;
                case 2: return BowlStyle.OffSpin;
                case 3: return BowlStyle.OffSpin;
                case 4: return BowlStyle.Fast;
                case 5: return BowlStyle.Fast;
                default: return BowlStyle.FastMedium;
            }
        }

        private void HandleRunUpStarted(float idealReleaseTime)
        {
            _awaitingRelease = true;
        }

        private void HandleRunUpCancelled()
        {
            _awaitingRelease = false;
        }

        private void HandleDeliveryPlanGenerated(DeliveryPlan plan)
        {
            if (!plan.resolved) return;

            _awaitingRelease = false;
            _activeDelivery = plan;

            if (batting != null)
            {
                _awaitingSwing = true;
                batting.BeginDelivery(plan.idealContactTimeSec, plan.stumpsThreatened);
            }
            else
            {
                ResolveBall(new SwingResult
                {
                    resolved = true,
                    grade = ShotTimingGrade.Missed,
                    shotType = ShotType.Defensive,
                    runs = 0,
                    contactTimeSec = plan.idealContactTimeSec
                });
            }
        }

        private void HandleSwingResolved(SwingResult result)
        {
            if (_ballAlreadyResolved) return;
            ResolveBall(result);
        }

        private void ResolveBall(SwingResult result)
        {
            if (_ballAlreadyResolved) return;
            _ballAlreadyResolved = true;
            _awaitingSwing = false;
            _awaitingRelease = false;

            _totalDeliveries++;
            _currentInnings.ballsFaced++;

            if (result.isWicket)
            {
                _currentInnings.wickets++;
                OnWicket?.Invoke(_currentInnings.wickets);
            }
            else
            {
                _currentInnings.runs += result.runs;
                if (result.isSix) _currentInnings.sixes++;
                else if (result.isBoundary) _currentInnings.fours++;
            }

            FireScoreChanged();
            OnBallResolved?.Invoke(result);

            int ballInOver = _currentInnings.ballsFaced % 6;
            bool overComplete = ballInOver == 0;
            bool oddRuns = !result.isWicket && (result.runs % 2) == 1;

            if (overComplete)
            {
                OnOverComplete?.Invoke();
            }

            if (overComplete) _strikeIndicator = !_strikeIndicator;
            if (oddRuns) _strikeIndicator = !_strikeIndicator;

            if (_currentInnings.wickets >= maxWickets ||
                _currentInnings.ballsFaced >= maxOvers * 6)
            {
                CompleteInnings();
                return;
            }

            // Chasing side passes the target: the match ends at once, mid-over.
            if (_inningsIndex == 1 && _currentInnings.runs > _firstInnings.runs)
            {
                CompleteInnings();
                return;
            }

            if (autoStartNextBall)
            {
                _nextBallAtSec = Time.time + autoNextBallDelaySec;
            }
        }

        private void CompleteInnings()
        {
            if (_inningsIndex == 0)
            {
                _firstInnings = _currentInnings;
                OnInningsComplete?.Invoke(_firstInnings);
                SetPhase(MatchPhase.InningsBreak);
                _secondInningsAtSec = Time.time + inningsBreakDelaySec;
            }
            else
            {
                _secondInnings = _currentInnings;
                OnInningsComplete?.Invoke(_secondInnings);
                SetPhase(MatchPhase.Completed);
                OnMatchComplete?.Invoke();
            }
        }

        private void SetPhase(MatchPhase phase)
        {
            if (_phase == phase) return;
            _phase = phase;
            OnPhaseChanged?.Invoke(phase);
        }

        private void FireScoreChanged()
        {
            OnScoreChanged?.Invoke(_currentInnings);
        }

        public string GetScoreSummary()
        {
            return _currentInnings.battingTeam + " " + _currentInnings.ScoreDisplay +
                   " (" + _currentInnings.OversDisplay + "/" + maxOvers + ")";
        }

        /// <summary>Runs required to win for the chasing side, or -1 during the first innings.</summary>
        public int GetTargetRuns()
        {
            if (_inningsIndex == 0) return -1;
            return _firstInnings.runs + 1;
        }

        /// <summary>Runs still required by the chasing side, clamped to 0.</summary>
        public int GetRunsNeededToWin()
        {
            if (_inningsIndex == 0) return -1;
            int target = _firstInnings.runs + 1;
            int needed = target - _currentInnings.runs;
            return needed < 0 ? 0 : needed;
        }

        /// <summary>Balls remaining in the innings.</summary>
        public int GetBallsRemaining()
        {
            int total = maxOvers * 6;
            int remaining = total - _currentInnings.ballsFaced;
            return remaining < 0 ? 0 : remaining;
        }

        public bool IsSecondInningsChasing()
        {
            if (_inningsIndex == 0) return false;
            return _currentInnings.runs < (_firstInnings.runs + 1);
        }
    }
}
