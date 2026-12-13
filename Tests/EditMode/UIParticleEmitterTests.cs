using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameCore.UIParticles.Tests
{
    public sealed class UIParticleEmitterTests
    {
        private GameObject _canvasGo;
        private Canvas _canvas;
        private readonly List<GameObject> _created = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _canvasGo = new GameObject("TestCanvas", typeof(Canvas), typeof(CanvasScaler));
            _canvas = _canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _created)
                if (go != null) Object.DestroyImmediate(go);
            _created.Clear();
            Object.DestroyImmediate(_canvasGo);
        }

        private UIParticleEmitter CreateEmitter(string name = "Emitter")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_canvasGo.transform, false);
            _created.Add(go);
            var emitter = go.AddComponent<UIParticleEmitter>();
            emitter.Main.RandomSeed = 1234;
            emitter.Main.PlayOnEnable = false;
            emitter.Main.StartDelay = UIParticleValue.Constant(0f);
            emitter.Emission.RateOverTime = UIParticleValue.Constant(0f);
            emitter.Emission.Bursts = new UIParticleBurst[0];
            return emitter;
        }

        private static UIParticleBurst Burst(int count, float time = 0f, int cycles = 1, float interval = 0.1f) =>
            new UIParticleBurst { Time = time, CountMin = count, CountMax = count, Cycles = cycles, Interval = interval, Probability = 1f };

        // ------------------------------------------------------------ emission

        [Test]
        public void Burst_EmitsExactlyItsCount()
        {
            UIParticleEmitter emitter = CreateEmitter();
            emitter.Main.StartLifetime = UIParticleValue.Constant(5f);
            emitter.Emission.Bursts = new[] { Burst(25) };

            emitter.Simulate(0.1f);

            Assert.AreEqual(25, emitter.ParticleCount);
            Assert.IsTrue(emitter.IsAlive);
        }

        [Test]
        public void BurstCycles_RepeatAtTheirInterval()
        {
            UIParticleEmitter emitter = CreateEmitter();
            emitter.Main.StartLifetime = UIParticleValue.Constant(10f);
            emitter.Main.Duration = 5f;
            emitter.Emission.Bursts = new[] { Burst(4, 0f, cycles: 3, interval: 0.5f) };

            emitter.Simulate(0.25f);
            Assert.AreEqual(4, emitter.ParticleCount);
            emitter.Simulate(1.2f);
            Assert.AreEqual(12, emitter.ParticleCount, "three cycles at 0, 0.5 and 1.0 s");
        }

        [Test]
        public void RateOverTime_EmitsAboutRateTimesSeconds()
        {
            UIParticleEmitter emitter = CreateEmitter();
            emitter.Main.StartLifetime = UIParticleValue.Constant(10f);
            emitter.Main.Duration = 5f;
            emitter.Emission.RateOverTime = UIParticleValue.Constant(20f);

            emitter.Simulate(1f);

            Assert.That(emitter.ParticleCount, NUnit.Framework.Is.InRange(19, 21));
        }

        [Test]
        public void MaxParticles_CapsTheCount()
        {
            UIParticleEmitter emitter = CreateEmitter();
            emitter.Main.StartLifetime = UIParticleValue.Constant(10f);
            emitter.Main.MaxParticles = 10;
            emitter.Emission.Bursts = new[] { Burst(50) };

            emitter.Simulate(0.1f);

            Assert.AreEqual(10, emitter.ParticleCount);
        }

        [Test]
        public void Particles_DieAfterTheirLifetime_AndFinishedFiresOnce()
        {
            UIParticleEmitter emitter = CreateEmitter();
            emitter.Main.Looping = false;
            emitter.Main.Duration = 0.2f;
            emitter.Main.StartLifetime = UIParticleValue.Constant(0.5f);
            emitter.Emission.Bursts = new[] { Burst(8) };
            int finished = 0;
            emitter.Finished += _ => finished++;

            emitter.Simulate(0.3f);
            Assert.AreEqual(8, emitter.ParticleCount);
            emitter.Simulate(1.5f);

            Assert.AreEqual(0, emitter.ParticleCount);
            Assert.IsFalse(emitter.IsAlive);
            Assert.AreEqual(1, finished);
        }

        [Test]
        public void SameSeed_GivesTheSameParticles()
        {
            UIParticleEmitter a = CreateEmitter("A");
            UIParticleEmitter b = CreateEmitter("B");
            foreach (UIParticleEmitter e in new[] { a, b })
            {
                e.Main.StartLifetime = UIParticleValue.Range(1f, 3f);
                e.Main.StartSpeed = UIParticleValue.Range(50f, 300f);
                e.Emission.Bursts = new[] { Burst(20) };
            }

            a.Simulate(0.5f);
            b.Simulate(0.5f);
            var pa = new List<UIParticleInfo>();
            var pb = new List<UIParticleInfo>();
            a.GetParticles(pa);
            b.GetParticles(pb);

            Assert.AreEqual(pa.Count, pb.Count);
            for (int i = 0; i < pa.Count; i++)
                Assert.That(Vector2.Distance(pa[i].Position, pb[i].Position), NUnit.Framework.Is.LessThan(0.001f));
        }

        // ------------------------------------------------------------ motion and appearance

        [Test]
        public void Gravity_PullsParticlesDown()
        {
            UIParticleEmitter emitter = CreateEmitter();
            emitter.Shape.Enabled = false;
            emitter.Main.StartSpeed = UIParticleValue.Constant(0f);
            emitter.Main.StartLifetime = UIParticleValue.Constant(5f);
            emitter.Main.Gravity = new Vector2(0f, -1000f);
            emitter.Emission.Bursts = new[] { Burst(5) };

            emitter.Simulate(1f);
            var particles = new List<UIParticleInfo>();
            emitter.GetParticles(particles);

            foreach (UIParticleInfo p in particles)
                Assert.That(p.Position.y, NUnit.Framework.Is.LessThan(-300f), "about -500 after 1 s at -1000 units/s²");
        }

        [Test]
        public void ColorOverLifetime_FadesAlphaToZero()
        {
            UIParticleEmitter emitter = CreateEmitter();
            emitter.Main.StartLifetime = UIParticleValue.Constant(1f);
            emitter.Emission.Bursts = new[] { Burst(3) };
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            emitter.ColorOverLifetime.Enabled = true;
            emitter.ColorOverLifetime.Color = new UIParticleColor { Mode = UIParticleColorMode.Gradient, GradientMin = fade };

            emitter.Simulate(0.9f);
            var particles = new List<UIParticleInfo>();
            emitter.GetParticles(particles);

            Assert.IsNotEmpty(particles);
            foreach (UIParticleInfo p in particles)
                Assert.That(p.Color.a, NUnit.Framework.Is.LessThan(0.25f));
        }

        [Test]
        public void SizeOverLifetime_ScalesTheStartSize()
        {
            UIParticleEmitter emitter = CreateEmitter();
            emitter.Main.StartSize = UIParticleValue.Constant(40f);
            emitter.Main.StartLifetime = UIParticleValue.Constant(1f);
            emitter.Emission.Bursts = new[] { Burst(1) };
            emitter.SizeOverLifetime.Enabled = true;
            emitter.SizeOverLifetime.Size = UIParticleValue.FromCurve(AnimationCurve.Linear(0f, 1f, 1f, 0f));

            emitter.Simulate(0.5f);
            var particles = new List<UIParticleInfo>();
            emitter.GetParticles(particles);

            Assert.That(particles[0].Size.x, NUnit.Framework.Is.InRange(15f, 25f), "half of 40 at half life");
        }

        // ------------------------------------------------------------ attractor

        [Test]
        public void Attractor_FliesEveryParticleToTheTargetAndReportsArrivals()
        {
            UIParticleEmitter emitter = CreateEmitter();
            var targetGo = new GameObject("Target", typeof(RectTransform));
            targetGo.transform.SetParent(_canvasGo.transform, false);
            _created.Add(targetGo);
            var target = (RectTransform)targetGo.transform;
            target.anchoredPosition = new Vector2(400f, 600f);

            emitter.Main.StartLifetime = UIParticleValue.Constant(3f);
            emitter.Main.Looping = false;
            emitter.Main.Duration = 0.1f;
            emitter.Attractor.Delay = UIParticleValue.Constant(0.2f);
            emitter.Attractor.FlightTime = UIParticleValue.Constant(0.5f);
            emitter.Attractor.TargetPunch = 0f;

            int arrivals = 0, completed = 0;
            emitter.FlyTo(target, 12, () => completed++, n => arrivals = n);
            emitter.Simulate(2f, restart: false);

            Assert.AreEqual(12, emitter.ArrivedCount);
            Assert.AreEqual(12, arrivals);
            Assert.AreEqual(1, completed);
            Assert.AreEqual(0, emitter.ParticleCount, "KillOnArrive removes arrived particles");
        }

        [Test]
        public void Attractor_ParticlesAreHeadingToTheTargetMidFlight()
        {
            UIParticleEmitter emitter = CreateEmitter();
            var targetGo = new GameObject("Target", typeof(RectTransform));
            targetGo.transform.SetParent(_canvasGo.transform, false);
            _created.Add(targetGo);
            var target = (RectTransform)targetGo.transform;
            target.anchoredPosition = new Vector2(0f, 800f);

            emitter.Main.StartLifetime = UIParticleValue.Constant(3f);
            emitter.Main.StartSpeed = UIParticleValue.Constant(0f);
            emitter.Attractor.Path = UIParticleAttractorPath.Straight;
            emitter.Attractor.Ease = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            emitter.Attractor.Delay = UIParticleValue.Constant(0f);
            emitter.Attractor.FlightTime = UIParticleValue.Constant(1f);
            emitter.Attractor.TargetPunch = 0f;
            emitter.Shape.Enabled = false;

            emitter.FlyTo(target, 4);
            emitter.Simulate(0.5f, restart: false);
            var particles = new List<UIParticleInfo>();
            emitter.GetParticles(particles);

            Assert.AreEqual(4, particles.Count);
            foreach (UIParticleInfo p in particles)
            {
                Assert.IsTrue(p.Attracting);
                Assert.That(p.Position.y, NUnit.Framework.Is.InRange(300f, 500f), "halfway along a straight linear flight");
            }
        }

        // ------------------------------------------------------------ sub-emitters, presets, mesh

        [Test]
        public void SubEmitterOnDeath_EmitsIntoTheOtherEmitter()
        {
            UIParticleEmitter parent = CreateEmitter("Parent");
            UIParticleEmitter child = CreateEmitter("Child");
            child.Main.StartLifetime = UIParticleValue.Constant(5f);
            child.Play();

            parent.Main.StartLifetime = UIParticleValue.Constant(0.2f);
            parent.Main.Looping = false;
            parent.Main.Duration = 0.1f;
            parent.Emission.Bursts = new[] { Burst(3) };
            parent.SubEmitters.Enabled = true;
            parent.SubEmitters.OnDeath = child;
            parent.SubEmitters.OnDeathCount = 4;

            parent.Simulate(1f);

            Assert.AreEqual(12, child.ParticleCount);
        }

        [Test]
        public void EveryPreset_ProducesParticles()
        {
            foreach (UIParticlePresets.Preset preset in System.Enum.GetValues(typeof(UIParticlePresets.Preset)))
            {
                UIParticleEmitter emitter = CreateEmitter(preset.ToString());
                UIParticlePresets.Apply(emitter, preset);
                emitter.Main.RandomSeed = 7;
                if (emitter.Attractor.Enabled) emitter.Attractor.Target = (RectTransform)_canvasGo.transform;

                emitter.Simulate(0.6f);

                Assert.That(emitter.ParticleCount, NUnit.Framework.Is.GreaterThan(0), preset + " emitted nothing in 0.6 s");
                Assert.IsFalse(string.IsNullOrEmpty(UIParticlePresets.Describe(preset)));
            }
        }

        private RectTransform CreateTarget(Vector2 anchoredPosition)
        {
            var go = new GameObject("Target", typeof(RectTransform));
            go.transform.SetParent(_canvasGo.transform, false);
            _created.Add(go);
            var target = (RectTransform)go.transform;
            target.anchoredPosition = anchoredPosition;
            return target;
        }

        [Test]
        public void EveryCoinStyle_DeliversEveryCoinAndCompletesOnce()
        {
            RectTransform target = CreateTarget(new Vector2(350f, 700f));
            foreach (UIParticleCoinStyles.Style style in UIParticleCoinStyles.All)
            {
                UIParticleEmitter emitter = CreateEmitter(style.ToString());
                UIParticleCoinStyles.Apply(emitter, style);
                emitter.Main.RandomSeed = 11;
                emitter.Attractor.TargetPunch = 0f;
                int count = UIParticleCoinStyles.RecommendedCount(style);
                int arrived = 0, completed = 0;

                emitter.FlyTo(target, count, UIParticleCoinStyles.SpreadSeconds(style), () => completed++, n => arrived = n);
                emitter.Simulate(5f, restart: false);

                Assert.AreEqual(count, arrived, style + ": not every coin arrived");
                Assert.AreEqual(1, completed, style + ": onComplete must fire exactly once");
                Assert.AreEqual(0, emitter.ParticleCount, style + ": coins left on screen");
                Assert.IsFalse(string.IsNullOrEmpty(UIParticleCoinStyles.Describe(style)));
            }
        }

        [Test]
        public void FlyToWithSpread_SpawnsOverTimeNotAtOnce()
        {
            RectTransform target = CreateTarget(new Vector2(0f, 900f));
            UIParticleEmitter emitter = CreateEmitter();
            UIParticleCoinStyles.Apply(emitter, UIParticleCoinStyles.Style.Stream);
            emitter.Attractor.TargetPunch = 0f;
            int completed = 0;

            emitter.FlyTo(target, 10, 1f, () => completed++);
            Assert.AreEqual(1, emitter.ParticleCount, "the first coin leaves immediately");
            Assert.IsTrue(emitter.HasPendingFlights);

            emitter.Simulate(0.5f, restart: false);
            Assert.That(emitter.ParticleCount + emitter.ArrivedCount, NUnit.Framework.Is.InRange(5, 7), "about half spawned after half the spread time");
            Assert.AreEqual(0, completed);

            emitter.Simulate(3f, restart: false);
            Assert.IsFalse(emitter.HasPendingFlights);
            Assert.AreEqual(10, emitter.ArrivedCount);
            Assert.AreEqual(1, completed);
        }

        [Test]
        public void FlyFromTo_StartsAtTheSourceElement()
        {
            RectTransform source = CreateTarget(new Vector2(-300f, -400f));
            RectTransform target = CreateTarget(new Vector2(300f, 600f));
            UIParticleEmitter emitter = CreateEmitter();
            UIParticleCoinStyles.Apply(emitter, UIParticleCoinStyles.Style.FastCollect);

            emitter.FlyFromTo(source, target, 3);

            Assert.That(Vector3.Distance(emitter.rectTransform.position, source.position), NUnit.Framework.Is.LessThan(0.01f));
            Assert.AreEqual(3, emitter.ParticleCount);
        }

        [Test]
        public void ProceduralSprites_AreCreatedOnceAndCached()
        {
            Sprite[] sprites = { UIParticleSprites.Coin, UIParticleSprites.Star, UIParticleSprites.Diamond, UIParticleSprites.Heart, UIParticleSprites.Glow, UIParticleSprites.Disc, UIParticleSprites.Square };
            foreach (Sprite s in sprites) Assert.IsNotNull(s);
            Assert.AreSame(UIParticleSprites.Star, UIParticleSprites.Star);
            Assert.AreEqual(64, UIParticleSprites.Star.texture.width);
            Assert.IsFalse(UIParticleSprites.Star.texture.isReadable, "pixels are uploaded to the GPU and released from CPU memory");
        }

        [Test]
        public void Mesh_HasOneQuadPerParticle()
        {
            UIParticleEmitter emitter = CreateEmitter();
            emitter.Main.StartLifetime = UIParticleValue.Constant(5f);
            emitter.Emission.Bursts = new[] { Burst(7) };
            emitter.Simulate(0.1f);

            var vh = new VertexHelper();
            var populate = typeof(Graphic).GetMethod("OnPopulateMesh", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, new[] { typeof(VertexHelper) }, null);
            populate.Invoke(emitter, new object[] { vh });

            Assert.AreEqual(28, vh.currentVertCount);
            Assert.AreEqual(42, vh.currentIndexCount);
            vh.Dispose();
        }

        [Test]
        public void SteadyStateTick_DoesNotAllocate()
        {
            UIParticleEmitter emitter = CreateEmitter();
            emitter.Main.MaxParticles = 300;
            emitter.Main.StartLifetime = UIParticleValue.Range(0.5f, 1.5f);
            emitter.Emission.RateOverTime = UIParticleValue.Constant(150f);
            emitter.Noise.Enabled = true;
            emitter.Velocity.Enabled = true;
            emitter.Velocity.Orbital = UIParticleValue.Constant(45f);
            emitter.ColorOverLifetime.Enabled = true;
            emitter.SizeOverLifetime.Enabled = true;
            emitter.Rotation.Enabled = true;
            emitter.Play();
            for (int i = 0; i < 120; i++) emitter.EditorTick(1f / 60f); // reach steady state, grow buffers

            Assert.That(() =>
            {
                for (int i = 0; i < 30; i++) emitter.EditorTick(1f / 60f);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
