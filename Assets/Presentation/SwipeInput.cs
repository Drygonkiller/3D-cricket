using UnityEngine;
using RealGroundCricket.MatchLogic;

namespace RealGroundCricket.Presentation
{
    /// <summary>
    /// Reads swipe and tap input from touch on Android and mouse in the Editor, and translates
    /// it into <see cref="MatchController"/> calls.
    ///
    /// Rules:
    /// - Tap : duration < <see cref="tapMaxTimeSec"/> AND movement < <see cref="tapMaxMovePx"/> pixels.
    ///
    ///         If <see cref="MatchController.IsAwaitingRelease"/> -> RequestRelease().
    ///
    ///         Else if <see cref="MatchController.IsAwaitingSwing"/> -> RequestSwing(ShotType.Defensive).
    ///
    /// - Swipe: movement >= <see cref="swipeMinPx"/> pixels. Only acts while IsAwaitingSwing is true.
    ///
    ///         Direction maps to a shot (dominant axis wins):
    ///
    ///             up    -> Lofted
    ///             left  -> Cut
    ///             right -> Pull
    ///             down  -> StraightDrive
    ///
    /// - Input is ignored whenever neither IsAwaitingRelease nor IsAwaitingSwing is true.
    ///
    /// Screen coordinates follow Unity's convention: +x is right, +y is up.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SwipeInput : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("MatchController in the scene. Auto-found in Awake if left unassigned.")]
        [SerializeField] private MatchController controller;

        [Header("Thresholds")]
        [Tooltip("A press shorter than this (seconds) can be a tap.")]
        [SerializeField] private float tapMaxTimeSec = 0.3f;

        [Tooltip("A press that moves less than this many pixels can be a tap.")]
        [SerializeField] private float tapMaxMovePx = 20f;

        [Tooltip("A press that moves at least this many pixels is treated as a swipe.")]
        [SerializeField] private float swipeMinPx = 40f;

        private Vector2 _pressPos;
        private float _pressTime;
        private bool _isPressed;
        private bool _useTouch;

        /// <summary>Tap max duration in seconds.</summary>
        public float TapMaxTimeSec
        {
            get { return tapMaxTimeSec; }
            set { tapMaxTimeSec = value; }
        }

        /// <summary>Tap max movement in pixels.</summary>
        public float TapMaxMovePx
        {
            get { return tapMaxMovePx; }
            set { tapMaxMovePx = value; }
        }

        /// <summary>Swipe minimum movement in pixels.</summary>
        public float SwipeMinPx
        {
            get { return swipeMinPx; }
            set { swipeMinPx = value; }
        }

        /// <summary>True between a press and its release.</summary>
        public bool IsPressed { get { return _isPressed; } }

        private void Awake()
        {
            if (controller == null)
            {
                controller = FindFirstObjectByType<MatchController>();
            }

            if (controller == null)
            {
                Debug.LogError("[SwipeInput] No MatchController found in scene. Input will be ignored.");
            }

            // Use real touch APIs on mobile, mouse APIs in the Editor (and on desktop builds).
            _useTouch = Input.touchSupported && (
                Application.platform == RuntimePlatform.Android ||
                Application.platform == RuntimePlatform.IPhonePlayer);
        }

        private void Update()
        {
            if (controller == null) return;

            if (_useTouch)
            {
                HandleTouch();
            }
            else
            {
                HandleMouse();
            }
        }

        private void HandleTouch()
        {
            if (Input.touchCount == 0) return;

            Touch touch = Input.GetTouch(0);
            if (touch.phase == TouchPhase.Began)
            {
                BeginPress(touch.position);
            }
            else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                ResolvePress(touch.position);
            }
        }

        private void HandleMouse()
        {
            if (Input.GetMouseButtonDown(0))
            {
                Vector3 mp = Input.mousePosition;
                BeginPress(new Vector2(mp.x, mp.y));
            }
            else if (Input.GetMouseButtonUp(0))
            {
                Vector3 mp = Input.mousePosition;
                ResolvePress(new Vector2(mp.x, mp.y));
            }
        }

        private void BeginPress(Vector2 pos)
        {
            _pressPos = pos;
            _pressTime = Time.unscaledTime;
            _isPressed = true;
        }

        private void ResolvePress(Vector2 endPos)
        {
            if (!_isPressed) return;
            _isPressed = false;

            float duration = Time.unscaledTime - _pressTime;
            float dx = endPos.x - _pressPos.x;
            float dy = endPos.y - _pressPos.y;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);

            bool isTap = duration < tapMaxTimeSec && dist < tapMaxMovePx;
            bool isSwipe = dist >= swipeMinPx;

            if (isTap)
            {
                if (controller.IsAwaitingRelease)
                {
                    controller.RequestRelease();
                }
                else if (controller.IsAwaitingSwing)
                {
                    controller.RequestSwing(ShotType.Defensive);
                }
            }
            else if (isSwipe)
            {
                if (controller.IsAwaitingSwing)
                {
                    ShotType shot = MapSwipeToShot(dx, dy);
                    controller.RequestSwing(shot);
                }
            }
        }

        private static ShotType MapSwipeToShot(float dx, float dy)
        {
            // Dominant axis determines the shot.
            if (Mathf.Abs(dy) >= Mathf.Abs(dx))
            {
                return dy >= 0f ? ShotType.Lofted : ShotType.StraightDrive;
            }
            else
            {
                return dx >= 0f ? ShotType.Pull : ShotType.Cut;
            }
        }
    }
}
