using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// Menu: BECOME AN IDOL > Build Story UI
// Builds the visual-novel StoryCanvas and the EndingCanvas inside the existing Canvas, creates the
// Korean TMP font assets, adds a CONTINUE button to the results screen and wires everything.
// Safe to run again: objects are matched by name and only missing ones are created. Undoable.
public static class StoryUIBuilder
{
    private const string FontDir = "Assets/DanceGame/Fonts";
    private const string StoryDir = "Assets/DanceGame/Story";
    private const string StageSpritePath = "Assets/DanceGame/Scripts/UI/Backgrounds/bg1.png";

    private static readonly Color Pink = Hex("FF4FD8");
    private static readonly Color SoftPink = Hex("FF6EC7");
    private static readonly Color Violet = Hex("B98CFF");
    private static readonly Color Lavender = Hex("C9A7FF");
    private static readonly Color PanelDark = new Color(0.06f, 0.02f, 0.14f, 0.88f);

    private static TMP_FontAsset body, bold;
    private static Material boldGlow;
    private static Sprite rounded, knob;
    private static readonly List<string> log = new List<string>();

    private struct CastMember
    {
        public string objectName, id, displayName, englishName;
        public Color nameColor, placeholderColor;
        public float x;
    }

    private static readonly CastMember[] Cast =
    {
        new CastMember { objectName = "PlayerPlaceholder", id = "player", displayName = "나", englishName = "PLAYER",
            nameColor = Hex("7FA8FF"), placeholderColor = Hex("6F86D6"), x = 0.22f },
        new CastMember { objectName = "ScoutPlaceholder", id = "scout", displayName = "스카우터", englishName = "SCOUT",
            nameColor = Hex("FFB347"), placeholderColor = Hex("E3963E"), x = 0.78f },
        new CastMember { objectName = "SaRaPlaceholder", id = "sara", displayName = "사라", englishName = "SA RA",
            nameColor = Hex("FF6EC7"), placeholderColor = Hex("E85BB8"), x = 0.5f },
    };

    [MenuItem("BECOME AN IDOL/Build Story UI")]
    public static void Build()
    {
        log.Clear();
        Scene scene = SceneManager.GetActiveScene();
        Canvas canvas = FindInScene<Canvas>(scene, c => c.isRootCanvas && c.name == "Canvas");
        if (canvas == null)
        {
            EditorUtility.DisplayDialog("Build Story UI", "Could not find the root 'Canvas' in the open scene.", "OK");
            return;
        }

        body = GetOrCreateFontAsset("GothicA1-Medium");
        bold = GetOrCreateFontAsset("GothicA1-Bold");
        if (body == null || bold == null)
        {
            EditorUtility.DisplayDialog("Build Story UI",
                "Korean fonts not found in " + FontDir + " (GothicA1-Medium.ttf / GothicA1-Bold.ttf).", "OK");
            return;
        }
        boldGlow = GetOrCreateGlowMaterial(bold, FontDir + "/GothicA1-Bold SDF Neon.mat");
        rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        Undo.SetCurrentGroupName("Build Story UI");
        int undoGroup = Undo.GetCurrentGroup();

        UIManager ui = FindInScene<UIManager>(scene, _ => true);
        GameFlow gameFlow = FindInScene<GameFlow>(scene, _ => true);
        var canvasRect = (RectTransform)canvas.transform;

        StoryDirector director = BuildStoryCanvas(canvasRect, out GameObject storyRoot, out bool storyCreated);
        EndingUI ending = BuildEndingCanvas(canvasRect, ui, out GameObject endingRoot, out bool endingCreated);

        StoryFlow flow = GetOrAdd<StoryFlow>(storyRoot);
        Wire(flow, ("uiManager", ui), ("director", director), ("endingUI", ending), ("gameFlow", gameFlow));
        var flowSo = new SerializedObject(flow);
        SetIfEmpty(flowSo, "introScript", AssetDatabase.LoadAssetAtPath<TextAsset>(StoryDir + "/Intro.txt"));
        SetIfEmpty(flowSo, "goodEndingScript", AssetDatabase.LoadAssetAtPath<TextAsset>(StoryDir + "/GoodEnding.txt"));
        SetIfEmpty(flowSo, "badEndingScript", AssetDatabase.LoadAssetAtPath<TextAsset>(StoryDir + "/BadEnding.txt"));
        flowSo.ApplyModifiedProperties();

        if (ui != null)
        {
            var so = new SerializedObject(ui);
            SetIfEmpty(so, "storyFlow", flow);
            SetIfEmpty(so, "visualNovelPanel", storyRoot);
            SetIfEmpty(so, "endingPanel", endingRoot);
            so.ApplyModifiedProperties();
            log.Add("Wired UIManager: Story Flow, Visual Novel Panel, Ending Panel.");
        }
        else log.Add("WARNING: no UIManager found in the scene.");

        BuildContinueButton(canvasRect);
        WireExitButton(canvasRect);

        if (storyCreated) storyRoot.SetActive(false);
        if (endingCreated) endingRoot.SetActive(false);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = storyRoot;
        Debug.Log("<b>Build Story UI</b> done. Save the scene (Ctrl+S) to keep it.\n- " + string.Join("\n- ", log));
    }

    // ===================================================== Story canvas

    private static StoryDirector BuildStoryCanvas(RectTransform canvas, out GameObject rootObject, out bool rootCreated)
    {
        bool created;
        RectTransform root = Child(canvas, "StoryCanvas", out created);
        rootCreated = created;
        if (created)
        {
            Stretch(root);
            root.SetAsLastSibling();
            log.Add("Created StoryCanvas.");
        }
        GetOrAdd<Canvas>(root.gameObject);
        GetOrAdd<GraphicRaycaster>(root.gameObject);
        rootObject = root.gameObject;
        StoryDirector director = GetOrAdd<StoryDirector>(root.gameObject);

        // --- Background (two layers for cross-fades)
        RectTransform bg = Child(root, "Background", out created);
        if (created) Stretch(bg);
        StoryBackgroundView bgA = BackgroundLayer(bg, "BackgroundA", 1f);
        StoryBackgroundView bgB = BackgroundLayer(bg, "BackgroundB", 0f);

        // --- Characters
        RectTransform layer = Child(root, "CharacterLayer", out created);
        if (created) Stretch(layer);
        var views = new List<Object>();
        foreach (CastMember m in Cast) views.Add(CharacterSlot(layer, m));

        // --- Click anywhere to advance
        RectTransform click = Child(root, "ClickCatcher", out created);
        if (created)
        {
            Stretch(click);
            Img(click, null, new Color(0f, 0f, 0f, 0f)).raycastTarget = true;
        }
        Wire(GetOrAdd<StoryClickArea>(click.gameObject), ("director", director));

        // --- Dialogue box
        RectTransform panel = Child(root, "DialoguePanel", out created);
        if (created)
        {
            panel.anchorMin = new Vector2(0f, 0f);
            panel.anchorMax = new Vector2(1f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.offsetMin = new Vector2(140f, 0f);
            panel.offsetMax = new Vector2(-140f, 0f);
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, 280f);
            panel.anchoredPosition = new Vector2(0f, 40f);
            Img(panel, rounded, PanelDark, Image.Type.Sliced);
            AddOutline(panel.gameObject, new Color(Pink.r, Pink.g, Pink.b, 0.9f), new Vector2(2f, -2f), false);
            AddOutline(panel.gameObject, new Color(Violet.r, Violet.g, Violet.b, 0.35f), new Vector2(6f, -6f), true);
            CanvasGroup g = GetOrAdd<CanvasGroup>(panel.gameObject);
            g.alpha = 0f;
            g.blocksRaycasts = false; // clicks fall through to ClickCatcher
        }

        RectTransform portrait = Child(panel, "Portrait", out created);
        if (created)
        {
            Place(portrait, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(212f, 212f), new Vector2(0f, 0.5f));
            Img(portrait, rounded, new Color(0.12f, 0.05f, 0.25f, 1f), Image.Type.Sliced);
            AddOutline(portrait.gameObject, new Color(Violet.r, Violet.g, Violet.b, 0.8f), new Vector2(2f, -2f), false);
        }
        RectTransform portraitPh = Child(portrait, "PortraitPlaceholder", out created);
        if (created)
        {
            Place(portraitPh, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(156f, 156f), new Vector2(0.5f, 0.5f));
            Img(portraitPh, knob, SoftPink);
        }
        RectTransform portraitInitial = Child(portrait, "PortraitInitial", out created);
        if (created)
        {
            Stretch(portraitInitial);
            Text(portraitInitial, "?", bold, 80f, Color.white, TextAlignmentOptions.Center);
        }
        RectTransform portraitArt = Child(portrait, "PortraitArt", out created);
        if (created)
        {
            Stretch(portraitArt, 6f);
            Image art = Img(portraitArt, null, Color.white);
            art.preserveAspect = true;
            art.enabled = false;
        }

        RectTransform plate = Child(panel, "CharacterNamePlate", out created);
        if (created)
        {
            Place(plate, new Vector2(0f, 1f), new Vector2(262f, 0f), new Vector2(380f, 62f), new Vector2(0f, 0.5f));
            Img(plate, rounded, Color.white, Image.Type.Sliced);
            GetOrAdd<UIVerticalGradient>(plate.gameObject).SetColors(Color.white, new Color(0.62f, 0.45f, 0.95f));
            AddOutline(plate.gameObject, new Color(1f, 1f, 1f, 0.35f), new Vector2(2f, -2f), false);
        }
        RectTransform nameRect = Child(plate, "CharacterName", out created);
        if (created)
        {
            Stretch(nameRect);
            Text(nameRect, "이름  NAME", bold, 30f, Color.white, TextAlignmentOptions.Center);
        }

        RectTransform dialogue = Child(panel, "DialogueText", out created);
        if (created)
        {
            Stretch(dialogue);
            dialogue.offsetMin = new Vector2(270f, 86f);
            dialogue.offsetMax = new Vector2(-80f, -50f);
            TextMeshProUGUI t = Text(dialogue, "대사가 여기에 표시됩니다.", body, 38f, Color.white, TextAlignmentOptions.TopLeft, wrap: true);
            t.lineSpacing = 8f;
        }
        RectTransform translation = Child(panel, "TranslationText", out created);
        if (created)
        {
            translation.anchorMin = new Vector2(0f, 0f);
            translation.anchorMax = new Vector2(1f, 0f);
            translation.pivot = new Vector2(0f, 0f);
            translation.offsetMin = new Vector2(270f, 24f);
            translation.offsetMax = new Vector2(-110f, 74f);
            Text(translation, "English translation", body, 25f, Lavender, TextAlignmentOptions.MidlineLeft, FontStyles.Italic, wrap: true);
        }
        RectTransform next = Child(panel, "NextIndicator", out created);
        if (created)
        {
            Place(next, new Vector2(1f, 0f), new Vector2(-48f, 42f), new Vector2(24f, 24f), new Vector2(0.5f, 0.5f));
            next.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Img(next, null, Pink);
            AddOutline(next.gameObject, new Color(1f, 1f, 1f, 0.6f), new Vector2(2f, -2f), false);
        }

        // --- Choices
        RectTransform choices = Child(root, "ChoicePanel", out created);
        if (created)
        {
            Stretch(choices);
            Img(choices, null, new Color(0f, 0f, 0f, 0.35f)).raycastTarget = true;
            CanvasGroup g = GetOrAdd<CanvasGroup>(choices.gameObject);
            g.alpha = 0f;
            g.blocksRaycasts = false;
            g.interactable = false;
        }
        RectTransform list = Child(choices, "ChoiceButtons", out created);
        if (created)
        {
            Place(list, new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(880f, 440f), new Vector2(0.5f, 0.5f));
            VerticalLayoutGroup v = GetOrAdd<VerticalLayoutGroup>(list.gameObject);
            v.spacing = 22f;
            v.childAlignment = TextAnchor.MiddleCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
        }
        RectTransform template = Child(list, "ChoiceButtonTemplate", out created);
        bool templateCreated = created;
        if (created)
        {
            Image img = Img(template, rounded, PanelDark, Image.Type.Sliced);
            img.raycastTarget = true;
            AddOutline(template.gameObject, new Color(Pink.r, Pink.g, Pink.b, 0.85f), new Vector2(2f, -2f), false);
            GetOrAdd<LayoutElement>(template.gameObject).preferredHeight = 108f;
            StyleButton(GetOrAdd<Button>(template.gameObject), img);
        }
        RectTransform templateLabel = Child(template, "Label", out created);
        if (created)
        {
            Stretch(templateLabel, 12f);
            Text(templateLabel, "선택지 | Choice", body, 34f, Color.white, TextAlignmentOptions.Center, wrap: true);
        }
        if (templateCreated) template.gameObject.SetActive(false);

        // --- Title card (montage captions)
        RectTransform title = Child(root, "TitleCard", out created);
        if (created)
        {
            Place(title, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1600f, 340f), new Vector2(0.5f, 0.5f));
            GetOrAdd<CanvasGroup>(title.gameObject).alpha = 0f;
        }
        RectTransform titleText = Child(title, "TitleText", out created);
        if (created)
        {
            Stretch(titleText);
            Text(titleText, "", bold, 108f, Color.white, TextAlignmentOptions.Center, mat: boldGlow, wrap: true);
        }

        // --- Skip
        RectTransform skip = Child(root, "SkipButton", out created);
        if (created)
        {
            Place(skip, new Vector2(1f, 1f), new Vector2(-36f, -30f), new Vector2(190f, 58f), new Vector2(1f, 1f));
            Image img = Img(skip, rounded, PanelDark, Image.Type.Sliced);
            img.raycastTarget = true;
            AddOutline(skip.gameObject, new Color(Violet.r, Violet.g, Violet.b, 0.8f), new Vector2(2f, -2f), false);
            StyleButton(GetOrAdd<Button>(skip.gameObject), img);
        }
        RectTransform skipLabel = Child(skip, "Label", out created);
        if (created)
        {
            Stretch(skipLabel);
            Text(skipLabel, "SKIP  ▶▶", bold, 24f, Lavender, TextAlignmentOptions.Center, spacing: 4f);
        }

        // --- Black fade overlay (topmost)
        RectTransform overlay = Child(root, "TransitionOverlay", out created);
        if (created)
        {
            Stretch(overlay);
            Img(overlay, null, Color.black);
            CanvasGroup g = GetOrAdd<CanvasGroup>(overlay.gameObject);
            g.alpha = 0f;
            g.blocksRaycasts = false;
        }

        // --- Wire the director
        Wire(director,
            ("backgroundA", bgA), ("backgroundB", bgB),
            ("dialogueGroup", panel.GetComponent<CanvasGroup>()), ("namePlate", plate.gameObject),
            ("namePlateGraphic", plate.GetComponent<Image>()), ("nameText", nameRect.GetComponent<TMP_Text>()),
            ("dialogueText", dialogue.GetComponent<TMP_Text>()), ("translationText", translation.GetComponent<TMP_Text>()),
            ("nextIndicator", next), ("portraitRoot", portrait.gameObject), ("portraitArt", portraitArt.GetComponent<Image>()),
            ("portraitPlaceholder", portraitPh.GetComponent<Image>()), ("portraitInitial", portraitInitial.GetComponent<TMP_Text>()),
            ("choicePanel", choices.GetComponent<CanvasGroup>()), ("choiceButtonTemplate", template.GetComponent<Button>()),
            ("titleGroup", title.GetComponent<CanvasGroup>()), ("titleText", titleText.GetComponent<TMP_Text>()),
            ("transitionOverlay", overlay.GetComponent<CanvasGroup>()), ("skipButton", skip.GetComponent<Button>()));

        var dso = new SerializedObject(director);
        SetArray(dso, "characters", views);
        // The debut stage already has real art in the project; the other locations stay placeholders.
        Sprite stage = AssetDatabase.LoadAssetAtPath<Sprite>(StageSpritePath);
        SerializedProperty bgs = dso.FindProperty("backgrounds");
        if (stage != null && bgs != null)
            for (int i = 0; i < bgs.arraySize; i++)
            {
                SerializedProperty e = bgs.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("id").stringValue == "debut_stage"
                    && e.FindPropertyRelative("sprite").objectReferenceValue == null)
                    e.FindPropertyRelative("sprite").objectReferenceValue = stage;
            }
        dso.ApplyModifiedProperties();
        return director;
    }

    private static StoryBackgroundView BackgroundLayer(RectTransform parent, string name, float alpha)
    {
        bool created;
        RectTransform rt = Child(parent, name, out created);
        if (created)
        {
            Stretch(rt);
            Img(rt, null, Color.white);
            GetOrAdd<UIVerticalGradient>(rt.gameObject).SetColors(Hex("1B1440"), Hex("6A2C70"));
            GetOrAdd<CanvasGroup>(rt.gameObject).alpha = alpha;
        }
        RectTransform label = Child(rt, "PlaceholderLabel", out created);
        if (created)
        {
            Place(label, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1700f, 320f), new Vector2(0.5f, 0.5f));
            Text(label, "<size=30%>PLACEHOLDER BACKGROUND</size>\nSTREET", bold, 96f, new Color(1f, 1f, 1f, 0.16f),
                TextAlignmentOptions.Center, spacing: 6f, wrap: true);
        }
        StoryBackgroundView view = GetOrAdd<StoryBackgroundView>(rt.gameObject);
        Wire(view, ("image", rt.GetComponent<Image>()), ("gradient", rt.GetComponent<UIVerticalGradient>()),
            ("placeholderLabel", label.GetComponent<TMP_Text>()));
        return view;
    }

    private static StoryCharacterView CharacterSlot(RectTransform layer, CastMember m)
    {
        bool created;
        RectTransform rt = Child(layer, m.objectName, out created);
        bool slotCreated = created;
        if (created)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(m.x, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(480f, 860f);
            rt.anchoredPosition = new Vector2(0f, 40f);
            CanvasGroup g = GetOrAdd<CanvasGroup>(rt.gameObject);
            g.alpha = 0f;
            g.blocksRaycasts = false;
        }
        RectTransform art = Child(rt, "Art", out created);
        if (created)
        {
            Stretch(art);
            Image img = Img(art, null, Color.white);
            img.preserveAspect = true;
            img.enabled = false;
        }
        RectTransform ph = Child(rt, "Placeholder", out created);
        if (created) Stretch(ph);
        RectTransform bodyRect = Child(ph, "Body", out created);
        if (created)
        {
            Place(bodyRect, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(330f, 560f), new Vector2(0.5f, 0f));
            Img(bodyRect, rounded, m.placeholderColor, Image.Type.Sliced);
        }
        RectTransform head = Child(ph, "Head", out created);
        if (created)
        {
            Place(head, new Vector2(0.5f, 0f), new Vector2(0f, 575f), new Vector2(210f, 210f), new Vector2(0.5f, 0f));
            Img(head, knob, m.placeholderColor);
        }
        RectTransform tag = Child(ph, "NameTag", out created);
        if (created)
        {
            Place(tag, new Vector2(0.5f, 0f), new Vector2(0f, 400f), new Vector2(320f, 120f), new Vector2(0.5f, 0.5f));
            Text(tag, m.englishName + "\n<size=50%>PLACEHOLDER</size>", bold, 44f, new Color(1f, 1f, 1f, 0.85f),
                TextAlignmentOptions.Center, spacing: 4f);
        }
        RectTransform expr = Child(ph, "ExpressionLabel", out created);
        if (created)
        {
            Place(expr, new Vector2(0.5f, 0f), new Vector2(0f, 310f), new Vector2(320f, 44f), new Vector2(0.5f, 0.5f));
            Text(expr, "", body, 28f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center);
        }

        StoryCharacterView view = GetOrAdd<StoryCharacterView>(rt.gameObject);
        var so = new SerializedObject(view);
        if (slotCreated)
        {
            so.FindProperty("characterId").stringValue = m.id;
            so.FindProperty("displayName").stringValue = m.displayName;
            so.FindProperty("englishName").stringValue = m.englishName;
            so.FindProperty("nameColor").colorValue = m.nameColor;
            so.FindProperty("placeholderColor").colorValue = m.placeholderColor;
        }
        so.FindProperty("artImage").objectReferenceValue = art.GetComponent<Image>();
        so.FindProperty("placeholderRoot").objectReferenceValue = ph.gameObject;
        so.FindProperty("expressionLabel").objectReferenceValue = expr.GetComponent<TMP_Text>();
        SetArray(so, "placeholderTinted", new List<Object> { bodyRect.GetComponent<Image>(), head.GetComponent<Image>() });
        so.ApplyModifiedProperties();
        return view;
    }

    // ===================================================== Ending canvas

    private static EndingUI BuildEndingCanvas(RectTransform canvas, UIManager ui, out GameObject rootObject, out bool rootCreated)
    {
        bool created;
        RectTransform root = Child(canvas, "EndingCanvas", out created);
        rootCreated = created;
        if (created)
        {
            Stretch(root);
            root.SetAsLastSibling();
            log.Add("Created EndingCanvas.");
        }
        GetOrAdd<Canvas>(root.gameObject);
        GetOrAdd<GraphicRaycaster>(root.gameObject);
        GetOrAdd<CanvasGroup>(root.gameObject);
        rootObject = root.gameObject;

        RectTransform bg = Child(root, "Background", out created);
        if (created)
        {
            Stretch(bg);
            Img(bg, null, Color.white);
            GetOrAdd<UIVerticalGradient>(bg.gameObject).SetColors(Hex("2A0A3D"), Pink);
        }
        RectTransform glows = Child(root, "Glows", out created);
        if (created)
        {
            Stretch(glows);
            Vector4[] spots = { new Vector4(0.1f, 0.85f, 260, 0), new Vector4(0.9f, 0.8f, 200, 0), new Vector4(0.75f, 0.2f, 320, 0),
                                new Vector4(0.35f, 0.15f, 180, 0), new Vector4(0.55f, 0.92f, 140, 0), new Vector4(0.95f, 0.45f, 120, 0) };
            for (int i = 0; i < spots.Length; i++)
            {
                RectTransform s = Child(glows, "Glow" + i, out bool glowCreated);
                if (!glowCreated) continue;
                Place(s, new Vector2(spots[i].x, spots[i].y), Vector2.zero, new Vector2(spots[i].z, spots[i].z), new Vector2(0.5f, 0.5f));
                Img(s, knob, new Color(1f, 0.6f, 0.95f, 0.14f));
            }
        }

        RectTransform character = Child(root, "CharacterPlaceholder", out created);
        if (created)
        {
            character.anchorMin = character.anchorMax = new Vector2(0.22f, 0f);
            character.pivot = new Vector2(0.5f, 0f);
            character.sizeDelta = new Vector2(480f, 860f);
            character.anchoredPosition = Vector2.zero;
        }
        RectTransform art = Child(character, "Art", out created);
        if (created)
        {
            Stretch(art);
            Image img = Img(art, null, Color.white);
            img.preserveAspect = true;
            img.enabled = false;
        }
        RectTransform ph = Child(character, "Placeholder", out created);
        if (created) Stretch(ph);
        RectTransform bodyRect = Child(ph, "Body", out created);
        if (created)
        {
            Place(bodyRect, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(330f, 560f), new Vector2(0.5f, 0f));
            Img(bodyRect, rounded, SoftPink, Image.Type.Sliced);
        }
        RectTransform head = Child(ph, "Head", out created);
        if (created)
        {
            Place(head, new Vector2(0.5f, 0f), new Vector2(0f, 575f), new Vector2(210f, 210f), new Vector2(0.5f, 0f));
            Img(head, knob, SoftPink);
        }
        RectTransform tag = Child(ph, "Label", out created);
        if (created)
        {
            Place(tag, new Vector2(0.5f, 0f), new Vector2(0f, 400f), new Vector2(320f, 120f), new Vector2(0.5f, 0.5f));
            Text(tag, "SA RA\n<size=55%>PLACEHOLDER</size>", bold, 44f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Center, spacing: 4f);
        }

        RectTransform content = Child(root, "Content", out created);
        if (created) Place(content, new Vector2(0.62f, 0.5f), new Vector2(0f, 20f), new Vector2(1150f, 600f), new Vector2(0.5f, 0.5f));
        RectTransform title = Child(content, "EndingTitle", out created);
        if (created)
        {
            Place(title, new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(1150f, 170f), new Vector2(0.5f, 0.5f));
            Text(title, "DEBUT SUCCESS!", bold, 104f, Color.white, TextAlignmentOptions.Center, spacing: 4f, mat: boldGlow);
        }
        RectTransform divider = Child(content, "Divider", out created);
        if (created)
        {
            Place(divider, new Vector2(0.5f, 0.5f), new Vector2(0f, 76f), new Vector2(560f, 3f), new Vector2(0.5f, 0.5f));
            Img(divider, null, new Color(1f, 1f, 1f, 0.6f));
        }
        RectTransform description = Child(content, "EndingDescription", out created);
        if (created)
        {
            Place(description, new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(1150f, 80f), new Vector2(0.5f, 0.5f));
            Text(description, "YOUR JOURNEY AS AN IDOL HAS BEGUN.", bold, 40f, new Color(1f, 0.9f, 1f), TextAlignmentOptions.Center, spacing: 6f);
        }
        Button retry = EndingButton(content, "RetryButton", "PLAY AGAIN", new Vector2(-165f, -120f), Pink, Color.white, out TMP_Text retryLabel);
        Button menu = EndingButton(content, "MainMenuButton", "MAIN MENU", new Vector2(165f, -120f), PanelDark, Pink, out TMP_Text menuLabel);

        EndingUI ending = GetOrAdd<EndingUI>(root.gameObject);
        Wire(ending, ("uiManager", ui), ("background", bg.GetComponent<Image>()), ("backgroundGradient", bg.GetComponent<UIVerticalGradient>()),
            ("titleText", title.GetComponent<TMP_Text>()), ("descriptionText", description.GetComponent<TMP_Text>()),
            ("characterArt", art.GetComponent<Image>()), ("characterPlaceholder", ph.gameObject),
            ("characterLabel", tag.GetComponent<TMP_Text>()), ("content", content),
            ("retryButton", retry), ("retryLabel", retryLabel), ("mainMenuButton", menu), ("mainMenuLabel", menuLabel));
        var so = new SerializedObject(ending);
        SetArray(so, "characterTinted", new List<Object> { bodyRect.GetComponent<Image>(), head.GetComponent<Image>() });
        so.ApplyModifiedProperties();
        return ending;
    }

    private static Button EndingButton(RectTransform parent, string name, string label, Vector2 pos, Color fill, Color outline, out TMP_Text text)
    {
        bool created;
        RectTransform rt = Child(parent, name, out created);
        if (created)
        {
            Place(rt, new Vector2(0.5f, 0.5f), pos, new Vector2(300f, 86f), new Vector2(0.5f, 0.5f));
            Image img = Img(rt, rounded, fill, Image.Type.Sliced);
            img.raycastTarget = true;
            AddOutline(rt.gameObject, new Color(outline.r, outline.g, outline.b, 0.85f), new Vector2(2f, -2f), false);
            StyleButton(GetOrAdd<Button>(rt.gameObject), img);
        }
        RectTransform l = Child(rt, "Label", out created);
        if (created)
        {
            Stretch(l);
            Text(l, label, bold, 30f, Color.white, TextAlignmentOptions.Center, spacing: 4f);
        }
        text = l.GetComponent<TMP_Text>();
        return GetOrAdd<Button>(rt.gameObject);
    }

    // ===================================================== Results CONTINUE + Exit

    private static void BuildContinueButton(RectTransform canvas)
    {
        Transform results = FindDeep(canvas, "ResultsPanel");
        if (results == null) { log.Add("WARNING: ResultsPanel not found; CONTINUE button skipped."); return; }
        Transform existing = results.Find("ContinueButton");
        Transform retry = results.Find("RetryButton");
        Transform menu = results.Find("MainMenuButton");
        GameObject cont = existing != null ? existing.gameObject : null;

        if (cont == null && retry != null)
        {
            cont = Object.Instantiate(retry.gameObject, results);
            cont.name = "ContinueButton";
            Undo.RegisterCreatedObjectUndo(cont, "Create ContinueButton");
            TMP_Text label = cont.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "CONTINUE  >";

            // Three buttons in a row: RETRY | CONTINUE (primary) | MAIN MENU.
            Layout(retry, -250f);
            Layout(cont.transform, 0f);
            if (menu != null) Layout(menu, 250f);

            // RETRY becomes a secondary (dark) button so CONTINUE stands out.
            Image retryImg = retry.GetComponent<Image>();
            Image menuImg = menu != null ? menu.GetComponent<Image>() : null;
            if (retryImg != null && menuImg != null) { Undo.RecordObject(retryImg, "Style Retry"); retryImg.color = menuImg.color; }
            Outline retryOutline = retry.GetComponent<Outline>();
            Outline menuOutline = menu != null ? menu.GetComponent<Outline>() : null;
            if (retryOutline != null && menuOutline != null) { Undo.RecordObject(retryOutline, "Style Retry"); retryOutline.effectColor = menuOutline.effectColor; }
            log.Add("Added CONTINUE button to ResultsPanel (RETRY restyled as secondary).");
        }
        ResultsUI results_ = results.GetComponent<ResultsUI>();
        if (results_ != null && cont != null)
        {
            var so = new SerializedObject(results_);
            SetIfEmpty(so, "continueButton", cont.GetComponent<Button>());
            so.ApplyModifiedProperties();
        }
    }

    private static void Layout(Transform button, float x)
    {
        var rt = (RectTransform)button;
        Undo.RecordObject(rt, "Layout results buttons");
        rt.sizeDelta = new Vector2(230f, rt.sizeDelta.y);
        rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
    }

    private static void WireExitButton(RectTransform canvas)
    {
        Transform exit = FindDeep(canvas, "ExitButton");
        Button button = exit != null ? exit.GetComponent<Button>() : null;
        if (button == null) { log.Add("WARNING: ExitButton not found."); return; }
        ExitGame quit = GetOrAdd<ExitGame>(exit.gameObject);
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            if (button.onClick.GetPersistentMethodName(i) == "QuitGame") return;
        Undo.RecordObject(button, "Wire Exit button");
        UnityEventTools.AddPersistentListener(button.onClick, quit.QuitGame);
        log.Add("Wired ExitButton -> ExitGame.QuitGame.");
    }

    // ===================================================== Fonts

    private static TMP_FontAsset GetOrCreateFontAsset(string baseName)
    {
        string assetPath = FontDir + "/" + baseName + " SDF.asset";
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null) return existing;
        Font font = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/" + baseName + ".ttf");
        if (font == null) return null;

        TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
            AtlasPopulationMode.Dynamic, true);
        if (asset == null) return null;
        asset.name = baseName + " SDF";
        AssetDatabase.CreateAsset(asset, assetPath);
        asset.material.name = asset.name + " Material";
        asset.atlasTexture.name = asset.name + " Atlas";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
        if (TMP_Settings.defaultFontAsset != null)
            asset.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        log.Add("Created dynamic font asset " + assetPath);
        return asset;
    }

    private static Material GetOrCreateGlowMaterial(TMP_FontAsset font, string path)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        var mat = new Material(font.material) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
        Shader sdf = Shader.Find("TextMeshPro/Distance Field");
        if (sdf != null) mat.shader = sdf;
        mat.EnableKeyword("GLOW_ON");
        mat.SetColor("_GlowColor", new Color(Pink.r, Pink.g, Pink.b, 0.75f));
        mat.SetFloat("_GlowOffset", 0f);
        mat.SetFloat("_GlowInner", 0.05f);
        mat.SetFloat("_GlowOuter", 0.45f);
        mat.SetFloat("_GlowPower", 0.85f);
        mat.SetFloat("_OutlineWidth", 0.08f);
        mat.SetColor("_OutlineColor", new Color(0.6f, 0.15f, 0.55f, 1f));
        AssetDatabase.CreateAsset(mat, path);
        log.Add("Created material " + path);
        return mat;
    }

    // ===================================================== Helpers

    private static RectTransform Child(RectTransform parent, string name, out bool created)
    {
        Transform existing = parent.Find(name);
        if (existing != null) { created = false; return existing as RectTransform; }
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        created = true;
        return (RectTransform)go.transform;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
        rt.localScale = Vector3.one;
    }

    private static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        rt.localScale = Vector3.one;
    }

    private static TextMeshProUGUI Text(RectTransform rt, string text, TMP_FontAsset font, float size, Color color,
        TextAlignmentOptions align, FontStyles style = FontStyles.Normal, float spacing = 0f, Material mat = null, bool wrap = false)
    {
        TextMeshProUGUI tmp = GetOrAdd<TextMeshProUGUI>(rt.gameObject);
        tmp.font = font;
        if (mat != null) tmp.fontSharedMaterial = mat;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.fontStyle = style;
        tmp.characterSpacing = spacing;
        tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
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

    private static void AddOutline(GameObject go, Color color, Vector2 distance, bool additional)
    {
        Outline o = additional ? Undo.AddComponent<Outline>(go) : GetOrAdd<Outline>(go);
        o.effectColor = color;
        o.effectDistance = distance;
    }

    private static void StyleButton(Button b, Graphic target)
    {
        b.targetGraphic = target;
        ColorBlock colors = b.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.82f, 0.97f);
        colors.pressedColor = new Color(0.78f, 0.62f, 0.86f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        b.colors = colors;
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
            SerializedProperty p = so.FindProperty(pair.field);
            if (p == null) { Debug.LogWarning("Build Story UI: field '" + pair.field + "' not found on " + target.GetType().Name); continue; }
            if (pair.value != null) p.objectReferenceValue = pair.value;
        }
        so.ApplyModifiedProperties();
    }

    private static void SetIfEmpty(SerializedObject so, string field, Object value)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null || value == null || p.objectReferenceValue != null) return;
        p.objectReferenceValue = value;
    }

    private static void SetArray(SerializedObject so, string field, List<Object> values)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null) return;
        p.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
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
