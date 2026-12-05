using UnityEngine;
using UnityEngine.UI;

// Dance progress bar (UI only). Reads GameFlow's public, read-only state and never
// changes it. Progress = (poses already finished + elapsed share of the pose being
// judged) / pose count. The fill Image is a separate element inside the static frame's slot.
[DisallowMultipleComponent]
public class DanceProgressUI : MonoBehaviour
{
    [SerializeField] private GameFlow gameFlow;
    [Tooltip("Image with Type = Filled, Fill Method = Horizontal, Fill Origin = Left, sized to the frame's inner slot.")]
    [SerializeField] private Image fill;
    [Tooltip("How fast the fill catches up with the real progress (fraction of the bar per second).")]
    [SerializeField, Min(0.01f)] private float catchUpSpeed = 0.6f;

    private float shown;

    private void Awake()
    {
        if (gameFlow == null) gameFlow = FindAnyObjectByType<GameFlow>();
        if (fill != null)
        {
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        }
    }

    private void OnEnable()
    {
        shown = Target();
        Apply();
    }

    private void Update()
    {
        float target = Target();
        // Drops (new game / reset) snap immediately; increases ease in.
        shown = target < shown ? target : Mathf.MoveTowards(shown, target, catchUpSpeed * Time.unscaledDeltaTime);
        Apply();
    }

    private float Target()
    {
        if (gameFlow == null || gameFlow.PoseCount <= 0) return 0f;
        float done;
        switch (gameFlow.State)
        {
            case DanceGameState.Countdown:
                done = gameFlow.PoseIndex;
                break;
            case DanceGameState.Judging:
                done = gameFlow.PoseIndex;
                var pose = gameFlow.CurrentPose;
                if (pose != null && pose.durationSeconds > 0f)
                    done += Mathf.Clamp01(1f - gameFlow.RemainingSeconds / pose.durationSeconds);
                break;
            case DanceGameState.Feedback:
                done = gameFlow.PoseIndex + 1;
                break;
            case DanceGameState.Finished:
                done = gameFlow.PoseCount;
                break;
            default:
                done = 0f;
                break;
        }
        return Mathf.Clamp01(done / gameFlow.PoseCount);
    }

    private void Apply()
    {
        if (fill != null) fill.fillAmount = shown;
    }
}
