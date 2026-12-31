using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>Small shared moves for the pixel UI kit: icons, highlighted frames, relic niches and reward blinks.</summary>
    public static class UiKit
    {
        private const float BlinkSeconds = 0.07f;

        public static void SetIcon(Image image, ArtLibrary art, UiIcon icon)
        {
            if (image == null || art == null || art.uiIcons == null || (int)icon >= art.uiIcons.Length) return;
            image.sprite = art.uiIcons[(int)icon];
        }

        /// <summary>Picks frame 1 when <paramref name="on"/>, else frame 0.</summary>
        public static void SetFrame(Image image, Sprite[] frames, bool on)
        {
            if (image != null && frames != null && frames.Length > 1) image.sprite = frames[on ? 1 : 0];
        }

        /// <summary>A relic at home shows in full color in a lit niche; a missing one is a flat Night Ink shape.</summary>
        public static void SetRelic(Image icon, ArtLibrary art, Sprite relic, bool owned)
        {
            icon.enabled = true;
            icon.sprite = relic;
            icon.color = owned ? Color.white : MiragePalette.NightInk;
            icon.material = owned || art == null ? null : art.uiSilhouette;
            if (art != null && icon.transform.parent != null)
                SetFrame(icon.transform.parent.GetComponent<Image>(), art.uiNiche, owned);
        }

        /// <summary>Flashes a row between its two frames, then leaves it as <paramref name="endOn"/>.</summary>
        public static void Blink(MonoBehaviour host, Image image, Sprite[] frames, bool endOn)
        {
            if (host != null && host.isActiveAndEnabled && image != null) host.StartCoroutine(BlinkRoutine(image, frames, endOn));
        }

        private static IEnumerator BlinkRoutine(Image image, Sprite[] frames, bool endOn)
        {
            for (int i = 0; i < 6; i++)
            {
                SetFrame(image, frames, i % 2 == 0);
                yield return new WaitForSecondsRealtime(BlinkSeconds);
            }
            SetFrame(image, frames, endOn);
        }
    }
}
