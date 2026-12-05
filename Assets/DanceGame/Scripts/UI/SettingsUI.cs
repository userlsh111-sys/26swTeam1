using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Settings modal shown over the Main Menu: volume slider (0-100 %), Korean / English
// language buttons and BACK. Values apply immediately and persist via GameSettings /
// Localization (PlayerPrefs). Lives on MainMenuPanel; the panel object itself stays inactive
// while closed. While open the Main Menu's CanvasGroup is non-interactable (modal).
public class SettingsUI : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject panel;
    [SerializeField] private CanvasGroup panelGroup;
    [SerializeField] private RectTransform card;
    [Tooltip("CanvasGroup on the Main Menu that is disabled while Settings is open.")]
    [SerializeField] private CanvasGroup menuGroup;
    [SerializeField] private Button openButton;

    [Header("Volume")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private TMP_Text volumeValueText;

    [Header("Language")]
    [SerializeField] private Button koreanButton;
    [SerializeField] private Button englishButton;
    [SerializeField] private TMP_Text koreanLabel;
    [SerializeField] private TMP_Text englishLabel;
    [Tooltip("Normal / Hover / Pressed art for the SELECTED language (bright).")]
    [SerializeField] private Sprite[] selectedSprites = new Sprite[3];
    [Tooltip("Normal / Hover / Pressed art for the other language (muted).")]
    [SerializeField] private Sprite[] unselectedSprites = new Sprite[3];
    [SerializeField] private Color selectedTextColor = Color.white;
    [SerializeField] private Color unselectedTextColor = new Color(0.78f, 0.72f, 0.88f, 0.75f);

    [Header("Back")]
    [SerializeField] private Button backButton;

    [Header("Animation")]
    [SerializeField, Min(0.01f)] private float openSeconds = 0.25f;
    [SerializeField, Min(0.01f)] private float closeSeconds = 0.18f;

    private Coroutine anim;
    public bool IsOpen { get; private set; }

    private void OnEnable()
    {
        if (openButton != null) openButton.onClick.AddListener(Open);
        if (backButton != null) backButton.onClick.AddListener(Close);
        if (koreanButton != null) koreanButton.onClick.AddListener(SelectKorean);
        if (englishButton != null) englishButton.onClick.AddListener(SelectEnglish);
        if (volumeSlider != null) volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
        Localization.Changed += RefreshLanguage;
        CloseImmediate();
    }

    private void OnDisable()
    {
        if (openButton != null) openButton.onClick.RemoveListener(Open);
        if (backButton != null) backButton.onClick.RemoveListener(Close);
        if (koreanButton != null) koreanButton.onClick.RemoveListener(SelectKorean);
        if (englishButton != null) englishButton.onClick.RemoveListener(SelectEnglish);
        if (volumeSlider != null) volumeSlider.onValueChanged.RemoveListener(OnVolumeChanged);
        Localization.Changed -= RefreshLanguage;
        CloseImmediate();
    }

    private void Update()
    {
        if (!IsOpen) return;
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
    }

    // ---------- Open / close ----------

    public void Open()
    {
        if (IsOpen || panel == null) return;
        IsOpen = true;
        panel.SetActive(true);
        if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(GameSettings.Volume);
        WriteVolume(GameSettings.Volume);
        RefreshLanguage();
        if (menuGroup != null) menuGroup.interactable = false;
        if (panelGroup != null) { panelGroup.interactable = true; panelGroup.blocksRaycasts = true; }
        Restart(Animate(true));
        // Keyboard / gamepad users land on the slider; mouse users see no highlight.
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(OpenedByKeyboard() && volumeSlider != null ? volumeSlider.gameObject : null);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        GameSettings.Save();
        if (panelGroup != null) panelGroup.interactable = false;
        bool keyboard = OpenedByKeyboard();
        Restart(Animate(false));
        if (menuGroup != null) menuGroup.interactable = true;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(keyboard && openButton != null ? openButton.gameObject : null);
    }

    private void CloseImmediate()
    {
        IsOpen = false;
        if (anim != null) { StopCoroutine(anim); anim = null; }
        if (panel != null) panel.SetActive(false);
        if (panelGroup != null) panelGroup.alpha = 0f;
        if (card != null) card.localScale = Vector3.one;
        if (menuGroup != null) menuGroup.interactable = true;
    }

    private static bool OpenedByKeyboard()
    {
        Keyboard kb = Keyboard.current;
        return kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame
                              || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame);
    }

    private void Restart(IEnumerator routine)
    {
        if (anim != null) StopCoroutine(anim);
        anim = isActiveAndEnabled ? StartCoroutine(routine) : null;
    }

    private IEnumerator Animate(bool opening)
    {
        float duration = opening ? openSeconds : closeSeconds;
        float from = panelGroup != null ? panelGroup.alpha : (opening ? 0f : 1f);
        float to = opening ? 1f : 0f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            if (panelGroup != null) panelGroup.alpha = Mathf.Lerp(from, to, UIAnim.EaseOutCubic(k));
            if (card != null)
                card.localScale = Vector3.one * (opening
                    ? Mathf.LerpUnclamped(0.9f, 1f, UIAnim.EaseOutBack(k))
                    : Mathf.Lerp(1f, 0.94f, k));
            yield return null;
        }
        if (panelGroup != null) panelGroup.alpha = to;
        if (card != null) card.localScale = Vector3.one;
        if (!opening && panel != null) panel.SetActive(false);
        anim = null;
    }

    // ---------- Volume ----------

    private void OnVolumeChanged(float value)
    {
        int v = Mathf.RoundToInt(value);
        GameSettings.Volume = v;   // applies to AudioListener immediately
        WriteVolume(v);
    }

    private void WriteVolume(int v)
    {
        if (volumeValueText != null) volumeValueText.text = v + "%";
    }

    // ---------- Language ----------

    private void SelectKorean() { Localization.Language = GameLanguage.Korean; RefreshLanguage(); }
    private void SelectEnglish() { Localization.Language = GameLanguage.English; RefreshLanguage(); }

    private void RefreshLanguage()
    {
        bool korean = Localization.IsKorean;
        StyleLanguage(koreanButton, koreanLabel, korean, Localization.Get("settings.korean", "한국어"));
        StyleLanguage(englishButton, englishLabel, !korean, Localization.Get("settings.english", "ENGLISH"));
    }

    // Selected language: bright pink art + white text. Other language: muted art + dim text.
    private void StyleLanguage(Button button, TMP_Text label, bool selected, string name)
    {
        if (label != null)
        {
            label.text = name;
            label.color = selected ? selectedTextColor : unselectedTextColor;
        }
        if (button == null) return;
        Sprite[] set = selected ? selectedSprites : unselectedSprites;
        if (set == null || set.Length < 3 || set[0] == null) return;
        if (button.targetGraphic is Image img) img.sprite = set[0];
        SpriteState s = button.spriteState;
        s.highlightedSprite = set[1];
        s.pressedSprite = set[2];
        s.selectedSprite = set[1];
        button.spriteState = s;
    }
}
