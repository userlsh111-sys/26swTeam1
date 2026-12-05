using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// BECOME AN IDOL > Build Dance Choreography
// Fills the EXISTING GameFlow (team lead's scoring / hold logic, unchanged) with:
//  * Pose Library: 12 unique Sara poses (Art/DancePoses), each with line (bone) targets for the arms.
//  * Dance Sequence: 19 timed events taken from the 17.46 s reference video (repeats preserved).
// and adds the Sara target image to the gameplay HUD. Idempotent.
//
// Coordinates: the player sees themselves like a mirror (player's left side on screen left; with the
// KinectBridge mapping this is KinectInput.mirror = OFF, confirmed in the real Kinect test 2026-12-02).
// Sara's limb on the LEFT side of her picture is therefore matched with the player's *Left joints
// (shown on the left of the mirrored view). Kinect data itself is not modified.
public static class ChoreographyBuilder
{
    const string PoseDir = "Assets/DanceGame/Art/DancePoses/";

    // ---- Pose Library (index = imageIndex = sprite slot) ----
    struct LibPose { public string id, name, file; public BoneTarget[] bones; }

    static readonly Vector2 ElbowL = new Vector2(0.40f, 0.55f), ElbowR = new Vector2(0.60f, 0.55f);
    static readonly Vector2 ShoulderL = new Vector2(0.43f, 0.70f), ShoulderR = new Vector2(0.57f, 0.70f);

    // Direction-only line target: endpoints get very wide radii so player position / body size
    // do not matter; the segment angle (tolerance 35 deg, Perfect = half) decides the match.
    static BoneTarget Line(DanceJoint a, DanceJoint b, Vector2 start, float dx, float dy)
    {
        Vector2 u = new Vector2(dx, dy).normalized;
        Vector2 end = new Vector2(Mathf.Clamp01(start.x + u.x * 90f / 640f), Mathf.Clamp01(start.y + u.y * 90f / 480f));
        return new BoneTarget { startJoint = a, endJoint = b, start = start, end = end,
                                endpointRadii = new Vector2(3f, 3f), angleToleranceDegrees = 35f };
    }

    static BoneTarget LForearm(float dx, float dy) => Line(DanceJoint.ElbowLeft, DanceJoint.HandLeft, ElbowL, dx, dy);
    static BoneTarget RForearm(float dx, float dy) => Line(DanceJoint.ElbowRight, DanceJoint.HandRight, ElbowR, dx, dy);
    static BoneTarget LArm(float dx, float dy) => Line(DanceJoint.ShoulderLeft, DanceJoint.HandLeft, ShoulderL, dx, dy);
    static BoneTarget RArm(float dx, float dy) => Line(DanceJoint.ShoulderRight, DanceJoint.HandRight, ShoulderR, dx, dy);
    static BoneTarget HandOnHipL() => LForearm(1f, -0.8f);   // elbow out, hand back on the waist

    static LibPose[] Library() => new[]
    {
        new LibPose { id = "heart",   name = "Finger Heart",   file = "pose_heart", bones = new[] { LForearm(1f, 0.6f), RForearm(-1f, 0.6f) } },
        new LibPose { id = "pose-1",  name = "Hip & Palm Up",  file = "pose_1",  bones = new[] { HandOnHipL(), RForearm(0.6f, 1f) } },
        new LibPose { id = "pose-2",  name = "Shrug Kick",     file = "pose_2",  bones = new[] { LForearm(-1f, 0.25f), RForearm(1f, 0.25f) } },
        new LibPose { id = "pose-3",  name = "Point Up",       file = "pose_3",  bones = new[] { HandOnHipL(), RForearm(0.1f, 1f) } },
        new LibPose { id = "pose-4",  name = "Point Out",      file = "pose_4",  bones = new[] { HandOnHipL(), RForearm(1f, 0.15f) } },
        new LibPose { id = "pose-5",  name = "Swing Right",    file = "pose_5",  bones = new[] { LArm(0.15f, -1f), RArm(0.8f, -0.75f) } },
        new LibPose { id = "pose-6",  name = "Swing Left",     file = "pose_6",  bones = new[] { LArm(-0.8f, -0.75f), RArm(-0.15f, -1f) } },
        new LibPose { id = "pose-7",  name = "Fist Up Right",  file = "pose_7",  bones = new[] { LForearm(1f, 0.1f), RForearm(0.3f, 1f) } },
        new LibPose { id = "pose-8",  name = "Fist Up Left",   file = "pose_8",  bones = new[] { LForearm(-0.3f, 1f), RForearm(-1f, 0.1f) } },
        new LibPose { id = "pose-9",  name = "Hip & Reach",    file = "pose_9",  bones = new[] { HandOnHipL(), RArm(0.8f, -0.75f) } },
        new LibPose { id = "pose-10", name = "Cute Fist",      file = "pose_10", bones = new[] { HandOnHipL(), RForearm(-1f, 0.25f) } },
        new LibPose { id = "pose-11", name = "V Sign",         file = "pose_11", bones = new[] { HandOnHipL(), RForearm(-0.4f, 1f) } },
    };

    // ---- Dance Sequence from the reference video (cut frames at 30 fps) ----
    // Video audio == songSrc.mp3 shifted by 0.043 s (cross-correlation 0.97), so song time = video time - 0.043.
    const float VideoToSongOffset = 0.043f;
    static readonly int[] CutFrames = { 0, 85, 109, 134, 158, 183, 204, 224, 241, 260, 278, 298, 316, 335, 353, 376, 396, 410, 442 };
    const float VideoEnd = 17.464f;
    // Library index per event (heart=0, pose_N=N).
    static readonly int[] SequenceLibraryIndex = { 0, 1, 2, 1, 2, 4, 3, 4, 3, 6, 5, 8, 7, 8, 9, 10, 11, 10, 0 };

    [MenuItem("BECOME AN IDOL/Build Dance Choreography")]
    public static void Build()
    {
        var flow = Object.FindAnyObjectByType<GameFlow>(FindObjectsInactive.Include);
        if (flow == null) { Debug.LogError("ChoreographyBuilder: GameFlow not found."); return; }
        LibPose[] lib = Library();
        var events = new List<PoseDefinition>();
        for (int i = 0; i < SequenceLibraryIndex.Length; i++)
        {
            float start = Mathf.Max(0f, CutFrames[i] / 30f - VideoToSongOffset);
            float end = (i + 1 < CutFrames.Length ? CutFrames[i + 1] / 30f : VideoEnd) - VideoToSongOffset;
            float duration = end - start;
            LibPose p = lib[SequenceLibraryIndex[i]];
            events.Add(new PoseDefinition
            {
                // GameFlow requires unique ids, so each event gets "<libraryId>#<step>"; the UI strips the suffix.
                id = p.id + "#" + (i + 1).ToString("00"),
                displayName = p.name,
                imageIndex = SequenceLibraryIndex[i],
                durationSeconds = duration,
                holdSeconds = duration > 2f ? 0.6f : Mathf.Min(0.3f, duration * 0.45f),
                perfectToleranceScale = 0.5f,
                joints = new JointTarget[0],
                bones = p.bones,
            });
        }

        Undo.RecordObject(flow, "Build Dance Choreography");
        FieldInfo posesField = typeof(GameFlow).GetField("poses", BindingFlags.NonPublic | BindingFlags.Instance);
        posesField.SetValue(flow, events.ToArray());
        var so = new SerializedObject(flow);
        so.Update();
        so.FindProperty("syncToMusic").boolValue = true;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(flow);

        // Sara target image in the gameplay HUD.
        Transform hud = null;
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name == "Canvas") hud = root.transform.Find("GameplayPanel/HUD");
        if (hud != null)
        {
            Transform t = hud.Find("SaraPose");
            GameObject go;
            if (t == null)
            {
                go = new GameObject("SaraPose", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Build Dance Choreography");
                go.layer = hud.gameObject.layer;
                go.transform.SetParent(hud, false);
            }
            else go = t.gameObject;
            go.transform.SetSiblingIndex(0);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(-160f, -20f);
            rt.sizeDelta = new Vector2(532f, 780f);
            Image img = go.GetComponent<Image>(); if (img == null) img = Undo.AddComponent<Image>(go);
            img.preserveAspect = true; img.raycastTarget = false; img.color = Color.white;
            img.enabled = false; // PoseImageUI enables it at runtime; avoids a white box in edit mode
            PoseImageUI ui = go.GetComponent<PoseImageUI>(); if (ui == null) ui = Undo.AddComponent<PoseImageUI>(go);
            var uso = new SerializedObject(ui);
            uso.FindProperty("gameFlow").objectReferenceValue = flow;
            uso.FindProperty("target").objectReferenceValue = img;
            var sprites = uso.FindProperty("poseSprites");
            sprites.arraySize = lib.Length;
            for (int i = 0; i < lib.Length; i++)
                sprites.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(PoseDir + lib[i].file + ".png");
            uso.ApplyModifiedProperties();
        }
        else Debug.LogWarning("ChoreographyBuilder: GameplayPanel/HUD not found; Sara image not added.");

        EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);
        float total = 0f; foreach (var e in events) total += e.durationSeconds;
        Debug.Log("ChoreographyBuilder: " + events.Count + " dance events from " + lib.Length + " unique poses, total "
                  + total.ToString("0.000") + " s, music-synced.");
    }
}
