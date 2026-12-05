using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// BECOME AN IDOL > Build Background Music
// Adds a scene-root "BackgroundMusic" object (AudioSource + BackgroundMusic) using
// Songs/BGM_ColorfulFlowers.mp3, imported as a streamed clip. Idempotent; touches nothing else.
public static class BackgroundMusicBuilder
{
    const string ClipPath = "Assets/DanceGame/Songs/BGM_ColorfulFlowers.mp3";

    [MenuItem("BECOME AN IDOL/Build Background Music")]
    public static void Build()
    {
        var importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
        if (importer == null) { Debug.LogError("BackgroundMusicBuilder: " + ClipPath + " not found."); return; }
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        if (s.loadType != AudioClipLoadType.Streaming)
        {
            s.loadType = AudioClipLoadType.Streaming;   // 4-minute track: stream instead of decoding into memory
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            importer.defaultSampleSettings = s;
            importer.SaveAndReimport();
        }
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);

        GameFlow flow = Object.FindAnyObjectByType<GameFlow>(FindObjectsInactive.Include);
        BackgroundMusic bgm = Object.FindAnyObjectByType<BackgroundMusic>(FindObjectsInactive.Include);
        GameObject go;
        if (bgm != null) go = bgm.gameObject;
        else
        {
            go = new GameObject("BackgroundMusic");
            Undo.RegisterCreatedObjectUndo(go, "Build Background Music");
        }
        AudioSource src = go.GetComponent<AudioSource>();
        if (src == null) src = Undo.AddComponent<AudioSource>(go);
        src.playOnAwake = false; src.loop = true; src.spatialBlend = 0f; src.clip = clip;
        if (bgm == null) bgm = Undo.AddComponent<BackgroundMusic>(go);

        var so = new SerializedObject(bgm);
        so.FindProperty("gameFlow").objectReferenceValue = flow;
        so.FindProperty("clip").objectReferenceValue = clip;
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log("BackgroundMusicBuilder: background music ready (" + (clip != null ? clip.length.ToString("0") + " s" : "no clip")
                  + ", GameFlow " + (flow != null ? "linked" : "NOT FOUND") + "). Save the scene.");
    }
}
