using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Menu: BECOME AN IDOL > Apply Art Pack
// Hooks the final art in Assets/DanceGame/Art into the existing story/ending UI:
//   1. Imports every art image as a UI Sprite (alpha kept, no mipmaps).
//   2. Assigns character sprites + expressions, background / cutscene sprites, ending art.
//   3. Small layout fixes for the real art (character slot size, portrait crop, aspect-correct backgrounds).
// No runtime code is changed. Safe to run again; fully undoable for scene changes.
public static class ArtPackIntegrator
{
    private const string Art = "Assets/DanceGame/Art";
    private static readonly List<string> log = new List<string>();
    private static readonly List<string> missing = new List<string>();

    // Story background id -> art file (relative to Art/). cs01..cs06 are cutscenes.
    private static readonly string[,] Backgrounds =
    {
        { "street",        "STREET  ·  거리",                "Backgrounds/bg_street" },
        { "agency",        "IDOL AGENCY  ·  기획사 앞",       "Backgrounds/bg_agency_exterior" },
        { "audition_room", "AUDITION ROOM  ·  오디션장",      "Backgrounds/bg_audition_room" },
        { "debut_stage",   "DEBUT STAGE  ·  데뷔 무대",       "Backgrounds/bg_debut_stage" },
        { "contract",      "CONTRACT SIGNING  ·  계약",       "Backgrounds/bg_contract_signing" },
        { "fans",          "FANS  ·  팬",                     "Backgrounds/bg_fans" },
        { "lightsticks",   "PURPLE LIGHTSTICKS  ·  응원봉",   "Backgrounds/bg_fans" }, // no separate art; bg_fans shows lightsticks
        { "announcement",  "DEBUT ANNOUNCEMENT  ·  데뷔 발표", "Backgrounds/bg_debut_announcement" },
        { "cs01", "CS01  ·  Scout notices the player", "Cutscenes/CS01_ScoutNoticesPlayer" },
        { "cs02", "CS02  ·  Agency arrival",           "Cutscenes/CS02_AgencyArrival" },
        { "cs03", "CS03  ·  First meeting with Sa Ra", "Cutscenes/CS03_FirstMeetingSaRa" },
        { "cs04", "CS04  ·  Contract signing",         "Cutscenes/CS04_ContractSigning" },
        { "cs05", "CS05  ·  Idol debut",               "Cutscenes/CS05_IdolDebut" },
        { "cs06", "CS06  ·  Audition failed",          "Cutscenes/CS06_AuditionFailed" },
    };

    private const float ArtAspect = 16f / 9f;                    // all backgrounds / cutscenes are 1672x941
    private static readonly Vector2 BustSlot = new Vector2(713f, 780f); // 1199x1312 busts, proportions kept
    private static readonly Color PlayerGray = new Color(0.66f, 0.66f, 0.69f, 1f);

    [MenuItem("BECOME AN IDOL/Apply Art Pack")]
    public static void Apply()
    {
        log.Clear();
        missing.Clear();

        ConfigureImporters();

        Scene scene = SceneManager.GetActiveScene();
        StoryDirector director = FindInScene<StoryDirector>(scene);
        StoryFlow flow = FindInScene<StoryFlow>(scene);
        EndingUI ending = FindInScene<EndingUI>(scene);
        if (director == null || flow == null || ending == null)
        {
            EditorUtility.DisplayDialog("Apply Art Pack",
                "StoryCanvas / EndingCanvas not found. Run 'BECOME AN IDOL > Build Story UI' first.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Apply Art Pack");
        int undoGroup = Undo.GetCurrentGroup();

        AssignBackgrounds(director);
        foreach (StoryCharacterView view in FindAllInScene<StoryCharacterView>(scene))
        {
            if (view.Id == "scout") AssignCharacter(view, "agent", new[] { "neutral", "smiling", "excited", "shocked" });
            else if (view.Id == "sara") AssignCharacter(view, "sara", new[] { "neutral", "smiling", "worried" });
            else if (view.Id == "player")
            {
                // Real player art if present; otherwise keep the gray silhouette.
                if (AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/Characters/player_neutral.png") != null)
                    AssignCharacter(view, "player", new[] { "neutral", "confused", "shy" });
                else StylePlayer(view);
            }
        }
        FixPortraitCrop(director.transform);
        AddEnvelopeFitter(director.transform.Find("Background/BackgroundA"));
        AddEnvelopeFitter(director.transform.Find("Background/BackgroundB"));
        AssignEndings(flow, ending);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        string summary = "<b>Apply Art Pack</b> done. Save the scene (Ctrl+S) to keep it.\n- " + string.Join("\n- ", log);
        if (missing.Count > 0) Debug.LogWarning(summary + "\nMISSING:\n- " + string.Join("\n- ", missing));
        else Debug.Log(summary + "\n- All art references resolved (0 missing).");
    }

    // ------------------------------------------------------------------ import settings

    private static void ConfigureImporters()
    {
        string[] folders = { Art + "/Backgrounds", Art + "/Characters", Art + "/Cutscenes", Art + "/Logo", Art + "/DancePoses" };
        int changedCount = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", folders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;
            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (importer.DoesSourceTextureHaveAlpha() && !importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
            if (importer.maxTextureSize < 2048) { importer.maxTextureSize = 2048; changed = true; }
            if (!changed) continue;
            importer.SaveAndReimport();
            changedCount++;
        }
        log.Add("Import settings: " + changedCount + " image(s) set to Sprite (2D and UI).");
    }

    private static Sprite Load(string relativePath)
    {
        string path = Art + "/" + relativePath + ".png";
        Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (s == null) missing.Add(path);
        return s;
    }

    // ------------------------------------------------------------------ story backgrounds / cutscenes

    private static void AssignBackgrounds(StoryDirector director)
    {
        var so = new SerializedObject(director);
        SerializedProperty list = so.FindProperty("backgrounds");
        for (int i = 0; i < Backgrounds.GetLength(0); i++)
        {
            string id = Backgrounds[i, 0];
            SerializedProperty entry = null;
            for (int j = 0; j < list.arraySize; j++)
                if (list.GetArrayElementAtIndex(j).FindPropertyRelative("id").stringValue == id)
                    entry = list.GetArrayElementAtIndex(j);
            if (entry == null)
            {
                list.InsertArrayElementAtIndex(list.arraySize);
                entry = list.GetArrayElementAtIndex(list.arraySize - 1);
                entry.FindPropertyRelative("id").stringValue = id;
                entry.FindPropertyRelative("top").colorValue = Color.black;
                entry.FindPropertyRelative("bottom").colorValue = Color.black;
            }
            entry.FindPropertyRelative("displayName").stringValue = Backgrounds[i, 1];
            entry.FindPropertyRelative("sprite").objectReferenceValue = Load(Backgrounds[i, 2]);
        }
        so.ApplyModifiedProperties();
        log.Add("Story backgrounds: " + Backgrounds.GetLength(0) + " ids assigned (7 locations + lightsticks + cs01–cs06).");
    }

    private static void AddEnvelopeFitter(Transform layer)
    {
        if (layer == null) { missing.Add("StoryCanvas background layer"); return; }
        AspectRatioFitter fitter = layer.GetComponent<AspectRatioFitter>();
        if (fitter == null) fitter = Undo.AddComponent<AspectRatioFitter>(layer.gameObject);
        Undo.RecordObject(fitter, "Background fitter");
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = ArtAspect;
    }

    // ------------------------------------------------------------------ characters

    private static void AssignCharacter(StoryCharacterView view, string prefix, string[] expressions)
    {
        var so = new SerializedObject(view);
        so.FindProperty("defaultSprite").objectReferenceValue = Load("Characters/" + prefix + "_neutral");
        SerializedProperty list = so.FindProperty("expressions");
        list.arraySize = expressions.Length;
        for (int i = 0; i < expressions.Length; i++)
        {
            SerializedProperty e = list.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("name").stringValue = expressions[i];
            e.FindPropertyRelative("sprite").objectReferenceValue = Load("Characters/" + prefix + "_" + expressions[i]);
        }
        so.ApplyModifiedProperties();

        var rect = (RectTransform)view.transform;
        Undo.RecordObject(rect, "Character slot size");
        rect.sizeDelta = BustSlot;                       // bottom stays behind the dialogue box, face above it
        rect.anchoredPosition = new Vector2(0f, 40f);
        log.Add(view.name + ": default + " + expressions.Length + " expressions (" + string.Join(", ", expressions) + ").");
    }

    private static void StylePlayer(StoryCharacterView view)
    {
        var so = new SerializedObject(view);
        so.FindProperty("placeholderColor").colorValue = PlayerGray;
        so.FindProperty("nameColor").colorValue = new Color(0.78f, 0.78f, 0.82f, 1f);
        so.ApplyModifiedProperties();
        // The silhouette *is* the player's final design: hide the development labels only.
        foreach (string label in new[] { "Placeholder/NameTag", "Placeholder/ExpressionLabel" })
        {
            Transform t = view.transform.Find(label);
            if (t != null && t.gameObject.activeSelf) { Undo.RecordObject(t.gameObject, "Hide label"); t.gameObject.SetActive(false); }
        }
        log.Add("Player: gender-neutral gray silhouette kept; development labels hidden.");
    }

    // Shows the face of a bust sprite inside the square dialogue-box portrait.
    private static void FixPortraitCrop(Transform storyRoot)
    {
        Transform portrait = storyRoot.Find("DialoguePanel/Portrait");
        Transform art = portrait != null ? portrait.Find("PortraitArt") : null;
        if (art == null) { missing.Add("DialoguePanel/Portrait/PortraitArt"); return; }
        if (portrait.GetComponent<RectMask2D>() == null) Undo.AddComponent<RectMask2D>(portrait.gameObject);
        var rect = (RectTransform)art;
        Undo.RecordObject(rect, "Portrait crop");
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(400f, 438f);         // same 1199:1312 ratio as the busts
        rect.anchoredPosition = new Vector2(0f, 6f);
        log.Add("Dialogue portrait: masked face crop of the speaker's current sprite.");
    }

    // ------------------------------------------------------------------ ending screens

    private static void AssignEndings(StoryFlow flow, EndingUI ending)
    {
        var so = new SerializedObject(flow);
        so.FindProperty("goodScreen.background").objectReferenceValue = Load("Backgrounds/bg_debut_stage");
        so.FindProperty("goodScreen.character").objectReferenceValue = Load("Characters/sara_smiling");
        so.FindProperty("badScreen.background").objectReferenceValue = Load("Backgrounds/bg_audition_room");
        so.FindProperty("badScreen.character").objectReferenceValue = Load("Characters/sara_neutral");
        so.ApplyModifiedProperties();

        Transform root = ending.transform;
        Transform bg = root.Find("Background");
        AddEnvelopeFitter(bg);

        // Dim layer so the big title stays readable over detailed artwork.
        Transform dim = root.Find("Dim");
        if (dim == null && bg != null)
        {
            var go = new GameObject("Dim", typeof(RectTransform));
            go.layer = root.gameObject.layer;
            go.transform.SetParent(root, false);
            Undo.RegisterCreatedObjectUndo(go, "Create Dim");
            go.transform.SetSiblingIndex(bg.GetSiblingIndex() + 1);
            var r = (RectTransform)go.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            Image img = go.AddComponent<Image>();
            img.color = new Color(0.05f, 0f, 0.1f, 0.5f);
            img.raycastTarget = false;
        }

        Transform character = root.Find("CharacterPlaceholder");
        if (character != null)
        {
            var r = (RectTransform)character;
            Undo.RecordObject(r, "Ending character size");
            r.anchorMin = r.anchorMax = new Vector2(0.19f, 0f);
            r.sizeDelta = new Vector2(720f, 788f);
            r.anchoredPosition = Vector2.zero;
        }
        log.Add("Ending screens: Sa Ra art + bg_debut_stage (good) / bg_audition_room (bad), dimmed for readability.");
    }

    // ------------------------------------------------------------------ helpers

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T c = root.GetComponentInChildren<T>(true);
            if (c != null) return c;
        }
        return null;
    }

    private static List<T> FindAllInScene<T>(Scene scene) where T : Component
    {
        var all = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects()) all.AddRange(root.GetComponentsInChildren<T>(true));
        return all;
    }
}
