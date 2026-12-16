using UnityEngine;
using RealGroundCricket.MatchLogic;

namespace RealGroundCricket.Presentation
{
    /// <summary>
    /// Drives the visible cricket ball. Attach to the CricketBall GameObject created by
    /// <see cref="RealGroundCricket.Scene.SceneBootstrapper"/> (Sphere primitive, kinematic
    /// Rigidbody, no gravity — position is set directly each frame).
    ///
    /// Delivery flight (from <see cref="Bowling.OnDeliveryPlanGenerated"/>):
    ///   release (line offset X, y=1.9, z=+10.06)
    ///     --arc--> bounce (same X, y=0.05, z=+10.06 - bounceDistanceMeters)
    ///     --arc--> contact (same X, y=0.8, z=-9.5)
    ///   Arrives exactly at <c>plan.idealContactTimeSec</c>. Lateral movement is applied as a
    ///   growing X offset that reaches full <c>plan.lateralMovementDegrees</c> at contact.
    ///
    /// Post-contact (from <see cref="Batting.OnSwingResolved"/>):
    ///   - isWicket           : ball travels into the batting stumps (z=-10.06, y=0.4) and stops.
    ///   - runs > 0           : ball launches in the shot direction with a parabolic arc over
    ///                          <see cref="shotDurationSec"/> seconds; distance is scaled by
    ///                          power01^3 * 65 m (Perfect ~55 m, Good ~25 m, Early/Late ~8 m).
    ///                          Direction 0 = down the ground (-z), positive = off side (+x),
    ///                          negative = leg side (-x).
    ///   - runs == 0, no wicket: ball travels past the batter to the keeper (z=-11.5, y=0.5).
    ///
    /// Update() moves the ball only while <see cref="IsFlying"/> is true. A new delivery plan
    /// arriving while flying resets the ball to the new release point.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BallController : MonoBehaviour
    {
        // === Pitch geometry (must match SceneBootstrapper) ===
        private const float RELEASE_Z = 10.06f;
        private const float CONTACT_Z = -9.5f;
        private const float RELEASE_Y = 1.9f;
        private const float CONTACT_Y = 0.8f;
        private const float BOUNCE_Y = 0.05f;
        private const float STUMP_Z = -10.06f;
        private const float STUMP_Y = 0.4f;
        private const float KEEPER_Z = -11.5f;
        private const float KEEPER_Y = 0.5f;

        private const float TOTAL_FLIGHT_DIST = RELEASE_Z - CONTACT_Z; // 19.56 m
        private const float LATERAL_DEG_TO_METERS = 0.1f;
        private const float POST_CONTACT_SPEED = 10f;
        private const float WICKET_DURATION = 0.2f;
        private const float PAST_BATTER_DURATION = 0.4f;
        private const float SIX_DISTANCE_BASE = 65f;

        private enum FlightMode
        {
            Idle = 0,
            Delivery = 1,
            Wicket = 2,
            Shot = 3,
            PastBatter = 4
        }

        [Header("References")]
        [SerializeField] private Bowling bowling;
        [SerializeField] private Batting batting;
        [SerializeField] private MatchController matchController;

        [Header("Tuning")]
        [Tooltip("Total air time for a hit shot (six, four, or runs). Default 1.2 s.")]
        [SerializeField] private float shotDurationSec = 1.2f;

        private FlightMode _mode = FlightMode.Idle;
        private bool _isFlying;

        // Delivery flight state
        private float _releaseTime;
        private float _bounceTime;
        private float _contactTime;
        private Vector3 _releasePos;
        private Vector3 _bouncePos;
        private Vector3 _contactPos;
        private float _lateralMax;

        // Post-contact flight state
        private Vector3 _postStart;
        private Vector3 _postEnd;
        private float _postStartTime;
        private float _postDuration;
        private float _shotArcHeight;

        /// <summary>True while the ball is moving under the controller's drive.</summary>
        public bool IsFlying { get { return _isFlying; } }

        /// <summary>Current world-space position of the ball.</summary>
        public Vector3 BallPosition { get { return transform.position; } }

        private void Awake()
        {
            if (bowling == null) bowling = FindFirstObjectByType<Bowling>();
            if (batting == null) batting = FindFirstObjectByType<Batting>();
            if (matchController == null) matchController = FindFirstObjectByType<MatchController>();

            if (shotDurationSec <= 0f) shotDurationSec = 1.2f;
        }

        private void OnEnable()
        {
            if (bowling != null) bowling.OnDeliveryPlanGenerated += HandleDeliveryPlan;
            if (batting != null) batting.OnSwingResolved += HandleSwingResult;
        }

        private void OnDisable()
        {
            if (bowling != null) bowling.OnDeliveryPlanGenerated -= HandleDeliveryPlan;
            if (batting != null) batting.OnSwingResolved -= HandleSwingResult;
        }

        private void HandleDeliveryPlan(DeliveryPlan plan)
        {
            if (!plan.resolved) return;

            float lineX = LineOffset(plan.line);

            _releaseTime = plan.releaseTimeSec;
            _contactTime = plan.idealContactTimeSec;
            float flightDur = Mathf.Max(0.05f, _contactTime - _releaseTime);

            float bounceDist = Mathf.Clamp(plan.bounceDistanceMeters, 0f, TOTAL_FLIGHT_DIST);
            _bounceTime = _releaseTime + flightDur * (bounceDist / TOTAL_FLIGHT_DIST);

            _releasePos = new Vector3(lineX, RELEASE_Y, RELEASE_Z);
            _bouncePos = new Vector3(lineX, BOUNCE_Y, RELEASE_Z - bounceDist);
            _contactPos = new Vector3(lineX, CONTACT_Y, CONTACT_Z);

            _lateralMax = plan.lateralMovementDegrees * LATERAL_DEG_TO_METERS;

            _mode = FlightMode.Delivery;
            _isFlying = true;

            transform.position = _releasePos;
        }

        private void HandleSwingResult(SwingResult result)
        {
            if (!result.resolved) return;
            if (_mode != FlightMode.Delivery) return;

            Vector3 launchPos = transform.position;

            if (result.isWicket)
            {
                _postStart = launchPos;
                _postEnd = new Vector3(0f, STUMP_Y, STUMP_Z);
                _postStartTime = Time.time;
                _postDuration = WICKET_DURATION;
                _shotArcHeight = 0.25f;
                _mode = FlightMode.Wicket;
                _isFlying = true;
            }
            else if (result.runs > 0)
            {
                float angleRad = result.directionDegrees * Mathf.Deg2Rad;
                // direction 0 = -z (down the ground), +90 = +x (off side), -90 = -x (leg side).
                Vector3 shotDir = new Vector3(Mathf.Sin(angleRad), 0f, -Mathf.Cos(angleRad));

                float power = Mathf.Max(0.01f, result.power01);
                float distance = SIX_DISTANCE_BASE * Mathf.Pow(power, 3f);

                float elevationDeg = result.isSix ? 40f : (result.isBoundary ? 12f : 15f);
                float peak = Mathf.Max(0.5f, distance * Mathf.Tan(elevationDeg * Mathf.Deg2Rad) * 0.25f);

                _postStart = launchPos;
                _postEnd = launchPos + shotDir * distance;
                _postEnd.y = BOUNCE_Y;
                _postStartTime = Time.time;
                _postDuration = shotDurationSec;
                _shotArcHeight = peak;
                _mode = FlightMode.Shot;
                _isFlying = true;
            }
            else
            {
                _postStart = launchPos;
                _postEnd = new Vector3(0f, KEEPER_Y, KEEPER_Z);
                _postStartTime = Time.time;
                _postDuration = PAST_BATTER_DURATION;
                _shotArcHeight = 0.1f;
                _mode = FlightMode.PastBatter;
                _isFlying = true;
            }
        }

        private void Update()
        {
            if (!_isFlying) return;

            switch (_mode)
            {
                case FlightMode.Delivery: UpdateDelivery(); break;
                case FlightMode.Wicket: UpdateWicket(); break;
                case FlightMode.Shot: UpdateShot(); break;
                case FlightMode.PastBatter: UpdatePastBatter(); break;
                default: _isFlying = false; break;
            }
        }

        private void UpdateDelivery()
        {
            float t = Time.time;

            if (t < _releaseTime)
            {
                transform.position = _releasePos;
                return;
            }

            if (t < _contactTime)
            {
                float progress = Mathf.Clamp01((t - _releaseTime) / Mathf.Max(0.001f, _contactTime - _releaseTime));
                float lateralX = _lateralMax * progress;

                Vector3 pos;
                if (t < _bounceTime)
                {
                    float preFrac = Mathf.Clamp01((t - _releaseTime) / Mathf.Max(0.001f, _bounceTime - _releaseTime));
                    pos = Vector3.Lerp(_releasePos, _bouncePos, preFrac);
                    pos.y += Mathf.Sin(preFrac * Mathf.PI) * 0.25f;
                }
                else
                {
                    float postFrac = Mathf.Clamp01((t - _bounceTime) / Mathf.Max(0.001f, _contactTime - _bounceTime));
                    pos = Vector3.Lerp(_bouncePos, _contactPos, postFrac);
                    pos.y += Mathf.Sin(postFrac * Mathf.PI) * 0.15f;
                }

                pos.x += lateralX;
                transform.position = pos;
            }
            else
            {
                // Ball reached/passed contact without a swing result: continue toward the keeper.
                float overTime = t - _contactTime;
                Vector3 contactFinal = new Vector3(_contactPos.x + _lateralMax, _contactPos.y, _contactPos.z);
                Vector3 pos = contactFinal + Vector3.back * (overTime * POST_CONTACT_SPEED);

                if (pos.z < KEEPER_Z)
                {
                    pos.z = KEEPER_Z;
                    pos.y = KEEPER_Y;
                }

                transform.position = pos;
            }
        }

        private void UpdateWicket()
        {
            float progress = Mathf.Clamp01((Time.time - _postStartTime) / _postDuration);
            Vector3 pos = Vector3.Lerp(_postStart, _postEnd, progress);
            pos.y += Mathf.Sin(progress * Mathf.PI) * _shotArcHeight;
            transform.position = pos;

            if (progress >= 1f)
            {
                _isFlying = false;
                _mode = FlightMode.Idle;
            }
        }

        private void UpdateShot()
        {
            float progress = Mathf.Clamp01((Time.time - _postStartTime) / _postDuration);

            Vector3 startGround = new Vector3(_postStart.x, 0f, _postStart.z);
            Vector3 endGround = new Vector3(_postEnd.x, 0f, _postEnd.z);
            Vector3 horiz = Vector3.Lerp(startGround, endGround, progress);

            float y = Mathf.Lerp(_postStart.y, _postEnd.y, progress)
                    + Mathf.Sin(progress * Mathf.PI) * _shotArcHeight;

            transform.position = new Vector3(horiz.x, y, horiz.z);

            if (progress >= 1f)
            {
                _isFlying = false;
                _mode = FlightMode.Idle;
            }
        }

        private void UpdatePastBatter()
        {
            float progress = Mathf.Clamp01((Time.time - _postStartTime) / _postDuration);
            Vector3 pos = Vector3.Lerp(_postStart, _postEnd, progress);
            pos.y += Mathf.Sin(progress * Mathf.PI) * _shotArcHeight;
            transform.position = pos;

            if (progress >= 1f)
            {
                _isFlying = false;
                _mode = FlightMode.Idle;
            }
        }

        private static float LineOffset(Line line)
        {
            switch (line)
            {
                case Line.WideOff: return -1.2f;
                case Line.OutsideOff: return -0.7f;
                case Line.OffStump: return -0.25f;
                case Line.Stumps: return 0f;
                case Line.MiddleLeg: return 0.25f;
                case Line.WideLeg: return 0.8f;
                default: return 0f;
            }
        }
    }
}
