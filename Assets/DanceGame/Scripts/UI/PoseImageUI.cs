using UnityEngine;
using UnityEngine.UI;

// Shows Sara's target pose for the pose GameFlow is currently judging (UI only).
// The image comes from PoseDefinition.imageIndex -> poseSprites[index] (the 12-image Pose Library),
// so repeated poses in the choreography reuse the same artwork. Reads GameFlow, never changes it.
public class PoseImageUI : MonoBehaviour
{
    [SerializeField] private GameFlow gameFlow;
    [SerializeField] private Image target;
    [Tooltip("Pose Library: one sprite per unique pose; PoseDefinition.imageIndex picks the entry.")]
    [SerializeField] private Sprite[] poseSprites = new Sprite[0];
    [Tooltip("Short scale pop when the pose changes.")]
    [SerializeField, Min(0f)] private float popSeconds = 0.15f;

    private int shownIndex = -2;
    private float popTime = -1f;

    private void Awake()
    {
        if (gameFlow == null) gameFlow = FindAnyObjectByType<GameFlow>();
    }

    private void OnEnable() { shownIndex = -2; Update(); }

    private void Update()
    {
        if (target == null) return;
        PoseDefinition pose = gameFlow != null ? gameFlow.CurrentPose : null;
        bool active = gameFlow != null && pose != null && gameFlow.State != DanceGameState.Idle
                      && gameFlow.State != DanceGameState.Finished;
        int index = active ? pose.imageIndex : -1;
        if (index != shownIndex)
        {
            shownIndex = index;
            Sprite s = index >= 0 && index < poseSprites.Length ? poseSprites[index] : null;
            target.sprite = s;
            target.enabled = s != null;
            popTime = Time.unscaledTime;
        }
        float k = popSeconds > 0f ? Mathf.Clamp01((Time.unscaledTime - popTime) / popSeconds) : 1f;
        target.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.06f, 1f, UIAnim.EaseOutCubic(k));
    }
}
