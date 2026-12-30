using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Defers disk saves until pointer release, component disable, or app quit so dragging
    /// volume sliders never thrashes SaveSystem.
    /// </summary>
    public class SliderReleaseHandler : MonoBehaviour, IPointerUpHandler
    {
        private Action _onFlush;
        private bool _dirty;

        public static SliderReleaseHandler Attach(Slider slider, Action onFlush)
        {
            if (slider == null) return null;
            if (!slider.TryGetComponent(out SliderReleaseHandler handler))
                handler = slider.gameObject.AddComponent<SliderReleaseHandler>();
            handler._onFlush = onFlush;
            return handler;
        }

        public void NotifyDirty() => _dirty = true;

        public void OnPointerUp(PointerEventData eventData) => FlushIfDirty();

        private void OnDisable() => FlushIfDirty();

        private void OnApplicationQuit() => FlushIfDirty();

        public void FlushIfDirty()
        {
            if (!_dirty) return;
            _dirty = false;
            _onFlush?.Invoke();
        }
    }
}
