using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Plays a story script (TextAsset, see Assets/DanceGame/Story/README.md) on the visual-novel UI:
// typewriter dialogue, name plate + portrait, characters, backgrounds, fades, titles and choices.
// Knows nothing about gameplay; StoryFlow decides what happens when a script finishes.
public class StoryDirector : MonoBehaviour
{
    [Header("Cast (one view per character id)")]
    [SerializeField] private List<StoryCharacterView> characters = new List<StoryCharacterView>();

    [Header("Locations (assign Sprites to replace placeholders)")]
    [SerializeField] private List<StoryBackground> backgrounds = new List<StoryBackground>
    {
        new StoryBackground("street", "STREET  ·  거리", Rgb(0x1B1440), Rgb(0x6A2C70)),
        new StoryBackground("agency", "IDOL AGENCY  ·  기획사 앞", Rgb(0x22104A), Rgb(0x8E44AD)),
        new StoryBackground("audition_room", "AUDITION ROOM  ·  오디션장", Rgb(0x0F1B33), Rgb(0x3E5C8A)),
        new StoryBackground("debut_stage", "DEBUT STAGE  ·  데뷔 무대", Rgb(0x2A0A3D), Rgb(0xFF4FD8)),
        new StoryBackground("contract", "CONTRACT SIGNING  ·  계약", Rgb(0x2B1A10), Rgb(0xC79A5B)),
        new StoryBackground("fans", "FANS  ·  팬", Rgb(0x3D0F3A), Rgb(0xFF6EC7)),
        new StoryBackground("lightsticks", "PURPLE LIGHTSTICKS  ·  응원봉", Rgb(0x12002B), Rgb(0x9B4DFF)),
        new StoryBackground("announcement", "DEBUT ANNOUNCEMENT  ·  데뷔 발표", Rgb(0x2A0A3D), Rgb(0xFF9AE0)),
    };

    [Header("Background layers")]
    [SerializeField] private StoryBackgroundView backgroundA;
    [SerializeField] private StoryBackgroundView backgroundB;

    [Header("Dialogue box")]
    [SerializeField] private CanvasGroup dialogueGroup;
    [SerializeField] private GameObject namePlate;
    [SerializeField] private Graphic namePlateGraphic;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private TMP_Text translationText;
    [SerializeField] private RectTransform nextIndicator;
    [SerializeField] private GameObject portraitRoot;
    [SerializeField] private Image portraitArt;
    [SerializeField] private Graphic portraitPlaceholder;
    [SerializeField] private TMP_Text portraitInitial;

    [Header("Choices")]
    [SerializeField] private CanvasGroup choicePanel;
    [SerializeField] private Button choiceButtonTemplate;

    [Header("Overlays")]
    [SerializeField] private CanvasGroup titleGroup;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private CanvasGroup transitionOverlay;
    [SerializeField] private Button skipButton;

    [Header("Settings")]
    [SerializeField, Min(1f)] private float charactersPerSecond = 30f;
    [SerializeField] private bool showTranslations = true;
    [SerializeField, Min(0f)] private float defaultFadeSeconds = 0.6f;
    [SerializeField, Min(0f)] private float backgroundFadeSeconds = 0.6f;
    [SerializeField] private float textLeftWithPortrait = 270f;
    [SerializeField] private float textLeftWithoutPortrait = 60f;

    public bool IsPlaying => routine != null;

    private Coroutine routine;
    private Action onFinished;
    private bool advanceRequested;
    private string chosenTarget;
    private bool choosing;
    private StoryBackgroundView activeBackground;
    private readonly List<Button> spawnedChoices = new List<Button>();
    // Language support: what is on screen now, so a language switch can re-render it in place.
    private readonly List<StoryChoice> spawnedOptions = new List<StoryChoice>();
    private StoryCommand currentLine, currentTitle;
    private bool languageChangedWhileTyping;
    // Keyed by the TextAsset itself (Object.GetInstanceID() is a compile error in Unity 6.6).
    private readonly Dictionary<TextAsset, List<StoryCommand>> cache = new Dictionary<TextAsset, List<StoryCommand>>();

    // ================= Public API =================

    public void Play(TextAsset script, Action finished)
    {
        Stop();
        onFinished = finished;
        List<StoryCommand> commands = Load(script);
        if (commands == null || !isActiveAndEnabled)
        {
            if (!isActiveAndEnabled) Debug.LogWarning("StoryDirector: activate the story panel before Play().", this);
            Finish();
            return;
        }
        ResetStage();
        routine = StartCoroutine(Run(commands));
    }

    public void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        onFinished = null;
        ClearChoices();
        currentLine = currentTitle = null;
    }

    // Click / Space / Enter: completes the typewriter, then advances.
    public void RequestAdvance()
    {
        if (routine != null && !choosing) advanceRequested = true;
    }

    // Skip button: fade out and finish the current script.
    public void Skip()
    {
        if (routine == null) return;
        StopCoroutine(routine);
        ClearChoices();
        routine = StartCoroutine(SkipRoutine());
    }

    // ================= Lifecycle =================

    private void OnEnable()
    {
        if (skipButton != null) skipButton.onClick.AddListener(Skip);
        Localization.Changed += OnLanguageChanged;
    }

    private void OnDisable()
    {
        if (skipButton != null) skipButton.onClick.RemoveListener(Skip);
        Localization.Changed -= OnLanguageChanged;
        // Leaving the panel (e.g. Main Menu) cancels the script without calling back.
        Stop();
    }

    private void Update()
    {
        if (routine == null) return;
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            RequestAdvance();
#endif
        if (nextIndicator != null && nextIndicator.gameObject.activeSelf)
        {
            float bob = Mathf.Sin(Time.unscaledTime * 6f) * 5f;
            nextIndicator.anchoredPosition = new Vector2(nextIndicator.anchoredPosition.x, 42f + bob);
        }
    }

    // ================= Runner =================

    private IEnumerator Run(List<StoryCommand> commands)
    {
        var labels = new Dictionary<string, int>();
        for (int i = 0; i < commands.Count; i++)
            if (commands[i].type == StoryCommandType.Label) labels[commands[i].id] = i;

        int index = 0;
        while (index < commands.Count)
        {
            StoryCommand c = commands[index++];
            switch (c.type)
            {
                case StoryCommandType.Line: yield return ShowLine(c); break;
                case StoryCommandType.Background: yield return ChangeBackground(c); break;
                case StoryCommandType.Show:
                    StoryCharacterView shown = FindCharacter(c.id, c.lineNumber);
                    if (shown != null) shown.Show(c.position, c.hasPosition, c.expression);
                    break;
                case StoryCommandType.Hide:
                    StoryCharacterView hidden = FindCharacter(c.id, c.lineNumber);
                    if (hidden != null) hidden.Hide();
                    break;
                case StoryCommandType.HideAll:
                    foreach (StoryCharacterView v in characters) if (v != null) v.Hide();
                    break;
                case StoryCommandType.Move:
                    StoryCharacterView moved = FindCharacter(c.id, c.lineNumber);
                    if (moved != null) moved.MoveTo(c.position);
                    break;
                case StoryCommandType.Expression:
                    StoryCharacterView changed = FindCharacter(c.id, c.lineNumber);
                    if (changed != null) changed.SetExpression(c.expression);
                    break;
                case StoryCommandType.Fade:
                    yield return Fade(transitionOverlay, c.fadeOut ? 1f : 0f, Seconds(c, defaultFadeSeconds));
                    break;
                case StoryCommandType.Wait: yield return Wait(Mathf.Max(0f, c.seconds)); break;
                case StoryCommandType.Title: yield return ShowTitle(c); break;
                case StoryCommandType.HideBox: yield return Fade(dialogueGroup, 0f, 0.2f); break;
                case StoryCommandType.Choice:
                    yield return Choose(c);
                    if (chosenTarget != null && labels.TryGetValue(chosenTarget, out int target)) index = target + 1;
                    break;
                case StoryCommandType.Goto:
                    if (labels.TryGetValue(c.id, out int jump)) index = jump + 1;
                    else Debug.LogWarning("Story: unknown label '" + c.id + "' (line " + c.lineNumber + ").", this);
                    break;
                case StoryCommandType.End: index = commands.Count; break;
            }
        }
        Finish();
    }

    private IEnumerator SkipRoutine()
    {
        yield return Fade(transitionOverlay, 1f, 0.3f);
        Finish();
    }

    private void Finish()
    {
        routine = null;
        Action callback = onFinished;
        onFinished = null;
        callback?.Invoke();
    }

    // ================= Commands =================

    private IEnumerator ShowLine(StoryCommand c)
    {
        // Safety net: never type dialogue onto a black screen.
        if (transitionOverlay != null && transitionOverlay.alpha > 0.99f)
            yield return Fade(transitionOverlay, 0f, defaultFadeSeconds);

        StoryCharacterView speaker = string.IsNullOrEmpty(c.speaker) ? null : FindCharacter(c.speaker, -1);
        if (speaker != null && c.expression != null) speaker.SetExpression(c.expression);
        foreach (StoryCharacterView v in characters)
            if (v != null) v.SetFocus(speaker == null || v == speaker);

        SetSpeaker(c, speaker);

        // Load the new line (fully hidden) BEFORE the box fades back in. Otherwise the box
        // re-appears for its fade-in still showing the previous section's last line and
        // translation, which then gets swapped out ("first line replaced immediately").
        if (nextIndicator != null) nextIndicator.gameObject.SetActive(false);
        currentLine = c;
        languageChangedWhileTyping = false;
        if (translationText != null)
        {
            translationText.text = SecondaryText(c);
            translationText.alpha = 0f;
        }
        if (dialogueText != null)
        {
            dialogueText.text = MainText(c);
            dialogueText.maxVisibleCharacters = 0;
        }

        if (dialogueGroup != null && dialogueGroup.alpha < 1f) yield return Fade(dialogueGroup, 1f, 0.2f);

        // Discard any click / key pressed during the preceding transition or fade-in.
        advanceRequested = false;
        if (dialogueText != null)
        {
            dialogueText.ForceMeshUpdate();
            int total = dialogueText.textInfo.characterCount;
            float shown = 0f;
            while (shown < total)
            {
                if (advanceRequested) { advanceRequested = false; break; }
                if (languageChangedWhileTyping) break;
                shown += charactersPerSecond * Time.unscaledDeltaTime;
                dialogueText.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
                yield return null;
            }
            dialogueText.maxVisibleCharacters = int.MaxValue;
        }

        if (translationText != null && !string.IsNullOrEmpty(SecondaryText(c)))
            translationText.alpha = 1f;
        if (nextIndicator != null) nextIndicator.gameObject.SetActive(true);

        advanceRequested = false;
        while (!advanceRequested) yield return null;
        advanceRequested = false;
        if (nextIndicator != null) nextIndicator.gameObject.SetActive(false);
    }

    private void SetSpeaker(StoryCommand c, StoryCharacterView speaker)
    {
        bool named = !string.IsNullOrEmpty(c.speaker);
        if (namePlate != null) namePlate.SetActive(named);
        if (named && nameText != null)
        {
            nameText.text = SpeakerName(c, speaker);
        }
        if (named && namePlateGraphic != null)
            namePlateGraphic.color = speaker != null ? speaker.NameColor : Color.white;

        bool portrait = speaker != null;
        if (portraitRoot != null) portraitRoot.SetActive(portrait);
        if (portrait)
        {
            Sprite face = speaker.Portrait;
            if (portraitArt != null) { portraitArt.sprite = face; portraitArt.enabled = face != null; portraitArt.preserveAspect = true; }
            if (portraitPlaceholder != null) { portraitPlaceholder.gameObject.SetActive(face == null); portraitPlaceholder.color = speaker.PlaceholderColor; }
            if (portraitInitial != null)
            {
                portraitInitial.gameObject.SetActive(face == null);
                portraitInitial.text = string.IsNullOrEmpty(speaker.DisplayName) ? "?" : speaker.DisplayName.Substring(0, 1);
            }
        }
        float left = portrait ? textLeftWithPortrait : textLeftWithoutPortrait;
        SetLeft(dialogueText, left);
        SetLeft(translationText, left);
    }

    private static void SetLeft(TMP_Text text, float left)
    {
        if (text == null) return;
        RectTransform r = text.rectTransform;
        r.offsetMin = new Vector2(left, r.offsetMin.y);
    }

    private IEnumerator ChangeBackground(StoryCommand c)
    {
        StoryBackground def = FindBackground(c.id);
        if (def == null) Debug.LogWarning("Story: unknown background '" + c.id + "' (line " + c.lineNumber + ").", this);
        float seconds = Seconds(c, backgroundFadeSeconds);

        if (c.throughBlack) yield return Fade(transitionOverlay, 1f, seconds * 0.5f);

        StoryBackgroundView incoming = activeBackground == backgroundA ? backgroundB : backgroundA;
        StoryBackgroundView outgoing = activeBackground;
        if (incoming == null) yield break;
        incoming.Apply(def);
        incoming.transform.SetAsLastSibling();

        bool instant = c.instant || c.throughBlack || outgoing == null;
        if (instant) incoming.Group.alpha = 1f;
        else
        {
            incoming.Group.alpha = 0f;
            yield return Fade(incoming.Group, 1f, seconds);
        }
        if (outgoing != null && outgoing != incoming) outgoing.Group.alpha = 0f;
        activeBackground = incoming;

        if (c.throughBlack) yield return Fade(transitionOverlay, 0f, seconds * 0.5f);
    }

    private IEnumerator ShowTitle(StoryCommand c)
    {
        if (titleGroup == null || titleText == null) yield break;
        if (string.IsNullOrEmpty(c.text)) { yield return Fade(titleGroup, 0f, 0.3f); yield break; }
        if (titleGroup.alpha > 0f) yield return Fade(titleGroup, 0f, 0.15f);
        currentTitle = c;
        titleText.text = TitleText(c);
        yield return Fade(titleGroup, 1f, 0.35f);
    }

    private IEnumerator Wait(float seconds)
    {
        advanceRequested = false;
        float t = 0f;
        while (t < seconds && !advanceRequested) { t += Time.unscaledDeltaTime; yield return null; }
        advanceRequested = false;
    }

    private IEnumerator Choose(StoryCommand c)
    {
        chosenTarget = null;
        if (choicePanel == null || choiceButtonTemplate == null || c.choices == null || c.choices.Count == 0) yield break;
        ClearChoices();
        foreach (StoryChoice option in c.choices)
        {
            Button b = Instantiate(choiceButtonTemplate, choiceButtonTemplate.transform.parent);
            b.gameObject.name = "Choice_" + option.target;
            b.gameObject.SetActive(true);
            TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = ChoiceText(option);
            spawnedOptions.Add(option);
            string target = option.target;
            b.onClick.AddListener(() => chosenTarget = target ?? "");
            spawnedChoices.Add(b);
        }
        choosing = true;
        choicePanel.blocksRaycasts = true;
        choicePanel.interactable = true;
        yield return Fade(choicePanel, 1f, 0.2f);
        while (chosenTarget == null) yield return null;
        choosing = false;
        choicePanel.interactable = false;
        yield return Fade(choicePanel, 0f, 0.15f);
        ClearChoices();
    }

    private void ClearChoices()
    {
        foreach (Button b in spawnedChoices) if (b != null) Destroy(b.gameObject);
        spawnedChoices.Clear();
        spawnedOptions.Clear();
        choosing = false;
        if (choicePanel != null)
        {
            choicePanel.alpha = 0f;
            choicePanel.blocksRaycasts = false;
            choicePanel.interactable = false;
        }
    }

    // ================= Language =================
    // Korean: Korean line + English translation underneath (when showTranslations).
    // English: English line only. Story scripts hold both: "한국어 | English".

    private static string MainText(StoryCommand c) => Localization.Pick(c.text, c.translation);

    private string SecondaryText(StoryCommand c)
        => Localization.IsKorean && showTranslations && !string.IsNullOrEmpty(c.translation) ? c.translation : "";

    private string TitleText(StoryCommand c)
    {
        string sub = SecondaryText(c);
        return MainText(c) + (string.IsNullOrEmpty(sub) ? "" : "\n<size=42%>" + sub + "</size>");
    }

    private string ChoiceText(StoryChoice option)
    {
        string main = Localization.Pick(option.text, option.translation);
        bool sub = Localization.IsKorean && showTranslations && !string.IsNullOrEmpty(option.translation);
        return main + (sub ? "\n<size=65%><alpha=#B3>" + option.translation + "</size>" : "");
    }

    private static string SpeakerName(StoryCommand c, StoryCharacterView speaker)
    {
        if (speaker == null) return c.speaker.ToUpperInvariant();
        if (!Localization.IsKorean)
            return "<b>" + (string.IsNullOrEmpty(speaker.EnglishName) ? speaker.DisplayName : speaker.EnglishName) + "</b>";
        return "<b>" + speaker.DisplayName + "</b>  <size=70%><alpha=#CC>" + speaker.EnglishName + "</size>";
    }

    // Re-render whatever is on screen in the new language without touching story progress.
    private void OnLanguageChanged()
    {
        if (currentLine != null && dialogueText != null)
        {
            StoryCharacterView speaker = string.IsNullOrEmpty(currentLine.speaker) ? null : FindCharacter(currentLine.speaker, -1);
            if (nameText != null && !string.IsNullOrEmpty(currentLine.speaker)) nameText.text = SpeakerName(currentLine, speaker);
            dialogueText.text = MainText(currentLine);
            dialogueText.maxVisibleCharacters = int.MaxValue;
            languageChangedWhileTyping = true;
            if (translationText != null)
            {
                translationText.text = SecondaryText(currentLine);
                translationText.alpha = string.IsNullOrEmpty(translationText.text) ? 0f : 1f;
            }
        }
        if (currentTitle != null && titleText != null && titleGroup != null && titleGroup.alpha > 0f)
            titleText.text = TitleText(currentTitle);
        for (int i = 0; i < spawnedChoices.Count && i < spawnedOptions.Count; i++)
        {
            TMP_Text label = spawnedChoices[i] != null ? spawnedChoices[i].GetComponentInChildren<TMP_Text>(true) : null;
            if (label != null) label.text = ChoiceText(spawnedOptions[i]);
        }
    }

    // ================= Helpers =================

    private void ResetStage()
    {
        advanceRequested = false;
        chosenTarget = null;
        foreach (StoryCharacterView v in characters) if (v != null) v.HideImmediately();
        if (dialogueGroup != null) { dialogueGroup.alpha = 0f; dialogueGroup.blocksRaycasts = false; }
        if (titleGroup != null) titleGroup.alpha = 0f;
        if (transitionOverlay != null) { transitionOverlay.alpha = 1f; transitionOverlay.blocksRaycasts = false; }
        if (nextIndicator != null) nextIndicator.gameObject.SetActive(false);
        if (choiceButtonTemplate != null) choiceButtonTemplate.gameObject.SetActive(false);
        ClearChoices();
    }

    private static IEnumerator Fade(CanvasGroup group, float to, float seconds)
    {
        if (group == null) yield break;
        float from = group.alpha, t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, UIAnim.EaseOutCubic(t / seconds));
            yield return null;
        }
        group.alpha = to;
    }

    private static float Seconds(StoryCommand c, float fallback) { return c.seconds >= 0f ? c.seconds : fallback; }

    private List<StoryCommand> Load(TextAsset script)
    {
        if (script == null) { Debug.LogWarning("StoryDirector: no script assigned.", this); return null; }
        if (Application.isEditor) cache.Remove(script); // pick up edits without restarting Play Mode
        if (cache.TryGetValue(script, out List<StoryCommand> cached)) return cached;
        var warnings = new List<string>();
        List<StoryCommand> commands = StoryScriptParser.Parse(script.text, warnings);
        foreach (string w in warnings) Debug.LogWarning("Story '" + script.name + "' " + w, script);
        cache[script] = commands;
        return commands;
    }

    private StoryCharacterView FindCharacter(string id, int lineNumber)
    {
        foreach (StoryCharacterView v in characters)
            if (v != null && string.Equals(v.Id, id, StringComparison.OrdinalIgnoreCase)) return v;
        if (lineNumber >= 0) Debug.LogWarning("Story: unknown character '" + id + "' (line " + lineNumber + ").", this);
        return null;
    }

    private StoryBackground FindBackground(string id)
    {
        foreach (StoryBackground b in backgrounds)
            if (b != null && string.Equals(b.id, id, StringComparison.OrdinalIgnoreCase)) return b;
        return null;
    }

    private static Color Rgb(int hex)
    {
        return new Color(((hex >> 16) & 0xFF) / 255f, ((hex >> 8) & 0xFF) / 255f, (hex & 0xFF) / 255f, 1f);
    }
}
