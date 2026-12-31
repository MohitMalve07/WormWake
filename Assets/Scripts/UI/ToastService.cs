using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// FIFO queued toast banner with a whole-pixel slide and block arbitration.
    /// Audit fix: nulls _routine in OnDisable
    /// so re-enabling cleanly resumes queued toasts.
    /// </summary>
    public class ToastService : MonoBehaviour
    {
        private readonly struct ToastEntry
        {
            public readonly string Title;
            public readonly string Subtitle;
            public readonly Color Accent;
            public readonly float Duration;

            public ToastEntry(string title, string subtitle, Color accent, float duration)
            {
                Title = title;
                Subtitle = subtitle;
                Accent = accent;
                Duration = duration;
            }
        }

        [SerializeField] private RectTransform toastCard;
        [SerializeField] private Image accentBar;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI subtitleText;

        private readonly Queue<ToastEntry> _queue = new Queue<ToastEntry>(8);
        private const float SlidePx = 24f;
        private Coroutine _routine;
        private Vector2? _home;

        public Func<bool> IsBlocked;
        public int QueuedCount => _queue.Count;
        public bool IsShowing => _routine != null && toastCard != null && toastCard.gameObject.activeSelf;

        public void Configure(RectTransform card, Image accent, TextMeshProUGUI title, TextMeshProUGUI subtitle)
        {
            toastCard = card;
            accentBar = accent;
            titleText = title;
            subtitleText = subtitle;
            if (toastCard != null) toastCard.gameObject.SetActive(false);
        }

        public void Enqueue(string title, string subtitle, Color accent, float duration = 1.6f)
        {
            if (string.IsNullOrEmpty(title)) return;
            _queue.Enqueue(new ToastEntry(title, subtitle ?? string.Empty, accent, Mathf.Max(0.4f, duration)));
            TryStartNext();
        }

        public void ClearQueue()
        {
            _queue.Clear();
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
            if (toastCard != null) toastCard.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            TryStartNext();
        }

        private void OnDisable()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
            if (toastCard != null) toastCard.gameObject.SetActive(false);
        }

        private void TryStartNext()
        {
            if (!isActiveAndEnabled || _routine != null || _queue.Count == 0 || toastCard == null) return;
            _routine = StartCoroutine(ProcessQueue());
        }

        private IEnumerator ProcessQueue()
        {
            while (_queue.Count > 0)
            {
                while (IsBlocked != null && IsBlocked())
                {
                    yield return null;
                }

                var entry = _queue.Dequeue();
                if (titleText != null) titleText.text = entry.Title;
                if (subtitleText != null)
                {
                    subtitleText.text = entry.Subtitle;
                    subtitleText.gameObject.SetActive(!string.IsNullOrEmpty(entry.Subtitle));
                }
                if (accentBar != null) accentBar.color = entry.Accent;

                toastCard.gameObject.SetActive(true);
                // Slides in whole pixels: scaling the card would break the pixel grid.
                Vector2 home = _home ??= toastCard.anchoredPosition;
                toastCard.anchoredPosition = home + new Vector2(0f, SlidePx);

                yield return JuiceEase.Tween(
                    0.22f,
                    k =>
                    {
                        toastCard.anchoredPosition = home + new Vector2(0f, PixelText.Snap(SlidePx * (1f - k)));
                    },
                    JuiceEase.OutBack,
                    unscaled: true);

                float hold = entry.Duration;
                bool abortedByBlock = false;
                while (hold > 0f)
                {
                    if (IsBlocked != null && IsBlocked())
                    {
                        abortedByBlock = true;
                        break;
                    }
                    hold -= Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    yield return null;
                }

                if (abortedByBlock)
                {
                    toastCard.gameObject.SetActive(false);
                    continue;
                }

                yield return JuiceEase.Tween(
                    0.14f,
                    k =>
                    {
                        toastCard.anchoredPosition = home + new Vector2(0f, PixelText.Snap(SlidePx * k));
                    },
                    JuiceEase.InCubic,
                    unscaled: true);

                toastCard.gameObject.SetActive(false);
            }

            _routine = null;
        }
    }
}
