using System;
using System.Collections;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Lightweight zero-dependency easing curves and clamped coroutine tween helper
    /// so UI transitions, modal pops, and hit flashes keep animating cleanly at Time.timeScale = 0.
    /// </summary>
    public static class JuiceEase
    {
        private const float MaxDeltaTime = 0.05f;

        public static float Linear(float t) => Mathf.Clamp01(t);

        public static float InCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t;
        }

        public static float OutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        public static float InBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return c3 * t * t * t - c1 * t * t;
        }

        public static float OutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        public static float OutElastic(float t)
        {
            t = Mathf.Clamp01(t);
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c4 = (2f * Mathf.PI) / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        public static float InOutQuad(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
        }

        public static IEnumerator Tween(
            float duration,
            Action<float> apply,
            Func<float, float> ease = null,
            bool unscaled = true)
        {
            if (duration <= 0.001f)
            {
                apply?.Invoke(1f);
                yield break;
            }

            var curve = ease ?? OutCubic;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float dt = unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
                elapsed += Mathf.Min(dt, MaxDeltaTime);
                apply?.Invoke(curve(Mathf.Clamp01(elapsed / duration)));
                yield return null;
            }

            apply?.Invoke(1f);
        }
    }
}
