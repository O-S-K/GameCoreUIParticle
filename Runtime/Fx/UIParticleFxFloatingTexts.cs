using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameCore.UIParticles
{
    /// <summary>
    /// Pooled "+250"-style texts that rise and fade, owned by a <see cref="UIParticleFx"/> layer. Runs on unscaled time.
    /// Created by UIParticleFx.ShowText; you do not add this yourself.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class UIParticleFxFloatingTexts : MonoBehaviour
    {
        private const float Duration = 0.95f;
        private const float Rise = 130f;

        private sealed class Floater
        {
            public Text Text;
            public Outline Outline;
            public float Age = -1f;
            public Vector2 Start;
            public Color Color;
        }

        private static Font s_Font;
        private readonly List<Floater> _floaters = new List<Floater>(4);
        private RectTransform _root;

        /// <summary>Unity's built-in UI font.</summary>
        public static Font BuiltinFont => s_Font != null ? s_Font : (s_Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        /// <summary>Number of texts currently animating.</summary>
        public int ActiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _floaters.Count; i++) if (_floaters[i].Age >= 0f) n++;
                return n;
            }
        }

        public void Setup(RectTransform root) => _root = root;

        public void Show(Vector3 worldPosition, string text, Color color, int fontSize, Font font)
        {
            if (_root == null) _root = (RectTransform)transform;
            Floater f = Take();
            f.Text.text = text;
            f.Text.fontSize = fontSize;
            f.Text.font = font;
            f.Color = color;
            f.Text.color = color;
            f.Start = _root.InverseTransformPoint(worldPosition);
            f.Text.rectTransform.anchoredPosition = f.Start;
            f.Text.rectTransform.localScale = Vector3.one * 0.6f;
            f.Text.gameObject.SetActive(true);
            f.Age = 0f;
        }

        public void ClearAll()
        {
            for (int i = 0; i < _floaters.Count; i++)
            {
                _floaters[i].Age = -1f;
                if (_floaters[i].Text != null) _floaters[i].Text.gameObject.SetActive(false);
            }
        }

        private Floater Take()
        {
            for (int i = 0; i < _floaters.Count; i++)
                if (_floaters[i].Age < 0f && _floaters[i].Text != null) return _floaters[i];

            var go = new GameObject("Fx Floating Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(_root, false);
            rect.sizeDelta = new Vector2(600f, 120f);
            var label = go.GetComponent<Text>();
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.fontStyle = FontStyle.Bold;
            var outline = go.AddComponent<Outline>();
            outline.effectDistance = new Vector2(2f, -2f);
            var floater = new Floater { Text = label, Outline = outline };
            _floaters.Add(floater);
            return floater;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _floaters.Count; i++)
            {
                Floater f = _floaters[i];
                if (f.Age < 0f || f.Text == null) continue;
                f.Age += dt;
                float k = Mathf.Clamp01(f.Age / Duration);

                float up = 1f - (1f - k) * (1f - k); // ease-out rise
                f.Text.rectTransform.anchoredPosition = f.Start + new Vector2(0f, Rise * up + 40f);
                float pop = k < 0.15f ? Mathf.Lerp(0.6f, 1.15f, k / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((k - 0.15f) / 0.15f));
                f.Text.rectTransform.localScale = Vector3.one * pop;
                float alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                Color c = f.Color;
                c.a *= alpha;
                f.Text.color = c;
                f.Outline.effectColor = new Color(0f, 0f, 0f, 0.6f * alpha);

                if (k >= 1f)
                {
                    f.Age = -1f;
                    f.Text.gameObject.SetActive(false);
                }
            }
        }
    }
}
