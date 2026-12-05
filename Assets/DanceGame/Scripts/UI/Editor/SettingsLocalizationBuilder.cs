using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// BECOME AN IDOL > Build Settings + Localization
// Idempotent scene setup for UI polish stage 2:
//  1. Korean glyph fallback (Gothic A1) for every TextMeshPro font (TMP Settings).
//  2. Settings modal under MainMenuPanel (volume slider, Korean/English, BACK) + SettingsUI.
//  3. LocalizedText on static labels (menu, score panel, results, SKIP, settings).
//  4. Ending screen localization keys on StoryFlow.
//  5. Stable dialogue layout: Korean line and translation in fixed, top-anchored areas.
// Gameplay / Kinect objects are not touched.
public static class SettingsLocalizationBuilder
{
    const string Fonts = "Assets/DanceGame/Fonts/";
    const string Buttons = "Assets/DanceGame/Art/Buttons/";
    const string Elements = "Assets/DanceGame/Art/UIElements/";
    const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

    static readonly Color Lavender = new Color(0.79f, 0.65f, 1f);
    static readonly Color Pink = new Color(1f, 0.31f, 0.85f);

    [MenuItem("BECOME AN IDOL/Build Settings + Localization")]
    public static void Build()
    {
        var log = new List<string>();
        AddKoreanFallback(log);

        Transform canvas = null;
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name == "Canvas") canvas = root.transform;
        if (canvas == null) { Debug.LogError("SettingsLocalizationBuilder: no root 'Canvas'."); return; }

        BuildSettings(canvas, log);
        AddLocalizedLabels(canvas, log);
        SetEndingKeys(log);
        FixDialogueLayout(canvas, log);

        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Debug.Log("SettingsLocalizationBuilder: done.\n" + string.Join("\n", log));
    }

    // ---------------- 1. Fonts ----------------

    static void AddKoreanFallback(List<string> log)
    {
        var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
        var gothic = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts + "GothicA1-Bold SDF.asset");
        if (settings == null || gothic == null) { log.Add("WARNING: TMP Settings or Gothic A1 font not found; Korean fallback not set"); return; }
        var so = new SerializedObject(settings);
        // Korean wraps between words (at spaces) instead of in the middle of a word.
        SerializedProperty hangul = so.FindProperty("m_UseModernHangulLineBreakingRules");
        if (hangul != null && !hangul.boolValue)
        {
            hangul.boolValue = true;
            so.ApplyModifiedProperties();
            log.Add("TMP Settings: modern Hangul line breaking (wrap at spaces) enabled");
        }
        SerializedProperty list = so.FindProperty("m_fallbackFontAssets");
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == gothic)
            {
                EditorUtility.SetDirty(settings); AssetDatabase.SaveAssetIfDirty(settings);
                log.Add("Korean fallback already set"); return;
            }
        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = gothic;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssetIfDirty(settings);
        log.Add("TMP Settings: Gothic A1 Bold added as global fallback (Hangul in LiberationSans labels)");
    }

    // ---------------- 2. Settings modal ----------------

    static void BuildSettings(Transform canvas, List<string> log)
    {
        Transform menu = canvas.Find("MainMenuPanel");
        Button settingsButton = menu != null ? menu.Find("SettingsButton")?.GetComponent<Button>() : null;
        if (menu == null || settingsButton == null) { log.Add("SKIPPED settings: MainMenuPanel/SettingsButton not found"); return; }

        var bold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts + "GothicA1-Bold SDF.asset");
        var neon = AssetDatabase.LoadAssetAtPath<Material>(Fonts + "GothicA1-Bold SDF Neon.mat");
        Sprite round = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        Sprite track = Load(Elements + "UI_Hold_Track.png"), fill = Load(Elements + "UI_Hold_Fill.png"), spark = Load(Elements + "UI_Sparkles.png");
        Sprite[] action = { Load(Buttons + "BTN_Action_Normal.png"), Load(Buttons + "BTN_Action_Hover.png"), Load(Buttons + "BTN_Action_Pressed.png") };
        Sprite[] exit = { Load(Buttons + "BTN_Exit_Normal.png"), Load(Buttons + "BTN_Exit_Hover.png"), Load(Buttons + "BTN_Exit_Pressed.png") };

        // Main menu becomes non-interactable while the modal is open.
        CanvasGroup menuGroup = GetOrAdd<CanvasGroup>(menu.gameObject);

        RectTransform panel = Child(menu, "SettingsPanel");
        panel.SetAsLastSibling();
        Stretch(panel);
        CanvasGroup panelGroup = GetOrAdd<CanvasGroup>(panel.gameObject);
        panelGroup.ignoreParentGroups = true;
        panelGroup.alpha = 0f;

        Image dim = GetOrAdd<Image>(Child(panel, "Dim").gameObject);
        Stretch(dim.rectTransform);
        dim.sprite = null; dim.color = new Color(0.02f, 0f, 0.06f, 0.72f); dim.raycastTarget = true;
        dim.transform.SetSiblingIndex(0);

        RectTransform card = Child(panel, "Card");
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(820f, 640f);
        Image cardImg = GetOrAdd<Image>(card.gameObject);
        cardImg.sprite = round; cardImg.type = Image.Type.Sliced; cardImg.pixelsPerUnitMultiplier = 0.35f;
        cardImg.color = new Color(0.08f, 0.03f, 0.2f, 0.97f); cardImg.raycastTarget = true;
        var outlines = card.GetComponents<Outline>();
        Outline o1 = outlines.Length > 0 ? outlines[0] : Undo.AddComponent<Outline>(card.gameObject);
        Outline o2 = outlines.Length > 1 ? outlines[1] : Undo.AddComponent<Outline>(card.gameObject);
        o1.effectColor = new Color(Pink.r, Pink.g, Pink.b, 0.95f); o1.effectDistance = new Vector2(2f, -2f);
        o2.effectColor = new Color(0.73f, 0.55f, 1f, 0.35f); o2.effectDistance = new Vector2(6f, -6f);

        Image sparkA = Art(card, "SparklesTopLeft", spark); Place(sparkA.rectTransform, -22f, -26f, 64f, 60f);
        Image sparkB = Art(card, "SparklesBottomRight", spark); Place(sparkB.rectTransform, 770f, 586f, 46f, 44f);

        TMP_Text title = Label(card, "Title", bold, 56f, HorizontalAlignmentOptions.Center, Color.white, 0f, 34f, 820f, 72f);
        if (neon != null) title.fontSharedMaterial = neon;
        Localize(title, "settings.title", "");

        Image divider = GetOrAdd<Image>(Child(card, "Divider").gameObject);
        Place(divider.rectTransform, 90f, 120f, 640f, 3f);
        divider.color = new Color(Pink.r, Pink.g, Pink.b, 0.7f); divider.raycastTarget = false;

        // Volume
        TMP_Text volLabel = Label(card, "VolumeLabel", bold, 30f, HorizontalAlignmentOptions.Left, Lavender, 80f, 146f, 400f, 44f);
        Localize(volLabel, "settings.volume", "");
        TMP_Text volValue = Label(card, "VolumeValue", bold, 32f, HorizontalAlignmentOptions.Right, Color.white, 540f, 146f, 200f, 44f);
        volValue.text = "100%";
        Slider slider = BuildSlider(card, track, fill, spark);

        // Language
        TMP_Text langLabel = Label(card, "LanguageLabel", bold, 30f, HorizontalAlignmentOptions.Left, Lavender, 80f, 286f, 400f, 44f);
        Localize(langLabel, "settings.language", "");
        Button korean = MakeButton(card, "KoreanButton", action, new Vector2(-175f, 380f), new Vector2(330f, 120f), bold, 34f, out TMP_Text koreanLabel);
        Button english = MakeButton(card, "EnglishButton", exit, new Vector2(175f, 380f), new Vector2(330f, 120f), bold, 34f, out TMP_Text englishLabel);
        koreanLabel.text = "한국어"; englishLabel.text = "ENGLISH";

        // Back
        Button back = MakeButton(card, "BackButton", exit, new Vector2(0f, 536f), new Vector2(320f, 112f), bold, 32f, out TMP_Text backLabel);
        Localize(backLabel, "settings.back", "");

        // Keyboard / gamepad navigation inside the modal.
        SetNav(slider, null, korean, null, null);
        SetNav(korean, slider, back, null, english);
        SetNav(english, slider, back, korean, null);
        SetNav(back, korean, null, null, null);

        var ui = GetOrAdd<SettingsUI>(menu.gameObject);
        var so = new SerializedObject(ui);
        Ref(so, "panel", panel.gameObject); Ref(so, "panelGroup", panelGroup); Ref(so, "card", card);
        Ref(so, "menuGroup", menuGroup); Ref(so, "openButton", settingsButton);
        Ref(so, "volumeSlider", slider); Ref(so, "volumeValueText", volValue);
        Ref(so, "koreanButton", korean); Ref(so, "englishButton", english);
        Ref(so, "koreanLabel", koreanLabel); Ref(so, "englishLabel", englishLabel);
        Ref(so, "backButton", back);
        SetSprites(so.FindProperty("selectedSprites"), action);
        SetSprites(so.FindProperty("unselectedSprites"), exit);
        so.ApplyModifiedProperties();

        panel.gameObject.SetActive(false);
        log.Add("Settings: MainMenuPanel/SettingsPanel + SettingsUI (SettingsButton opens it)");
    }

    static Slider BuildSlider(RectTransform card, Sprite track, Sprite fillSprite, Sprite handleSprite)
    {
        RectTransform root = Child(card, "VolumeSlider");
        Place(root, 80f, 200f, 660f, 44f);
        Slider slider = GetOrAdd<Slider>(root.gameObject);

        Image bg = GetOrAdd<Image>(Child(root, "Background").gameObject);
        Stretch(bg.rectTransform);
        bg.sprite = track; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 110f / 44f; bg.color = Color.white;

        RectTransform area = Child(root, "Fill Area");
        Stretch(area); area.offsetMin = new Vector2(6f, 7f); area.offsetMax = new Vector2(-6f, -7f);
        Image fill = GetOrAdd<Image>(Child(area, "Fill").gameObject);
        fill.sprite = fillSprite; fill.type = Image.Type.Sliced; fill.pixelsPerUnitMultiplier = 90f / 30f; fill.color = Color.white;
        fill.raycastTarget = false;
        fill.rectTransform.sizeDelta = Vector2.zero;

        RectTransform handleArea = Child(root, "Handle Slide Area");
        Stretch(handleArea); handleArea.offsetMin = new Vector2(16f, 0f); handleArea.offsetMax = new Vector2(-16f, 0f);
        Image handle = GetOrAdd<Image>(Child(handleArea, "Handle").gameObject);
        handle.sprite = handleSprite; handle.preserveAspect = true; handle.color = Color.white;
        handle.rectTransform.sizeDelta = new Vector2(60f, 12f); // height = slide area + 12

        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f; slider.maxValue = 100f; slider.wholeNumbers = true;
        slider.SetValueWithoutNotify(100f);
        slider.transition = Selectable.Transition.ColorTint;
        ColorBlock cb = slider.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1f, 0.75f, 0.95f);
        cb.selectedColor = new Color(1f, 0.6f, 0.92f);
        cb.pressedColor = new Color(0.85f, 0.5f, 1f);
        slider.colors = cb;
        EditorUtility.SetDirty(slider);
        return slider;
    }

    static Button MakeButton(Transform parent, string name, Sprite[] art, Vector2 centerFromTop, Vector2 size,
                             TMP_FontAsset font, float fontSize, out TMP_Text label)
    {
        RectTransform rt = Child(parent, name);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(centerFromTop.x, -centerFromTop.y);
        rt.sizeDelta = size;
        Image img = GetOrAdd<Image>(rt.gameObject);
        img.sprite = art[0]; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 350f / size.y;
        img.color = Color.white; img.raycastTarget = true;
        Button b = GetOrAdd<Button>(rt.gameObject);
        b.targetGraphic = img;
        b.transition = Selectable.Transition.SpriteSwap;
        b.spriteState = new SpriteState { highlightedSprite = art[1], pressedSprite = art[2], selectedSprite = art[1] };
        GetOrAdd<NeonButtonSelection>(rt.gameObject);

        RectTransform lr = Child(rt, "Label");
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
        float padX = Mathf.Round(size.y * 0.72f), padY = Mathf.Round(size.y * 0.26f);
        lr.offsetMin = new Vector2(padX, padY); lr.offsetMax = new Vector2(-padX, -padY);
        label = GetOrAdd<TextMeshProUGUI>(lr.gameObject);
        label.font = font; label.fontSize = fontSize; label.fontSizeMax = fontSize; label.fontSizeMin = 16f;
        label.enableAutoSizing = true;
        label.horizontalAlignment = HorizontalAlignmentOptions.Center;
        label.verticalAlignment = VerticalAlignmentOptions.Geometry;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = Color.white; label.raycastTarget = false;
        EditorUtility.SetDirty(b); EditorUtility.SetDirty(label);
        return b;
    }

    static void SetNav(Selectable s, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        var n = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
        s.navigation = n;
        EditorUtility.SetDirty(s);
    }

    static void SetSprites(SerializedProperty p, Sprite[] sprites)
    {
        if (p == null) return;
        p.arraySize = sprites.Length;
        for (int i = 0; i < sprites.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
    }

    // ---------------- 3. Static labels ----------------

    static void AddLocalizedLabels(Transform canvas, List<string> log)
    {
        var map = new (string path, string key, string suffix)[]
        {
            ("MainMenuPanel/StartButton/Text (TMP)", "menu.start", ""),
            ("MainMenuPanel/SettingsButton/Text (TMP)", "menu.settings", ""),
            ("MainMenuPanel/ExitButton/Text (TMP)", "menu.exit", ""),
            ("StoryCanvas/SkipButton/Label", "story.skip", "  ▶▶"),
            ("GameplayPanel/GameplayBackground/ScorePanel/ScoreLabel", "hud.score", ""),
            ("GameplayPanel/GameplayBackground/ScorePanel/PerfectCounter/Label", "hud.perfect", ""),
            ("GameplayPanel/GameplayBackground/ScorePanel/GoodCounter/Label", "hud.good", ""),
            ("GameplayPanel/GameplayBackground/ScorePanel/MissCounter/Label", "hud.miss", ""),
            ("ResultsPanel/Card/Title", "results.title", ""),
            ("ResultsPanel/Card/FinalScoreLabel", "results.finalScore", ""),
            ("ResultsPanel/Card/PerfectRow/Label", "results.perfect", ""),
            ("ResultsPanel/Card/GoodRow/Label", "results.good", ""),
            ("ResultsPanel/Card/MissRow/Label", "results.miss", ""),
            ("ResultsPanel/Card/AccuracyRow/Label", "results.accuracy", ""),
            ("ResultsPanel/RetryButton/Label", "results.retry", ""),
            ("ResultsPanel/ContinueButton/Label", "results.continue", "  >"),
            ("ResultsPanel/MainMenuButton/Label", "results.mainMenu", ""),
        };
        int n = 0;
        foreach (var (path, key, suffix) in map)
        {
            Transform t = canvas.Find(path);
            var text = t != null ? t.GetComponent<TMP_Text>() : null;
            if (text == null) { log.Add("MISSING label: " + path); continue; }
            Localize(text, key, suffix);
            n++;
        }
        log.Add("LocalizedText added/updated on " + n + " labels");
    }

    static void Localize(TMP_Text text, string key, string suffix)
    {
        var lt = GetOrAdd<LocalizedText>(text.gameObject);
        var so = new SerializedObject(lt);
        so.FindProperty("key").stringValue = key;
        so.FindProperty("suffix").stringValue = suffix;
        so.ApplyModifiedProperties();
    }

    // ---------------- 4. Endings ----------------

    static void SetEndingKeys(List<string> log)
    {
        var flow = Object.FindAnyObjectByType<StoryFlow>(FindObjectsInactive.Include);
        if (flow == null) { log.Add("WARNING: StoryFlow not found; ending texts not localized"); return; }
        var so = new SerializedObject(flow);
        var good = so.FindProperty("goodScreen.localizationKey");
        var bad = so.FindProperty("badScreen.localizationKey");
        if (good != null) good.stringValue = "ending.good";
        if (bad != null) bad.stringValue = "ending.bad";
        so.ApplyModifiedProperties();
        log.Add("Endings: StoryFlow good/bad screens use ending.good / ending.bad keys");
    }

    // ---------------- 5. Dialogue layout ----------------
    // Panel is 1640x377. Both text areas are anchored to the panel's top edge with fixed
    // offsets and top-left alignment, so neither moves with text length. Right edge 1190
    // keeps clear of the frame's star (top right) and equalizer (bottom right).

    static void FixDialogueLayout(Transform canvas, List<string> log)
    {
        Transform panel = canvas.Find("StoryCanvas/DialoguePanel");
        var body = panel != null ? panel.Find("DialogueText")?.GetComponent<TMP_Text>() : null;
        var sub = panel != null ? panel.Find("TranslationText")?.GetComponent<TMP_Text>() : null;
        if (body == null || sub == null) { log.Add("SKIPPED dialogue layout"); return; }
        TopArea(body, 156f, 94f, 38f, 30f);
        TopArea(sub, 256f, 58f, 26f, 20f);
        log.Add("Dialogue: main line y 156-250, translation y 256-314 (fixed, top-left)");
    }

    static void TopArea(TMP_Text text, float top, float height, float size, float minSize)
    {
        RectTransform rt = text.rectTransform;
        Undo.RecordObject(rt, "Settings + Localization");
        Undo.RecordObject(text, "Settings + Localization");
        float left = rt.offsetMin.x;                 // StoryDirector owns the left offset
        if (left < 60f || left > 200f) left = 105f;
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.offsetMin = new Vector2(left, -(top + height));
        rt.offsetMax = new Vector2(-450f, -top);
        text.horizontalAlignment = HorizontalAlignmentOptions.Left;
        text.verticalAlignment = VerticalAlignmentOptions.Top;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Truncate;
        text.fontSize = size; text.fontSizeMax = size; text.fontSizeMin = minSize;
        text.enableAutoSizing = true;                // only shrinks when a very long line would not fit
        text.margin = Vector4.zero;
        EditorUtility.SetDirty(text);
    }

    // ---------------- helpers ----------------

    static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

    static void Ref(SerializedObject so, string name, Object value)
    {
        var p = so.FindProperty(name);
        if (p != null) p.objectReferenceValue = value;
    }

    static TMP_Text Label(Transform parent, string name, TMP_FontAsset font, float size, HorizontalAlignmentOptions align,
                          Color color, float x, float y, float w, float h)
    {
        RectTransform rt = Child(parent, name);
        Place(rt, x, y, w, h);
        var t = GetOrAdd<TextMeshProUGUI>(rt.gameObject);
        if (font != null) t.font = font;
        t.fontSize = size; t.fontSizeMax = size; t.fontSizeMin = 16f; t.enableAutoSizing = true;
        t.horizontalAlignment = align; t.verticalAlignment = VerticalAlignmentOptions.Middle;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.color = color; t.raycastTarget = false;
        EditorUtility.SetDirty(t);
        return t;
    }

    static Image Art(Transform parent, string name, Sprite sprite)
    {
        Image img = GetOrAdd<Image>(Child(parent, name).gameObject);
        img.sprite = sprite; img.preserveAspect = true; img.color = Color.white; img.raycastTarget = false;
        return img;
    }

    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static RectTransform Child(Transform parent, string name)
    {
        Transform t = parent.Find(name);
        if (t != null) { Undo.RecordObject(t, "Settings + Localization"); return (RectTransform)t; }
        var go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Settings + Localization");
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        if (c == null) c = Undo.AddComponent<T>(go);
        else Undo.RecordObject(c, "Settings + Localization");
        return c;
    }
}
