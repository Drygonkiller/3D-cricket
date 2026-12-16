using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using RealGroundCricket.MatchLogic;

namespace RealGroundCricket.Presentation
{
    /// <summary>
    /// On-screen HUD built entirely at runtime with TextMeshPro — no prefabs required.
    ///
    /// Elements:
    ///  1. Score bug (top-left, dark panel):
    ///       "{team} {runs}/{wickets} ({overs} ov)"
    ///       + "Target {N} — Need {M} off {B}" when in the chase
    ///       + "RR {x} • Req {y}"  (or just "RR {x}" in the first innings)
    ///  2. Big centre grade popup: "PERFECT!", "GOOD", "EARLY", "LATE", "MISSED"
    ///     with the run outcome underneath ("+4", "SIX!", "WICKET!", "DOT BALL"),
    ///     shown for <see cref="gradeHoldSec"/> then faded out.
    ///  3. Small bottom message line for match events (INNINGS BREAK, match result).
    ///
    /// Subscribes only to real events on MatchController (OnScoreChanged, OnPhaseChanged)
    /// and Batting (OnSwingResolved). Unsubscribes in OnDisable.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Hud : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MatchController controller;
        [SerializeField] private Batting batting;
        [SerializeField] private TMP_FontAsset fontAsset;

        [Header("Timing")]
        [Tooltip("Seconds the grade popup stays fully visible before fading.")]
        [SerializeField] private float gradeHoldSec = 0.8f;

        [Tooltip("Seconds the bottom message stays fully visible before fading.")]
        [SerializeField] private float messageHoldSec = 2.5f;

        [Tooltip("Fade-out duration in seconds.")]
        [SerializeField] private float fadeDurationSec = 0.3f;

        [Header("Style")]
        [SerializeField] private Color panelColor = new Color(0f, 0f, 0f, 0.55f);
        [SerializeField] private Color textColor = Color.white;
        [SerializeField] private Vector2 referenceResolution = new Vector2(1080f, 1920f);

        // UI references
        private TextMeshProUGUI _scoreText;
        private TextMeshProUGUI _gradeText;
        private CanvasGroup _gradeGroup;
        private TextMeshProUGUI _messageText;
        private CanvasGroup _messageGroup;

        private Coroutine _gradeFadeRoutine;
        private Coroutine _messageFadeRoutine;

        private void Awake()
        {
            if (controller == null) controller = FindFirstObjectByType<MatchController>();
            if (batting == null) batting = FindFirstObjectByType<Batting>();

            if (controller == null)
            {
                Debug.LogError("[Hud] No MatchController found in scene. HUD cannot update.");
            }

            BuildUI();
        }

        private void OnEnable()
        {
            if (controller != null)
            {
                controller.OnScoreChanged += HandleScoreChanged;
                controller.OnPhaseChanged += HandlePhaseChanged;
            }
            if (batting != null)
            {
                batting.OnSwingResolved += HandleSwingResolved;
            }
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.OnScoreChanged -= HandleScoreChanged;
                controller.OnPhaseChanged -= HandlePhaseChanged;
            }
            if (batting != null)
            {
                batting.OnSwingResolved -= HandleSwingResolved;
            }
        }

        private void Start()
        {
            if (controller != null)
            {
                RefreshScore(controller.CurrentInnings);
            }
        }

        private void BuildUI()
        {
            GameObject canvasGO = new GameObject("HudCanvas");
            canvasGO.transform.SetParent(transform, false);

            Canvas canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            BuildScoreBug(canvasGO.transform);
            BuildGradePopup(canvasGO.transform);
            BuildMessageLine(canvasGO.transform);
        }

        private void BuildScoreBug(Transform parent)
        {
            GameObject panel = new GameObject("ScoreBug");
            panel.transform.SetParent(parent, false);

            RectTransform rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(24f, -24f);
            rt.sizeDelta = new Vector2(0f, 0f);

            Image bg = panel.AddComponent<Image>();
            bg.color = panelColor;
            bg.raycastTarget = false;

            ContentSizeFitter fitter = panel.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(20, 20, 14, 14);
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            GameObject textGO = new GameObject("ScoreText");
            textGO.transform.SetParent(panel.transform, false);

            _scoreText = textGO.AddComponent<TextMeshProUGUI>();
            ConfigureText(_scoreText, 30f, 18f, 44f, false);
            _scoreText.alignment = TextAlignmentOptions.TopLeft;
        }

        private void BuildGradePopup(Transform parent)
        {
            GameObject gradeGO = new GameObject("GradePopup");
            gradeGO.transform.SetParent(parent, false);

            RectTransform rt = gradeGO.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 140f);
            rt.sizeDelta = new Vector2(900f, 320f);

            _gradeGroup = gradeGO.AddComponent<CanvasGroup>();
            _gradeGroup.alpha = 0f;
            _gradeGroup.interactable = false;
            _gradeGroup.blocksRaycasts = false;

            _gradeText = gradeGO.AddComponent<TextMeshProUGUI>();
            ConfigureText(_gradeText, 96f, 40f, 150f, true);
            _gradeText.alignment = TextAlignmentOptions.Center;
        }

        private void BuildMessageLine(Transform parent)
        {
            GameObject msgGO = new GameObject("MessageLine");
            msgGO.transform.SetParent(parent, false);

            RectTransform rt = msgGO.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 80f);
            rt.sizeDelta = new Vector2(1000f, 100f);

            _messageGroup = msgGO.AddComponent<CanvasGroup>();
            _messageGroup.alpha = 0f;
            _messageGroup.interactable = false;
            _messageGroup.blocksRaycasts = false;

            _messageText = msgGO.AddComponent<TextMeshProUGUI>();
            ConfigureText(_messageText, 48f, 24f, 80f, true);
            _messageText.alignment = TextAlignmentOptions.Center;
        }

        private void ConfigureText(TextMeshProUGUI text, float fontSize, float minSize, float maxSize, bool autoSize)
        {
            TMP_FontAsset font = GetFont();
            if (font != null) text.font = font;

            text.color = textColor;
            text.fontSize = fontSize;
            text.fontSizeMin = minSize;
            text.fontSizeMax = maxSize;
            text.fontStyle = FontStyles.Bold;
            text.raycastTarget = false;
            text.enableAutoSizing = autoSize;
            text.text = string.Empty;
        }

        private TMP_FontAsset GetFont()
        {
            if (fontAsset != null) return fontAsset;
            if (TMP_Settings.defaultFontAsset != null) return TMP_Settings.defaultFontAsset;
            return Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        }

        private void HandleScoreChanged(InningsScore score)
        {
            RefreshScore(score);
        }

        private void HandlePhaseChanged(MatchPhase phase)
        {
            switch (phase)
            {
                case MatchPhase.InningsBreak:
                    ShowMessage("INNINGS BREAK", messageHoldSec);
                    break;
                case MatchPhase.Completed:
                    ShowMessage(ComputeMatchResult(), messageHoldSec);
                    break;
            }

            if (controller != null)
            {
                RefreshScore(controller.CurrentInnings);
            }
        }

        private void HandleSwingResolved(SwingResult result)
        {
            if (!result.resolved) return;
            if (_gradeText == null || _gradeGroup == null) return;

            string gradeLabel = GradeLabel(result.grade);
            string subLabel = SubLabel(result);

            _gradeText.text = gradeLabel + "\n<size=55%>" + subLabel + "</size>";
            _gradeGroup.alpha = 1f;

            if (_gradeFadeRoutine != null) StopCoroutine(_gradeFadeRoutine);
            _gradeFadeRoutine = StartCoroutine(FadeRoutine(_gradeGroup, gradeHoldSec));
        }

        private void RefreshScore(InningsScore score)
        {
            if (_scoreText == null) return;

            string team = string.IsNullOrEmpty(score.battingTeam) ? "TEAM" : score.battingTeam;
            string text = team + " " + score.runs + "/" + score.wickets + " (" + score.OversDisplay + " ov)";

            float rr = 0f;
            if (score.ballsFaced > 0)
            {
                rr = (float)score.runs / (score.ballsFaced / 6.0f);
            }

            bool inSecondInnings = controller != null && controller.InningsIndex >= 1;
            if (inSecondInnings)
            {
                int target = controller.GetTargetRuns();
                int needed = controller.GetRunsNeededToWin();
                int ballsLeft = controller.GetBallsRemaining();

                text += "\nTarget " + target + " — Need " + needed + " off " + ballsLeft;

                float req = 0f;
                if (ballsLeft > 0)
                {
                    req = (float)needed / (ballsLeft / 6.0f);
                }
                text += "\nRR " + rr.ToString("0.00") + " • Req " + req.ToString("0.00");
            }
            else
            {
                text += "\nRR " + rr.ToString("0.00");
            }

            _scoreText.text = text;
        }

        private void ShowMessage(string text, float holdSec)
        {
            if (_messageText == null || _messageGroup == null) return;

            _messageText.text = text;
            _messageGroup.alpha = 1f;

            if (_messageFadeRoutine != null) StopCoroutine(_messageFadeRoutine);
            _messageFadeRoutine = StartCoroutine(FadeRoutine(_messageGroup, holdSec));
        }

        private IEnumerator FadeRoutine(CanvasGroup group, float holdSec)
        {
            yield return new WaitForSecondsRealtime(holdSec);

            float t = 0f;
            float start = group.alpha;
            float dur = Mathf.Max(0.01f, fadeDurationSec);

            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(start, 0f, Mathf.Clamp01(t / dur));
                yield return null;
            }
            group.alpha = 0f;
        }

        private static string GradeLabel(ShotTimingGrade grade)
        {
            switch (grade)
            {
                case ShotTimingGrade.Perfect: return "PERFECT!";
                case ShotTimingGrade.Good: return "GOOD";
                case ShotTimingGrade.Early: return "EARLY";
                case ShotTimingGrade.Late: return "LATE";
                case ShotTimingGrade.Missed: return "MISSED";
                default: return string.Empty;
            }
        }

        private static string SubLabel(SwingResult r)
        {
            if (r.isWicket) return "WICKET!";
            if (r.isSix) return "SIX!";
            if (r.isBoundary) return "+4";
            if (r.runs > 0) return "+" + r.runs;
            return "DOT BALL";
        }

        private string ComputeMatchResult()
        {
            if (controller == null) return "MATCH COMPLETE";

            InningsScore first = controller.FirstInnings;
            InningsScore second = controller.SecondInnings;

            if (second.runs > first.runs)
            {
                int wicketsLeft = Mathf.Max(0, controller.MaxWickets - second.wickets);
                string team = string.IsNullOrEmpty(second.battingTeam) ? "Chaser" : second.battingTeam;
                return "MATCH WON — " + team + " wins by " + wicketsLeft +
                       (wicketsLeft == 1 ? " wicket" : " wickets");
            }

            if (first.runs > second.runs)
            {
                int margin = first.runs - second.runs;
                string team = string.IsNullOrEmpty(first.battingTeam) ? "Defender" : first.battingTeam;
                return "MATCH WON — " + team + " wins by " + margin +
                       (margin == 1 ? " run" : " runs");
            }

            return "MATCH TIED";
        }
    }
}
