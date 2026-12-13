#if GAMECORE_FRAMEWORK
using System;
using GameCore.Abstractions;
using GameCore.Kernel;
using UnityEngine;

namespace GameCore.UIParticles
{
    // =====================================================================================================
    // GameCoreFramework integration. Compiled only when com.gamecore.framework is installed (GAMECORE_FRAMEWORK,
    // set by the asmdef's versionDefines); without it the package works on its own through UIParticleFx.Default.
    // =====================================================================================================

    /// <summary>Published on Core.Events for every arrival of a UIParticleFx flight.</summary>
    public readonly struct UIParticleArrivedEvent : IEvent
    {
        public readonly int Index;
        public readonly int Total;

        public UIParticleArrivedEvent(int index, int total)
        {
            Index = index;
            Total = total;
        }
    }

    /// <summary>Published on Core.Events once a UIParticleFx flight has fully arrived.</summary>
    public readonly struct UIParticleFlightCompletedEvent : IEvent
    {
        public readonly int Count;

        public UIParticleFlightCompletedEvent(int count) => Count = count;
    }

    /// <summary>
    /// Registers <see cref="IUIParticleFx"/> in the container. Arrivals play <see cref="UIParticleFxSettings.ArriveSoundId"/>
    /// through IAudioService (pitch rising per arrival) and are published on IEventBus, when those services exist.
    /// <code>container.Install(new UIParticleModuleInstaller(settings)); ... Core.Get&lt;IUIParticleFx&gt;().Fly(...)</code>
    /// </summary>
    public sealed class UIParticleModuleInstaller : IModuleInstaller
    {
        private readonly UIParticleFxSettings _settings;

        public UIParticleModuleInstaller(UIParticleFxSettings settings = null) => _settings = settings;

        public void Install(ServiceContainer container)
        {
            container.RegisterSingleton<IUIParticleFx>(scope =>
            {
                scope.TryResolve<IAudioService>(out var audio);
                scope.TryResolve<IEventBus>(out var events);
                return new UIParticleFxGameCoreService(new UIParticleFx(_settings), audio, events);
            });
        }
    }

    /// <summary>
    /// Scene installer: add it next to GameCoreRoot / your AppBootstrapper (or as a child) and assign the settings asset.
    /// The bootstrapper installs it automatically.
    /// </summary>
    [AddComponentMenu("GameCore/UI Particle Installer")]
    public sealed class UIParticleInstallerBehaviour : MonoModuleInstaller
    {
        [SerializeField] private UIParticleFxSettings _settings;

        public override void Install(ServiceContainer container) => container.Install(new UIParticleModuleInstaller(_settings));
    }

    /// <summary>
    /// The registered <see cref="IUIParticleFx"/>: forwards to <see cref="UIParticleFx"/> and adds GameCore audio and events.
    /// Disposed with its container, which removes the effect layers it created.
    /// </summary>
    public sealed class UIParticleFxGameCoreService : IUIParticleFx, IDisposable
    {
        private readonly UIParticleFx _fx;
        private readonly IAudioService _audio;
        private readonly IEventBus _events;

        public UIParticleFxGameCoreService(UIParticleFx fx, IAudioService audio, IEventBus events)
        {
            _fx = fx ?? throw new ArgumentNullException(nameof(fx));
            _audio = audio;
            _events = events;
            _fx.Arrived += OnArrived;
            _fx.FlightCompleted += OnFlightCompleted;
        }

        /// <summary>The engine-only service underneath (pool size, layers).</summary>
        public UIParticleFx Inner => _fx;

        public UIParticleFxSettings Settings => _fx.Settings;

        public event Action<UIParticleArrival> Arrived
        {
            add => _fx.Arrived += value;
            remove => _fx.Arrived -= value;
        }

        public event Action<int> FlightCompleted
        {
            add => _fx.FlightCompleted += value;
            remove => _fx.FlightCompleted -= value;
        }

        public void Fly(UIParticleCoinStyles.Style style, RectTransform from, RectTransform to, int count,
            Action onComplete = null, Action<int> onEachArrive = null, Sprite sprite = null, Color? color = null)
            => _fx.Fly(style, from, to, count, onComplete, onEachArrive, sprite, color);

        public void Fly(UIParticleStyleAsset style, RectTransform from, RectTransform to, int count,
            Action onComplete = null, Action<int> onEachArrive = null, Sprite sprite = null, Color? color = null)
            => _fx.Fly(style, from, to, count, onComplete, onEachArrive, sprite, color);

        public void FlyToCounter(UIParticleCoinStyles.Style style, RectTransform from, UIParticleCounter counter, int amount,
            int coins = -1, Action onComplete = null, Sprite sprite = null, Color? color = null)
            => _fx.FlyToCounter(style, from, counter, amount, coins, onComplete, sprite, color);

        public void ShowText(RectTransform at, string text, Color? color = null) => _fx.ShowText(at, text, color);

        public void FlyFromWorld(UIParticleCoinStyles.Style style, Vector3 worldPosition, Camera worldCamera, RectTransform to, int count,
            Action onComplete = null, Action<int> onEachArrive = null, Sprite sprite = null, Color? color = null)
            => _fx.FlyFromWorld(style, worldPosition, worldCamera, to, count, onComplete, onEachArrive, sprite, color);

        public void Play(UIParticlePresets.Preset preset, RectTransform at, Sprite sprite = null, Color? color = null)
            => _fx.Play(preset, at, sprite, color);

        public void ClearAll() => _fx.ClearAll();

        public void Dispose()
        {
            _fx.Arrived -= OnArrived;
            _fx.FlightCompleted -= OnFlightCompleted;
            _fx.Dispose();
        }

        private void OnArrived(UIParticleArrival arrival)
        {
            UIParticleFxSettings s = _fx.Settings;
            if (_audio != null && !string.IsNullOrEmpty(s.ArriveSoundId))
            {
                AudioPlayOptions options = AudioPlayOptions.DefaultUi;
                options.Pitch = Mathf.Min(s.PitchMax, s.PitchStart + s.PitchStep * (arrival.Index - 1));
                options.CooldownSeconds = 0f; // every coin clinks, the rising pitch keeps it pleasant
                options.MaxPolyphony = 8;
                _audio.Play(s.ArriveSoundId, options);
            }
            _events?.Publish(new UIParticleArrivedEvent(arrival.Index, arrival.Total));
        }

        private void OnFlightCompleted(int count)
        {
            UIParticleFxSettings s = _fx.Settings;
            if (_audio != null && !string.IsNullOrEmpty(s.CompleteSoundId))
                _audio.Play(s.CompleteSoundId, AudioPlayOptions.DefaultUi);
            _events?.Publish(new UIParticleFlightCompletedEvent(count));
        }
    }
}
#endif
