using System;
using System.Collections;
using TMPro;
using UnityEngine;

// Temporary PERFECT / GOOD / MISS popup with the points earned.
[RequireComponent(typeof(CanvasGroup))]
public class FeedbackUI : MonoBehaviour
{
    [Serializable]
    public struct GradeStyle
    {
        public string label;
        public Color color;
        [Tooltip("Optional TMP material (e.g. neon glow). Empty = text's default material.")]
        public Material material;
        [Min(0.1f)] public float startScale;
        public bool shake;
    }

    [SerializeField] private TMP_Text gradeText;
    [SerializeField] private TMP_Text pointsText;

    [SerializeField] private GradeStyle perfect = new GradeStyle
    { label = "PERFECT", color = new Color(1f, 0.31f, 0.85f), startScale = 1.6f };
    [SerializeField] private GradeStyle good = new GradeStyle
    { label = "GOOD", color = new Color(0.73f, 0.55f, 1f), startScale = 1.35f };
    [SerializeField] private GradeStyle miss = new GradeStyle
    { label = "MISS", color = new Color(0.88f, 0.34f, 0.44f, 0.9f), startScale = 1.1f, shake = true };

    [Header("Timing (seconds)")]
    [SerializeField, Min(0f)] private float fadeIn = 0.14f;
    [SerializeField, Min(0f)] private float hold = 0.5f;
    [SerializeField, Min(0f)] private float fadeOut = 0.3f;
    [SerializeField] private float riseDistance = 24f;

    private CanvasGroup group;
    private RectTransform rect;
    private Vector2 basePosition;
    private Material defaultMaterial;
    private Coroutine routine;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        rect = transform as RectTransform;
        if (rect != null) basePosition = rect.anchoredPosition;
        if (gradeText != null) defaultMaterial = gradeText.fontSharedMaterial;
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    public void Show(PoseGrade grade, int points)
    {
        if (grade == PoseGrade.None) { Hide(); return; }
        GradeStyle style = grade == PoseGrade.Perfect ? perfect : grade == PoseGrade.Good ? good : miss;

        if (gradeText != null)
        {
            string key = grade == PoseGrade.Perfect ? "feedback.perfect" : grade == PoseGrade.Good ? "feedback.good" : "feedback.miss";
            gradeText.text = Localization.Get(key, style.label);
            gradeText.color = style.color;
            gradeText.fontSharedMaterial = style.material != null ? style.material : defaultMaterial;
        }
        if (pointsText != null)
        {
            pointsText.text = "+" + Mathf.Max(0, points);
            Color c = Color.Lerp(style.color, Color.white, 0.45f);
            c.a = points > 0 ? 1f : 0.55f;
            pointsText.color = c;
        }
        if (!isActiveAndEnabled) return;
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Play(style));
    }

    public void Hide()
    {
        if (routine != null) { StopCoroutine(routine); routine = null; }
        ResetVisuals();
    }

    private IEnumerator Play(GradeStyle style)
    {
        float t = 0f;
        while (t < fadeIn)
        {
            t += Time.unscaledDeltaTime;
            float k = fadeIn > 0f ? t / fadeIn : 1f;
            group.alpha = UIAnim.EaseOutCubic(k);
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(style.startScale, 1f, UIAnim.EaseOutBack(k));
            if (rect != null)
                rect.anchoredPosition = basePosition + (style.shake ? new Vector2(Mathf.Sin(k * 40f) * 10f * (1f - k), 0f) : Vector2.zero);
            yield return null;
        }
        group.alpha = 1f;
        transform.localScale = Vector3.one;
        if (rect != null) rect.anchoredPosition = basePosition;

        float waited = 0f;
        while (waited < hold) { waited += Time.unscaledDeltaTime; yield return null; }

        t = 0f;
        while (t < fadeOut)
        {
            t += Time.unscaledDeltaTime;
            float k = fadeOut > 0f ? Mathf.Clamp01(t / fadeOut) : 1f;
            group.alpha = 1f - k;
            if (rect != null) rect.anchoredPosition = basePosition + new Vector2(0f, riseDistance * UIAnim.EaseOutCubic(k));
            yield return null;
        }
        ResetVisuals();
        routine = null;
    }

    private void ResetVisuals()
    {
        if (group != null) group.alpha = 0f;
        transform.localScale = Vector3.one;
        if (rect != null) rect.anchoredPosition = basePosition;
    }

    private void OnDisable() { Hide(); }
}
