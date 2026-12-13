using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GameCore.UIParticles
{
    /// <summary>
    /// A currency counter that rolls up smoothly and punches when value is added — the landing spot for reward flights.
    /// Put it on the counter (or anywhere) and assign the text and the icon the coins fly to; then
    /// <c>fx.FlyToCounter(style, from, counter, 250)</c> splits the 250 across the arriving coins.
    /// Works with a legacy <see cref="Text"/> and, when TextMeshPro is available, a TMP_Text.
    /// </summary>
    [AddComponentMenu("UI/GameCore/UI Particle Counter")]
    [DisallowMultipleComponent]
    public sealed class UIParticleCounter : MonoBehaviour
    {
        [Tooltip("Where flights land. Empty = this object's RectTransform.")]
        [SerializeField] private RectTransform _icon;
        [SerializeField] private Text _text;
#if UIPARTICLE_TMP
        [SerializeField] private TMPro.TMP_Text _tmpText;
#endif
        [Tooltip("string.Format pattern for the number, e.g. {0:N0} or x{0}.")]
        [SerializeField] private string _format = "{0:N0}";
        [Tooltip("Seconds the number takes to roll to a new value.")]
        [SerializeField, Min(0f)] private float _rollDuration = 0.35f;
        [Tooltip("Scale bump of the text when value is added (0 = off).")]
        [SerializeField, Range(0f, 0.5f)] private float _punch = 0.12f;
        [SerializeField] private int _value;

        [SerializeField] private UIParticleIntEvent _onValueChanged = new UIParticleIntEvent();

        private float _shown;
        private float _rollFrom;
        private float _rollTime = -1f;
        private int _lastWritten = int.MinValue;
        private float _punchTime = -1f;
        private Vector3 _textBaseScale = Vector3.one;
        private RectTransform _textRect;

        /// <summary>The real value (the displayed number may still be rolling toward it).</summary>
        public int Value => _value;

        /// <summary>The number currently shown.</summary>
        public int DisplayedValue => Mathf.RoundToInt(_shown);

        /// <summary>Where flights land.</summary>
        public RectTransform Target => _icon != null ? _icon : (RectTransform)transform;

        /// <summary>Raised with the new value whenever it changes.</summary>
        public UIParticleIntEvent OnValueChanged => _onValueChanged;

        private void Awake()
        {
            _shown = _value;
            _textRect = TextRect();
            if (_textRect != null) _textBaseScale = _textRect.localScale;
            Write(force: true);
        }

        private void OnDisable()
        {
            if (_textRect != null) _textRect.localScale = _textBaseScale;
            _punchTime = -1f;
            _shown = _value;
            _rollTime = -1f;
            Write(force: true);
        }

        /// <summary>Sets the value; <paramref name="animate"/> rolls the number instead of jumping.</summary>
        public void SetValue(int value, bool animate = false)
        {
            if (value == _value && !animate) return;
            _value = value;
            if (animate) StartRoll();
            else
            {
                _shown = value;
                _rollTime = -1f;
                Write(force: true);
            }
            _onValueChanged.Invoke(_value);
        }

        /// <summary>Adds to the value with a roll and a punch (what each arriving coin calls).</summary>
        public void Add(int amount)
        {
            if (amount == 0) return;
            _value += amount;
            StartRoll();
            if (_punch > 0f && _textRect != null) _punchTime = 0f;
            _onValueChanged.Invoke(_value);
        }

        private void StartRoll()
        {
            if (_rollDuration <= 0f || !isActiveAndEnabled)
            {
                _shown = _value;
                _rollTime = -1f;
                Write(force: false);
                return;
            }
            _rollFrom = _shown;
            _rollTime = 0f;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_rollTime >= 0f)
            {
                _rollTime += dt;
                float k = Mathf.Clamp01(_rollTime / _rollDuration);
                float eased = 1f - (1f - k) * (1f - k); // ease-out
                _shown = Mathf.Lerp(_rollFrom, _value, eased);
                if (k >= 1f)
                {
                    _shown = _value;
                    _rollTime = -1f;
                }
                Write(force: false);
            }

            if (_punchTime >= 0f && _textRect != null)
            {
                const float duration = 0.18f;
                _punchTime += dt;
                float k = Mathf.Clamp01(_punchTime / duration);
                float bump = Mathf.Sin(k * Mathf.PI) * _punch;
                _textRect.localScale = _textBaseScale * (1f + bump);
                if (k >= 1f)
                {
                    _textRect.localScale = _textBaseScale;
                    _punchTime = -1f;
                }
            }
        }

        private RectTransform TextRect()
        {
            if (_text != null) return _text.rectTransform;
#if UIPARTICLE_TMP
            if (_tmpText != null) return _tmpText.rectTransform;
#endif
            return null;
        }

        private void Write(bool force)
        {
            int shown = Mathf.RoundToInt(_shown);
            if (!force && shown == _lastWritten) return; // text (and its string) only changes when the integer does
            _lastWritten = shown;
            string label = string.IsNullOrEmpty(_format) ? shown.ToString() : string.Format(_format, shown);
            if (_text != null) _text.text = label;
#if UIPARTICLE_TMP
            if (_tmpText != null) _tmpText.text = label;
#endif
        }

        /// <summary>Wires the counter from code (procedural UI, tests).</summary>
        public void Configure(Text text, RectTransform icon, int startValue = 0, string format = "{0:N0}")
        {
            _text = text;
            _icon = icon;
            _format = format;
            _value = startValue;
            _shown = startValue;
            _textRect = TextRect();
            if (_textRect != null) _textBaseScale = _textRect.localScale;
            Write(force: true);
        }

        /// <summary>Splits <paramref name="amount"/> across <paramref name="pieces"/> arrivals: what arrival <paramref name="index"/> (1-based) adds.</summary>
        public static int ShareOf(int amount, int pieces, int index)
        {
            if (pieces <= 0) return 0;
            long a = amount;
            return (int)(a * index / pieces - a * (index - 1) / pieces);
        }
    }
}
