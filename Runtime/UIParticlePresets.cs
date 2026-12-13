using System;
using UnityEngine;

namespace GameCore.UIParticles
{
    /// <summary>
    /// Ready-made setups for <see cref="UIParticleEmitter"/>, tuned for a 1080x1920 reference canvas.
    /// <see cref="Apply"/> only writes module fields: it resets every module to its defaults, then sets what the preset needs.
    /// Kept across a preset change: the source sprite/texture, the Graphic color/material, the attractor target references
    /// (Target, WorldTarget, WorldCamera) and the Events module (so wired listeners are not lost).
    /// </summary>
    public static class UIParticlePresets
    {
        public enum Preset
        {
            Default,
            CoinCollect,
            Confetti,
            ConfettiBurst,
            Sparkle,
            Explosion,
            Snow,
            MagicDust,
            RingPulse,
            Fireworks,
            Bubbles
        }

        /// <summary>Resets the emitter's modules and applies <paramref name="preset"/>.</summary>
        public static void Apply(UIParticleEmitter emitter, Preset preset)
        {
            if (emitter == null) throw new ArgumentNullException(nameof(emitter));
            ResetModules(emitter);
            switch (preset)
            {
                case Preset.CoinCollect: ApplyCoinCollect(emitter); break;
                case Preset.Confetti: ApplyConfetti(emitter); break;
                case Preset.ConfettiBurst: ApplyConfettiBurst(emitter); break;
                case Preset.Sparkle: ApplySparkle(emitter); break;
                case Preset.Explosion: ApplyExplosion(emitter); break;
                case Preset.Snow: ApplySnow(emitter); break;
                case Preset.MagicDust: ApplyMagicDust(emitter); break;
                case Preset.RingPulse: ApplyRingPulse(emitter); break;
                case Preset.Fireworks: ApplyFireworks(emitter); break;
                case Preset.Bubbles: ApplyBubbles(emitter); break;
            }
        }

        /// <summary>One-line description of a preset (used by the inspector and menus).</summary>
        public static string Describe(Preset preset)
        {
            switch (preset)
            {
                case Preset.CoinCollect: return "Burst of coins pops out, then arcs into the attractor target (use FlyTo).";
                case Preset.Confetti: return "Continuous rainbow confetti falling from a wide line at the top of the screen.";
                case Preset.ConfettiBurst: return "One big upward burst of confetti that tumbles down with gravity.";
                case Preset.Sparkle: return "Looping twinkles that fade and pulse in place.";
                case Preset.Explosion: return "Fast outward burst, yellow to red, shrinking and fading.";
                case Preset.Snow: return "Slow flakes drifting down from a full-width band at the top.";
                case Preset.MagicDust: return "Orbiting glowing dust with trails and a cyan-purple-pink gradient.";
                case Preset.RingPulse: return "Evenly spaced ring that pulses outward every second.";
                case Preset.Fireworks: return "Rockets shoot up; assign a child burst emitter to Sub-Emitters > On Death for the explosion.";
                case Preset.Bubbles: return "Bubbles rise, wobble with noise and grow.";
                default: return "Module defaults: a simple circle emitter.";
            }
        }

        // -------------------------------------------------------------------------------------------------
        // Reset
        // -------------------------------------------------------------------------------------------------

        private static void ResetModules(UIParticleEmitter e)
        {
            RectTransform target = e.Attractor != null ? e.Attractor.Target : null;
            Transform worldTarget = e.Attractor != null ? e.Attractor.WorldTarget : null;
            Camera worldCamera = e.Attractor != null ? e.Attractor.WorldCamera : null;

            e.Main = new UIParticleMainModule();
            e.Emission = new UIParticleEmissionModule();
            e.Shape = new UIParticleShapeModule();
            e.Velocity = new UIParticleVelocityModule();
            e.Noise = new UIParticleNoiseModule();
            e.ColorOverLifetime = new UIParticleColorOverLifetimeModule();
            e.SizeOverLifetime = new UIParticleSizeOverLifetimeModule();
            e.Rotation = new UIParticleRotationModule();
            e.TextureSheet = new UIParticleTextureSheetModule();
            e.Attractor = new UIParticleAttractorModule { Target = target, WorldTarget = worldTarget, WorldCamera = worldCamera };
            e.Trail = new UIParticleTrailModule();
            e.SubEmitters = new UIParticleSubEmitterModule();
            if (e.Events == null) e.Events = new UIParticleEventsModule();
        }

        // -------------------------------------------------------------------------------------------------
        // Presets
        // -------------------------------------------------------------------------------------------------

        private static void ApplyCoinCollect(UIParticleEmitter e)
        {
            var m = e.Main;
            m.Duration = 1f;
            m.Looping = false;
            m.PlayOnEnable = false; // call FlyTo(target, count) or Play() from code
            m.StartLifetime = UIParticleValue.Constant(2.5f); // the attractor removes coins on arrival
            m.StartSpeed = UIParticleValue.Range(550f, 950f);
            m.StartSize = UIParticleValue.Range(70f, 90f);
            m.StartRotation = UIParticleValue.Range(-15f, 15f);
            m.MaxParticles = 64;

            e.Emission.RateOverTime = UIParticleValue.Constant(0f);
            e.Emission.Bursts = new[] { Burst(0f, 18, 18) };

            var s = e.Shape;
            s.Shape = UIParticleShapeType.Circle;
            s.Radius = 30f;
            s.RadiusThickness = 1f;
            s.Direction = UIParticleDirectionMode.Outward;
            s.Spread = 30f;

            // Short outward pop that settles quickly.
            e.Velocity.Enabled = true;
            e.Velocity.Drag = UIParticleValue.Constant(6f);

            // Pop-in scale over the first ~0.3 s of life.
            e.SizeOverLifetime.Enabled = true;
            e.SizeOverLifetime.Size = UIParticleValue.FromCurve(Curve(
                new Keyframe(0f, 0.3f), new Keyframe(0.06f, 1.15f), new Keyframe(0.12f, 1f), new Keyframe(1f, 1f)));

            var a = e.Attractor;
            a.Enabled = true;
            a.StartMode = UIParticleAttractorStart.AfterDelay;
            a.Delay = UIParticleValue.Range(0.35f, 0.6f);
            a.FlightTime = UIParticleValue.Range(0.5f, 0.75f);
            a.Ease = EaseIn();
            a.Path = UIParticleAttractorPath.Arc;
            a.Curvature = 0.3f;
            a.SizeOverFlight = AnimationCurve.Linear(0f, 1f, 1f, 0.55f);
            a.KillOnArrive = true;
            a.TargetPunch = 0.15f;
        }

        private static void ApplyConfetti(UIParticleEmitter e)
        {
            var m = e.Main;
            m.Duration = 5f;
            m.Looping = true;
            m.StartLifetime = UIParticleValue.Range(7f, 9f);
            m.StartSpeed = UIParticleValue.Range(80f, 220f);
            m.SeparateAxesSize = true;
            m.StartSize = UIParticleValue.Range(18f, 28f);
            m.StartSizeY = UIParticleValue.Range(10f, 16f);
            m.StartRotation = UIParticleValue.Range(0f, 360f);
            m.StartColor = RandomFrom(Rainbow(GradientMode.Fixed));
            m.Gravity = new Vector2(0f, -200f);
            m.MaxParticles = 400;

            e.Emission.RateOverTime = UIParticleValue.Constant(40f);

            var s = e.Shape;
            s.Shape = UIParticleShapeType.Line;
            s.Size = new Vector2(1080f, 0f);
            s.Direction = UIParticleDirectionMode.Angle;
            s.Angle = 270f;
            s.Spread = 40f;

            e.Velocity.Enabled = true;
            e.Velocity.Drag = UIParticleValue.Constant(0.8f); // terminal fall speed ~250 px/s

            e.Rotation.Enabled = true;
            e.Rotation.AngularVelocity = UIParticleValue.Range(-360f, 360f);

            EnableLightNoise(e, 60f, 0.4f);
            EnableFade(e, 0.02f, 0.88f);
            e.TextureSheet.Enabled = false;
        }

        private static void ApplyConfettiBurst(UIParticleEmitter e)
        {
            var m = e.Main;
            m.Duration = 1f;
            m.Looping = false;
            m.StartLifetime = UIParticleValue.Range(3f, 4.5f);
            m.StartSpeed = UIParticleValue.Range(900f, 1700f);
            m.SeparateAxesSize = true;
            m.StartSize = UIParticleValue.Range(18f, 30f);
            m.StartSizeY = UIParticleValue.Range(10f, 16f);
            m.StartRotation = UIParticleValue.Range(0f, 360f);
            m.StartColor = RandomFrom(Rainbow(GradientMode.Fixed));
            m.Gravity = new Vector2(0f, -1100f);
            m.MaxParticles = 200;

            e.Emission.RateOverTime = UIParticleValue.Constant(0f);
            e.Emission.Bursts = new[] { Burst(0f, 150, 150) };

            var s = e.Shape;
            s.Shape = UIParticleShapeType.Circle;
            s.Radius = 30f;
            s.Direction = UIParticleDirectionMode.Angle;
            s.Angle = 90f;
            s.Spread = 60f;

            e.Velocity.Enabled = true;
            e.Velocity.Drag = UIParticleValue.Constant(2.2f); // fast pop, then a slow flutter down

            e.Rotation.Enabled = true;
            e.Rotation.AngularVelocity = UIParticleValue.Range(-540f, 540f);

            EnableLightNoise(e, 40f, 0.5f);
            EnableFade(e, 0f, 0.85f);
        }

        private static void ApplySparkle(UIParticleEmitter e)
        {
            var m = e.Main;
            m.Duration = 2f;
            m.Looping = true;
            m.StartLifetime = UIParticleValue.Range(0.6f, 1.2f);
            m.StartSpeed = UIParticleValue.Range(0f, 15f);
            m.StartSize = UIParticleValue.Range(14f, 32f);
            m.StartRotation = UIParticleValue.Range(0f, 90f);
            m.StartColor = new UIParticleColor
            {
                Mode = UIParticleColorMode.RandomBetweenTwoColors,
                ColorMin = Color.white,
                ColorMax = new Color(1f, 0.93f, 0.6f, 1f)
            };
            m.MaxParticles = 50;

            e.Emission.RateOverTime = UIParticleValue.Constant(12f);

            var s = e.Shape;
            s.Shape = UIParticleShapeType.Rectangle;
            s.Size = new Vector2(200f, 200f);
            s.EmitFrom = UIParticleEmitFrom.Volume;
            s.Direction = UIParticleDirectionMode.Random;

            EnableFade(e, 0.3f, 0.3f);

            e.SizeOverLifetime.Enabled = true;
            e.SizeOverLifetime.Size = UIParticleValue.FromCurve(Curve(
                new Keyframe(0f, 0f), new Keyframe(0.25f, 1f), new Keyframe(0.5f, 0.6f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));

            e.Rotation.Enabled = true;
            e.Rotation.AngularVelocity = UIParticleValue.Range(-90f, 90f);
        }

        private static void ApplyExplosion(UIParticleEmitter e)
        {
            var m = e.Main;
            m.Duration = 1f;
            m.Looping = false;
            m.StartLifetime = UIParticleValue.Range(0.5f, 0.9f);
            m.StartSpeed = UIParticleValue.Range(600f, 1400f);
            m.StartSize = UIParticleValue.Range(28f, 56f);
            m.StartRotation = UIParticleValue.Range(0f, 360f);
            m.MaxParticles = 80;

            e.Emission.RateOverTime = UIParticleValue.Constant(0f);
            e.Emission.Bursts = new[] { Burst(0f, 60, 60) };

            var s = e.Shape;
            s.Shape = UIParticleShapeType.Circle;
            s.Radius = 10f;
            s.Direction = UIParticleDirectionMode.Outward;

            e.Velocity.Enabled = true;
            e.Velocity.Drag = UIParticleValue.Constant(3.5f);

            e.SizeOverLifetime.Enabled = true;
            e.SizeOverLifetime.Size = UIParticleValue.FromCurve(AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));

            e.ColorOverLifetime.Enabled = true;
            e.ColorOverLifetime.Color = GradientColor(MakeGradient(
                new[] { new Color(1f, 0.95f, 0.45f), new Color(1f, 0.5f, 0.1f), new Color(0.8f, 0.1f, 0.05f) },
                new[] { 0f, 0.35f, 0.75f },
                new[] { 1f, 1f, 0f },
                new[] { 0f, 0.6f, 1f }));

            e.Rotation.Enabled = true;
            e.Rotation.AngularVelocity = UIParticleValue.Range(-120f, 120f);
        }

        private static void ApplySnow(UIParticleEmitter e)
        {
            var m = e.Main;
            m.Duration = 5f;
            m.Looping = true;
            m.Prewarm = true;
            m.StartLifetime = UIParticleValue.Range(11f, 14f);
            m.StartSpeed = UIParticleValue.Range(90f, 160f);
            m.StartSize = UIParticleValue.Range(8f, 22f);
            m.StartRotation = UIParticleValue.Range(0f, 360f);
            m.StartColor = new UIParticleColor
            {
                Mode = UIParticleColorMode.RandomBetweenTwoColors,
                ColorMin = Color.white,
                ColorMax = new Color(0.85f, 0.92f, 1f, 0.8f)
            };
            m.MaxParticles = 400;

            e.Emission.RateOverTime = UIParticleValue.Constant(25f);

            // Thin full-width band along the top edge.
            var s = e.Shape;
            s.Shape = UIParticleShapeType.Rectangle;
            s.Size = new Vector2(1100f, 20f);
            s.EmitFrom = UIParticleEmitFrom.Volume;
            s.Direction = UIParticleDirectionMode.Angle;
            s.Angle = 270f;
            s.Spread = 30f;

            e.Noise.Enabled = true;
            e.Noise.Strength = 50f;
            e.Noise.Frequency = 0.3f;
            e.Noise.ScrollSpeed = 0.2f;
            e.Noise.Octaves = 2;

            e.Rotation.Enabled = true;
            e.Rotation.AngularVelocity = UIParticleValue.Range(-30f, 30f);

            EnableFade(e, 0.05f, 0.9f);
        }

        private static void ApplyMagicDust(UIParticleEmitter e)
        {
            var m = e.Main;
            m.Duration = 3f;
            m.Looping = true;
            m.StartLifetime = UIParticleValue.Range(1.2f, 2f);
            m.StartSpeed = UIParticleValue.Range(20f, 60f);
            m.StartSize = UIParticleValue.Range(10f, 22f);
            m.MaxParticles = 100;

            e.Emission.RateOverTime = UIParticleValue.Constant(30f);

            var s = e.Shape;
            s.Shape = UIParticleShapeType.Circle;
            s.Radius = 60f;
            s.RadiusThickness = 0.25f;
            s.Direction = UIParticleDirectionMode.Outward;

            e.Velocity.Enabled = true;
            e.Velocity.Orbital = UIParticleValue.Range(90f, 160f);
            e.Velocity.Drag = UIParticleValue.Constant(0.5f);

            EnableLightNoise(e, 40f, 0.8f);

            e.ColorOverLifetime.Enabled = true;
            e.ColorOverLifetime.Color = GradientColor(MakeGradient(
                new[] { new Color(0.4f, 0.9f, 1f), new Color(0.7f, 0.4f, 1f), new Color(1f, 0.4f, 0.8f) },
                new[] { 0f, 0.5f, 1f },
                new[] { 0f, 1f, 1f, 0f },
                new[] { 0f, 0.15f, 0.6f, 1f }));

            e.SizeOverLifetime.Enabled = true;
            e.SizeOverLifetime.Size = UIParticleValue.FromCurve(AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            var t = e.Trail;
            t.Enabled = true;
            t.Lifetime = 0.4f;
            t.MinVertexDistance = 4f;
            t.WidthOverTrail = AnimationCurve.Linear(0f, 0.8f, 1f, 0f);
            t.ColorOverTrail = MakeGradient(new[] { Color.white, Color.white }, new[] { 0f, 1f }, new[] { 1f, 0f }, new[] { 0f, 1f });
            t.InheritParticleColor = true;
            t.Ratio = 1f;
            t.MaxPoints = 20;
        }

        private static void ApplyRingPulse(UIParticleEmitter e)
        {
            var m = e.Main;
            m.Duration = 1f;
            m.Looping = true;
            m.StartLifetime = UIParticleValue.Constant(0.6f);
            m.StartSpeed = UIParticleValue.Constant(260f);
            m.StartSize = UIParticleValue.Constant(16f);
            m.MaxParticles = 120;

            e.Emission.RateOverTime = UIParticleValue.Constant(0f);
            e.Emission.Bursts = new[] { Burst(0f, 36, 36) };

            var s = e.Shape;
            s.Shape = UIParticleShapeType.Circle;
            s.Radius = 40f;
            s.RadiusThickness = 0f;
            s.EmitFrom = UIParticleEmitFrom.Edge;
            s.Uniform = true;
            s.Direction = UIParticleDirectionMode.Outward;

            e.Velocity.Enabled = true;
            e.Velocity.Drag = UIParticleValue.Constant(1.5f);

            EnableFade(e, 0f, 0f);

            e.SizeOverLifetime.Enabled = true;
            e.SizeOverLifetime.Size = UIParticleValue.FromCurve(AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
        }

        private static void ApplyFireworks(UIParticleEmitter e)
        {
            var m = e.Main;
            m.Duration = 2f;
            m.Looping = true;
            m.StartLifetime = UIParticleValue.Range(0.9f, 1.2f);
            m.StartSpeed = UIParticleValue.Range(1000f, 1300f);
            m.StartSize = UIParticleValue.Constant(16f);
            m.StartColor = RandomFrom(Rainbow(GradientMode.Blend));
            m.Gravity = new Vector2(0f, -1000f);
            m.AlignToDirection = true;
            m.MaxParticles = 30;

            e.Emission.RateOverTime = UIParticleValue.Constant(0f);
            e.Emission.Bursts = new[] { Burst(0f, 1, 2, 4, 0.45f) };

            var s = e.Shape;
            s.Shape = UIParticleShapeType.Line;
            s.Size = new Vector2(500f, 0f);
            s.Direction = UIParticleDirectionMode.Angle;
            s.Angle = 90f;
            s.Spread = 20f;

            var t = e.Trail;
            t.Enabled = true;
            t.Lifetime = 0.35f;
            t.MinVertexDistance = 6f;
            t.WidthOverTrail = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            t.InheritParticleColor = true;
            t.MaxPoints = 16;

            // The explosion is a separate emitter the user assigns: create a child UIParticleEmitter with the
            // Explosion preset (Looping off, PlayOnEnable off) and drag it into Sub-Emitters > On Death.
            e.SubEmitters.Enabled = true;
            e.SubEmitters.OnDeath = null;
            e.SubEmitters.OnDeathCount = 40;
        }

        private static void ApplyBubbles(UIParticleEmitter e)
        {
            var m = e.Main;
            m.Duration = 4f;
            m.Looping = true;
            m.StartLifetime = UIParticleValue.Range(5f, 8f);
            m.StartSpeed = UIParticleValue.Range(80f, 180f);
            m.StartSize = UIParticleValue.Range(20f, 56f);
            m.StartColor = new UIParticleColor
            {
                Mode = UIParticleColorMode.RandomBetweenTwoColors,
                ColorMin = new Color(1f, 1f, 1f, 0.55f),
                ColorMax = new Color(0.75f, 0.9f, 1f, 0.75f)
            };
            m.MaxParticles = 80;

            e.Emission.RateOverTime = UIParticleValue.Constant(8f);

            var s = e.Shape;
            s.Shape = UIParticleShapeType.Rectangle;
            s.Size = new Vector2(900f, 20f);
            s.EmitFrom = UIParticleEmitFrom.Volume;
            s.Direction = UIParticleDirectionMode.Angle;
            s.Angle = 90f;
            s.Spread = 10f;

            e.Noise.Enabled = true;
            e.Noise.Strength = 70f;
            e.Noise.Frequency = 0.5f;
            e.Noise.ScrollSpeed = 0.3f;

            e.SizeOverLifetime.Enabled = true;
            e.SizeOverLifetime.Size = UIParticleValue.FromCurve(Curve(
                new Keyframe(0f, 0.2f), new Keyframe(0.15f, 0.9f), new Keyframe(1f, 1.25f)));

            EnableFade(e, 0.1f, 0.85f);
        }

        // -------------------------------------------------------------------------------------------------
        // Helpers
        // -------------------------------------------------------------------------------------------------

        private static UIParticleBurst Burst(float time, int min, int max, int cycles = 1, float interval = 0.1f)
        {
            return new UIParticleBurst { Time = time, CountMin = min, CountMax = max, Cycles = cycles, Interval = interval, Probability = 1f };
        }

        private static AnimationCurve Curve(params Keyframe[] keys) => new AnimationCurve(keys);

        /// <summary>Slow start, fast finish: particles accelerate into the target.</summary>
        private static AnimationCurve EaseIn() => new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2.2f, 0f));

        private static void EnableLightNoise(UIParticleEmitter e, float strength, float frequency)
        {
            e.Noise.Enabled = true;
            e.Noise.Strength = strength;
            e.Noise.Frequency = frequency;
            e.Noise.ScrollSpeed = 0.3f;
            e.Noise.Octaves = 1;
        }

        /// <summary>White color over lifetime that fades in until <paramref name="fadeInEnd"/> and out from <paramref name="fadeOutStart"/>.</summary>
        private static void EnableFade(UIParticleEmitter e, float fadeInEnd, float fadeOutStart)
        {
            float[] alphas;
            float[] times;
            if (fadeInEnd <= 0f && fadeOutStart <= 0f)
            {
                alphas = new[] { 1f, 0f };
                times = new[] { 0f, 1f };
            }
            else if (fadeInEnd <= 0f)
            {
                alphas = new[] { 1f, 1f, 0f };
                times = new[] { 0f, fadeOutStart, 1f };
            }
            else
            {
                alphas = new[] { 0f, 1f, 1f, 0f };
                times = new[] { 0f, fadeInEnd, Mathf.Max(fadeInEnd, fadeOutStart), 1f };
            }
            e.ColorOverLifetime.Enabled = true;
            e.ColorOverLifetime.Color = GradientColor(MakeGradient(new[] { Color.white, Color.white }, new[] { 0f, 1f }, alphas, times));
        }

        private static Gradient Rainbow(GradientMode mode)
        {
            var colors = new[]
            {
                new Color(1f, 0.25f, 0.3f), new Color(1f, 0.6f, 0.15f), new Color(1f, 0.9f, 0.2f), new Color(0.35f, 0.9f, 0.35f),
                new Color(0.25f, 0.85f, 1f), new Color(0.3f, 0.45f, 1f), new Color(0.85f, 0.35f, 1f)
            };
            var times = new float[colors.Length];
            for (int i = 0; i < times.Length; i++)
                times[i] = mode == GradientMode.Fixed ? (i + 1f) / colors.Length : i / (colors.Length - 1f);
            var g = MakeGradient(colors, times, new[] { 1f, 1f }, new[] { 0f, 1f });
            g.mode = mode;
            return g;
        }

        private static Gradient MakeGradient(Color[] colors, float[] colorTimes, float[] alphas, float[] alphaTimes)
        {
            var colorKeys = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++) colorKeys[i] = new GradientColorKey(colors[i], colorTimes[i]);
            var alphaKeys = new GradientAlphaKey[alphas.Length];
            for (int i = 0; i < alphas.Length; i++) alphaKeys[i] = new GradientAlphaKey(alphas[i], alphaTimes[i]);
            var g = new Gradient();
            g.SetKeys(colorKeys, alphaKeys);
            return g;
        }

        private static UIParticleColor GradientColor(Gradient g)
        {
            return new UIParticleColor { Mode = UIParticleColorMode.Gradient, GradientMin = g, GradientMax = g, ColorMin = Color.white, ColorMax = Color.white };
        }

        private static UIParticleColor RandomFrom(Gradient g)
        {
            return new UIParticleColor { Mode = UIParticleColorMode.RandomColorFromGradient, GradientMin = g, GradientMax = g, ColorMin = Color.white, ColorMax = Color.white };
        }
    }
}
