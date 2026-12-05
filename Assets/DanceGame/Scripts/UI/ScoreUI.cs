using System.Collections;
using TMPro;
using UnityEngine;

// Score panel: big animated score + PERFECT / GOOD / MISS counters.
// Driven by GameplayUIController; holds no reference to GameFlow itself.
public class ScoreUI : MonoBehaviour
{
    [Header("Texts")]
    [SerializeField] private TMP_Text scoreValue;
    [SerializeField] private TMP_Text perfectValue;
    [SerializeField] private TMP_Text goodValue;
    [SerializeField] private TMP_Text missValue;

    [Header("Animation")]
    [SerializeField] private string scoreFormat = "D4";
    [SerializeField, Min(0f)] private float countUpSeconds = 0.45f;
    [SerializeField, Min(0f)] private float scorePunch = 0.16f;
    [SerializeField, Min(0f)] private float counterPunch = 0.3f;

    private int shownScore, targetScore;
    private int perfect = -1, good = -1, miss = -1;
    private Coroutine countRoutine;

    public void SetValues(int score, int perfectCount, int goodCount, int missCount, bool animate)
    {
        bool canAnimate = animate && isActiveAndEnabled;
        SetCounter(perfectValue, ref perfect, perfectCount, canAnimate);
        SetCounter(goodValue, ref good, goodCount, canAnimate);
        SetCounter(missValue, ref miss, missCount, canAnimate);

        if (score == targetScore && countRoutine == null) { WriteScore(score); return; }
        targetScore = score;
        if (countRoutine != null) { StopCoroutine(countRoutine); countRoutine = null; }
        if (canAnimate && score > shownScore && countUpSeconds > 0f)
        {
            countRoutine = StartCoroutine(CountUp(shownScore, score));
            if (scoreValue != null) StartCoroutine(UIAnim.Punch(scoreValue.transform, scorePunch, 0.35f));
        }
        else WriteScore(score);
    }

    private void SetCounter(TMP_Text text, ref int current, int value, bool animate)
    {
        if (current == value) return;
        bool increased = value > current && current >= 0;
        current = value;
        if (text == null) return;
        text.text = value.ToString();
        if (animate && increased) StartCoroutine(UIAnim.Punch(text.transform, counterPunch, 0.3f));
    }

    private IEnumerator CountUp(int from, int to)
    {
        float t = 0f;
        while (t < countUpSeconds)
        {
            t += Time.unscaledDeltaTime;
            WriteScore(Mathf.RoundToInt(Mathf.Lerp(from, to, UIAnim.EaseOutCubic(t / countUpSeconds))));
            yield return null;
        }
        WriteScore(to);
        countRoutine = null;
    }

    private void WriteScore(int value)
    {
        shownScore = value;
        if (scoreValue != null) scoreValue.text = FormatScore(value);
    }

    private string FormatScore(int value)
    {
        try { return value.ToString(string.IsNullOrEmpty(scoreFormat) ? "D" : scoreFormat); }
        catch (System.FormatException) { return value.ToString(); }
    }

    private void OnDisable()
    {
        // Coroutines die with the object; leave the panel in a clean final state.
        StopAllCoroutines();
        countRoutine = null;
        WriteScore(targetScore);
        ResetScale(scoreValue); ResetScale(perfectValue); ResetScale(goodValue); ResetScale(missValue);
    }

    private static void ResetScale(TMP_Text text)
    { if (text != null) text.transform.localScale = Vector3.one; }
}
