using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// BECOME AN IDOL > Apply UI Pack
// Applies the neon UI art pack (Art/Buttons, Art/UIElements) to the EXISTING scene UI:
//  - button art with Normal / Hover / Pressed sprite swap (callbacks untouched)
//  - TopBar art on the gameplay song bar (HUD/SongInfo)
//  - dialogue box frame on StoryCanvas/DialoguePanel (no portrait, no diamond indicator)
//  - dance progress bar: static frame + separate horizontal fill driven by DanceProgressUI
// Idempotent: safe to run more than once. Only visuals/layout are changed.
public static class UIPackIntegrator
{
    const string ButtonsDir = "Assets/DanceGame/Art/Buttons";
    const string ElementsDir = "Assets/DanceGame/Art/UIElements";
    const string TopBarPath = ElementsDir + "/TopBar.png";
    const string DialoguePath = ElementsDir + "/UI_DialogueBox_Main.png";
    const string ProgressFramePath = ElementsDir + "/UI_DanceProgress_Frame.png";
    const string ProgressFillPath = ElementsDir + "/Generated/UI_DanceProgress_Fill.png";
    const string PoseFramePath = ElementsDir + "/UI_PoseHold_Frame.png";
    const string PoseBackingPath = ElementsDir + "/Generated/UI_PoseHold_Backing.png"; // dark fill cut from the frame's own interior
    const string HoldTrackPath = ElementsDir + "/UI_Hold_Track.png";
    const string HoldFillPath = ElementsDir + "/UI_Hold_Fill.png";
    const string PoseIconPath = ElementsDir + "/UI_Pose_Icon.png";
    const string PoseLabelPath = ElementsDir + "/UI_Pose_Label.png";
    const string HoldLabelPath = ElementsDir + "/UI_Hold_Label.png";
    const string SparklesPath = ElementsDir + "/UI_Sparkles.png";
    const string TimerBadgePath = ElementsDir + "/UI_Timer_Badge.png";

    // 9-slice borders (left, bottom, right, top) in source pixels.
    // Frame: corners, the left dot band, the top sparkles and the bottom-right star stay unscaled.
    static readonly Vector4 PoseFrameBorder = new Vector4(160f, 200f, 300f, 235f);
    static readonly Vector4 HoldTrackBorder = new Vector4(55f, 0f, 55f, 0f);
    static readonly Vector4 HoldFillBorder = new Vector4(45f, 0f, 45f, 0f);

    static Vector4 BorderFor(string path)
    {
        if (path == PoseFramePath || path == PoseBackingPath) return PoseFrameBorder;
        if (path == HoldTrackPath) return HoldTrackBorder;
        if (path == HoldFillPath) return HoldFillBorder;
        return Vector4.zero;
    }

    // 9-slice caps (left, bottom, right, top) in source pixels: keeps the star / stripe
    // decorations at the ends undistorted when a button is wider than the art.
    static readonly Vector4 ButtonBorder = new Vector4(300f, 0f, 330f, 0f);
    const float ButtonArtHeight = 350f;
    const float DialogueTextLeft = 105f;

    [MenuItem("BECOME AN IDOL/Apply UI Pack")]
    public static void Apply()
    {
        ConfigureImporters();

        Transform canvas = FindCanvas();
        if (canvas == null) { Debug.LogError("UIPackIntegrator: no root GameObject named 'Canvas' in the open scene."); return; }
        var log = new List<string>();

        // ---- Buttons (sizes keep the art's 1300x350 proportions vertically) ----
        StyleButton(canvas, "MainMenuPanel/StartButton", "Start", new Vector2(483f, 130f), log);
        StyleButton(canvas, "MainMenuPanel/SettingsButton", "Settings", new Vector2(483f, 130f), log);
        StyleButton(canvas, "MainMenuPanel/ExitButton", "Exit", new Vector2(483f, 130f), log);
        StyleButton(canvas, "StoryPanel/StartPerformanceButton", "Action", new Vector2(483f, 120f), log);
        StyleButton(canvas, "ResultsPanel/RetryButton", "Action", new Vector2(320f, 112f), log, new Vector2(-340f, -440f));
        StyleButton(canvas, "ResultsPanel/ContinueButton", "Action", new Vector2(320f, 112f), log, new Vector2(0f, -440f));
        StyleButton(canvas, "ResultsPanel/MainMenuButton", "Exit", new Vector2(320f, 112f), log, new Vector2(340f, -440f));
        StyleButton(canvas, "StoryCanvas/ChoicePanel/ChoiceButtons/ChoiceButtonTemplate", "Action", new Vector2(880f, 190f), log);
        // Two-line choice labels (Korean + translation): Hangul renders high in its line box,
        // so nudge the block down and cap the size so both lines sit inside the pill.
        Transform choiceLabel = canvas.Find("StoryCanvas/ChoicePanel/ChoiceButtons/ChoiceButtonTemplate/Label");
        if (choiceLabel != null)
        {
            var lr = (RectTransform)choiceLabel;
            Undo.RecordObject(lr, "Apply UI Pack");
            lr.offsetMin = new Vector2(lr.offsetMin.x, 57f - 12f);
            lr.offsetMax = new Vector2(lr.offsetMax.x, -57f - 12f);
            CapLabel(choiceLabel.parent, 30f);
        }
        StyleButton(canvas, "StoryCanvas/SkipButton", "Exit", new Vector2(250f, 90f), log);
        StyleButton(canvas, "EndingCanvas/Content/RetryButton", "Action", new Vector2(380f, 130f), log, new Vector2(-210f, -120f));
        StyleButton(canvas, "EndingCanvas/Content/MainMenuButton", "Exit", new Vector2(380f, 130f), log, new Vector2(210f, -120f));

        ApplyTopBar(canvas, log);
        ApplyDialogueBox(canvas, log);
        ApplyProgressBar(canvas, log);
        ApplyPoseHoldPanel(canvas, log);
        ApplyHudLayout(canvas, log);
        ApplyResultsLayout(canvas, log);

        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Debug.Log("UIPackIntegrator: UI pack applied.\n" + string.Join("\n", log));
    }

    // ---------------- Import settings ----------------

    static void ConfigureImporters()
    {
        var paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ButtonsDir, ElementsDir }))
            paths.Add(AssetDatabase.GUIDToAssetPath(guid));

        foreach (string p in paths)
        {
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null) continue;
            bool isButton = p.StartsWith(ButtonsDir + "/");
            bool changed = false;
            if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
            if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
            if (ti.alphaSource != TextureImporterAlphaSource.FromInput) { ti.alphaSource = TextureImporterAlphaSource.FromInput; changed = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; changed = true; }
            if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; changed = true; }
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; changed = true; }
            Vector4 border = isButton ? ButtonBorder : BorderFor(p);
            if (ti.spriteBorder != border) { ti.spriteBorder = border; changed = true; }
            if (changed) ti.SaveAndReimport();
        }
    }

    static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);
    static Sprite ButtonSprite(string kind, string state) => LoadSprite(ButtonsDir + "/BTN_" + kind + "_" + state + ".png");

    static Transform FindCanvas()
    {
        var scene = EditorSceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == "Canvas") return root.transform;
        return null;
    }

    // ---------------- Buttons ----------------

    static void StyleButton(Transform canvas, string path, string kind, Vector2 size, List<string> log, Vector2? position = null)
    {
        Transform t = canvas.Find(path);
        if (t == null) { log.Add("SKIPPED (not found): " + path); return; }
        var img = t.GetComponent<Image>();
        var btn = t.GetComponent<Button>();
        Sprite normal = ButtonSprite(kind, "Normal"), hover = ButtonSprite(kind, "Hover"), pressed = ButtonSprite(kind, "Pressed");
        if (img == null || btn == null || normal == null || hover == null || pressed == null)
        { log.Add("SKIPPED (missing Image/Button/sprites): " + path); return; }

        Undo.RecordObject(img, "Apply UI Pack");
        img.sprite = normal;
        img.overrideSprite = null;
        img.type = Image.Type.Sliced;
        img.fillCenter = true;
        img.pixelsPerUnitMultiplier = ButtonArtHeight / size.y;
        img.preserveAspect = false;
        img.color = Color.white;
        img.raycastTarget = true;

        Undo.RecordObject(btn, "Apply UI Pack");
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.SpriteSwap;
        btn.spriteState = new SpriteState
        {
            highlightedSprite = hover,
            pressedSprite = pressed,
            // Selected = Hover so keyboard/gamepad navigation is visible;
            // NeonButtonSelection clears mouse-made selections on pointer exit.
            selectedSprite = hover,
            disabledSprite = null
        };

        var rt = (RectTransform)t;
        Undo.RecordObject(rt, "Apply UI Pack");
        rt.sizeDelta = size;
        if (position.HasValue) rt.anchoredPosition = position.Value;

        GetOrAdd<NeonButtonSelection>(t.gameObject);

        var le = t.GetComponent<LayoutElement>();
        if (le != null) { Undo.RecordObject(le, "Apply UI Pack"); le.preferredHeight = size.y; }

        FitLabel(t, size);
        DisableShadows(t.gameObject);
        EditorUtility.SetDirty(img); EditorUtility.SetDirty(btn);
        log.Add("Button " + kind + ": " + path);
    }

    // Keep the label clear of the star icon on the left and the stripes on the right;
    // shrink (never grow) the text if it still does not fit.
    static void FitLabel(Transform button, Vector2 size)
    {
        TMP_Text label = null;
        foreach (Transform c in button)
        {
            label = c.GetComponent<TMP_Text>();
            if (label != null) break;
        }
        if (label == null) return;
        RectTransform lr = label.rectTransform;
        if (lr.anchorMin != Vector2.zero || lr.anchorMax != Vector2.one) return; // only stretch-anchored labels
        Undo.RecordObject(lr, "Apply UI Pack");
        Undo.RecordObject(label, "Apply UI Pack");
        // Equal padding on both sides keeps the label centred on the button and clear of the
        // star icon (left) and stripes/sparkle (right); vertical padding matches the visible pill
        // (the art has ~20% transparent margin above and below).
        float padX = Mathf.Round(size.y * 0.72f), padY = Mathf.Round(size.y * 0.3f);
        lr.offsetMin = new Vector2(padX, padY);
        lr.offsetMax = new Vector2(-padX, -padY);
        label.horizontalAlignment = HorizontalAlignmentOptions.Center;
        // Geometry centres the visible glyphs (Hangul sits high in its line box with Middle).
        label.verticalAlignment = VerticalAlignmentOptions.Geometry;
        if (!label.enableAutoSizing)
        {
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = Mathf.Min(18f, label.fontSize);
            label.enableAutoSizing = true;
        }
        EditorUtility.SetDirty(label);
    }

    // Old flat-UI Outline/Shadow effects would duplicate the new art; disable (not delete).
    static void DisableShadows(GameObject go)
    {
        foreach (Shadow s in go.GetComponents<Shadow>())
        {
            if (!s.enabled) continue;
            Undo.RecordObject(s, "Apply UI Pack");
            s.enabled = false;
        }
    }

    // ---------------- Top bar ----------------

    static void ApplyTopBar(Transform canvas, List<string> log)
    {
        Transform bar = canvas.Find("GameplayPanel/HUD/SongInfo");
        Sprite sprite = LoadSprite(TopBarPath);
        if (bar == null || sprite == null) { log.Add("SKIPPED top bar (HUD/SongInfo or TopBar sprite missing)"); return; }
        var img = bar.GetComponent<Image>();
        if (img != null)
        {
            Undo.RecordObject(img, "Apply UI Pack");
            img.sprite = sprite; img.type = Image.Type.Simple; img.preserveAspect = false; img.color = Color.white;
            EditorUtility.SetDirty(img);
        }
        DisableShadows(bar.gameObject);

        // 2013x257 art -> 860x110 keeps the aspect ratio.
        var rt = (RectTransform)bar;
        Undo.RecordObject(rt, "Apply UI Pack");
        // Top-left corner, 40 px side margin / 28 px top margin (reference 1920x1080).
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(40f, -28f);
        rt.sizeDelta = new Vector2(860f, 110f);

        // Keep the text clear of the star emblem on the left and the rim.
        var text = bar.Find("SongInfoText") as RectTransform;
        if (text != null)
        {
            Undo.RecordObject(text, "Apply UI Pack");
            text.anchorMin = Vector2.zero; text.anchorMax = Vector2.one;
            text.offsetMin = new Vector2(141f, 20f);
            text.offsetMax = new Vector2(-57f, -24f);
        }
        log.Add("Top bar: GameplayPanel/HUD/SongInfo");
    }

    // ---------------- Dialogue box ----------------

    static void ApplyDialogueBox(Transform canvas, List<string> log)
    {
        Transform panel = canvas.Find("StoryCanvas/DialoguePanel");
        Sprite sprite = LoadSprite(DialoguePath);
        if (panel == null || sprite == null) { log.Add("SKIPPED dialogue box (DialoguePanel or sprite missing)"); return; }

        var img = panel.GetComponent<Image>();
        if (img != null)
        {
            Undo.RecordObject(img, "Apply UI Pack");
            img.sprite = sprite; img.type = Image.Type.Simple; img.preserveAspect = false; img.color = Color.white;
            EditorUtility.SetDirty(img);
        }
        DisableShadows(panel.gameObject);

        // 1883x433 art -> 1640x377 (same aspect), centred at the bottom.
        var rt = (RectTransform)panel;
        Undo.RecordObject(rt, "Apply UI Pack");
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 24f);
        rt.sizeDelta = new Vector2(1640f, 377f);

        SetActive(panel.Find("Portrait"), false);
        SetActive(panel.Find("NextIndicator"), false);

        // Speaker name sits inside the frame's slanted name tab.
        Transform plate = panel.Find("CharacterNamePlate");
        if (plate != null)
        {
            var prt = (RectTransform)plate;
            Undo.RecordObject(prt, "Apply UI Pack");
            prt.anchorMin = prt.anchorMax = new Vector2(0f, 1f);
            prt.pivot = new Vector2(0f, 0.5f);
            prt.anchoredPosition = new Vector2(200f, -89f);
            prt.sizeDelta = new Vector2(340f, 66f);
            var plateImg = plate.GetComponent<Image>();
            if (plateImg != null) { Undo.RecordObject(plateImg, "Apply UI Pack"); plateImg.enabled = false; }
            foreach (var fx in plate.GetComponents<UnityEngine.UI.BaseMeshEffect>())
            { Undo.RecordObject(fx, "Apply UI Pack"); fx.enabled = false; }
        }

        var body = panel.Find("DialogueText") as RectTransform;
        if (body != null)
        {
            Undo.RecordObject(body, "Apply UI Pack");
            body.anchorMin = Vector2.zero; body.anchorMax = Vector2.one;
            body.offsetMin = new Vector2(DialogueTextLeft, 125f);
            body.offsetMax = new Vector2(-168f, -139f);
        }
        var tr = panel.Find("TranslationText") as RectTransform;
        if (tr != null)
        {
            Undo.RecordObject(tr, "Apply UI Pack");
            tr.anchorMin = Vector2.zero; tr.anchorMax = new Vector2(1f, 0f);
            tr.pivot = Vector2.zero;
            tr.offsetMin = new Vector2(DialogueTextLeft, 33f);
            tr.offsetMax = new Vector2(-456f, 118f);
        }

        // StoryDirector references: no portrait, no diamond indicator, name tinted per speaker.
        var director = Object.FindAnyObjectByType<StoryDirector>(FindObjectsInactive.Include);
        if (director != null)
        {
            var so = new SerializedObject(director);
            SetRef(so, "portraitRoot", null);
            SetRef(so, "nextIndicator", null);
            var nameText = so.FindProperty("nameText");
            if (nameText != null) SetRef(so, "namePlateGraphic", nameText.objectReferenceValue);
            if (nameText != null && nameText.objectReferenceValue is TMP_Text nt)
            {
                Undo.RecordObject(nt, "Apply UI Pack");
                nt.horizontalAlignment = HorizontalAlignmentOptions.Center;
                nt.verticalAlignment = VerticalAlignmentOptions.Middle;
                nt.textWrappingMode = TextWrappingModes.NoWrap;
                nt.fontSizeMax = 30f; nt.fontSizeMin = 18f; nt.enableAutoSizing = true;
                EditorUtility.SetDirty(nt);
            }
            SetFloat(so, "textLeftWithPortrait", DialogueTextLeft);
            SetFloat(so, "textLeftWithoutPortrait", DialogueTextLeft);
            so.ApplyModifiedProperties();
        }
        else log.Add("WARNING: StoryDirector not found; dialogue references not updated");
        log.Add("Dialogue box: StoryCanvas/DialoguePanel (portrait + next indicator hidden)");
    }

    static void SetActive(Transform t, bool active)
    {
        if (t == null || t.gameObject.activeSelf == active) return;
        Undo.RecordObject(t.gameObject, "Apply UI Pack");
        t.gameObject.SetActive(active);
    }

    static void SetRef(SerializedObject so, string name, Object value)
    {
        var p = so.FindProperty(name);
        if (p != null) p.objectReferenceValue = value;
    }

    static void SetFloat(SerializedObject so, string name, float value)
    {
        var p = so.FindProperty(name);
        if (p != null) p.floatValue = value;
    }

    // ---------------- Dance progress bar ----------------

    static void ApplyProgressBar(Transform canvas, List<string> log)
    {
        Transform hud = canvas.Find("GameplayPanel/HUD");
        Sprite frameSprite = LoadSprite(ProgressFramePath);
        Sprite fillSprite = LoadSprite(ProgressFillPath);
        if (hud == null || frameSprite == null || fillSprite == null) { log.Add("SKIPPED progress bar (HUD or sprites missing)"); return; }

        RectTransform root = Child(hud, "DanceProgress");
        Transform song = hud.Find("SongInfo");
        if (song != null) root.SetSiblingIndex(song.GetSiblingIndex() + 1);
        // 1817x315 art -> 700x121.
        // Top-right corner, vertically centred on the song bar (1817x315 art -> 680x118).
        root.anchorMin = root.anchorMax = new Vector2(1f, 1f);
        root.pivot = new Vector2(1f, 1f);
        root.anchoredPosition = new Vector2(-40f, -24f);
        root.sizeDelta = new Vector2(680f, 118f);

        // Fill sits inside the frame's inner slot (within the slot's neon outline) and is drawn
        // after the frame so the slot's translucent glow does not wash it out.
        RectTransform fillRt = Child(root, "Fill");
        fillRt.anchorMin = new Vector2(0.172f, 0.378f);
        fillRt.anchorMax = new Vector2(0.936f, 0.538f);
        fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
        Image fill = GetOrAdd<Image>(fillRt.gameObject);
        fill.sprite = fillSprite;
        fill.color = Color.white;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0f;
        fill.preserveAspect = false;
        fill.raycastTarget = false;

        RectTransform frameRt = Child(root, "Frame");
        frameRt.SetSiblingIndex(0);
        fillRt.SetSiblingIndex(1);
        frameRt.anchorMin = Vector2.zero; frameRt.anchorMax = Vector2.one;
        frameRt.offsetMin = frameRt.offsetMax = Vector2.zero;
        Image frame = GetOrAdd<Image>(frameRt.gameObject);
        frame.sprite = frameSprite;
        frame.type = Image.Type.Simple;
        frame.color = Color.white;
        frame.preserveAspect = false;
        frame.raycastTarget = false;

        var ui = GetOrAdd<DanceProgressUI>(root.gameObject);
        var so = new SerializedObject(ui);
        SetRef(so, "gameFlow", Object.FindAnyObjectByType<GameFlow>(FindObjectsInactive.Include));
        SetRef(so, "fill", fill);
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(fill); EditorUtility.SetDirty(frame);
        log.Add("Progress bar: GameplayPanel/HUD/DanceProgress (Fill under Frame, DanceProgressUI)");
    }

    // ---------------- Pose / Hold panel (bottom right) ----------------
    // Reuses the existing PosePanel and its text objects, so GameplayUIController keeps
    // writing pose number, pose name, timer and hold progress exactly as before.

    const float PoseW = 820f, PoseH = 300f;
    const float PoseFrameScale = 820f / 1774f;      // frame borders drawn at this scale

    static void ApplyPoseHoldPanel(Transform canvas, List<string> log)
    {
        Transform panel = canvas.Find("GameplayPanel/HUD/PosePanel");
        Sprite frameS = LoadSprite(PoseFramePath), backS = LoadSprite(PoseBackingPath), trackS = LoadSprite(HoldTrackPath),
               fillS = LoadSprite(HoldFillPath), iconS = LoadSprite(PoseIconPath), poseLblS = LoadSprite(PoseLabelPath),
               holdLblS = LoadSprite(HoldLabelPath), sparkS = LoadSprite(SparklesPath), badgeS = LoadSprite(TimerBadgePath);
        if (panel == null) { log.Add("SKIPPED pose panel (GameplayPanel/HUD/PosePanel not found)"); return; }
        if (frameS == null || backS == null || trackS == null || fillS == null || iconS == null || poseLblS == null
            || holdLblS == null || sparkS == null || badgeS == null)
        { log.Add("SKIPPED pose panel: one or more Pose/Hold sprites are missing"); return; }

        var prt = (RectTransform)panel;
        Undo.RecordObject(prt, "Apply UI Pack");
        prt.anchorMin = prt.anchorMax = new Vector2(1f, 0f);
        prt.pivot = new Vector2(1f, 0f);
        prt.anchoredPosition = new Vector2(-40f, 36f);
        prt.sizeDelta = new Vector2(PoseW, PoseH);
        var oldBg = panel.GetComponent<Image>();
        if (oldBg != null && oldBg.enabled) { Undo.RecordObject(oldBg, "Apply UI Pack"); oldBg.enabled = false; }
        DisableShadows(panel.gameObject);

        float mult = 1f / PoseFrameScale;
        Image back = Art(panel, "Backing", backS, Image.Type.Sliced, mult); Stretch(back.rectTransform); back.transform.SetSiblingIndex(0);
        Image frame = Art(panel, "Frame", frameS, Image.Type.Sliced, mult); Stretch(frame.rectTransform); frame.transform.SetSiblingIndex(1);

        Place(Art(panel, "Sparkles", sparkS).rectTransform, 4f, -4f, 46f, 44f);
        Place(Art(panel, "PoseIcon", iconS).rectTransform, 82f, 80f, 64f, 49f);
        Place(Art(panel, "PoseLabelArt", poseLblS).rectTransform, 154f, 81f, 160f, 48f);
        Place(Art(panel, "TimerBadge", badgeS).rectTransform, 570f, 134f, 180f, 57f);
        Place(Art(panel, "HoldLabelArt", holdLblS).rectTransform, 82f, 198f, 115f, 44f);

        PlaceText(panel, "PoseCounter", 326f, 80f, 230f, 50f, HorizontalAlignmentOptions.Left, 34f);
        PlaceText(panel, "PoseName", 86f, 138f, 470f, 50f, HorizontalAlignmentOptions.Left, 34f);
        PlaceText(panel, "TimerText", 630f, 134f, 116f, 57f, HorizontalAlignmentOptions.Center, 42f);
        PlaceText(panel, "HoldPercent", 602f, 200f, 80f, 40f, HorizontalAlignmentOptions.Center, 28f);

        // Old generic pieces replaced by art (hidden, not deleted).
        SetActive(panel.Find("TimeBar"), false);
        SetActive(panel.Find("HoldLabel"), false);

        // Hold bar: track art + existing Fill rect (resized by GameplayUIController) used as a mask
        // that reveals the full-length fill art from left to right.
        const float trackW = 388f, trackH = 34f;
        Transform bar = panel.Find("HoldBar");
        if (bar != null)
        {
            var brt = (RectTransform)bar;
            Place(brt, 208f, 203f, trackW, trackH);
            var trackImg = GetOrAdd<Image>(bar.gameObject);
            trackImg.sprite = trackS; trackImg.type = Image.Type.Sliced; trackImg.pixelsPerUnitMultiplier = 110f / trackH;
            trackImg.color = Color.white; trackImg.raycastTarget = false;
            EditorUtility.SetDirty(trackImg);

            Transform fill = bar.Find("Fill");
            if (fill != null)
            {
                var frt = (RectTransform)fill;
                Undo.RecordObject(frt, "Apply UI Pack");
                frt.anchorMin = new Vector2(0f, 0f);
                frt.anchorMax = new Vector2(Mathf.Clamp01(frt.anchorMax.x), 1f);
                frt.pivot = new Vector2(0f, 0.5f);
                frt.offsetMin = new Vector2(0f, 4f);
                frt.offsetMax = new Vector2(0f, -4f);
                var oldFill = fill.GetComponent<Image>();
                if (oldFill != null && oldFill.enabled) { Undo.RecordObject(oldFill, "Apply UI Pack"); oldFill.enabled = false; }
                GetOrAdd<RectMask2D>(fill.gameObject);

                Image art = Art(fill, "FillArt", fillS, Image.Type.Sliced, 90f / (trackH - 8f));
                var art_rt = art.rectTransform;
                art_rt.anchorMin = new Vector2(0f, 0f); art_rt.anchorMax = new Vector2(0f, 1f);
                art_rt.pivot = new Vector2(0f, 0.5f);
                art_rt.anchoredPosition = new Vector2(4f, 0f);
                art_rt.sizeDelta = new Vector2(trackW - 8f, 0f);
            }
            else log.Add("WARNING: PosePanel/HoldBar/Fill not found; hold fill not styled");
        }
        else log.Add("WARNING: PosePanel/HoldBar not found");

        // Order: backing, frame, decorations, then the dynamic text on top.
        foreach (string n in new[] { "Sparkles", "PoseIcon", "PoseLabelArt", "TimerBadge", "HoldLabelArt", "HoldBar",
                                     "PoseCounter", "PoseName", "TimerText", "HoldPercent" })
        {
            Transform c = panel.Find(n);
            if (c != null) c.SetAsLastSibling();
        }

        // The POSE word now comes from the label art.
        var hud = Object.FindAnyObjectByType<GameplayUIController>(FindObjectsInactive.Include);
        if (hud != null)
        {
            var so = new SerializedObject(hud);
            var p = so.FindProperty("counterIncludesPoseWord");
            if (p != null) p.boolValue = false;
            so.ApplyModifiedProperties();
        }
        log.Add("Pose/Hold panel: GameplayPanel/HUD/PosePanel restyled (bottom right)");
    }

    static Image Art(Transform parent, string name, Sprite sprite, Image.Type type = Image.Type.Simple, float mult = 1f)
    {
        RectTransform rt = Child(parent, name);
        Image img = GetOrAdd<Image>(rt.gameObject);
        img.sprite = sprite; img.type = type; img.pixelsPerUnitMultiplier = mult;
        img.preserveAspect = type == Image.Type.Simple;
        img.color = Color.white; img.raycastTarget = false;
        EditorUtility.SetDirty(img);
        return img;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // Top-left based placement inside a fixed-size panel.
    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        Undo.RecordObject(rt, "Apply UI Pack");
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    static void PlaceText(Transform panel, string name, float x, float y, float w, float h, HorizontalAlignmentOptions align, float maxSize)
    {
        Transform t = panel.Find(name);
        if (t == null) return;
        Place((RectTransform)t, x, y, w, h);
        var tmp = t.GetComponent<TMP_Text>();
        if (tmp == null) return;
        Undo.RecordObject(tmp, "Apply UI Pack");
        tmp.horizontalAlignment = align;
        tmp.verticalAlignment = VerticalAlignmentOptions.Middle;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Truncate;
        tmp.fontSizeMax = maxSize; tmp.fontSizeMin = 16f; tmp.enableAutoSizing = true;
        tmp.raycastTarget = false;
        EditorUtility.SetDirty(tmp);
    }

    // ---------------- HUD layout ----------------

    static void ApplyHudLayout(Transform canvas, List<string> log)
    {
        // Score panel: right edge aligned with the progress bar and pose panel (40 px margin),
        // centred in the space between them.
        var score = canvas.Find("GameplayPanel/GameplayBackground/ScorePanel") as RectTransform;
        if (score != null)
        {
            Undo.RecordObject(score, "Apply UI Pack");
            score.anchorMin = score.anchorMax = new Vector2(1f, 0.5f);
            score.pivot = new Vector2(0.5f, 0.5f);
            score.anchoredPosition = new Vector2(-40f - score.sizeDelta.x * 0.5f, 99f);
            log.Add("Score panel: right side, 40 px margin");
        }
        // Countdown / START! / GO! / FINISH! pop text: screen centre.
        var countdown = canvas.Find("GameplayPanel/HUD/Countdown") as RectTransform;
        if (countdown != null)
        {
            Undo.RecordObject(countdown, "Apply UI Pack");
            countdown.anchorMin = countdown.anchorMax = new Vector2(0.5f, 0.5f);
            countdown.pivot = new Vector2(0.5f, 0.5f);
            countdown.anchoredPosition = new Vector2(0f, 30f);
            var tmp = countdown.GetComponent<TMP_Text>();
            if (tmp != null) { Undo.RecordObject(tmp, "Apply UI Pack"); tmp.horizontalAlignment = HorizontalAlignmentOptions.Center; tmp.verticalAlignment = VerticalAlignmentOptions.Middle; }
            log.Add("Countdown/FINISH text: screen centre");
        }
    }

    // ---------------- Results ----------------

    static void ApplyResultsLayout(Transform canvas, List<string> log)
    {
        Transform results = canvas.Find("ResultsPanel");
        if (results == null) { log.Add("SKIPPED results layout"); return; }
        // Centre the card and the three buttons on screen (the HUD now uses both top corners).
        foreach (string n in new[] { "Card", "RetryButton", "ContinueButton", "MainMenuButton" })
        {
            var rt = results.Find(n) as RectTransform;
            if (rt == null) continue;
            Undo.RecordObject(rt, "Apply UI Pack");
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        }
        Transform card = results.Find("Card");
        if (card != null)
        {
            // Every text block is centred on the card's vertical axis; stat rows are a fixed-width
            // two-column table (label left, value right) clear of the corner star art.
            foreach (string n in new[] { "Title", "SongText", "RankText", "FinalScoreLabel", "FinalScoreValue" })
            {
                Transform t = card.Find(n);
                var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
                if (tmp == null) continue;
                var rt = (RectTransform)t;
                Undo.RecordObject(rt, "Apply UI Pack"); Undo.RecordObject(tmp, "Apply UI Pack");
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, rt.anchoredPosition.y);
                tmp.horizontalAlignment = HorizontalAlignmentOptions.Center;
                tmp.verticalAlignment = VerticalAlignmentOptions.Middle;
            }
            // Vertical rhythm inside the card art (top inner edge ~68 px, corner star from ~555 px).
            SetY(card, "Title", -70f, 40f);
            SetY(card, "SongText", -112f, 30f);
            SetY(card, "RankText", -144f, 126f);
            SetY(card, "FinalScoreLabel", -274f, 30f);
            SetY(card, "FinalScoreValue", -302f, 86f);
            SetY(card, "Divider", -394f, 3f);
            var divider = card.Find("Divider") as RectTransform;
            if (divider != null) divider.sizeDelta = new Vector2(260f, divider.sizeDelta.y); // same width as the stat rows
            SetY(card, "PerfectRow", -404f, 34f);
            SetY(card, "GoodRow", -438f, 34f);
            SetY(card, "MissRow", -472f, 34f);
            SetY(card, "AccuracyRow", -506f, 34f);
            foreach (string n in new[] { "PerfectRow", "GoodRow", "MissRow", "AccuracyRow" })
            {
                var row = card.Find(n) as RectTransform;
                if (row == null) continue;
                Undo.RecordObject(row, "Apply UI Pack");
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, row.anchoredPosition.y);
                row.sizeDelta = new Vector2(260f, row.sizeDelta.y);
                var label = row.Find("Label")?.GetComponent<TMP_Text>();
                var value = row.Find("Value")?.GetComponent<TMP_Text>();
                if (label != null) { Undo.RecordObject(label, "Apply UI Pack"); label.horizontalAlignment = HorizontalAlignmentOptions.Left; label.verticalAlignment = VerticalAlignmentOptions.Middle; }
                if (value != null) { Undo.RecordObject(value, "Apply UI Pack"); value.horizontalAlignment = HorizontalAlignmentOptions.Right; value.verticalAlignment = VerticalAlignmentOptions.Middle; }
            }
        }
        // One label size for the three buttons so they read as a set (fits "CONTINUE >").
        foreach (string n in new[] { "RetryButton", "ContinueButton", "MainMenuButton" })
            CapLabel(results.Find(n), 24f);
        log.Add("Results: card + buttons centred on screen, card text centred");
    }

    static void CapLabel(Transform button, float maxSize)
    {
        if (button == null) return;
        foreach (Transform c in button)
        {
            var tmp = c.GetComponent<TMP_Text>();
            if (tmp == null) continue;
            Undo.RecordObject(tmp, "Apply UI Pack");
            tmp.fontSizeMax = maxSize;
            tmp.fontSize = maxSize;
            EditorUtility.SetDirty(tmp);
            return;
        }
    }

    static void SetY(Transform parent, string name, float y, float height)
    {
        var rt = parent.Find(name) as RectTransform;
        if (rt == null) return;
        Undo.RecordObject(rt, "Apply UI Pack");
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, height);
    }

    static RectTransform Child(Transform parent, string name)
    {
        Transform t = parent.Find(name);
        if (t != null) { Undo.RecordObject(t, "Apply UI Pack"); return (RectTransform)t; }
        var go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Apply UI Pack");
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        if (c == null) c = Undo.AddComponent<T>(go);
        else Undo.RecordObject(c, "Apply UI Pack");
        return c;
    }
}
