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
            Assert.AreEqual(1, Emitters().Length, "a finished emitter is reused instead of creating a new one");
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
