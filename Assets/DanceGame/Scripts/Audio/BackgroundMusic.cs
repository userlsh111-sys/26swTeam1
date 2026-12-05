using UnityEngine;

// Looping background music for menus, story, results and endings.
// Fades out (and pauses) while the dance is running — GameFlow Countdown / Judging / Feedback —
// so it never overlaps "Pretty Girl", then fades back in and resumes where it stopped.
// Reads GameFlow.State only; gameplay code is not modified. Overall volume still follows
// the Settings slider through AudioListener.volume.
[RequireComponent(typeof(AudioSource))]
public class BackgroundMusic : MonoBehaviour
{
    [SerializeField] private GameFlow gameFlow;
    [SerializeField] private AudioClip clip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.45f;
    [SerializeField] private float fadeOutSeconds = 0.6f;
    [SerializeField] private float fadeInSeconds = 1.5f;

    private AudioSource source;
    private float level;   // 0..1 fade multiplier

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        if (clip != null) source.clip = clip;
        if (gameFlow == null) gameFlow = FindAnyObjectByType<GameFlow>();
    }

    private void OnEnable()
    {
        level = DanceRunning ? 0f : 1f;
        Apply();
    }

    private bool DanceRunning
    {
        get
        {
            if (gameFlow == null || !gameFlow.isActiveAndEnabled) return false;
            DanceGameState s = gameFlow.State;
            return s == DanceGameState.Countdown || s == DanceGameState.Judging || s == DanceGameState.Feedback;
        }
    }

    private void Update()
    {
        if (source == null || source.clip == null) return;
        float target = DanceRunning ? 0f : 1f;
        float seconds = target > level ? fadeInSeconds : fadeOutSeconds;
        level = seconds > 0f ? Mathf.MoveTowards(level, target, Time.unscaledDeltaTime / seconds) : target;
        Apply();
    }

    private void Apply()
    {
        if (source == null || source.clip == null) return;
        source.volume = volume * level;
        if (level <= 0f)
        {
            if (source.isPlaying) source.Pause();           // keep position; resume after the dance
        }
        else if (!source.isPlaying)
        {
            if (source.time > 0f) source.UnPause(); else source.Play();
        }
    }
}
