using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Pooled screen-space floating callouts clamped horizontally within the portrait playfield.
    /// Zero-GC after pool warmup.
    /// </summary>
    public class FloatingTextManager : MonoBehaviour
    {
        [SerializeField] private RectTransform container;
        [SerializeField] private TMP_FontAsset fontAsset;
        [SerializeField] private Material textMaterial;
        [SerializeField] private int poolSize = 16;

        private readonly List<FloatingTextItem> _pool = new List<FloatingTextItem>(16);

        public int ActiveCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _pool.Count; i++)
                {
                    if (_pool[i] != null && _pool[i].IsActive) count++;
                }
                return count;
            }
        }

        public void Configure(RectTransform parent, TMP_FontAsset font, Material material, int initialPool = 16)
        {
            container = parent;
            fontAsset = font;
            textMaterial = material;
            poolSize = Mathf.Max(4, initialPool);
            EnsurePool();
        }

        private void Awake()
        {
            if (container == null) container = transform as RectTransform;
            EnsurePool();
        }

        private void EnsurePool()
        {
            if (container == null || _pool.Count >= poolSize) return;
            // The scene already holds a set with the pixel font on it.
            if (_pool.Count == 0) container.GetComponentsInChildren(true, _pool);
            for (int i = _pool.Count; i < poolSize; i++)
            {
                var go = new GameObject($"FloatText_{i}");
                go.transform.SetParent(container, false);
                var rt = go.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(220f, 36f);

                var tmp = go.AddComponent<TextMeshProUGUI>();
                if (fontAsset != null) tmp.font = fontAsset;
                if (textMaterial != null) tmp.fontSharedMaterial = textMaterial;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.raycastTarget = false;

                var item = go.AddComponent<FloatingTextItem>();
                item.Setup(tmp, rt);
                item.Deactivate();
                _pool.Add(item);
            }
        }

        public FloatingTextItem Spawn(
            string text,
            Vector2 anchoredPos,
            Color color,
            float fontSize = 18f,
            float duration = 0.72f,
            float risePx = 36f)
        {
            EnsurePool();
            FloatingTextItem slot = null;
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i] != null && !_pool[i].IsActive)
                {
                    slot = _pool[i];
                    break;
                }
            }
            if (slot == null && _pool.Count > 0)
            {
                slot = _pool[0];
            }
            if (slot == null) return null;

            float halfClamp = 120f;
            if (container != null && container.rect.width > 80f)
            {
                halfClamp = Mathf.Max(40f, container.rect.width * 0.5f - 70f);
            }
            anchoredPos.x = Mathf.Clamp(anchoredPos.x, -halfClamp, halfClamp);
            // Keep floating text above the bottom quarter thumb zone.
            float minY = container != null ? -container.rect.height * 0.2f : -120f;
            anchoredPos.y = Mathf.Max(anchoredPos.y, minY);

            slot.Show(text, anchoredPos, color, fontSize, duration, risePx);
            return slot;
        }

        public void ClearAll()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i] != null) _pool[i].Deactivate();
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = 0; i < _pool.Count; i++)
            {
                var item = _pool[i];
                if (item != null && item.IsActive) item.Tick(dt);
            }
        }
    }
}
