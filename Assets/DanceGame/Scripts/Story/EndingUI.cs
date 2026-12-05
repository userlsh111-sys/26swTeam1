using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Content of a final ending screen. Edited on StoryFlow (Good Screen / Bad Screen).
[Serializable]
public class EndingScreen
{
    [Tooltip("Localization key prefix, e.g. 'ending.good' -> ending.good.title / .description / .retry / .mainMenu in UIStrings.txt. Empty = use the texts below as-is.")]
    public string localizationKey;
    public string title = "DEBUT SUCCESS!";
    [TextArea] public string description = "YOUR JOURNEY AS AN IDOL HAS BEGUN.";
    public string retryLabel = "PLAY AGAIN";
    public string mainMenuLabel = "MAIN MENU";
    public Color backgroundTop = new Color(0.16f, 0.04f, 0.24f);
    public Color backgroundBottom = new Color(1f, 0.31f, 0.85f);
    public Color titleColor = Color.white;
    [Tooltip("Optional artwork. Empty = gradient placeholder.")]
    public Sprite background;
    [Tooltip("Optional character artwork. Empty = silhouette placeholder.")]
    public Sprite character;
    public Color characterColor = new Color(1f, 0.43f, 0.78f);
    public string characterLabel = "SA RA";
}

// Final "DEBUT SUCCESS!" / "AUDITION FAILED…" screen with PLAY AGAIN / MAIN MENU.
[RequireComponent(typeof(CanvasGroup))]
public class EndingUI : MonoBehaviour
{
    [SerializeField] private UIManager uiManager;

    [Header("Parts")]
    [SerializeField] private Image background;
    [SerializeField] private UIVerticalGradient backgroundGradient;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private Image characterArt;
    [SerializeField] private GameObject characterPlaceholder;
    [SerializeField] private Graphic[] characterTinted = new Graphic[0];
    [SerializeField] private TMP_Text characterLabel;
    [SerializeField] private RectTransform content;
    [SerializeField] private Button retryButton;
    [SerializeField] private TMP_Text retryLabel;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private TMP_Text mainMenuLabel;

    [Header("Animation")]
    [SerializeField, Min(0f)] private float fadeSeconds = 0.8f;

    private CanvasGroup group;
    private EndingScreen current;

    private void Awake() { group = GetComponent<CanvasGroup>(); }

    private string Text(EndingScreen s, string field, string fallback)
        => string.IsNullOrEmpty(s.localizationKey) ? fallback : Localization.Get(s.localizationKey + "." + field, fallback);

    private void OnLanguageChanged() { if (current != null) Apply(current); }

    private void OnEnable()
    {
        if (retryButton != null) retryButton.onClick.AddListener(OnRetry);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenu);
        Localization.Changed += OnLanguageChanged;
    }

    private void OnDisable()
    {
        if (retryButton != null) retryButton.onClick.RemoveListener(OnRetry);
        if (mainMenuButton != null) mainMenuButton.onClick.RemoveListener(OnMainMenu);
        Localization.Changed -= OnLanguageChanged;
        StopAllCoroutines();
        if (content != null) content.localScale = Vector3.one;
    }

    public void Show(EndingScreen screen)
    {
        if (screen == null) return;
        Apply(screen);
        if (!isActiveAndEnabled) return;
        StopAllCoroutines();
        StartCoroutine(Appear());
    }

    private void Apply(EndingScreen s)
    {
        current = s;
        if (background != null)
        {
            background.sprite = s.background;
            background.color = Color.white;
        }
        if (backgroundGradient != null)
        {
            backgroundGradient.enabled = s.background == null;
            backgroundGradient.SetColors(s.backgroundTop, s.backgroundBottom);
        }
        if (titleText != null) { titleText.text = Text(s, "title", s.title); titleText.color = s.titleColor; }
        if (descriptionText != null) descriptionText.text = Text(s, "description", s.description);
        if (retryLabel != null) retryLabel.text = Text(s, "retry", s.retryLabel);
        if (mainMenuLabel != null) mainMenuLabel.text = Text(s, "mainMenu", s.mainMenuLabel);

        bool hasArt = s.character != null;
        if (characterArt != null) { characterArt.sprite = s.character; characterArt.enabled = hasArt; characterArt.preserveAspect = true; }
        if (characterPlaceholder != null) characterPlaceholder.SetActive(!hasArt);
        if (characterTinted != null) foreach (Graphic g in characterTinted) if (g != null) g.color = s.characterColor;
        if (characterLabel != null) characterLabel.text = s.characterLabel + "\n<size=55%>PLACEHOLDER</size>";
    }

    private IEnumerator Appear()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = true;
        float t = 0f;
        while (t < fadeSeconds)
        {
            t += Time.unscaledDeltaTime;
            float k = fadeSeconds > 0f ? t / fadeSeconds : 1f;
            group.alpha = UIAnim.EaseOutCubic(k);
            if (content != null) content.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1f, UIAnim.EaseOutBack(k));
            yield return null;
        }
        group.alpha = 1f;
        group.interactable = true;
        if (content != null) content.localScale = Vector3.one;
        if (titleText != null) yield return UIAnim.Punch(titleText.transform, 0.12f, 0.45f);
    }

    private void OnRetry() { if (uiManager != null) uiManager.Retry(); }
    private void OnMainMenu() { if (uiManager != null) uiManager.ReturnToMainMenu(); }
}
