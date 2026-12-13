using UnityEngine;

namespace GameCore.UIParticles
{
    /// <summary>
    /// A saved effect: every module setting plus sprite and tint, as an asset designers can create, tweak and reuse —
    /// your own coin flights and bursts next to the built-in <see cref="UIParticleCoinStyles"/>.
    /// Create one from an emitter's inspector (<b>Save as Style Asset…</b>) or via
    /// <b>Create &gt; GameCore &gt; UI Particle &gt; Style</b>, then <c>fx.Fly(styleAsset, from, to, count)</c> or
    /// <c>styleAsset.ApplyTo(emitter)</c>.
    /// Scene references (attractor targets, sub-emitters, event listeners) are never stored or overwritten.
    /// </summary>
    [CreateAssetMenu(fileName = "UIParticleStyle", menuName = "GameCore/UI Particle/Style")]
    public sealed class UIParticleStyleAsset : ScriptableObject
    {
        [TextArea(1, 3)] public string Description;
        public Sprite Sprite;
        public Color Tint = Color.white;
        [Tooltip("Items Fly() sends when the caller passes count <= 0.")]
        [Min(1)] public int RecommendedCount = 14;
        [Tooltip("Seconds Fly() spreads the spawns over (0 = all at once).")]
        [Min(0f)] public float SpreadSeconds;

        public UIParticleMainModule Main = new UIParticleMainModule();
        public UIParticleEmissionModule Emission = new UIParticleEmissionModule();
        public UIParticleShapeModule Shape = new UIParticleShapeModule();
        public UIParticleVelocityModule Velocity = new UIParticleVelocityModule();
        public UIParticleNoiseModule Noise = new UIParticleNoiseModule();
        public UIParticleColorOverLifetimeModule ColorOverLifetime = new UIParticleColorOverLifetimeModule();
        public UIParticleSizeOverLifetimeModule SizeOverLifetime = new UIParticleSizeOverLifetimeModule();
        public UIParticleRotationModule Rotation = new UIParticleRotationModule();
        public UIParticleTextureSheetModule TextureSheet = new UIParticleTextureSheetModule();
        public UIParticleAttractorModule Attractor = new UIParticleAttractorModule();
        public UIParticleTrailModule Trail = new UIParticleTrailModule();

        /// <summary>Copies every stored setting onto <paramref name="emitter"/>, keeping its scene references.</summary>
        public void ApplyTo(UIParticleEmitter emitter)
        {
            if (emitter == null) return;
            RectTransform target = emitter.Attractor != null ? emitter.Attractor.Target : null;
            Transform worldTarget = emitter.Attractor != null ? emitter.Attractor.WorldTarget : null;
            Camera worldCamera = emitter.Attractor != null ? emitter.Attractor.WorldCamera : null;

            emitter.Main = Copy(Main);
            emitter.Emission = Copy(Emission);
            emitter.Shape = Copy(Shape);
            emitter.Velocity = Copy(Velocity);
            emitter.Noise = Copy(Noise);
            emitter.ColorOverLifetime = Copy(ColorOverLifetime);
            emitter.SizeOverLifetime = Copy(SizeOverLifetime);
            emitter.Rotation = Copy(Rotation);
            emitter.TextureSheet = Copy(TextureSheet);
            emitter.Attractor = Copy(Attractor);
            emitter.Trail = Copy(Trail);

            emitter.Attractor.Target = target;
            emitter.Attractor.WorldTarget = worldTarget;
            emitter.Attractor.WorldCamera = worldCamera;
            if (Sprite != null) emitter.Sprite = Sprite;
            emitter.color = Tint;
            emitter.SetVerticesDirty();
        }

        /// <summary>Stores <paramref name="emitter"/>'s current settings, sprite and tint (scene references are cleared).</summary>
        public void CaptureFrom(UIParticleEmitter emitter)
        {
            if (emitter == null) return;
            Main = Copy(emitter.Main);
            Emission = Copy(emitter.Emission);
            Shape = Copy(emitter.Shape);
            Velocity = Copy(emitter.Velocity);
            Noise = Copy(emitter.Noise);
            ColorOverLifetime = Copy(emitter.ColorOverLifetime);
            SizeOverLifetime = Copy(emitter.SizeOverLifetime);
            Rotation = Copy(emitter.Rotation);
            TextureSheet = Copy(emitter.TextureSheet);
            Attractor = Copy(emitter.Attractor);
            Trail = Copy(emitter.Trail);

            Attractor.Target = null;
            Attractor.WorldTarget = null;
            Attractor.WorldCamera = null;
            Sprite = emitter.Sprite;
            Tint = emitter.color;
        }

        /// <summary>Deep copy through Unity's serializer (curves and gradients are cloned, asset references kept).</summary>
        private static T Copy<T>(T source) where T : class, new()
        {
            var copy = new T();
            if (source != null) JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(source), copy);
            return copy;
        }
    }
}
