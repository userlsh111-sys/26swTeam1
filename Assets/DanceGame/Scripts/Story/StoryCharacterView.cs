using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A character on the story stage. Works with a placeholder silhouette today;
// assign Default Sprite / Expressions later and the placeholder hides itself.
[RequireComponent(typeof(CanvasGroup))]
public class StoryCharacterView : MonoBehaviour
{
    [Serializable]
    public struct Expression
    {
        public string name;
        public Sprite sprite;
    }

    [Header("Identity (id is used in story scripts)")]
    [SerializeField] private string characterId = "scout";
    [SerializeField] private string displayName = "스카우터";
    [SerializeField] private string englishName = "SCOUT";
    [SerializeField] private Color nameColor = new Color(1f, 0.31f, 0.85f);

    [Header("Artwork (leave empty to use the placeholder)")]
    [SerializeField] private Sprite defaultSprite;
    [Tooltip("Face shown in the dialogue box. Falls back to the current body sprite.")]
    [SerializeField] private Sprite portraitSprite;
    [SerializeField] private Expression[] expressions = new Expression[0];

    [Header("Parts")]
    [SerializeField] private Image artImage;
    [SerializeField] private GameObject placeholderRoot;
    [SerializeField] private Graphic[] placeholderTinted = new Graphic[0];
    [SerializeField] private TMP_Text expressionLabel;
    [SerializeField] private Color placeholderColor = new Color(1f, 0.7f, 0.3f);

    [Header("Animation")]
    [SerializeField, Min(0.1f)] private float fadeSpeed = 4f;
    [SerializeField, Min(0.1f)] private float moveSpeed = 6f;
    [SerializeField, Range(0f, 1f)] private float dimmedBrightness = 0.55f;

    public string Id => characterId;
    public string DisplayName => displayName;
    public string EnglishName => englishName;
    public Color NameColor => nameColor;
    public Color PlaceholderColor => placeholderColor;
    public bool IsShown { get; private set; }
    public string CurrentExpression { get; private set; }

    // Sprite for the dialogue-box portrait (null = use placeholder).
    public Sprite Portrait => portraitSprite != null ? portraitSprite : CurrentSprite;
    public Sprite CurrentSprite
    {
        get
        {
            if (!string.IsNullOrEmpty(CurrentExpression) && expressions != null)
                foreach (Expression e in expressions)
                    if (e.sprite != null && string.Equals(e.name, CurrentExpression, StringComparison.OrdinalIgnoreCase))
                        return e.sprite;
            return defaultSprite;
        }
    }

    private CanvasGroup group;
    private RectTransform rect;
    private float targetAlpha, targetX, focus = 1f, targetFocus = 1f;
    private bool initialized;

    public static float AnchorX(StagePosition position)
    {
        return position == StagePosition.Left ? 0.22f : position == StagePosition.Right ? 0.78f : 0.5f;
    }

    private void Init()
    {
        if (initialized) return;
        initialized = true;
        group = GetComponent<CanvasGroup>();
        rect = transform as RectTransform;
        group.blocksRaycasts = false;
        group.interactable = false;
        targetX = rect != null ? rect.anchorMin.x : 0.5f;
        if (!IsShown) group.alpha = 0f;
        RefreshArt();
    }

    private void Awake() { Init(); }

    public void Show(StagePosition position, bool hasPosition, string expression)
    {
        Init();
        if (expression != null) SetExpression(expression);
        bool wasShown = IsShown;
        IsShown = true;
        targetAlpha = 1f;
        if (hasPosition || !wasShown)
        {
            targetX = AnchorX(position);
            if (!wasShown) SetAnchorX(targetX); // appear in place, then fade in
        }
    }

    public void Hide()
    {
        Init();
        IsShown = false;
        targetAlpha = 0f;
    }

    public void HideImmediately()
    {
        Init();
        IsShown = false;
        targetAlpha = 0f;
        group.alpha = 0f;
        CurrentExpression = null;
        RefreshArt();
    }

    public void MoveTo(StagePosition position)
    {
        Init();
        targetX = AnchorX(position);
    }

    public void SetExpression(string expression)
    {
        Init();
        CurrentExpression = expression;
        RefreshArt();
    }

    public void SetFocus(bool focused) { targetFocus = focused ? 1f : 0f; }

    private void RefreshArt()
    {
        Sprite sprite = CurrentSprite;
        bool hasArt = sprite != null;
        if (artImage != null)
        {
            artImage.sprite = sprite;
            artImage.enabled = hasArt;
            artImage.preserveAspect = true;
        }
        if (placeholderRoot != null) placeholderRoot.SetActive(!hasArt);
        if (expressionLabel != null)
            expressionLabel.text = string.IsNullOrEmpty(CurrentExpression) ? "" : "(" + CurrentExpression + ")";
        ApplyTint();
    }

    private void Update()
    {
        if (!initialized) return;
        float dt = Time.unscaledDeltaTime;
        group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, fadeSpeed * dt);
        if (rect != null && !Mathf.Approximately(rect.anchorMin.x, targetX))
            SetAnchorX(Mathf.Lerp(rect.anchorMin.x, targetX, 1f - Mathf.Exp(-moveSpeed * dt)));
        if (!Mathf.Approximately(focus, targetFocus))
        {
            focus = Mathf.MoveTowards(focus, targetFocus, 5f * dt);
            ApplyTint();
        }
    }

    private void ApplyTint()
    {
        float b = Mathf.Lerp(dimmedBrightness, 1f, focus);
        Color shade = new Color(b, b, b, 1f);
        if (artImage != null) artImage.color = shade;
        if (placeholderTinted != null)
            foreach (Graphic g in placeholderTinted)
                if (g != null) g.color = placeholderColor * shade;
    }

    private void SetAnchorX(float x)
    {
        if (rect == null) return;
        if (Mathf.Abs(x - targetX) < 0.0005f) x = targetX;
        rect.anchorMin = new Vector2(x, rect.anchorMin.y);
        rect.anchorMax = new Vector2(x, rect.anchorMax.y);
    }
}
