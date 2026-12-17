using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BlockOut.View
{
    /// <summary>
    /// Small 2D animations for the interface: scale, fade and counting. They are coroutines, so start
    /// them with StartCoroutine. All of them use unscaled time and stop quietly if their object is destroyed.
    /// </summary>
    public static class UiTween
    {
        public static float EaseOutCubic(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }

        /// <summary>Overshoots a little before settling on 1.</summary>
        public static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            t = Mathf.Clamp01(t) - 1f;
            return 1f + c3 * t * t * t + c1 * t * t;
        }

        /// <summary>Grows from a smaller size to full size with a little bounce, fading in at the same time.</summary>
        public static IEnumerator PopIn(RectTransform rect, CanvasGroup group, float seconds, float fromScale = 0.82f)
        {
            for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime)
            {
                if (rect == null) yield break;

                float t = time / seconds;
                rect.localScale = Vector3.one * Mathf.LerpUnclamped(fromScale, 1f, EaseOutBack(t));
                if (group != null) group.alpha = EaseOutCubic(t);
                yield return null;
            }

            if (rect != null) rect.localScale = Vector3.one;
            if (group != null) group.alpha = 1f;
        }

        /// <summary>Starts at the peak scale and settles back to 1.</summary>
        public static IEnumerator Pulse(RectTransform rect, float peak, float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime)
            {
                if (rect == null) yield break;

                rect.localScale = Vector3.one * Mathf.Lerp(peak, 1f, EaseOutCubic(time / seconds));
                yield return null;
            }

            if (rect != null) rect.localScale = Vector3.one;
        }

        /// <summary>Slides in from an offset (in canvas units) to where the object already sits.</summary>
        public static IEnumerator SlideIn(RectTransform rect, Vector2 from, float seconds)
        {
            Vector2 rest = rect.anchoredPosition;
            for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime)
            {
                if (rect == null) yield break;

                rect.anchoredPosition = Vector2.LerpUnclamped(rest + from, rest, EaseOutBack(time / seconds));
                yield return null;
            }

            if (rect != null) rect.anchoredPosition = rest;
        }

        /// <summary>Counts a number up from 0, rewriting the text each frame with the given format.</summary>
        public static IEnumerator CountUp(Text text, Func<int, string> format, int to, float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime)
            {
                if (text == null) yield break;

                text.text = format(Mathf.RoundToInt(to * EaseOutCubic(time / seconds)));
                yield return null;
            }

            if (text != null) text.text = format(to);
        }
    }
}
