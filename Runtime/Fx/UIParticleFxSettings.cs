using UnityEngine;

namespace GameCore.UIParticles
{
    /// <summary>
    /// Project-wide settings for <see cref="UIParticleFx"/>: default look of reward flights, layer sorting, pool size and
    /// arrival sounds. Optional — without an asset the defaults below are used.
    /// With GameCoreFramework installed it also shows as a page in the GameCore Hub (Packages > UI Particle).
    /// </summary>
#if GAMECORE_FRAMEWORK
    [GameCoreSettings("Packages/UI Particle", Order = 50, DefaultAssetPath = "Assets/_Game/Configs/UIParticleFxSettings.asset",
        Description = "Defaults for UIParticleFx.Fly (sprite, color, sorting, pool, sounds).")]
#endif
    [CreateAssetMenu(fileName = "UIParticleFxSettings", menuName = "GameCore/UI Particle/Fx Settings")]
    public sealed class UIParticleFxSettings : ScriptableObject
    {
        [Header("Look")]
        [Tooltip("Sprite used when Fly() is called without one. Empty = the procedural coin.")]
        public Sprite DefaultSprite;
        public Color DefaultColor = new Color(1f, 0.84f, 0.28f);
        public UIParticleCoinStyles.Style DefaultStyle = UIParticleCoinStyles.Style.BurstArc;

        [Header("Arrival juice")]
        [Tooltip("Small burst of sparks on the target at every arrival.")]
        public bool ArrivalFlash = true;
        public Color FlashColor = new Color(1f, 0.95f, 0.7f);
        [Range(1, 12)] public int FlashCount = 4;
        [Tooltip("FlyToCounter shows \"+amount\" rising from the counter when the flight ends.")]
        public bool FloatingText = true;
        public Color FloatingTextColor = new Color(1f, 0.92f, 0.45f);
        [Min(8)] public int FloatingTextSize = 54;
        [Tooltip("Font for the floating text. Empty = Unity's built-in LegacyRuntime font.")]
        public Font FloatingTextFont;

        [Header("Layer")]
        [Tooltip("Sorting order of the nested Canvas the flights draw on, inside the target's root canvas. Above popups by default.")]
        public int SortingOrder = 5000;
        [Tooltip("Emitters kept per canvas for reuse.")]
        [Min(1)] public int MaxPooledEmitters = 8;

        [Header("Sound (GameCore Audio ids; empty = silent)")]
        public string ArriveSoundId = "";
        [Tooltip("Pitch of the first arrival; each next arrival of a flight adds PitchStep, up to PitchMax.")]
        public float PitchStart = 1f;
        public float PitchStep = 0.035f;
        public float PitchMax = 1.6f;
        public string CompleteSoundId = "";

        /// <summary>Settings with every default (used when no asset is supplied).</summary>
        public static UIParticleFxSettings CreateDefault()
        {
            var settings = CreateInstance<UIParticleFxSettings>();
            settings.hideFlags = HideFlags.DontSave;
            return settings;
        }
    }
}
