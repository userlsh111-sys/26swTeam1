using UnityEngine;

// Player settings that persist between launches (PlayerPrefs).
//  * Volume 0-100 drives AudioListener.volume, i.e. every sound in the game, without touching
//    any AudioSource owned by gameplay code (GameFlow keeps its own song volume).
//  * Language is stored by Localization.
public static class GameSettings
{
    public const string VolumeKey = "settings.volume";
    public const int DefaultVolume = 100;

    public static int Volume
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, DefaultVolume), 0, 100);
        set
        {
            int v = Mathf.Clamp(value, 0, 100);
            PlayerPrefs.SetInt(VolumeKey, v);
            AudioListener.volume = v / 100f;
        }
    }

    public static void Save() => PlayerPrefs.Save();

    // Apply the saved volume before the first scene loads.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplySaved() { AudioListener.volume = Volume / 100f; }
}
