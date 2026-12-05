using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Results screen. Reads the final numbers from GameFlow when the panel is shown
// (GameFlow keeps them until the next StartGame/ResetGame) and animates them in.
[RequireComponent(typeof(CanvasGroup))]
public class ResultsUI : MonoBehaviour
{
    [Header("Game")]
    [SerializeField] private GameFlow gameFlow;
    [SerializeField] private UIManager uiManager;

    [Header("Layout")]
    [SerializeField] private RectTransform card;
    [SerializeField] private TMP_Text songText;
    [SerializeField] private TMP_Text rankText;
    [SerializeField] private TMP_Text scoreValue;
    [SerializeField] private TMP_Text perfectValue;
    [SerializeField] private TMP_Text goodValue;
    [SerializeField] private TMP_Text missValue;
    [SerializeField] private TMP_Text accuracyValue;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button mainMenuButton;
    [Tooltip("Optional. Goes on to the story ending (UIManager.ContinueToEnding).")]
    [SerializeField] private Button continueButton;

    [Header("Content")]
    [SerializeField] private string songLabel = "RESCENE — Pretty Girl";
    [SerializeField] private string scoreFormat = "D4";

    [Header("Animation")]
    [SerializeField, Min(0f)] private float fadeSeconds = 0.35f;
    [SerializeField, Min(0f)] private float countUpSeconds = 1.0f;

    private CanvasGroup group;

    private void Awake() { group = GetComponent<CanvasGroup>(); }

    private void OnEnable()
    {
        if (retryButton != null) retryButton.onClick.AddListener(OnRetry);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenu);
        if (continueButton != null) continueButton.onClick.AddListener(OnContinue);
        Populate();
        StartCoroutine(Appear());
    }

    private void OnDisable()
    {
        if (retryButton != null) retryButton.onClick.RemoveListener(OnRetry);
        if (mainMenuButton != null) mainMenuButton.onClick.RemoveListener(OnMainMenu);
        if (continueButton != null) continueButton.onClick.RemoveListener(OnContinue);
        StopAllCoroutines();
        if (card != null) card.localScale = Vector3.one;
        if (rankText != null) rankText.transform.localScale = Vector3.one;
    }

    private void OnRetry() { if (uiManager != null) uiManager.Retry(); }
    private void OnMainMenu() { if (uiManager != null) uiManager.ReturnToMainMenu(); }
    private void OnContinue() { if (uiManager != null) uiManager.ContinueToEnding(); }

    // ---------- Data ----------

    // Hit rate: share of poses that were PERFECT or GOOD. Safe with zero poses.
    public static float CalculateAccuracy(int perfect, int good, int miss)
    {
        int total = perfect + good + miss;
        return total <= 0 ? 0f : (perfect + good) / (float)total;
    }

    public static string CalculateRank(int perfect, int good, int miss)
    {
        int total = perfect + good + miss;
        if (total <= 0) return "-";
        float accuracy = CalculateAccuracy(perfect, good, miss);
        if (perfect == total) return "S";
        if (accuracy >= 0.9f) return "A";
        if (accuracy >= 0.7f) return "B";
        if (accuracy >= 0.5f) return "C";
        return "D";
    }

    private int Perfect => gameFlow != null ? gameFlow.PerfectCount : 0;
    private int Good => gameFlow != null ? gameFlow.GoodCount : 0;
    private int Miss => gameFlow != null ? gameFlow.MissCount : 0;
    private int FinalScore => gameFlow != null ? gameFlow.Score : 0;

    private void Populate()
    {
        if (songText != null) songText.text = songLabel;
        if (rankText != null) rankText.text = CalculateRank(Perfect, Good, Miss);
        SetText(perfectValue, Perfect.ToString());
        SetText(goodValue, Good.ToString());
        SetText(missValue, Miss.ToString());
        SetText(scoreValue, FormatScore(0));
        SetText(accuracyValue, "0%");
    }

    // ---------- Animation ----------

    private IEnumerator Appear()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        SetButtonsInteractable(false);
        group.alpha = 0f;
        if (card != null) card.localScale = Vector3.one * 0.92f;

        float t = 0f;
        while (t < fadeSeconds)
        {
            t += Time.unscaledDeltaTime;
            float k = fadeSeconds > 0f ? t / fadeSeconds : 1f;
            group.alpha = UIAnim.EaseOutCubic(k);
            if (card != null) card.localScale = Vector3.one * Mathf.LerpUnclamped(0.92f, 1f, UIAnim.EaseOutBack(k));
            yield return null;
        }
        group.alpha = 1f;
        if (card != null) card.localScale = Vector3.one;
        SetButtonsInteractable(true);

        float accuracy = CalculateAccuracy(Perfect, Good, Miss);
        int score = FinalScore;
        t = 0f;
        while (t < countUpSeconds)
        {
            t += Time.unscaledDeltaTime;
            float k = UIAnim.EaseOutCubic(countUpSeconds > 0f ? t / countUpSeconds : 1f);
            SetText(scoreValue, FormatScore(Mathf.RoundToInt(score * k)));
            SetText(accuracyValue, Mathf.RoundToInt(accuracy * 100f * k) + "%");
            yield return null;
        }
        SetText(scoreValue, FormatScore(score));
        SetText(accuracyValue, Mathf.RoundToInt(accuracy * 100f) + "%");
        if (rankText != null) yield return UIAnim.Punch(rankText.transform, 0.35f, 0.4f);
    }

    private void SetButtonsInteractable(bool value)
    {
        if (group != null) { group.interactable = value; group.blocksRaycasts = true; }
    }

    private string FormatScore(int value)
    {
        try { return value.ToString(string.IsNullOrEmpty(scoreFormat) ? "D" : scoreFormat); }
        catch (System.FormatException) { return value.ToString(); }
    }

    private static void SetText(TMP_Text text, string value) { if (text != null) text.text = value; }
}
