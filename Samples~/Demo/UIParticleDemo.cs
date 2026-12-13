using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameCore.UIParticles.Demo
{
    /// <summary>
    /// Builds a complete demo UI at runtime: a 1080x1920 canvas, a coin wallet, and buttons for coin collection,
    /// confetti, explosion, a moving magic trail, and a sparkle clipped by a RectMask2D.
    /// Add this component to an empty GameObject in an empty scene and press Play.
    /// </summary>
    [AddComponentMenu("GameCore/UI Particle Demo")]
    public sealed class UIParticleDemo : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _coinsPerCollect = 15;

        private static readonly Color Gold = new Color(1f, 0.8f, 0.2f, 1f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.26f, 0.38f, 1f);

        private Font _font;
        private Sprite _circle;
        private Sprite _glow;
        private Sprite _square;

        private RectTransform _canvas;
        private RectTransform _walletIcon;
        private Text _walletText;
        private Text _status;
        private int _wallet;

        private UIParticleEmitter _coins;
        private UIParticleEmitter _confetti;
        private UIParticleEmitter _explosion;
        private UIParticleEmitter _magic;
        private UIParticleEmitter _sparkle;
        private RectTransform _magicRect;
        private Text _magicLabel;
        private Text _sparkleLabel;

        private void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _circle = CreateDiscSprite("Circle", 64, false);
            _glow = CreateDiscSprite("Glow", 64, true);
            _square = CreateSquareSprite();

            EnsureEventSystem();
            _canvas = CreateCanvas();
            BuildBackground();
            BuildWallet();
            BuildMaskedPanel();
            BuildButtons();
            BuildEmitters();
        }

        private void OnDestroy()
        {
            if (_coins != null) _coins.ParticleArrived -= OnCoinArrived;
        }

        private void Update()
        {
            // Move the magic emitter on a figure-eight so its trails are visible.
            if (_magic == null || !_magic.IsEmitting) return;
            float t = Time.unscaledTime;
            _magicRect.anchoredPosition = new Vector2(Mathf.Cos(t * 1.6f) * 300f, 80f + Mathf.Sin(t * 3.2f) * 140f);
        }

        // -------------------------------------------------------------------------------------------------
        // Layout
        // -------------------------------------------------------------------------------------------------

        private void BuildBackground()
        {
            Image bg = CreateImage("Background", _canvas, Vector2.zero, Vector2.zero, null, new Color(0.07f, 0.08f, 0.13f, 1f));
            RectTransform rt = bg.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;

            CreateText("Title", _canvas, new Vector2(0f, 760f), new Vector2(1000f, 80f), "GameCore UI Particle", 52, Color.white);
            _status = CreateText("Status", _canvas, new Vector2(0f, -880f), new Vector2(1000f, 60f), "Tap a button", 34, new Color(1f, 1f, 1f, 0.6f));
        }

        private void BuildWallet()
        {
            Image panel = CreateImage("Wallet", _canvas, new Vector2(0f, 620f), new Vector2(440f, 130f), _square, new Color(0f, 0f, 0f, 0.35f));
            Image icon = CreateImage("Wallet Icon", panel.rectTransform, new Vector2(-130f, 0f), new Vector2(92f, 92f), _circle, Gold);
            _walletIcon = icon.rectTransform;
            _walletText = CreateText("Wallet Amount", panel.rectTransform, new Vector2(50f, 0f), new Vector2(260f, 110f), "0", 72, Color.white);
            _walletText.alignment = TextAnchor.MiddleLeft;
        }

        private void BuildMaskedPanel()
        {
            CreateText("Mask Label", _canvas, new Vector2(0f, 470f), new Vector2(900f, 50f), "RectMask2D clips the sparkle below", 32, new Color(1f, 1f, 1f, 0.6f));
            Image panel = CreateImage("Masked Panel", _canvas, new Vector2(0f, 300f), new Vector2(640f, 260f), _square, new Color(1f, 1f, 1f, 0.06f));
            panel.gameObject.AddComponent<RectMask2D>();

            // Shape is larger than the panel: everything outside is clipped.
            _sparkle = CreateEmitter("Masked Sparkle", panel.rectTransform, Vector2.zero, UIParticlePresets.Preset.Sparkle, _glow, new Color(1f, 0.95f, 0.75f, 1f), e =>
            {
                e.Shape.Size = new Vector2(900f, 500f);
                e.Emission.RateOverTime = UIParticleValue.Constant(40f);
                e.Main.MaxParticles = 120;
                e.Main.PlayOnEnable = true;
            });
        }

        private void BuildButtons()
        {
            CreateButton("Collect coins", new Vector2(0f, -150f), OnCollectCoins);
            CreateButton("Confetti", new Vector2(0f, -285f), OnConfetti);
            CreateButton("Explosion", new Vector2(0f, -420f), OnExplosion);
            _magicLabel = CreateButton("Magic trail: off", new Vector2(0f, -555f), OnMagicTrail);
            _sparkleLabel = CreateButton("Masked sparkle: on", new Vector2(0f, -690f), OnMaskedSparkle);
        }

        private void BuildEmitters()
        {
            // Created after the buttons so particles draw on top of them (sibling order = draw order).
            _coins = CreateEmitter("Coins", _canvas, new Vector2(0f, -150f), UIParticlePresets.Preset.CoinCollect, _circle, Gold, e =>
            {
                e.Emission.Enabled = false; // FlyTo emits its own count
                e.Attractor.Target = _walletIcon;
            });
            _coins.ParticleArrived += OnCoinArrived;

            _confetti = CreateEmitter("Confetti", _canvas, new Vector2(0f, -900f), UIParticlePresets.Preset.ConfettiBurst, _square, Color.white, null);
            _explosion = CreateEmitter("Explosion", _canvas, new Vector2(0f, 80f), UIParticlePresets.Preset.Explosion, _glow, Color.white, null);
            _magic = CreateEmitter("Magic Trail", _canvas, new Vector2(0f, 80f), UIParticlePresets.Preset.MagicDust, _glow, Color.white, e =>
            {
                e.Main.SimulationSpace = UIParticleSimulationSpace.Canvas; // particles stay behind as the emitter moves
            });
            _magicRect = _magic.rectTransform;
        }

        // -------------------------------------------------------------------------------------------------
        // Button handlers
        // -------------------------------------------------------------------------------------------------

        private void OnCollectCoins()
        {
            _status.text = "Coins flying...";
            _coins.FlyTo(_walletIcon, _coinsPerCollect, OnCoinsComplete);
        }

        private void OnCoinArrived(int arrivedSoFar)
        {
            _wallet++;
            _walletText.text = _wallet.ToString();
        }

        private void OnCoinsComplete() => _status.text = "All coins collected";

        private void OnConfetti()
        {
            _confetti.Play(true);
            _status.text = "Confetti!";
        }

        private void OnExplosion()
        {
            _explosion.Play(true);
            _status.text = "Boom";
        }

        private void OnMagicTrail()
        {
            bool on = !_magic.IsEmitting;
            if (on) _magic.Play(true);
            else _magic.Stop();
            _magicLabel.text = on ? "Magic trail: on" : "Magic trail: off";
        }

        private void OnMaskedSparkle()
        {
            bool on = !_sparkle.IsEmitting;
            if (on) _sparkle.Play(true);
            else _sparkle.Stop();
            _sparkleLabel.text = on ? "Masked sparkle: on" : "Masked sparkle: off";
        }

        // -------------------------------------------------------------------------------------------------
        // Factories
        // -------------------------------------------------------------------------------------------------

        private UIParticleEmitter CreateEmitter(string name, RectTransform parent, Vector2 position, UIParticlePresets.Preset preset,
            Sprite sprite, Color color, Action<UIParticleEmitter> configure)
        {
            // Configure while inactive so PlayOnEnable sees the final settings.
            var go = new GameObject(name, typeof(RectTransform));
            go.SetActive(false);
            Place(go, parent, position, new Vector2(100f, 100f));

            var emitter = go.AddComponent<UIParticleEmitter>();
            UIParticlePresets.Apply(emitter, preset);
            emitter.Main.PlayOnEnable = false; // button-driven by default
            emitter.Sprite = sprite;
            emitter.color = color;
            emitter.raycastTarget = false;
            configure?.Invoke(emitter);

            go.SetActive(true);
            return emitter;
        }

        private RectTransform CreateCanvas()
        {
            var go = new GameObject("UI Particle Demo Canvas", typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 0;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            Type inputSystemModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputSystemModule != null) go.AddComponent(inputSystemModule);
            else go.AddComponent<StandaloneInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        private Text CreateButton(string label, Vector2 position, UnityEngine.Events.UnityAction onClick)
        {
            Image image = CreateImage(label + " Button", _canvas, position, new Vector2(600f, 110f), _square, ButtonColor);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            Text text = CreateText("Label", image.rectTransform, Vector2.zero, new Vector2(600f, 110f), label, 44, Color.white);
            return text;
        }

        private Image CreateImage(string name, RectTransform parent, Vector2 position, Vector2 size, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Place(go, parent, position, size);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text CreateText(string name, RectTransform parent, Vector2 position, Vector2 size, string value, int fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            Place(go, parent, position, size);
            var text = go.GetComponent<Text>();
            text.font = _font;
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform Place(GameObject go, RectTransform parent, Vector2 position, Vector2 size)
        {
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        // -------------------------------------------------------------------------------------------------
        // Procedural sprites (the demo needs no asset files)
        // -------------------------------------------------------------------------------------------------

        private static Sprite CreateDiscSprite(string name, int size, bool soft)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            float radius = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - radius;
                    float dy = y + 0.5f - radius;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = soft ? Mathf.Pow(Mathf.Clamp01(1f - d / radius), 1.6f) : Mathf.Clamp01(radius - 1f - d + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateSquareSprite()
        {
            const int size = 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Square", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
