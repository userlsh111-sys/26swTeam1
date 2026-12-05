using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Menu: BECOME AN IDOL > Build Gameplay HUD
// Builds the gameplay HUD and results screen into the OPEN scene and wires every reference.
// Safe to run again: existing objects (matched by name) are kept as they are and only
// missing ones are created, so manual tweaks survive. Fully undoable (Ctrl+Z).
public static class GameplayHUDBuilder
{
    private const string MaterialFolder = "Assets/DanceGame/Scripts/UI/Materials";
    private const string PanelSpritePath = "Assets/DanceGame/Scripts/UI/Backgrounds/panel1.png";

    private static readonly Color Pink = Hex("FF4FD8");
    private static readonly Color SoftPink = Hex("FF6EC7");
    private static readonly Color Lavender = Hex("C9A7FF");
    private static readonly Color Violet = Hex("B98CFF");
    private static readonly Color MissRed = Hex("E0566F");
    private static readonly Color PanelDark = new Color(0.07f, 0.02f, 0.15f, 0.82f);
    private static readonly Color TrackColor = new Color(1f, 1f, 1f, 0.12f);

    private static TMP_FontAsset font;
    private static Material glowPink, glowViolet;
    private static Sprite rounded;
    private static readonly List<string> log = new List<string>();

    [MenuItem("BECOME AN IDOL/Build Gameplay HUD")]
    public static void Build()
    {
        log.Clear();
        Scene scene = SceneManager.GetActiveScene();
        Canvas canvas = FindInScene<Canvas>(scene, c => c.isRootCanvas && c.name == "Canvas")
                        ?? FindInScene<Canvas>(scene, c => c.isRootCanvas);
        Transform gameplayPanel = canvas != null ? FindDeep(canvas.transform, "GameplayPanel") : null;
        if (gameplayPanel == null)
        {
            EditorUtility.DisplayDialog("Build Gameplay HUD", "Could not find Canvas/GameplayPanel in the open scene.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Build Gameplay HUD");
        int undoGroup = Undo.GetCurrentGroup();

        font = TMP_Settings.defaultFontAsset;
        rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        glowPink = GetOrCreateGlowMaterial("TMP Neon Pink", Pink, 0.45f);
        glowViolet = GetOrCreateGlowMaterial("TMP Neon Violet", Violet, 0.35f);

        GameFlow gameFlow = FindInScene<GameFlow>(scene, _ => true);
        AuditionFlow audition = FindInScene<AuditionFlow>(scene, _ => true);
        UIManager uiManager = FindInScene<UIManager>(scene, _ => true);

        ScoreUI scoreUI = BuildScorePanel(gameplayPanel);
        HudRefs hud = BuildHud(gameplayPanel);
        ResultsRefs results = BuildResults(canvas.transform, gameplayPanel);

        // ---- Wire references ----
        if (scoreUI != null) Wire(hud.controller, ("scoreUI", scoreUI));
        Wire(hud.controller,
            ("gameFlow", gameFlow), ("uiManager", uiManager), ("resultsFallback", results.ui),
            ("feedbackUI", hud.feedback), ("songInfoText", hud.songInfo), ("countdownText", hud.countdown),
            ("posePanel", hud.posePanel), ("poseCounterText", hud.poseCounter), ("poseNameText", hud.poseName),
            ("timerText", hud.timer), ("timerFill", hud.timerFill), ("timerFillGraphic", hud.timerFillGraphic),
            ("holdFill", hud.holdFill), ("holdFillGraphic", hud.holdFillGraphic), ("holdPercentText", hud.holdPercent),
            ("errorText", hud.error));
        WireStyle(hud.feedback, "perfect", glowPink);
        WireStyle(hud.feedback, "good", glowViolet);
        Wire(results.ui, ("gameFlow", gameFlow), ("uiManager", uiManager));

        if (uiManager != null)
        {
            var so = new SerializedObject(uiManager);
            SetIfEmpty(so, "mainMenuPanel", FindDeep(canvas.transform, "MainMenuPanel"));
            SetIfEmpty(so, "storyPanel", FindDeep(canvas.transform, "StoryPanel"));
            SetIfEmpty(so, "gameplayPanel", gameplayPanel);
            SetIfEmpty(so, "resultsPanel", results.root);
            SetIfEmpty(so, "gameFlow", gameFlow);
            SetIfEmpty(so, "auditionFlow", audition);
            so.ApplyModifiedProperties();
            log.Add("Wired UIManager panels and GameFlow/AuditionFlow.");
        }
        else log.Add("WARNING: no UIManager found; results fall back to ResultsUI directly and buttons do nothing.");

        if (audition != null)
        {
            var so = new SerializedObject(audition);
            SerializedProperty p = so.FindProperty("drawLegacyOverlay");
            if (p != null && p.boolValue)
            {
                p.boolValue = false;
                so.ApplyModifiedProperties();
                log.Add("AuditionFlow: turned off Draw Legacy Overlay (Menu/Playing/Result IMGUI boxes).");
            }
        }
        if (gameFlow == null) log.Add("WARNING: no GameFlow found in the scene; assign it on HUD and ResultsPanel.");

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = hud.controller.gameObject;
        Debug.Log("<b>Build Gameplay HUD</b> done. Save the scene (Ctrl+S) to keep it.\n- " + string.Join("\n- ", log));
    }

    // ======================= Score panel =======================

    private static ScoreUI BuildScorePanel(Transform gameplayPanel)
    {
        Transform panel = FindDeep(gameplayPanel, "ScorePanel");
        if (panel == null)
        {
            log.Add("WARNING: ScorePanel not found under GameplayPanel; score panel skipped.");
            return null;
        }
        var panelRect = (RectTransform)panel;
        bool created;

        RectTransform label = Child(panelRect, "ScoreLabel", out created);
        if (created)
        {
            Place(label, new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(260f, 40f));
            Text(label, "SCORE", 30f, Hex("F6B8FF"), TextAlignmentOptions.Center, glowViolet, FontStyles.Bold, 18f);
        }

        // Reuse the existing ScoreText as the score value.
        Transform existingValue = panelRect.Find("ScoreValue");
        Transform legacy = FindDeep(panelRect, "ScoreText");
        RectTransform value;
        if (existingValue == null && legacy != null)
        {
            Undo.RecordObject(legacy.gameObject, "Rename ScoreText");
            legacy.gameObject.name = "ScoreValue";
            value = (RectTransform)legacy;
            created = true;
            log.Add("Renamed existing ScoreText to ScoreValue and restyled it.");
        }
        else value = Child(panelRect, "ScoreValue", out created);
        if (created)
        {
            Undo.RecordObject(value, "Place ScoreValue");
            Place(value, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(300f, 100f));
            TextMeshProUGUI tmp = Text(value, "0000", 88f, Color.white, TextAlignmentOptions.Center, glowPink, FontStyles.Bold, 4f);
            Gradient(tmp, Color.white, Hex("FFB3EE"));
        }

        RectTransform divider = Child(panelRect, "Divider", out created);
        if (created)
        {
            Place(divider, new Vector2(0.5f, 1f), new Vector2(0f, -212f), new Vector2(240f, 3f));
            Img(divider, null, new Color(Pink.r, Pink.g, Pink.b, 0.7f));
        }

        TMP_Text perfect = Counter(panelRect, "PerfectCounter", "PERFECT", Pink, -232f, 260f, 44f, 28f, 32f);
        TMP_Text good = Counter(panelRect, "GoodCounter", "GOOD", Violet, -282f, 260f, 44f, 28f, 32f);
        TMP_Text miss = Counter(panelRect, "MissCounter", "MISS", MissRed, -332f, 260f, 44f, 28f, 32f);

        ScoreUI ui = GetOrAdd<ScoreUI>(panel.gameObject);
        Wire(ui, ("scoreValue", value.GetComponent<TMP_Text>()), ("perfectValue", perfect), ("goodValue", good), ("missValue", miss));
        return ui;
    }

    // ======================= HUD =======================

    private struct HudRefs
    {
        public GameplayUIController controller;
        public FeedbackUI feedback;
        public TMP_Text songInfo, countdown, poseCounter, poseName, timer, holdPercent, error;
        public GameObject posePanel;
        public RectTransform timerFill, holdFill;
        public Graphic timerFillGraphic, holdFillGraphic;
    }

    private static HudRefs BuildHud(Transform gameplayPanel)
    {
        var refs = new HudRefs();
        bool created;
        RectTransform hud = Child((RectTransform)gameplayPanel, "HUD", out created);
        if (created) Stretch(hud);
        hud.SetAsLastSibling();
        refs.controller = GetOrAdd<GameplayUIController>(hud.gameObject);

        // Song info: top of the right half (the left half is the skeleton stage).
        RectTransform song = Child(hud, "SongInfo", out created);
        if (created)
        {
            Place(song, new Vector2(0.75f, 1f), new Vector2(0f, -34f), new Vector2(640f, 70f));
            Img(song, rounded, PanelDark, Image.Type.Sliced);
            AddOutline(song, new Color(Pink.r, Pink.g, Pink.b, 0.75f));
        }
        RectTransform songText = Child(song, "SongInfoText", out created);
        if (created)
        {
            Stretch(songText);
            Text(songText, "RESCENE — Pretty Girl", 32f, Color.white, TextAlignmentOptions.Center, null, FontStyles.Bold, 2f);
        }
        refs.songInfo = songText.GetComponent<TMP_Text>();

        RectTransform error = Child(hud, "ErrorText", out created);
        if (created)
        {
            Place(error, new Vector2(0.75f, 1f), new Vector2(0f, -118f), new Vector2(880f, 50f));
            Text(error, "", 26f, MissRed, TextAlignmentOptions.Center, null, FontStyles.Bold, 0f);
            error.gameObject.SetActive(false);
        }
        refs.error = error.GetComponent<TMP_Text>();

        BuildPosePanel(hud, ref refs);

        // Countdown + feedback: centered on the dancer's half of the screen.
        RectTransform countdown = Child(hud, "Countdown", out created);
        if (created)
        {
            Place(countdown, new Vector2(0.25f, 0.5f), new Vector2(0f, 30f), new Vector2(760f, 320f), new Vector2(0.5f, 0.5f));
            TextMeshProUGUI tmp = Text(countdown, "", 230f, Color.white, TextAlignmentOptions.Center, glowPink, FontStyles.Bold, 6f);
            tmp.alpha = 0f;
        }
        refs.countdown = countdown.GetComponent<TMP_Text>();

        RectTransform feedback = Child(hud, "Feedback", out created);
        if (created)
        {
            Place(feedback, new Vector2(0.25f, 0.74f), Vector2.zero, new Vector2(800f, 230f), new Vector2(0.5f, 0.5f));
            GetOrAdd<CanvasGroup>(feedback.gameObject).alpha = 0f;
        }
        RectTransform grade = Child(feedback, "GradeText", out created);
        if (created)
        {
            Place(grade, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(800f, 150f));
            Text(grade, "PERFECT", 128f, Pink, TextAlignmentOptions.Center, glowPink, FontStyles.Bold | FontStyles.Italic, 8f);
        }
        RectTransform points = Child(feedback, "PointsText", out created);
        if (created)
        {
            Place(points, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(400f, 64f), new Vector2(0.5f, 0f));
            Text(points, "+100", 50f, Color.white, TextAlignmentOptions.Center, null, FontStyles.Bold, 4f);
        }
        refs.feedback = GetOrAdd<FeedbackUI>(feedback.gameObject);
        Wire(refs.feedback, ("gradeText", grade.GetComponent<TMP_Text>()), ("pointsText", points.GetComponent<TMP_Text>()));
        return refs;
    }

    private static void BuildPosePanel(RectTransform hud, ref HudRefs refs)
    {
        bool created;
        RectTransform pose = Child(hud, "PosePanel", out created);
        bool poseCreated = created;
        if (created)
        {
            Place(pose, new Vector2(0.75f, 0f), new Vector2(0f, 36f), new Vector2(860f, 170f), new Vector2(0.5f, 0f));
            Img(pose, rounded, PanelDark, Image.Type.Sliced);
            AddOutline(pose, new Color(Violet.r, Violet.g, Violet.b, 0.6f));
        }
        refs.posePanel = pose.gameObject;

        RectTransform counter = Child(pose, "PoseCounter", out created);
        if (created)
        {
            Place(counter, new Vector2(0f, 1f), new Vector2(28f, -16f), new Vector2(420f, 32f), new Vector2(0f, 1f));
            Text(counter, "POSE  1 / 3", 24f, Violet, TextAlignmentOptions.Left, null, FontStyles.Bold, 8f);
        }
        RectTransform name = Child(pose, "PoseName", out created);
        if (created)
        {
            Place(name, new Vector2(0f, 1f), new Vector2(28f, -46f), new Vector2(560f, 46f), new Vector2(0f, 1f));
            Text(name, "Pose name", 34f, Color.white, TextAlignmentOptions.Left, null, FontStyles.Bold, 1f);
        }
        RectTransform timer = Child(pose, "TimerText", out created);
        if (created)
        {
            Place(timer, new Vector2(1f, 1f), new Vector2(-28f, -10f), new Vector2(220f, 76f), new Vector2(1f, 1f));
            Text(timer, "6.0<size=55%>s</size>", 60f, SoftPink, TextAlignmentOptions.Right, glowPink, FontStyles.Bold, 2f);
        }

        Bar(pose, "TimeBar", new Vector2(28f, -100f), -28f, 8f, true, out RectTransform timeFill);
        refs.timerFill = timeFill;
        refs.timerFillGraphic = timeFill.GetComponent<Graphic>();

        RectTransform holdLabel = Child(pose, "HoldLabel", out created);
        if (created)
        {
            Place(holdLabel, new Vector2(0f, 0f), new Vector2(28f, 20f), new Vector2(110f, 36f), new Vector2(0f, 0f));
            Text(holdLabel, "HOLD", 24f, Violet, TextAlignmentOptions.Left, null, FontStyles.Bold, 8f);
        }
        Bar(pose, "HoldBar", new Vector2(140f, 28f), -124f, 20f, false, out RectTransform holdFill);
        refs.holdFill = holdFill;
        refs.holdFillGraphic = holdFill.GetComponent<Graphic>();

        RectTransform percent = Child(pose, "HoldPercent", out created);
        if (created)
        {
            Place(percent, new Vector2(1f, 0f), new Vector2(-28f, 18f), new Vector2(90f, 40f), new Vector2(1f, 0f));
            Text(percent, "0%", 28f, Color.white, TextAlignmentOptions.Right, null, FontStyles.Bold, 0f);
        }

        refs.poseCounter = counter.GetComponent<TMP_Text>();
        refs.poseName = name.GetComponent<TMP_Text>();
        refs.timer = timer.GetComponent<TMP_Text>();
        refs.holdPercent = percent.GetComponent<TMP_Text>();
        if (poseCreated) pose.gameObject.SetActive(false); // shown by the controller during play
    }

    // Horizontal track + fill. top=true anchors to the panel's top edge, otherwise the bottom.
    private static RectTransform Bar(RectTransform parent, string name, Vector2 leftAndY, float right, float height,
                                     bool top, out RectTransform fill)
    {
        bool created;
        RectTransform bar = Child(parent, name, out created);
        if (created)
        {
            float y = top ? 1f : 0f;
            bar.anchorMin = new Vector2(0f, y);
            bar.anchorMax = new Vector2(1f, y);
            bar.pivot = new Vector2(0.5f, y);
            bar.offsetMin = new Vector2(leftAndY.x, 0f);
            bar.offsetMax = new Vector2(right, 0f);
            bar.sizeDelta = new Vector2(bar.sizeDelta.x, height);
            bar.anchoredPosition = new Vector2(bar.anchoredPosition.x, leftAndY.y);
            Img(bar, rounded, TrackColor, Image.Type.Sliced);
        }
        fill = Child(bar, "Fill", out created);
        if (created)
        {
            Stretch(fill);
            Img(fill, rounded, top ? SoftPink : Violet, Image.Type.Sliced);
            fill.anchorMax = new Vector2(top ? 1f : 0f, 1f);
        }
        return bar;
    }

    // ======================= Results =======================

    private struct ResultsRefs { public ResultsUI ui; public GameObject root; }

    private static ResultsRefs BuildResults(Transform canvas, Transform gameplayPanel)
    {
        bool created;
        RectTransform root = Child((RectTransform)canvas, "ResultsPanel", out created);
        bool newPanel = created;
        if (created)
        {
            Stretch(root);
            root.SetSiblingIndex(gameplayPanel.GetSiblingIndex() + 1);
            GetOrAdd<CanvasGroup>(root.gameObject);
        }

        RectTransform dim = Child(root, "Dim", out created);
        if (created)
        {
            Stretch(dim);
            Img(dim, null, new Color(0.03f, 0f, 0.08f, 0.74f)).raycastTarget = true;
        }

        // Card sits on the right half; the left half stays free for the skeleton view.
        RectTransform card = Child(root, "Card", out created);
        if (created)
        {
            Place(card, new Vector2(0.75f, 0.5f), new Vector2(0f, 50f), new Vector2(540f, 850f), new Vector2(0.5f, 0.5f));
            Sprite frame = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);
            Image img = Img(card, frame, frame != null ? Color.white : PanelDark, frame != null ? Image.Type.Simple : Image.Type.Sliced);
            img.preserveAspect = true;
            if (frame == null) log.Add("WARNING: panel1.png sprite not found; results card uses a plain panel.");
        }

        SimpleText(card, "Title", "RESULTS", new Vector2(0f, -64f), new Vector2(400f, 44f), 34f, Hex("F6B8FF"), glowViolet, 20f);
        TMP_Text song = SimpleText(card, "SongText", "RESCENE — Pretty Girl", new Vector2(0f, -106f), new Vector2(440f, 32f), 24f, Lavender, null, 2f);
        TMP_Text rank = SimpleText(card, "RankText", "S", new Vector2(0f, -136f), new Vector2(300f, 130f), 120f, Color.white, glowPink, 0f);
        SimpleText(card, "FinalScoreLabel", "FINAL SCORE", new Vector2(0f, -270f), new Vector2(320f, 30f), 24f, Lavender, null, 10f);
        TMP_Text score = SimpleText(card, "FinalScoreValue", "0000", new Vector2(0f, -298f), new Vector2(440f, 88f), 78f, Color.white, glowPink, 4f);
        if (newPanel)
        {
            Gradient(rank as TextMeshProUGUI, Color.white, Pink);
            Gradient(score as TextMeshProUGUI, Color.white, Hex("FFB3EE"));
        }

        RectTransform divider = Child(card, "Divider", out created);
        if (created)
        {
            Place(divider, new Vector2(0.5f, 1f), new Vector2(0f, -394f), new Vector2(320f, 3f));
            Img(divider, null, new Color(Pink.r, Pink.g, Pink.b, 0.7f));
        }

        TMP_Text perfect = Counter(card, "PerfectRow", "PERFECT", Pink, -408f, 300f, 36f, 24f, 28f);
        TMP_Text good = Counter(card, "GoodRow", "GOOD", Violet, -446f, 300f, 36f, 24f, 28f);
        TMP_Text miss = Counter(card, "MissRow", "MISS", MissRed, -484f, 300f, 36f, 24f, 28f);
        TMP_Text accuracy = Counter(card, "AccuracyRow", "ACCURACY", Lavender, -522f, 300f, 36f, 24f, 28f);

        Button retry = MakeButton(root, "RetryButton", "RETRY", new Vector2(-135f, -440f), Pink, Color.white);
        Button menu = MakeButton(root, "MainMenuButton", "MAIN MENU", new Vector2(135f, -440f), PanelDark, Pink);

        ResultsUI ui = GetOrAdd<ResultsUI>(root.gameObject);
        Wire(ui, ("card", card), ("songText", song), ("rankText", rank), ("scoreValue", score),
            ("perfectValue", perfect), ("goodValue", good), ("missValue", miss), ("accuracyValue", accuracy),
            ("retryButton", retry), ("mainMenuButton", menu));

        if (newPanel) root.gameObject.SetActive(false);
        return new ResultsRefs { ui = ui, root = root.gameObject };
    }

    private static Button MakeButton(RectTransform parent, string name, string label, Vector2 offset, Color fill, Color outline)
    {
        bool created;
        RectTransform rt = Child(parent, name, out created);
        if (created)
        {
            Place(rt, new Vector2(0.75f, 0.5f), offset, new Vector2(250f, 78f), new Vector2(0.5f, 0.5f));
            Image img = Img(rt, rounded, fill, Image.Type.Sliced);
            img.raycastTarget = true;
            AddOutline(rt, new Color(outline.r, outline.g, outline.b, 0.85f));
            Button b = GetOrAdd<Button>(rt.gameObject);
            b.targetGraphic = img;
            ColorBlock colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.82f, 0.97f);
            colors.pressedColor = new Color(0.78f, 0.62f, 0.86f);
            colors.selectedColor = new Color(1f, 0.82f, 0.97f);
            colors.fadeDuration = 0.08f;
            b.colors = colors;
        }
        RectTransform text = Child(rt, "Label", out created);
        if (created)
        {
            Stretch(text);
            Text(text, label, 30f, Color.white, TextAlignmentOptions.Center, null, FontStyles.Bold, 6f);
        }
        return GetOrAdd<Button>(rt.gameObject);
    }

    // ======================= Shared pieces =======================

    // A row with a left-aligned label and a right-aligned value. Returns the value text.
    private static TMP_Text Counter(RectTransform parent, string name, string label, Color labelColor, float y,
                                    float width, float height, float labelSize, float valueSize)
    {
        bool created;
        RectTransform row = Child(parent, name, out created);
        if (created) Place(row, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(width, height));

        RectTransform l = Child(row, "Label", out created);
        if (created)
        {
            Stretch(l);
            Text(l, label, labelSize, labelColor, TextAlignmentOptions.Left, null, FontStyles.Bold, 6f);
        }
        RectTransform v = Child(row, "Value", out created);
        if (created)
        {
            Stretch(v);
            Text(v, "0", valueSize, Color.white, TextAlignmentOptions.Right, null, FontStyles.Bold, 0f);
        }
        return v.GetComponent<TMP_Text>();
    }

    private static TMP_Text SimpleText(RectTransform parent, string name, string text, Vector2 pos, Vector2 size,
                                       float fontSize, Color color, Material mat, float spacing)
    {
        bool created;
        RectTransform rt = Child(parent, name, out created);
        if (created)
        {
            Place(rt, new Vector2(0.5f, 1f), pos, size);
            Text(rt, text, fontSize, color, TextAlignmentOptions.Center, mat, FontStyles.Bold, spacing);
        }
        return rt.GetComponent<TMP_Text>();
    }

    private static Material GetOrCreateGlowMaterial(string name, Color glow, float outer)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        if (font == null || font.material == null) return null;

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/DanceGame/Scripts/UI", "Materials");

        var mat = new Material(font.material) { name = name };
        Shader sdf = Shader.Find("TextMeshPro/Distance Field");
        if (sdf != null) mat.shader = sdf;
        mat.EnableKeyword("GLOW_ON");
        mat.SetColor("_GlowColor", new Color(glow.r, glow.g, glow.b, 0.75f));
        mat.SetFloat("_GlowOffset", 0f);
        mat.SetFloat("_GlowInner", 0.05f);
        mat.SetFloat("_GlowOuter", outer);
        mat.SetFloat("_GlowPower", 0.85f);
        mat.SetFloat("_OutlineWidth", 0.08f);
        mat.SetColor("_OutlineColor", new Color(glow.r * 0.6f, glow.g * 0.4f, glow.b * 0.8f, 1f));
        AssetDatabase.CreateAsset(mat, path);
        log.Add("Created material " + path);
        return mat;
    }

    private static RectTransform Child(RectTransform parent, string name, out bool created)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            created = false;
            return existing as RectTransform;
        }
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        created = true;
        return (RectTransform)go.transform;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
    { Place(rt, anchor, position, size, anchor); }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
        rt.localScale = Vector3.one;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
    }

    private static TextMeshProUGUI Text(RectTransform rt, string text, float size, Color color,
                                        TextAlignmentOptions align, Material mat, FontStyles style, float spacing)
    {
        TextMeshProUGUI tmp = GetOrAdd<TextMeshProUGUI>(rt.gameObject);
        Undo.RecordObject(tmp, "Style text");
        if (font != null) tmp.font = font;
        if (mat != null) tmp.fontSharedMaterial = mat;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.fontStyle = style;
        tmp.characterSpacing = spacing;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void Gradient(TextMeshProUGUI tmp, Color top, Color bottom)
    {
        if (tmp == null) return;
        tmp.enableVertexGradient = true;
        tmp.colorGradient = new VertexGradient(top, top, bottom, bottom);
    }

    private static Image Img(RectTransform rt, Sprite sprite, Color color, Image.Type type = Image.Type.Simple)
    {
        Image img = GetOrAdd<Image>(rt.gameObject);
        img.sprite = sprite;
        img.type = sprite != null ? type : Image.Type.Simple;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void AddOutline(RectTransform rt, Color color)
    {
        Outline o = GetOrAdd<Outline>(rt.gameObject);
        o.effectColor = color;
        o.effectDistance = new Vector2(2f, -2f);
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : Undo.AddComponent<T>(go);
    }

    private static void Wire(Object target, params (string field, Object value)[] pairs)
    {
        if (target == null) return;
        var so = new SerializedObject(target);
        foreach (var pair in pairs)
        {
            string field = pair.field;
            Object value = pair.value;
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("Build Gameplay HUD: field '" + field + "' not found on " + target.GetType().Name); continue; }
            if (value != null) p.objectReferenceValue = value;
        }
        so.ApplyModifiedProperties();
    }

    private static void WireStyle(FeedbackUI feedback, string style, Material mat)
    {
        if (feedback == null || mat == null) return;
        var so = new SerializedObject(feedback);
        SerializedProperty p = so.FindProperty(style + ".material");
        if (p != null && p.objectReferenceValue == null) { p.objectReferenceValue = mat; so.ApplyModifiedProperties(); }
    }

    private static void SetIfEmpty(SerializedObject so, string field, Object value)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null || value == null || p.objectReferenceValue != null) return;
        if (value is Transform t && p.type.Contains("GameObject")) value = t.gameObject;
        p.objectReferenceValue = value;
    }

    private static T FindInScene<T>(Scene scene, System.Func<T, bool> match) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (T c in root.GetComponentsInChildren<T>(true))
                if (match(c)) return c;
        return null;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }
}
 