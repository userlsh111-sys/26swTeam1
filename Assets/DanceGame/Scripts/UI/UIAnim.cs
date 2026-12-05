using System.Collections;
using UnityEngine;

// Small easing helpers shared by the HUD and results screen.
// Everything runs on unscaled time, matching GameFlow (Time.realtimeSinceStartup).
public static class UIAnim
{
    public static float EaseOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t) * (1f - t);
    }

    public static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        t = Mathf.Clamp01(t) - 1f;
        return 1f + c3 * t * t * t + c1 * t * t;
    }

    // Quick "pop": scales up by strength and settles back to 1.
    public static IEnumerator Punch(Transform target, float strength, float duration)
    {
        if (target == null) yield break;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Clamp01(t / duration);
            target.localScale = Vector3.one * (1f + strength * k * k);
            yield return null;
        }
        target.localScale = Vector3.one;
    }

    // Moves a fill RectTransform's right anchor; works with any sprite (rounded or plain).
    public static void SetFill(RectTransform fill, float amount)
    {
        if (fill == null) return;
        Vector2 max = fill.anchorMax;
        max.x = Mathf.Clamp01(amount);
        fill.anchorMax = max;
    }
}
