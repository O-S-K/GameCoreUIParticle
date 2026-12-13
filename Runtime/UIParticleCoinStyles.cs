using UnityEngine;

namespace GameCore.UIParticles
{
    /// <summary>
    /// Ready-made "reward flies to the counter" styles for <see cref="UIParticleEmitter.FlyTo(RectTransform,int,float,System.Action,System.Action{int})"/>.
    /// Each style only writes module fields, so you can apply one and then tweak anything in the inspector.
    /// <example>
    /// <code>
    /// UIParticleCoinStyles.Apply(emitter, UIParticleCoinStyles.Style.Fountain);
    /// emitter.FlyTo(walletIcon, 15, UIParticleCoinStyles.SpreadSeconds(UIParticleCoinStyles.Style.Fountain), onDone, n => AddCoin());
    /// </code>
    /// </example>
    /// </summary>
    public static class UIParticleCoinStyles
    {
        public enum Style
        {
            /// <summary>Coins pop outward, hang for a moment, then arc into the target. The classic.</summary>
            BurstArc = 0,
            /// <summary>Coins pull back away from the target like a slingshot, then shoot in fast.</summary>
            Slingshot = 1,
            /// <summary>Coins shoot up like a fountain, fall a little, then get sucked into the target.</summary>
            Fountain = 2,
            /// <summary>Coins circle around the source for a moment, then peel off one by one to the target.</summary>
            Orbit = 3,
            /// <summary>A stream: coins leave one after another and follow each other to the target.</summary>
            Stream = 4,
            /// <summary>Coins scattered on a wide ring, then pulled in faster and faster like by a magnet.</summary>
            Magnet = 5,
            /// <summary>Coins snake left and right on their way to the target.</summary>
            Wave = 6,
            /// <summary>A big spinning explosion of coins that fills the screen, then everything rushes in.</summary>
            Supernova = 7,
            /// <summary>Coins rain down from above the source, then fly to the target.</summary>
            Shower = 8,
            /// <summary>Spinning coins (fake 3D flip) that wobble left and right on the way.</summary>
            SpinningCoins = 9,
            /// <summary>Big reward: many coins with golden trails and a long, showy flight.</summary>
            Jackpot = 10,
            /// <summary>Coins float up and sway like bubbles, then drift to the target.</summary>
            FloatUp = 11
        }

        /// <summary>All styles in display order (for menus and galleries).</summary>
        public static readonly Style[] All =
        {
            Style.BurstArc, Style.Slingshot, Style.Fountain, Style.Orbit, Style.Stream, Style.Magnet,
            Style.Wave, Style.Supernova, Style.Shower, Style.SpinningCoins, Style.Jackpot, Style.FloatUp
        };

        public static string Describe(Style style)
        {
            switch (style)
            {
                case Style.Slingshot: return "Pull back away from the target like a slingshot, then shoot in fast.";
                case Style.Fountain: return "Shoot up like a fountain, fall a little, then get sucked in.";
                case Style.Orbit: return "Circle around the source, then peel off one by one to the target.";
                case Style.Stream: return "One after another, following each other to the target.";
                case Style.Magnet: return "Scattered on a wide ring, pulled in faster and faster.";
                case Style.Wave: return "Snake left and right on the way to the target.";
                case Style.Supernova: return "A big spinning explosion that fills the screen, then everything rushes in.";
                case Style.Shower: return "Rain down from above, then fly to the target.";
                case Style.SpinningCoins: return "Spinning coins that wobble left and right on the way.";
                case Style.Jackpot: return "Many coins with golden trails and a long, showy flight.";
                case Style.FloatUp: return "Float up and sway like bubbles, then drift to the target.";
                default: return "Pop outward, hang for a moment, then arc into the target.";
            }
        }

        /// <summary>How many coins the style looks best with (pass it to FlyTo, or your own count).</summary>
        public static int RecommendedCount(Style style)
        {
            switch (style)
            {
                case Style.Stream: return 14;
                case Style.Orbit: return 12;
                case Style.Wave: return 10;
                case Style.Supernova: return 30;
                case Style.Jackpot: return 40;
                case Style.Shower: return 20;
                default: return 14;
            }
        }

        /// <summary>Seconds to spread the spawns over for FlyTo (0 = all at once).</summary>
        public static float SpreadSeconds(Style style)
        {
            switch (style)
            {
                case Style.Stream: return 0.7f;
                case Style.Shower: return 0.45f;
                case Style.Jackpot: return 0.6f;
                default: return 0f;
            }
        }

        /// <summary>Configures <paramref name="emitter"/> for <paramref name="style"/>. Keeps the sprite, color tint, events and attractor target.</summary>
        public static void Apply(UIParticleEmitter emitter, Style style)
        {
            if (emitter == null) return;
            UIParticlePresets.Apply(emitter, UIParticlePresets.Preset.CoinCollect);
            emitter.Emission.Enabled = false; // FlyTo emits the exact count
            emitter.Main.MaxParticles = 96;
            emitter.Main.StartColor = UIParticleColor.Solid(new Color(1f, 0.84f, 0.28f));

            switch (style)
            {
                case Style.Slingshot: Slingshot(emitter); break;
                case Style.Fountain: Fountain(emitter); break;
                case Style.Orbit: Orbit(emitter); break;
                case Style.Stream: Stream(emitter); break;
                case Style.Magnet: Magnet(emitter); break;
                case Style.Wave: Wave(emitter); break;
                case Style.Supernova: Supernova(emitter); break;
                case Style.Shower: Shower(emitter); break;
                case Style.SpinningCoins: SpinningCoins(emitter); break;
                case Style.Jackpot: Jackpot(emitter); break;
                case Style.FloatUp: FloatUp(emitter); break;
                // BurstArc: the CoinCollect preset as is.
            }
        }

        // ------------------------------------------------------------------------------------------- styles

        private static void Fountain(UIParticleEmitter e)
        {
            var m = e.Main;
            m.StartSpeed = UIParticleValue.Range(750f, 1250f);
            m.Gravity = new Vector2(0f, -2600f);
            e.Velocity.Drag = UIParticleValue.Constant(1.2f);
            var s = e.Shape;
            s.Radius = 10f;
            s.Direction = UIParticleDirectionMode.Angle;
            s.Angle = 90f;
            s.Spread = 70f;
            var a = e.Attractor;
            a.Delay = UIParticleValue.Range(0.55f, 0.85f);
            a.FlightTime = UIParticleValue.Range(0.45f, 0.65f);
            a.Path = UIParticleAttractorPath.Arc;
            a.Curvature = 0.18f;
        }

        private static void Stream(UIParticleEmitter e)
        {
            e.Main.StartSpeed = UIParticleValue.Range(120f, 260f);
            e.Shape.Radius = 6f;
            e.Shape.Direction = UIParticleDirectionMode.Angle;
            e.Shape.Angle = 90f;
            e.Shape.Spread = 40f;
            var a = e.Attractor;
            a.Delay = UIParticleValue.Constant(0.12f);
            a.FlightTime = UIParticleValue.Constant(0.55f);
            a.Path = UIParticleAttractorPath.Arc;
            a.Curvature = 0.25f;
            a.TargetPunch = 0.08f;
        }

        private static void Magnet(UIParticleEmitter e)
        {
            e.Main.StartSpeed = UIParticleValue.Range(0f, 40f);
            var s = e.Shape;
            s.Radius = 260f;
            s.RadiusThickness = 0.55f;
            s.Direction = UIParticleDirectionMode.Random;
            var a = e.Attractor;
            a.Delay = UIParticleValue.Range(0.2f, 0.65f);
            a.FlightTime = UIParticleValue.Range(0.55f, 0.75f);
            a.Path = UIParticleAttractorPath.Straight;
            a.Ease = Curve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(0.6f, 0.18f, 0.9f, 0.9f), new Keyframe(1f, 1f, 4.2f, 4.2f)); // exponential-ish pull
            a.SizeOverFlight = AnimationCurve.Linear(0f, 1f, 1f, 0.45f);
        }

        private static void Shower(UIParticleEmitter e)
        {
            var m = e.Main;
            m.StartSpeed = UIParticleValue.Range(60f, 160f);
            m.Gravity = new Vector2(0f, -900f);
            e.Velocity.Drag = UIParticleValue.Constant(0.6f);
            var s = e.Shape;
            s.Shape = UIParticleShapeType.Line;
            s.Size = new Vector2(520f, 0f);
            s.Offset = new Vector2(0f, 260f);
            s.Direction = UIParticleDirectionMode.Angle;
            s.Angle = 270f;
            s.Spread = 20f;
            var a = e.Attractor;
            a.Delay = UIParticleValue.Range(0.45f, 0.75f);
            a.FlightTime = UIParticleValue.Range(0.5f, 0.7f);
            a.Path = UIParticleAttractorPath.Arc;
            a.Curvature = 0.2f;
        }

        private static void SpinningCoins(UIParticleEmitter e)
        {
            // Fake 3D spin: width oscillates between 100% and 12% while height stays.
            var size = e.SizeOverLifetime;
            size.Enabled = true;
            size.SeparateAxes = true;
            size.Size = UIParticleValue.FromCurve(SpinCurve(cycles: 7, min: 0.12f));
            size.SizeY = UIParticleValue.FromCurve(Curve(new Keyframe(0f, 0.3f), new Keyframe(0.05f, 1.1f), new Keyframe(0.1f, 1f), new Keyframe(1f, 1f)));
            e.Main.StartRotation = UIParticleValue.Constant(0f);
            var a = e.Attractor;
            a.FlightTime = UIParticleValue.Range(0.7f, 0.9f);
            a.Path = UIParticleAttractorPath.Arc;
            a.Curvature = 0.55f; // random side per coin: a left/right wobble across the group
        }

        private static void Jackpot(UIParticleEmitter e)
        {
            var m = e.Main;
            m.StartSpeed = UIParticleValue.Range(700f, 1300f);
            m.StartSize = UIParticleValue.Range(64f, 96f);
            m.MaxParticles = 128;
            var a = e.Attractor;
            a.Delay = UIParticleValue.Range(0.5f, 0.9f);
            a.FlightTime = UIParticleValue.Range(0.8f, 1.1f);
            a.Path = UIParticleAttractorPath.Arc;
            a.Curvature = 0.45f;
            a.TargetPunch = 0.2f;
            var t = e.Trail;
            t.Enabled = true;
            t.Lifetime = 0.22f;
            t.MinVertexDistance = 8f;
            t.Ratio = 0.6f;
            t.MaxPoints = 12;
            t.WidthOverTrail = AnimationCurve.Linear(0f, 0.55f, 1f, 0f);
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.6f, 0.1f), 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            t.ColorOverTrail = gradient;
            t.InheritParticleColor = false;
        }

        private static void Slingshot(UIParticleEmitter e)
        {
            e.Main.StartSpeed = UIParticleValue.Range(120f, 260f);
            var a = e.Attractor;
            a.Delay = UIParticleValue.Range(0.22f, 0.4f);
            a.FlightTime = UIParticleValue.Range(0.55f, 0.68f);
            a.Path = UIParticleAttractorPath.Arc;
            a.Curvature = 0.12f;
            // Back-in: first move away from the target (negative progress), then shoot in with a steep finish.
            a.Ease = Curve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(0.35f, -0.16f, 0f, 0f), new Keyframe(1f, 1f, 3.2f, 3.2f));
            a.SizeOverFlight = Curve(new Keyframe(0f, 1f), new Keyframe(0.35f, 1.18f), new Keyframe(1f, 0.55f));
            a.TargetPunch = 0.18f;
        }

        private static void Orbit(UIParticleEmitter e)
        {
            var m = e.Main;
            m.StartSpeed = UIParticleValue.Constant(0f);
            m.StartRotation = UIParticleValue.Constant(0f);
            var s = e.Shape;
            s.Radius = 120f;
            s.EmitFrom = UIParticleEmitFrom.Edge;
            s.RadiusThickness = 0f;
            s.Uniform = true;
            var v = e.Velocity;
            v.Enabled = true;
            v.Drag = UIParticleValue.Constant(0f);
            v.Orbital = UIParticleValue.Constant(320f); // degrees per second around the source
            var a = e.Attractor;
            a.Delay = UIParticleValue.Range(0.6f, 1.25f); // staggered: coins peel off one by one
            a.FlightTime = UIParticleValue.Range(0.45f, 0.6f);
            a.Path = UIParticleAttractorPath.Arc;
            a.Curvature = 0.2f;
        }

        private static void Wave(UIParticleEmitter e)
        {
            e.Main.StartSpeed = UIParticleValue.Range(120f, 240f);
            var a = e.Attractor;
            a.Delay = UIParticleValue.Range(0.2f, 0.75f); // staggered, so the coins form a snaking line
            a.FlightTime = UIParticleValue.Range(1f, 1.2f);
            a.Path = UIParticleAttractorPath.Wave;
            a.Curvature = 0.2f;
            a.SpiralTurns = 1.5f;
            a.Ease = Curve(new Keyframe(0f, 0f, 0.6f, 0.6f), new Keyframe(1f, 1f, 1.6f, 1.6f));
        }

        private static void Supernova(UIParticleEmitter e)
        {
            var m = e.Main;
            m.StartSpeed = UIParticleValue.Range(1500f, 2400f);
            m.StartSize = UIParticleValue.Range(56f, 86f);
            e.Velocity.Drag = UIParticleValue.Constant(4.2f);
            e.Shape.Radius = 10f;
            e.Shape.Spread = 0f;
            e.Rotation.Enabled = true;
            e.Rotation.AngularVelocity = UIParticleValue.Range(-420f, 420f);
            var a = e.Attractor;
            a.Delay = UIParticleValue.Range(0.6f, 0.85f);
            a.FlightTime = UIParticleValue.Range(0.55f, 0.75f);
            a.Path = UIParticleAttractorPath.Arc;
            a.Curvature = 0.3f;
            a.TargetPunch = 0.22f;
        }

        private static void FloatUp(UIParticleEmitter e)
        {
            var m = e.Main;
            m.StartSpeed = UIParticleValue.Range(40f, 120f);
            var s = e.Shape;
            s.Radius = 130f;
            s.Direction = UIParticleDirectionMode.Angle;
            s.Angle = 90f;
            s.Spread = 70f;
            var v = e.Velocity;
            v.Enabled = true;
            v.Drag = UIParticleValue.Constant(0.4f);
            v.LinearY = UIParticleValue.Range(200f, 320f); // rise, each coin at its own pace
            var n = e.Noise;
            n.Enabled = true;
            n.Strength = 160f;
            n.Frequency = 0.8f;
            n.ScrollSpeed = 0.6f;
            var a = e.Attractor;
            a.Delay = UIParticleValue.Range(0.9f, 1.5f);
            a.FlightTime = UIParticleValue.Range(0.6f, 0.8f);
            a.Path = UIParticleAttractorPath.Arc;
            a.Curvature = 0.25f;
            a.Ease = Curve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));
        }

        // ------------------------------------------------------------------------------------------- helpers

        private static AnimationCurve Curve(params Keyframe[] keys) => new AnimationCurve(keys);

        /// <summary>|cos| shaped curve with <paramref name="cycles"/> half-turns over the normalized life.</summary>
        private static AnimationCurve SpinCurve(int cycles, float min)
        {
            var keys = new Keyframe[cycles * 2 + 1];
            for (int i = 0; i < keys.Length; i++)
            {
                float t = (float)i / (keys.Length - 1);
                keys[i] = new Keyframe(t, (i & 1) == 0 ? 1f : min, 0f, 0f);
            }
            return new AnimationCurve(keys);
        }
    }
}
