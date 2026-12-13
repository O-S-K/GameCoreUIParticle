using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameCore.UIParticles
{
    /// <summary>One arrival of a flight started with <see cref="IUIParticleFx"/>.</summary>
    public readonly struct UIParticleArrival
    {
        /// <summary>Arrivals of this flight so far (1-based).</summary>
        public readonly int Index;
        /// <summary>Items this flight sends.</summary>
        public readonly int Total;
        public readonly RectTransform Target;

        public UIParticleArrival(int index, int total, RectTransform target)
        {
            Index = index;
            Total = total;
            Target = target;
        }
    }

    /// <summary>Reward flights and one-shot effects without managing emitters yourself.</summary>
    public interface IUIParticleFx
    {
        UIParticleFxSettings Settings { get; }

        /// <summary>Raised for every arrival of every flight (sounds, haptics, analytics).</summary>
        event Action<UIParticleArrival> Arrived;
        /// <summary>Raised once per flight when all its items arrived; argument = item count.</summary>
        event Action<int> FlightCompleted;

        /// <summary>
        /// Sends <paramref name="count"/> items from <paramref name="from"/> to <paramref name="to"/> in the given style.
        /// <paramref name="sprite"/> / <paramref name="color"/> default to the settings. Callbacks fire once per arrival / once at the end.
        /// </summary>
        void Fly(UIParticleCoinStyles.Style style, RectTransform from, RectTransform to, int count,
            Action onComplete = null, Action<int> onEachArrive = null, Sprite sprite = null, Color? color = null);

        /// <summary>
        /// Fly using a saved <see cref="UIParticleStyleAsset"/> (your own designed effect). <paramref name="count"/> &lt;= 0 uses
        /// the asset's RecommendedCount; the asset's sprite/tint apply unless overridden.
        /// </summary>
        void Fly(UIParticleStyleAsset style, RectTransform from, RectTransform to, int count,
            Action onComplete = null, Action<int> onEachArrive = null, Sprite sprite = null, Color? color = null);

        /// <summary>Same as Fly, starting from a point in the 3D world seen by <paramref name="worldCamera"/> (Camera.main when null).</summary>
        void FlyFromWorld(UIParticleCoinStyles.Style style, Vector3 worldPosition, Camera worldCamera, RectTransform to, int count,
            Action onComplete = null, Action<int> onEachArrive = null, Sprite sprite = null, Color? color = null);

        /// <summary>Plays a one-shot preset (confetti, explosion...) centered on <paramref name="at"/>.</summary>
        void Play(UIParticlePresets.Preset preset, RectTransform at, Sprite sprite = null, Color? color = null);

        /// <summary>
        /// Reward to a counter: <paramref name="coins"/> items fly (default: the style's recommended count, at most
        /// <paramref name="amount"/>), each adds its share of <paramref name="amount"/> to <paramref name="counter"/> with a roll,
        /// and "+amount" rises from the counter at the end (Settings.FloatingText).
        /// </summary>
        void FlyToCounter(UIParticleCoinStyles.Style style, RectTransform from, UIParticleCounter counter, int amount,
            int coins = -1, Action onComplete = null, Sprite sprite = null, Color? color = null);

        /// <summary>Shows a short text (e.g. "+250") that rises and fades over <paramref name="at"/>.</summary>
        void ShowText(RectTransform at, string text, Color? color = null);

        /// <summary>Stops and removes every running effect.</summary>
        void ClearAll();
    }

    /// <summary>
    /// Pooled implementation of <see cref="IUIParticleFx"/>. Effects are drawn on a nested Canvas created inside the
    /// target's root canvas (override sorting = Settings.SortingOrder), so they appear above popups and only that small
    /// canvas is rebuilt every frame, not your whole UI. Emitters are reused once their flight is over.
    /// <para>Without GameCore use <see cref="Default"/>; with GameCore resolve it: <c>Core.Get&lt;IUIParticleFx&gt;()</c>.</para>
    /// </summary>
    public sealed class UIParticleFx : IUIParticleFx, IDisposable
    {
        private const string LayerName = "UIParticleFx Layer";

        private sealed class Layer
        {
            public Canvas RootCanvas;
            public RectTransform Root;
            public readonly List<UIParticleEmitter> Emitters = new List<UIParticleEmitter>(8);
            public UIParticleEmitter Flash;
            public UIParticleFxFloatingTexts Texts;
        }

        private static UIParticleFx s_Default;

        private readonly List<Layer> _layers = new List<Layer>(2);
        private bool _disposed;

        public UIParticleFxSettings Settings { get; }

        public event Action<UIParticleArrival> Arrived;
        public event Action<int> FlightCompleted;

        /// <summary>Shared instance with default settings, for projects that do not use GameCore's DI.</summary>
        public static UIParticleFx Default => s_Default ??= new UIParticleFx(null);

        public UIParticleFx(UIParticleFxSettings settings)
        {
            Settings = settings != null ? settings : UIParticleFxSettings.CreateDefault();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_Default = null; // Enter Play Mode without domain reload

        /// <summary>Emitters currently created across all layers (busy or idle).</summary>
        public int EmitterCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _layers.Count; i++) n += _layers[i].Emitters.Count;
                return n;
            }
        }

        public void Fly(UIParticleCoinStyles.Style style, RectTransform from, RectTransform to, int count,
            Action onComplete = null, Action<int> onEachArrive = null, Sprite sprite = null, Color? color = null)
        {
            if (to == null || count <= 0) { onComplete?.Invoke(); return; }
            UIParticleEmitter emitter = Prepare(style, to, sprite, color);
            if (emitter == null) { onComplete?.Invoke(); return; }

            if (from != null) emitter.rectTransform.position = from.TransformPoint(from.rect.center);
            else emitter.rectTransform.position = to.TransformPoint(to.rect.center);
            Launch(emitter, style, to, count, onComplete, onEachArrive);
        }

        public void Fly(UIParticleStyleAsset style, RectTransform from, RectTransform to, int count,
            Action onComplete = null, Action<int> onEachArrive = null, Sprite sprite = null, Color? color = null)
        {
            if (style == null) { Fly(Settings.DefaultStyle, from, to, count, onComplete, onEachArrive, sprite, color); return; }
            if (to == null) { onComplete?.Invoke(); return; }
            Layer layer = GetLayer(to);
            if (layer == null) { onComplete?.Invoke(); return; }

            UIParticleEmitter emitter = TakeEmitter(layer);
            style.ApplyTo(emitter);
            emitter.Emission.Enabled = false; // FlyTo emits the exact count
            emitter.Main.PlayOnEnable = false;
            if (sprite != null) emitter.Sprite = sprite;
            else if (emitter.Sprite == null) emitter.Sprite = Settings.DefaultSprite != null ? Settings.DefaultSprite : UIParticleSprites.Coin;
            if (color.HasValue) emitter.Main.StartColor = UIParticleColor.Solid(color.Value);

            emitter.rectTransform.position = from != null ? from.TransformPoint(from.rect.center) : to.TransformPoint(to.rect.center);
            int n = count > 0 ? count : style.RecommendedCount;
            LaunchWith(emitter, style.SpreadSeconds, to, n, onComplete, onEachArrive);
        }

        public void FlyFromWorld(UIParticleCoinStyles.Style style, Vector3 worldPosition, Camera worldCamera, RectTransform to, int count,
            Action onComplete = null, Action<int> onEachArrive = null, Sprite sprite = null, Color? color = null)
        {
            if (to == null || count <= 0) { onComplete?.Invoke(); return; }
            UIParticleEmitter emitter = Prepare(style, to, sprite, color);
            if (emitter == null) { onComplete?.Invoke(); return; }

            if (!emitter.PlaceAtWorldPoint(worldPosition, worldCamera))
                emitter.rectTransform.position = to.TransformPoint(to.rect.center); // behind the camera / no camera: start at the target
            Launch(emitter, style, to, count, onComplete, onEachArrive);
        }

        public void Play(UIParticlePresets.Preset preset, RectTransform at, Sprite sprite = null, Color? color = null)
        {
            if (at == null) return;
            Layer layer = GetLayer(at);
            if (layer == null) return;
            UIParticleEmitter emitter = TakeEmitter(layer);
            UIParticlePresets.Apply(emitter, preset);
            emitter.Main.Looping = false;
            emitter.Main.PlayOnEnable = false;
            emitter.Sprite = sprite != null ? sprite : UIParticleSprites.ForPreset(preset);
            emitter.color = color ?? Color.white;
            emitter.rectTransform.position = at.TransformPoint(at.rect.center);
            emitter.Play();
        }

        public void FlyToCounter(UIParticleCoinStyles.Style style, RectTransform from, UIParticleCounter counter, int amount,
            int coins = -1, Action onComplete = null, Sprite sprite = null, Color? color = null)
        {
            if (counter == null || amount <= 0) { onComplete?.Invoke(); return; }
            int pieces = coins > 0 ? coins : Mathf.Min(amount, UIParticleCoinStyles.RecommendedCount(style));
            pieces = Mathf.Max(1, pieces);
            RectTransform target = counter.Target;

            Fly(style, from, target, pieces,
                () =>
                {
                    if (Settings.FloatingText) ShowText(target, "+" + amount.ToString("N0"));
                    onComplete?.Invoke();
                },
                index => counter.Add(UIParticleCounter.ShareOf(amount, pieces, index)),
                sprite, color);
        }

        public void ShowText(RectTransform at, string text, Color? color = null)
        {
            if (at == null || string.IsNullOrEmpty(text)) return;
            Layer layer = GetLayer(at);
            if (layer == null) return;
            if (layer.Texts == null)
            {
                layer.Texts = layer.Root.gameObject.AddComponent<UIParticleFxFloatingTexts>();
                layer.Texts.Setup(layer.Root);
            }
            Font font = Settings.FloatingTextFont != null ? Settings.FloatingTextFont : UIParticleFxFloatingTexts.BuiltinFont;
            layer.Texts.Show(at.TransformPoint(at.rect.center), text, color ?? Settings.FloatingTextColor, Settings.FloatingTextSize, font);
        }

        public void ClearAll()
        {
            for (int i = 0; i < _layers.Count; i++)
            {
                foreach (UIParticleEmitter e in _layers[i].Emitters)
                    if (e != null) e.Stop(clear: true);
                if (_layers[i].Flash != null) _layers[i].Flash.Clear();
                if (_layers[i].Texts != null) _layers[i].Texts.ClearAll();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = 0; i < _layers.Count; i++)
                if (_layers[i].Root != null) DestroyObject(_layers[i].Root.gameObject);
            _layers.Clear();
            Arrived = null;
            FlightCompleted = null;
            if (ReferenceEquals(s_Default, this)) s_Default = null;
        }

        // ------------------------------------------------------------------------------------------- internals

        private UIParticleEmitter Prepare(UIParticleCoinStyles.Style style, RectTransform to, Sprite sprite, Color? color)
        {
            Layer layer = GetLayer(to);
            if (layer == null) return null;
            UIParticleEmitter emitter = TakeEmitter(layer);
            UIParticleCoinStyles.Apply(emitter, style);
            emitter.Sprite = sprite != null ? sprite : (Settings.DefaultSprite != null ? Settings.DefaultSprite : UIParticleSprites.Coin);
            emitter.Main.StartColor = UIParticleColor.Solid(color ?? Settings.DefaultColor);
            emitter.color = Color.white;
            return emitter;
        }

        private void Launch(UIParticleEmitter emitter, UIParticleCoinStyles.Style style, RectTransform to, int count,
            Action onComplete, Action<int> onEachArrive)
            => LaunchWith(emitter, UIParticleCoinStyles.SpreadSeconds(style), to, count, onComplete, onEachArrive);

        private void LaunchWith(UIParticleEmitter emitter, float spreadSeconds, RectTransform to, int count,
            Action onComplete, Action<int> onEachArrive)
        {
            emitter.FlyTo(to, count, spreadSeconds,
                () =>
                {
                    onComplete?.Invoke();
                    FlightCompleted?.Invoke(count);
                },
                n =>
                {
                    if (Settings.ArrivalFlash) Flash(to);
                    onEachArrive?.Invoke(n);
                    Arrived?.Invoke(new UIParticleArrival(n, count, to));
                });
        }

        private void Flash(RectTransform target)
        {
            if (target == null) return;
            Layer layer = GetLayer(target);
            if (layer == null) return;
            if (layer.Flash == null) layer.Flash = CreateFlashEmitter(layer.Root);
            layer.Flash.color = Settings.FlashColor;
            Vector3 local = layer.Flash.rectTransform.InverseTransformPoint(target.TransformPoint(target.rect.center));
            if (!layer.Flash.IsPlaying) layer.Flash.Play();
            layer.Flash.EmitAt(local, Settings.FlashCount);
        }

        private static UIParticleEmitter CreateFlashEmitter(RectTransform parent)
        {
            var go = new GameObject("Fx Arrival Flash", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(10f, 10f);
            go.layer = parent.gameObject.layer;
            var e = go.AddComponent<UIParticleEmitter>();
            e.raycastTarget = false;
            e.Sprite = UIParticleSprites.Glow;
            var m = e.Main;
            m.PlayOnEnable = false;
            m.Looping = true; // stays "playing" so EmitAt particles always simulate
            m.Duration = 1f;
            m.StartLifetime = UIParticleValue.Range(0.22f, 0.38f);
            m.StartSpeed = UIParticleValue.Range(90f, 240f);
            m.StartSize = UIParticleValue.Range(22f, 40f);
            m.MaxParticles = 96;
            e.Emission.Enabled = false;
            e.Shape.Shape = UIParticleShapeType.Point;
            e.Shape.Direction = UIParticleDirectionMode.Random;
            e.Velocity.Enabled = true;
            e.Velocity.Drag = UIParticleValue.Constant(5f);
            e.ColorOverLifetime.Enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            e.ColorOverLifetime.Color = new UIParticleColor { Mode = UIParticleColorMode.Gradient, GradientMin = fade };
            e.SizeOverLifetime.Enabled = true;
            e.SizeOverLifetime.Size = UIParticleValue.FromCurve(AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            return e;
        }

        private Layer GetLayer(RectTransform anyElement)
        {
            if (_disposed) return null;
            Canvas canvas = anyElement.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                Debug.LogWarning("[UIParticleFx] '" + anyElement.name + "' is not under a Canvas; nothing to draw on.", anyElement);
                return null;
            }
            Canvas root = canvas.rootCanvas;

            for (int i = _layers.Count - 1; i >= 0; i--)
            {
                Layer existing = _layers[i];
                if (existing.Root == null || existing.RootCanvas == null) { _layers.RemoveAt(i); continue; } // scene unloaded
                if (existing.RootCanvas == root) return existing;
            }

            var go = new GameObject(LayerName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(root.transform, false);
            rect.SetAsLastSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            go.layer = root.gameObject.layer;
            var nested = go.AddComponent<Canvas>();
            nested.overrideSorting = true;
            nested.sortingOrder = Settings.SortingOrder;
            nested.sortingLayerID = root.sortingLayerID;

            var layer = new Layer { RootCanvas = root, Root = rect };
            _layers.Add(layer);
            return layer;
        }

        private UIParticleEmitter TakeEmitter(Layer layer)
        {
            List<UIParticleEmitter> list = layer.Emitters;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                UIParticleEmitter e = list[i];
                if (e == null) { list.RemoveAt(i); continue; }
                if (e.ParticleCount == 0 && !e.HasPendingFlights && !e.IsEmitting) return e;
            }

            var go = new GameObject("Fx Emitter " + list.Count, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(layer.Root, false);
            rect.sizeDelta = new Vector2(100f, 100f);
            go.layer = layer.Root.gameObject.layer;
            var emitter = go.AddComponent<UIParticleEmitter>();
            emitter.raycastTarget = false;
            emitter.Main.PlayOnEnable = false;

            // Over the pool size: still serve the request, but trim idle extras so the pool does not grow forever.
            list.Add(emitter);
            if (list.Count > Settings.MaxPooledEmitters) TrimIdle(list, Settings.MaxPooledEmitters, emitter);
            return emitter;
        }

        private static void TrimIdle(List<UIParticleEmitter> list, int keep, UIParticleEmitter inUse)
        {
            for (int i = list.Count - 1; i >= 0 && list.Count > keep; i--)
            {
                UIParticleEmitter e = list[i];
                if (e == inUse || e == null || e.ParticleCount > 0 || e.HasPendingFlights || e.IsEmitting) continue;
                list.RemoveAt(i);
                DestroyObject(e.gameObject);
            }
        }

        private static void DestroyObject(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(go);
            else UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
