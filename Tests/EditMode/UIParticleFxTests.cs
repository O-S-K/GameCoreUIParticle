using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
#if GAMECORE_FRAMEWORK
using GameCore.Kernel;
#endif

namespace GameCore.UIParticles.Tests
{
    public sealed class UIParticleFxTests
    {
        private GameObject _canvasGo;
        private RectTransform _from;
        private RectTransform _to;
        private UIParticleFx _fx;

        [SetUp]
        public void SetUp()
        {
            _canvasGo = new GameObject("FxCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _from = CreateRect("From", new Vector2(-200f, -300f));
            _to = CreateRect("To", new Vector2(250f, 600f));
            _fx = new UIParticleFx(null);
        }

        [TearDown]
        public void TearDown()
        {
            _fx.Dispose();
            Object.DestroyImmediate(_canvasGo);
        }

        private RectTransform CreateRect(string name, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_canvasGo.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = position;
            return rect;
        }

        private UIParticleEmitter[] Emitters() => _canvasGo.GetComponentsInChildren<UIParticleEmitter>(true);

        private static void Advance(UIParticleEmitter[] emitters, float seconds)
        {
            for (float t = 0f; t < seconds; t += 1f / 60f)
                foreach (UIParticleEmitter e in emitters) e.EditorTick(1f / 60f);
        }

        [Test]
        public void Fly_DrawsOnANestedSortedCanvasInsideTheTargetsRootCanvas()
        {
            _fx.Fly(UIParticleCoinStyles.Style.BurstArc, _from, _to, 5);

            UIParticleEmitter[] emitters = Emitters();
            Assert.AreEqual(1, emitters.Length);
            Canvas layer = emitters[0].transform.parent.GetComponent<Canvas>();
            Assert.IsNotNull(layer, "the emitter sits on its own canvas (only it is rebuilt per frame)");
            Assert.IsTrue(layer.overrideSorting);
            Assert.AreEqual(_fx.Settings.SortingOrder, layer.sortingOrder);
            Assert.AreSame(_canvasGo.transform, layer.transform.parent);
            Assert.That(Vector3.Distance(emitters[0].rectTransform.position, _from.position), Is.LessThan(0.01f), "starts at the source");
        }

        [Test]
        public void Fly_DeliversEveryItem_RaisesEvents_AndReusesTheIdleEmitter()
        {
            int arrivals = 0, completed = 0, eventArrivals = 0, eventCompleted = 0, lastTotal = 0;
            _fx.Arrived += a => { eventArrivals++; lastTotal = a.Total; };
            _fx.FlightCompleted += n => eventCompleted += n;

            _fx.Fly(UIParticleCoinStyles.Style.BurstArc, _from, _to, 8, () => completed++, n => arrivals = n);
            Advance(Emitters(), 4f);

            Assert.AreEqual(8, arrivals);
            Assert.AreEqual(1, completed);
            Assert.AreEqual(8, eventArrivals);
            Assert.AreEqual(8, lastTotal);
            Assert.AreEqual(8, eventCompleted);

            _fx.Fly(UIParticleCoinStyles.Style.Fountain, _from, _to, 4);
            Assert.AreEqual(1, System.Array.FindAll(Emitters(), e => e.name != "Fx Arrival Flash").Length,
                "a finished emitter is reused instead of creating a new one");
        }

        [Test]
        public void OverlappingFlights_UseSeparateEmitters()
        {
            _fx.Fly(UIParticleCoinStyles.Style.BurstArc, _from, _to, 6);
            _fx.Fly(UIParticleCoinStyles.Style.Orbit, _from, _to, 6);

            Assert.AreEqual(2, Emitters().Length);
        }

        [Test]
        public void Play_RunsAOneShotPresetAtTheElement()
        {
            _fx.Play(UIParticlePresets.Preset.ConfettiBurst, _to);
            UIParticleEmitter[] emitters = Emitters();
            Advance(emitters, 0.2f);

            Assert.AreEqual(1, emitters.Length);
            Assert.That(emitters[0].ParticleCount, Is.GreaterThan(0));
            Assert.IsFalse(emitters[0].Main.Looping);
        }

        [Test]
        public void ElementOutsideACanvas_IsIgnoredWithACallback()
        {
            var loose = new GameObject("Loose", typeof(RectTransform));
            try
            {
                int completed = 0;
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("not under a Canvas"));
                _fx.Fly(UIParticleCoinStyles.Style.BurstArc, null, (RectTransform)loose.transform, 5, () => completed++);
                Assert.AreEqual(1, completed, "callers waiting on onComplete are never left hanging");
            }
            finally
            {
                Object.DestroyImmediate(loose);
            }
        }

        [TestCase(250, 14)]
        [TestCase(7, 3)]
        [TestCase(1000, 40)]
        public void CounterShares_AddUpToTheAmount(int amount, int pieces)
        {
            int sum = 0;
            for (int i = 1; i <= pieces; i++)
            {
                int share = UIParticleCounter.ShareOf(amount, pieces, i);
                Assert.That(share, Is.GreaterThanOrEqualTo(0));
                sum += share;
            }
            Assert.AreEqual(amount, sum);
        }

        [Test]
        public void FlyToCounter_AddsTheWholeAmount_FlashesAndShowsFloatingText()
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(_canvasGo.transform, false);
            var counter = _to.gameObject.AddComponent<UIParticleCounter>();
            counter.Configure(label, _to, 100);
            int completed = 0;

            _fx.FlyToCounter(UIParticleCoinStyles.Style.BurstArc, _from, counter, 250, 10, () => completed++);
            Advance(Emitters(), 4f);

            Assert.AreEqual(350, counter.Value);
            Assert.AreEqual(1, completed);
            UIParticleEmitter flash = System.Array.Find(Emitters(), e => e.name == "Fx Arrival Flash");
            Assert.IsNotNull(flash, "arrivals create the flash emitter");
            var texts = _canvasGo.GetComponentInChildren<UIParticleFxFloatingTexts>();
            Assert.IsNotNull(texts);
            Assert.AreEqual(1, texts.ActiveCount, "\"+250\" is rising");
            Assert.AreEqual("+250", System.Array.Find(_canvasGo.GetComponentsInChildren<Text>(), t => t.name == "Fx Floating Text").text);
        }

        [Test]
        public void StyleAsset_RoundTripsSettingsAndKeepsSceneReferences()
        {
            var source = new GameObject("Source", typeof(RectTransform)).AddComponent<UIParticleEmitter>();
            var targetEmitter = new GameObject("Target", typeof(RectTransform)).AddComponent<UIParticleEmitter>();
            var asset = ScriptableObject.CreateInstance<UIParticleStyleAsset>();
            try
            {
                UIParticleCoinStyles.Apply(source, UIParticleCoinStyles.Style.Supernova);
                source.Attractor.Target = _to;
                source.Main.StretchBySpeed = true;
                asset.CaptureFrom(source);
                Assert.IsNull(asset.Attractor.Target, "scene references are not stored in the asset");

                targetEmitter.Attractor.Target = _from;
                asset.ApplyTo(targetEmitter);

                Assert.AreSame(_from, targetEmitter.Attractor.Target, "the emitter keeps its own target");
                Assert.IsTrue(targetEmitter.Main.StretchBySpeed);
                Assert.AreEqual(source.Attractor.FlightTime.Max, targetEmitter.Attractor.FlightTime.Max);
                Assert.AreNotSame(source.Attractor.Ease, targetEmitter.Attractor.Ease, "curves are deep-copied");
                Assert.AreEqual(source.Attractor.Ease.length, targetEmitter.Attractor.Ease.length);

                int arrived = 0;
                asset.RecommendedCount = 9;
                _fx.Fly(asset, _from, _to, 0, null, n => arrived = n);
                Advance(Emitters(), 4f);
                Assert.AreEqual(9, arrived, "count <= 0 uses the asset's RecommendedCount");
            }
            finally
            {
                Object.DestroyImmediate(source.gameObject);
                Object.DestroyImmediate(targetEmitter.gameObject);
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void StretchBySpeed_LengthensFastParticles()
        {
            var emitter = new GameObject("Stretch", typeof(RectTransform)).AddComponent<UIParticleEmitter>();
            emitter.transform.SetParent(_canvasGo.transform, false);
            emitter.Main.RandomSeed = 3;
            emitter.Main.PlayOnEnable = false;
            emitter.Shape.Enabled = false;
            emitter.Main.StartSize = UIParticleValue.Constant(20f);
            emitter.Main.StartSpeed = UIParticleValue.Constant(1000f);
            emitter.Main.StartLifetime = UIParticleValue.Constant(5f);
            emitter.Emission.RateOverTime = UIParticleValue.Constant(0f);
            emitter.Emission.Bursts = new[] { new UIParticleBurst { CountMin = 1, CountMax = 1, Cycles = 1, Probability = 1f } };
            emitter.Main.StretchBySpeed = true;
            emitter.Main.StretchAmount = 1f;
            emitter.Main.MaxStretch = 3f;
            emitter.Simulate(0.1f);

            var vh = new VertexHelper();
            typeof(Graphic).GetMethod("OnPopulateMesh", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, new[] { typeof(VertexHelper) }, null).Invoke(emitter, new object[] { vh });
            var v0 = new UIVertex(); var v3 = new UIVertex();
            vh.PopulateUIVertex(ref v0, 0);
            vh.PopulateUIVertex(ref v3, 3);
            float length = Vector3.Distance(v0.position, v3.position);
            vh.Dispose();

            Assert.That(length, Is.GreaterThan(35f), "about twice the 20 px size at 1000 units/s");
        }

#if GAMECORE_FRAMEWORK
        private struct ArrivedCounter
        {
            public int Arrived;
            public int Completed;
        }

        [Test]
        public void GameCoreModule_RegistersTheServiceAndPublishesEvents()
        {
            var container = new ServiceContainer();
            var bus = new EventBus();
            container.RegisterInstance<IEventBus>(bus);
            container.Install(new UIParticleModuleInstaller());

            var fx = container.Resolve<IUIParticleFx>();
            Assert.IsInstanceOf<UIParticleFxGameCoreService>(fx);

            var counter = new ArrivedCounter();
            using (bus.Subscribe<UIParticleArrivedEvent>(e => counter.Arrived++))
            using (bus.Subscribe<UIParticleFlightCompletedEvent>(e => counter.Completed += e.Count))
            {
                fx.Fly(UIParticleCoinStyles.Style.BurstArc, _from, _to, 6);
                Advance(Emitters(), 4f);
            }

            Assert.AreEqual(6, counter.Arrived);
            Assert.AreEqual(6, counter.Completed);

            container.Dispose();
            Assert.AreEqual(0, Emitters().Length, "disposing the container removes the effect layer");
        }
#endif
    }
}
