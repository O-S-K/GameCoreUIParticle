using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameCore.UIParticles.Demo
{
    /// <summary>
    /// Coin Lab: every <see cref="UIParticleCoinStyles.Style"/> side by side. Pick a style, pick what flies (coins, gems,
    /// stars, hearts), set the count, then press Play or tap anywhere in the play area to send them from that point.
    /// Counters at the top go up as each item arrives. Add this component to an empty GameObject in an empty scene and press Play.
    /// </summary>
    [AddComponentMenu("GameCore/UI Particle Coin Lab")]
    public sealed class CoinLabDemo : MonoBehaviour
    {
        private enum Item { Coin = 0, Gem = 1, Star = 2, Heart = 3 }

        private sealed class Counter
        {
            public RectTransform Icon;
            public Text Label;
            public int Value;
        }

        private static readonly string[] ItemNames = { "Coins", "Gems", "Stars", "Hearts" };
        private static readonly Color[] ItemColors =
        {
            new Color(1f, 0.84f, 0.28f), new Color(0.35f, 0.9f, 1f), new Color(1f, 0.93f, 0.35f), new Color(1f, 0.35f, 0.45f)
        };

        private static readonly Color Background = new Color(0.07f, 0.08f, 0.13f, 1f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.26f, 0.38f, 1f);
        private static readonly Color SelectedColor = new Color(0.95f, 0.62f, 0.15f, 1f);

        [SerializeField] private float _showcaseInterval = 2.6f;

        private Font _font;
        private RectTransform _canvas;
        private RectTransform _playArea;
        private RectTransform _emitterRoot;
        private Text _styleTitle;
        private Text _styleDescription;
        private Text _countLabel;
        private Text _itemLabel;
        private Text _showcaseLabel;

        private readonly Counter[] _counters = new Counter[4];
        private readonly List<Image> _styleButtons = new List<Image>();
        private readonly List<UIParticleEmitter> _pool = new List<UIParticleEmitter>();

        private UIParticleCoinStyles.Style _style = UIParticleCoinStyles.Style.BurstArc;
        private Item _item = Item.Coin;
        private int _count = UIParticleCoinStyles.RecommendedCount(UIParticleCoinStyles.Style.BurstArc);
        private bool _showcase;
        private float _nextShowcase;
        private int _showcaseIndex;

        private void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();
            _canvas = CreateCanvas();

            Image bg = CreateImage("Background", _canvas, Vector2.zero, Vector2.zero, null, Background);
            Stretch(bg.rectTransform);

            BuildCounters();
            BuildPlayArea();
            BuildStyleGrid();
            BuildControls();
            _emitterRoot.SetAsLastSibling(); // flights draw over every button and panel
            SelectStyle(_style, play: false);
        }

        private void Update()
        {
            if (!_showcase || Time.unscaledTime < _nextShowcase) return;
            _nextShowcase = Time.unscaledTime + _showcaseInterval;
            UIParticleCoinStyles.Style style = UIParticleCoinStyles.All[_showcaseIndex % UIParticleCoinStyles.All.Length];
            _showcaseIndex++;
            SelectStyle(style, play: true);
        }

        // ------------------------------------------------------------------------------------------- layout

        private void BuildCounters()
        {
            CreateText("Title", _canvas, new Vector2(0f, 860f), new Vector2(1000f, 70f), "Coin Lab", 56, Color.white);
            for (int i = 0; i < 4; i++)
            {
                float x = -375f + i * 250f;
                Image panel = CreateImage(ItemNames[i] + " Counter", _canvas, new Vector2(x, 750f), new Vector2(230f, 100f), UIParticleSprites.Square, new Color(0f, 0f, 0f, 0.35f));
                Image icon = CreateImage("Icon", panel.rectTransform, new Vector2(-62f, 0f), new Vector2(70f, 70f), SpriteFor((Item)i), ItemColors[i]);
                Text label = CreateText("Value", panel.rectTransform, new Vector2(40f, 0f), new Vector2(130f, 90f), "0", 48, Color.white);
                label.alignment = TextAnchor.MiddleLeft;
                _counters[i] = new Counter { Icon = icon.rectTransform, Label = label };
            }
        }

        private void BuildPlayArea()
        {
            Image area = CreateImage("Play Area", _canvas, new Vector2(0f, 330f), new Vector2(1000f, 640f), UIParticleSprites.Square, new Color(1f, 1f, 1f, 0.04f));
            area.raycastTarget = true;
            _playArea = area.rectTransform;
            area.gameObject.AddComponent<CoinLabTapArea>().Tapped += OnPlayAreaTapped;

            _styleTitle = CreateText("Style Title", _playArea, new Vector2(0f, 270f), new Vector2(960f, 60f), "", 44, Color.white);
            _styleDescription = CreateText("Style Description", _playArea, new Vector2(0f, 220f), new Vector2(960f, 50f), "", 30, new Color(1f, 1f, 1f, 0.65f));
            CreateText("Hint", _playArea, new Vector2(0f, -285f), new Vector2(960f, 50f), "Tap anywhere here to send them from that point", 28, new Color(1f, 1f, 1f, 0.4f));

            // Emitters live on their own layer above the whole canvas so flights draw over every panel.
            var root = new GameObject("Emitters", typeof(RectTransform));
            _emitterRoot = Place(root, _canvas, Vector2.zero, Vector2.zero);
            Stretch(_emitterRoot);
        }

        private void BuildStyleGrid()
        {
            UIParticleCoinStyles.Style[] styles = UIParticleCoinStyles.All;
            for (int i = 0; i < styles.Length; i++)
            {
                int column = i % 3, row = i / 3;
                var position = new Vector2(-330f + column * 330f, -90f - row * 118f);
                UIParticleCoinStyles.Style style = styles[i];
                Image button = CreateButton(Nicify(style.ToString()), _canvas, position, new Vector2(310f, 100f), 34, () =>
                {
                    _showcase = false;
                    RefreshShowcaseLabel();
                    SelectStyle(style, play: true);
                });
                _styleButtons.Add(button);
            }
        }

        private void BuildControls()
        {
            const float y = -660f;
            Image itemButton = CreateButton("Coins", _canvas, new Vector2(-330f, y), new Vector2(310f, 100f), 36, CycleItem);
            _itemLabel = itemButton.GetComponentInChildren<Text>();

            CreateButton("-", _canvas, new Vector2(-95f, y), new Vector2(100f, 100f), 52, () => SetCount(_count - (_count > 20 ? 5 : 1)));
            _countLabel = CreateText("Count", _canvas, new Vector2(0f, y), new Vector2(110f, 100f), "", 44, Color.white);
            CreateButton("+", _canvas, new Vector2(95f, y), new Vector2(100f, 100f), 52, () => SetCount(_count + (_count >= 20 ? 5 : 1)));

            CreateButton("Play", _canvas, new Vector2(330f, y), new Vector2(310f, 100f), 40, () => Play(CenterOfPlayArea()));

            Image showcase = CreateButton("", _canvas, new Vector2(0f, -790f), new Vector2(640f, 90f), 32, () =>
            {
                _showcase = !_showcase;
                _nextShowcase = 0f;
                RefreshShowcaseLabel();
            });
            _showcaseLabel = showcase.GetComponentInChildren<Text>();
            RefreshShowcaseLabel();
            SetCount(_count);
        }

        // ------------------------------------------------------------------------------------------- actions

        private void SelectStyle(UIParticleCoinStyles.Style style, bool play)
        {
            _style = style;
            _styleTitle.text = Nicify(style.ToString());
            _styleDescription.text = UIParticleCoinStyles.Describe(style);
            SetCount(UIParticleCoinStyles.RecommendedCount(style));
            UIParticleCoinStyles.Style[] all = UIParticleCoinStyles.All;
            for (int i = 0; i < _styleButtons.Count; i++)
                _styleButtons[i].color = all[i] == style ? SelectedColor : ButtonColor;
            if (play) Play(CenterOfPlayArea());
        }

        private void OnPlayAreaTapped(Vector2 screenPosition)
        {
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(_emitterRoot, screenPosition, null, out Vector3 world))
                Play(world);
        }

        private void Play(Vector3 worldPosition)
        {
            UIParticleEmitter emitter = TakeEmitter();
            UIParticleCoinStyles.Apply(emitter, _style);
            emitter.Sprite = SpriteFor(_item);
            emitter.Main.StartColor = UIParticleColor.Solid(ItemColors[(int)_item]);
            emitter.rectTransform.position = worldPosition;

            Counter counter = _counters[(int)_item];
            emitter.FlyTo(counter.Icon, _count, UIParticleCoinStyles.SpreadSeconds(_style), null, _ =>
            {
                counter.Value++;
                counter.Label.text = counter.Value.ToString();
            });
        }

        /// <summary>An emitter with nothing in flight, so restyling it never disturbs a running flight.</summary>
        private UIParticleEmitter TakeEmitter()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                UIParticleEmitter e = _pool[i];
                if (e.ParticleCount == 0 && !e.HasPendingFlights) return e;
            }

            var go = new GameObject("Coin Emitter " + _pool.Count, typeof(RectTransform));
            Place(go, _emitterRoot, Vector2.zero, new Vector2(100f, 100f));
            var emitter = go.AddComponent<UIParticleEmitter>();
            emitter.raycastTarget = false;
            _pool.Add(emitter);
            return emitter;
        }

        private void CycleItem()
        {
            _item = (Item)(((int)_item + 1) % 4);
            _itemLabel.text = ItemNames[(int)_item];
        }

        private void SetCount(int count)
        {
            _count = Mathf.Clamp(count, 1, 80);
            _countLabel.text = _count.ToString();
        }

        private void RefreshShowcaseLabel()
        {
            if (_showcaseLabel != null) _showcaseLabel.text = _showcase ? "Showcase: on (every style in turn)" : "Showcase: off";
        }

        private Vector3 CenterOfPlayArea() => _playArea.TransformPoint(new Vector3(0f, -30f, 0f));

        private static Sprite SpriteFor(Item item)
        {
            switch (item)
            {
                case Item.Gem: return UIParticleSprites.Diamond;
                case Item.Star: return UIParticleSprites.Star;
                case Item.Heart: return UIParticleSprites.Heart;
                default: return UIParticleSprites.Coin;
            }
        }

        private static string Nicify(string name)
        {
            var chars = new List<char>(name.Length + 4);
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])) chars.Add(' ');
                chars.Add(name[i]);
            }
            return new string(chars.ToArray());
        }

        // ------------------------------------------------------------------------------------------- UI helpers

        private Image CreateButton(string label, RectTransform parent, Vector2 position, Vector2 size, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            Image image = CreateImage(label + " Button", parent, position, size, UIParticleSprites.Square, ButtonColor);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            CreateText("Label", image.rectTransform, Vector2.zero, size, label, fontSize, Color.white);
            return image;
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

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static RectTransform CreateCanvas()
        {
            var go = new GameObject("Coin Lab Canvas", typeof(RectTransform));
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
    }
}
