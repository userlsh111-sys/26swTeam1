using System.Collections;
using TMPro;
using UnityEngine;

// Gameplay HUD: song info, countdown, pose timer, hold progress, score and feedback.
// Listens to GameFlow.StateChanged / PoseJudged. The only per-frame work is reading
// RemainingSeconds and HoldProgress during Countdown/Judging, because GameFlow
// exposes those as continuously changing properties without events.
public class GameplayUIController : MonoBehaviour
{
    [Header("Game")]
    [SerializeField] private GameFlow gameFlow;
    [Tooltip("Shows the results panel when the song finishes. Optional.")]
    [SerializeField] private UIManager uiManager;
    [Tooltip("Used only if UIManager is not assigned.")]
    [SerializeField] private ResultsUI resultsFallback;

    [Header("Widgets")]
    [SerializeField] private ScoreUI scoreUI;
    [SerializeField] private FeedbackUI feedbackUI;

    [Header("Song info")]
    [SerializeField] private TMP_Text songInfoText;
    [SerializeField] private string artist = "RESCENE";
    [SerializeField] private string songTitle = "Pretty Girl";
    [SerializeField] private Color artistColor = new Color(1f, 0.43f, 0.78f);

    [Header("Countdown")]
    [SerializeField] private TMP_Text countdownText;
    [SerializeField] private Color[] countdownColors =
    { new Color(1f, 0.43f, 0.78f), new Color(0.85f, 0.45f, 1f), new Color(0.6f, 0.5f, 1f) };
    [SerializeField] private string firstStartLabel = "START!";
    [SerializeField] private string nextStartLabel = "GO!";
    [SerializeField] private string finishLabel = "FINISH!";
    [SerializeField, Min(0f)] private float resultsDelaySeconds = 1.2f;

    [Header("Pose panel")]
    [SerializeField] private GameObject posePanel;
    [SerializeField] private TMP_Text poseCounterText;
    [Tooltip("Off when the panel already shows a decorative POSE label next to the counter.")]
    [SerializeField] private bool counterIncludesPoseWord = true;
    [SerializeField] private TMP_Text poseNameText;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private RectTransform timerFill;
    [SerializeField] private UnityEngine.UI.Graphic timerFillGraphic;
    [SerializeField] private RectTransform holdFill;
    [SerializeField] private UnityEngine.UI.Graphic holdFillGraphic;
    [SerializeField] private TMP_Text holdPercentText;
    [SerializeField] private Color timerColor = new Color(1f, 0.43f, 0.78f);
    [SerializeField] private Color timerWarningColor = new Color(1f, 0.3f, 0.4f);
    [SerializeField, Min(0f)] private float timerWarningSeconds = 2f;
    [SerializeField] private Color holdColor = new Color(0.73f, 0.55f, 1f);
    [SerializeField] private Color holdCompleteColor = new Color(1f, 0.43f, 0.78f);

    [Header("Errors")]
    [SerializeField] private TMP_Text errorText;

    private bool subscribed;
    private int countdownDigit = -1;
    private float shownHold;
    private Coroutine countdownRoutine, resultsRoutine;

    private void Awake()
    {
        if (gameFlow == null)
        {
            gameFlow = FindAnyObjectByType<GameFlow>();
            if (gameFlow != null)
                Debug.LogWarning("GameplayUIController: GameFlow was not assigned; found one in the scene. Assign it in the Inspector.", this);
            else
                Debug.LogError("GameplayUIController: no GameFlow assigned or found.", this);
        }
        SetCountdownVisible(false);
        WriteSongInfo();
    }

    private void OnEnable()
    {
        Localization.Changed += OnLanguageChanged;
        Subscribe();
        Refresh();
    }

    private void OnDisable()
    {
        Localization.Changed -= OnLanguageChanged;
        Unsubscribe();
        StopAllCoroutines();
        countdownRoutine = resultsRoutine = null;
        SetCountdownVisible(false);
    }

    private void Subscribe()
    {
        if (subscribed || gameFlow == null) return;
        gameFlow.StateChanged += OnStateChanged;
        gameFlow.PoseJudged += OnPoseJudged;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        if (gameFlow != null)
        {
            gameFlow.StateChanged -= OnStateChanged;
            gameFlow.PoseJudged -= OnPoseJudged;
        }
        subscribed = false;
    }

    // Snap the HUD to the current game state without transition effects.
    private void Refresh()
    {
        WriteSongInfo();
        if (gameFlow == null) return;
        ApplyState(gameFlow.State, false);
    }

    private void OnStateChanged()
    {
        if (gameFlow != null) ApplyState(gameFlow.State, true);
    }

    private void OnPoseJudged(int poseIndex, PoseGrade grade, int awarded)
    {
        if (feedbackUI != null) feedbackUI.Show(grade, awarded);
        if (grade != PoseGrade.Miss) { shownHold = 1f; WriteHold(1f); }
    }

    private DanceGameState previousState = DanceGameState.Idle;

    private void ApplyState(DanceGameState state, bool transition)
    {
        DanceGameState from = previousState;
        previousState = state;
        WriteError();
        if (scoreUI != null)
            scoreUI.SetValues(gameFlow.Score, gameFlow.PerfectCount, gameFlow.GoodCount, gameFlow.MissCount, transition);

        bool showPose = state == DanceGameState.Countdown || state == DanceGameState.Judging || state == DanceGameState.Feedback;
        if (posePanel != null && posePanel.activeSelf != showPose) posePanel.SetActive(showPose);

        switch (state)
        {
            case DanceGameState.Idle:
                StopResults();
                StopCountdown();
                if (feedbackUI != null) feedbackUI.Hide();
                shownHold = 0f;
                WriteHold(0f);
                break;

            case DanceGameState.Countdown:
                StopResults();
                countdownDigit = -1;
                shownHold = 0f;
                WritePoseInfo(true);
                WriteTimer(true);
                WriteHold(0f);
                break;

            case DanceGameState.Judging:
                WritePoseInfo(false);
                // Only after a countdown: in the music-synced choreography poses follow each other directly.
                if (transition && from == DanceGameState.Countdown)
                    PopCountdown(gameFlow.PoseIndex <= 0 ? Localization.Get("hud.start", firstStartLabel)
                                                         : Localization.Get("hud.go", nextStartLabel), Color.white, 0.6f);
                break;

            case DanceGameState.Finished:
                if (transition)
                {
                    PopCountdown(Localization.Get("hud.finish", finishLabel), Color.white, resultsDelaySeconds);
                    StopResults();
                    resultsRoutine = StartCoroutine(ShowResultsAfterDelay());
                }
                break;
        }
    }

    private void Update()
    {
        if (gameFlow == null) return;
        DanceGameState state = gameFlow.State;
        if (state == DanceGameState.Countdown)
        {
            int digit = Mathf.CeilToInt(gameFlow.RemainingSeconds);
            if (digit > 0 && digit != countdownDigit)
            {
                countdownDigit = digit;
                Color color = countdownColors != null && countdownColors.Length > 0
                    ? countdownColors[(digit - 1) % countdownColors.Length] : Color.white;
                PopCountdown(digit.ToString(), color, 0.75f);
            }
        }
        else if (state == DanceGameState.Judging)
        {
            WriteTimer(false);
            shownHold = Mathf.MoveTowards(shownHold, gameFlow.HoldProgress, Time.unscaledDeltaTime * 5f);
            WriteHold(shownHold);
        }
    }

    // ---------- Song / pose / timer ----------

    private void WriteSongInfo()
    {
        if (songInfoText == null) return;
        string hex = ColorUtility.ToHtmlStringRGB(artistColor);
        songInfoText.text = "<size=60%><color=#C9A7FF>" + Localization.Get("hud.nowPlaying", "NOW PLAYING") + "</color></size>   <color=#" + hex + ">"
            + artist + "</color>  —  " + songTitle;
    }

    private void WritePoseInfo(bool upcoming)
    {
        int index = Mathf.Max(0, gameFlow.PoseIndex);
        if (poseCounterText != null)
        {
            string next = Localization.Get("hud.next", "NEXT"), pose = Localization.Get("hud.pose", "POSE");
            string prefix = counterIncludesPoseWord ? (upcoming ? next + " " + pose + "  " : pose + "  ") : (upcoming ? next + "  " : "");
            poseCounterText.text = prefix + (index + 1) + " / " + gameFlow.PoseCount;
        }
        if (poseNameText != null)
            poseNameText.text = PoseName(gameFlow.CurrentPose);
    }

    // Pose names are translated by pose id ("pose.<id>" in UIStrings.txt); unknown ids keep displayName.
    private static string PoseName(PoseDefinition pose)
    {
        if (pose == null) return "";
        string id = pose.id ?? "";
        int step = id.IndexOf('#');
        if (step >= 0) id = id.Substring(0, step);   // choreography events: "<libraryId>#<step>"
        string key = "pose." + id;
        return Localization.Has(key) ? Localization.Get(key, pose.displayName) : pose.displayName;
    }

    private void OnLanguageChanged()
    {
        WriteSongInfo();
        if (gameFlow != null && (gameFlow.State == DanceGameState.Countdown || gameFlow.State == DanceGameState.Judging
                                 || gameFlow.State == DanceGameState.Feedback))
            WritePoseInfo(gameFlow.State == DanceGameState.Countdown);
    }

    private void WriteTimer(bool full)
    {
        PoseDefinition pose = gameFlow.CurrentPose;
        float duration = pose != null ? pose.durationSeconds : 0f;
        float remaining = full ? duration : gameFlow.RemainingSeconds;
        bool warning = !full && remaining <= timerWarningSeconds;
        Color color = warning ? timerWarningColor : timerColor;
        if (timerText != null)
        {
            timerText.text = remaining.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "<size=55%>s</size>";
            timerText.color = color;
        }
        UIAnim.SetFill(timerFill, duration > 0f ? remaining / duration : 0f);
        if (timerFillGraphic != null) timerFillGraphic.color = color;
    }

    private void WriteHold(float progress)
    {
        UIAnim.SetFill(holdFill, progress);
        if (holdFillGraphic != null) holdFillGraphic.color = Color.Lerp(holdColor, holdCompleteColor, progress);
        if (holdPercentText != null) holdPercentText.text = Mathf.RoundToInt(progress * 100f) + "%";
    }

    private void WriteError()
    {
        if (errorText == null) return;
        string error = gameFlow != null ? gameFlow.Error : null;
        bool show = !string.IsNullOrEmpty(error);
        if (errorText.gameObject.activeSelf != show) errorText.gameObject.SetActive(show);
        if (show) errorText.text = error;
    }

    // ---------- Countdown ----------

    private void PopCountdown(string label, Color color, float visibleSeconds)
    {
        if (countdownText == null || !isActiveAndEnabled) return;
        StopCountdown();
        countdownRoutine = StartCoroutine(CountdownPop(label, color, visibleSeconds));
    }

    private IEnumerator CountdownPop(string label, Color color, float visibleSeconds)
    {
        countdownText.text = label;
        countdownText.color = color;
        SetCountdownVisible(true);
        Transform t = countdownText.transform;
        const float popIn = 0.25f;
        float fadeOut = Mathf.Min(0.25f, visibleSeconds * 0.4f);
        float elapsed = 0f;
        while (elapsed < visibleSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float a = elapsed < popIn ? elapsed / popIn : 1f;
            t.localScale = Vector3.one * Mathf.LerpUnclamped(1.8f, 1f, UIAnim.EaseOutBack(a));
            float alpha = UIAnim.EaseOutCubic(a);
            float outStart = visibleSeconds - fadeOut;
            if (fadeOut > 0f && elapsed > outStart) alpha *= 1f - Mathf.Clamp01((elapsed - outStart) / fadeOut);
            countdownText.alpha = alpha;
            yield return null;
        }
        SetCountdownVisible(false);
        countdownRoutine = null;
    }

    private void StopCountdown()
    {
        if (countdownRoutine != null) { StopCoroutine(countdownRoutine); countdownRoutine = null; }
        SetCountdownVisible(false);
    }

    private void SetCountdownVisible(bool visible)
    {
        if (countdownText == null) return;
        countdownText.alpha = visible ? countdownText.alpha : 0f;
        countdownText.transform.localScale = Vector3.one;
        if (!visible) countdownText.text = "";
    }

    // ---------- Results ----------

    private IEnumerator ShowResultsAfterDelay()
    {
        float waited = 0f;
        while (waited < resultsDelaySeconds) { waited += Time.unscaledDeltaTime; yield return null; }
        resultsRoutine = null;
        if (gameFlow == null || gameFlow.State != DanceGameState.Finished) yield break;
        if (uiManager != null) uiManager.ShowResults();
        else if (resultsFallback != null) resultsFallback.gameObject.SetActive(true);
    }

    private void StopResults()
    {
        if (resultsRoutine != null) { StopCoroutine(resultsRoutine); resultsRoutine = null; }
    }
}
