using System;
using System.Collections.Generic;
using GameCore.UIParticles.Internal;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GameCore.UIParticles
{
    /// <summary>
    /// Particle system drawn as a uGUI <see cref="MaskableGraphic"/>: no camera, no extra canvas. Works with Mask /
    /// RectMask2D, hierarchy sorting and CanvasGroup alpha. Units are canvas units in this RectTransform's local space.
    /// </summary>
    /// <remarks>
    /// In Play Mode the emitter simulates itself in LateUpdate (Main.TimeMode x Main.SimulationSpeed). Outside Play Mode
    /// it only advances through <see cref="EditorTick"/> or <see cref="Simulate"/>.
    /// </remarks>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("UI/GameCore/UI Particle Emitter")]
    public sealed class UIParticleEmitter : MaskableGraphic
    {
        private const float EditorMaxDeltaTime = 0.1f;
        private const float FixedStep = 1f / 60f;
        private const float PunchDuration = 0.15f;
        private const int MaxSubEmitDepth = 4;
        private const int MaxQuads = 16000; // 4 vertices each, stays below the 65k vertex limit

        [SerializeField] private Sprite _sprite;
        [SerializeField] private Texture _texture;
        [SerializeField, HideInInspector] private bool _defaultsApplied;

        /// <summary>Duration, looping, start values, simulation space, limits.</summary>
        public UIParticleMainModule Main = new();
        /// <summary>Rate over time / distance and bursts.</summary>
        public UIParticleEmissionModule Emission = new();
        /// <summary>Where particles spawn and which way they go.</summary>
        public UIParticleShapeModule Shape = new();
        public UIParticleVelocityModule Velocity = new();
        public UIParticleNoiseModule Noise = new();
        public UIParticleColorOverLifetimeModule ColorOverLifetime = new();
        public UIParticleSizeOverLifetimeModule SizeOverLifetime = new();
        public UIParticleRotationModule Rotation = new();
        public UIParticleTextureSheetModule TextureSheet = new();
        /// <summary>Flies particles to a UI or world target (coin collection).</summary>
        public UIParticleAttractorModule Attractor = new();
        public UIParticleTrailModule Trail = new();
        public UIParticleSubEmitterModule SubEmitters = new();
        public UIParticleEventsModule Events = new();

        [NonSerialized] private UIParticleSimulation _sim;
        [NonSerialized] private UIParticleEmissionClock _clock;
        [NonSerialized] private bool _playing;
        [NonSerialized] private bool _paused;
        [NonSerialized] private bool _finishArmed;
        [NonSerialized] private bool _firstArrivedFired;
        [NonSerialized] private bool _lastArrivedFired;
        [NonSerialized] private float _delayRemaining;
        [NonSerialized] private float _time;
        [NonSerialized] private float _simClock;
        [NonSerialized] private int _arrivedCount;
        [NonSerialized] private Vector2 _lastEmitterCanvasPosition;
        [NonSerialized] private bool _hasLastEmitterPosition;
        [NonSerialized] private bool _dispatchingEvents;
        [NonSerialized] private bool _flushingSubEmits;
        [NonSerialized] private List<FlyToCall> _calls;
        [NonSerialized] private UIParticleTrailGraphic _trailGraphic;
        [NonSerialized] private bool _warnedSelfBirth;
        [NonSerialized] private bool _warnedTrailParent;

        // Target punch.
        [NonSerialized] private Transform _punchTarget;
        [NonSerialized] private float _punchElapsed;
        [NonSerialized] private float _punchAmount;

        private static int s_SubEmitDepth;
        private static uint s_SeedCounter;
        /// <summary>Base scale of every punched target, shared by all emitters so overlapping punches never drift.</summary>
        private static readonly Dictionary<Transform, PunchBase> s_PunchBases = new();

        private struct PunchBase
        {
            public Vector3 Scale;
            public int Users;
        }

        private sealed class FlyToCall
        {
            public bool Active;
            public int Remaining;
            public int Arrived;
            /// <summary>Particles of this call not spawned yet (FlyTo with a spread time).</summary>
            public int Pending;
            public float Interval;
            public float Timer;
            public Action OnComplete;
            public Action<int> OnEachArrive;
        }

        /// <summary>Raised when emission ended and the last particle is gone (same moment as Events.OnFinished).</summary>
        public event Action<UIParticleEmitter> Finished;

        /// <summary>Raised per attractor arrival with the arrivals so far in this play (same moment as Events.OnParticleArrived).</summary>
        public event Action<int> ParticleArrived;

        public UIParticleEmitter()
        {
            useLegacyMeshGeneration = false;
        }

        // ============================================================================================= properties

        /// <summary>Particle sprite (atlas UVs respected). Takes priority over <see cref="Texture"/>.</summary>
        public Sprite Sprite
        {
            get => _sprite;
            set
            {
                if (_sprite == value) return;
                _sprite = value;
                SetAllDirty();
            }
        }

        /// <summary>Particle texture, used when <see cref="Sprite"/> is null.</summary>
        public Texture Texture
        {
            get => _texture;
            set
            {
                if (_texture == value) return;
                _texture = value;
                SetAllDirty();
            }
        }

        /// <summary>Sprite texture, else <see cref="Texture"/>, else white.</summary>
        public override Texture mainTexture
        {
            get
            {
                if (_sprite != null) return _sprite.texture;
                if (_texture != null) return _texture;
                return s_WhiteTexture != null ? s_WhiteTexture : Texture2D.whiteTexture;
            }
        }

        /// <summary>Started and not stopped (stays true while paused).</summary>
        public bool IsPlaying => _playing;

        public bool IsPaused => _paused;

        /// <summary>Still producing particles (within the duration or looping, emission enabled).</summary>
        public bool IsEmitting => _playing && _clock != null && !_clock.Ended && Emission != null && Emission.Enabled;

        /// <summary>Emitting or any particle alive.</summary>
        public bool IsAlive => IsEmitting || ParticleCount > 0;

        public int ParticleCount => _sim != null ? _sim.Count : 0;

        /// <summary>Seconds simulated since Play (after the start delay).</summary>
        public float Time => _time;

        /// <summary>Attractor arrivals since Play.</summary>
        public int ArrivedCount => _arrivedCount;

        /// <summary>Seconds left of the start delay.</summary>
        public float StartDelayRemaining => _delayRemaining;

        /// <summary>Capacity of the particle buffer (Main.MaxParticles after the last resize).</summary>
        public int Capacity => _sim != null ? _sim.Particles.Length : 0;

        // Internal access for UIParticleTrailGraphic.
        internal UIParticleSimulation SimulationInternal => _sim;
        internal float SimClock => _simClock;

        // ============================================================================================= Unity lifecycle

        protected override void Awake()
        {
            base.Awake();
            EnsureModules();
            if (!_defaultsApplied)
            {
                _defaultsApplied = true;
                raycastTarget = false;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureRuntime();
            _hasLastEmitterPosition = false;
            if (_trailGraphic != null) _trailGraphic.SetVerticesDirty();
            if (Application.isPlaying && Main.PlayOnEnable) Play(true);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ReleasePunch();
            if (_trailGraphic != null) _trailGraphic.SetVerticesDirty();
        }

        protected override void OnDestroy()
        {
            ReleasePunch();
            DestroyTrailGraphic();
            base.OnDestroy();
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            _defaultsApplied = true;
            raycastTarget = false;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            EnsureModules();
            Main.MaxParticles = Mathf.Max(1, Main.MaxParticles);
            Main.Duration = Mathf.Max(0.01f, Main.Duration);
            Main.SimulationSpeed = Mathf.Max(0f, Main.SimulationSpeed);
            TextureSheet.TilesX = Mathf.Max(1, TextureSheet.TilesX);
            TextureSheet.TilesY = Mathf.Max(1, TextureSheet.TilesY);
            TextureSheet.Cycles = Mathf.Max(1, TextureSheet.Cycles);
            TextureSheet.FrameCount = Mathf.Max(0, TextureSheet.FrameCount);
            Trail.MaxPoints = Mathf.Clamp(Trail.MaxPoints, 2, 64);
            Trail.Lifetime = Mathf.Max(0.01f, Trail.Lifetime);
            Trail.MinVertexDistance = Mathf.Max(0f, Trail.MinVertexDistance);
            Noise.Octaves = Mathf.Clamp(Noise.Octaves, 1, 3);
            SetVerticesDirty();
            SetMaterialDirty();
            if (_trailGraphic != null)
            {
                if (!Trail.Enabled) DestroyTrailGraphic(); // deferred in Edit Mode
                else _trailGraphic.SetAllDirty();
            }
        }
#endif

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            UpdatePunch(UnityEngine.Time.unscaledDeltaTime);
            EnsureModules();
            float dt = Main.TimeMode == UIParticleTimeMode.Unscaled ? UnityEngine.Time.unscaledDeltaTime : UnityEngine.Time.deltaTime;
            Step(dt * Main.SimulationSpeed);
        }

        // ============================================================================================= public API

        /// <summary>
        /// Starts playing. <paramref name="restart"/> clears live particles and restarts the duration, start delay,
        /// bursts and random sequence; otherwise resumes a paused emitter or starts a stopped one keeping its particles.
        /// </summary>
        public void Play(bool restart = true)
        {
            EnsureRuntime();
            if (_playing && !restart)
            {
                _paused = false;
                return;
            }

            if (restart)
            {
                _sim.ClearAll();
                DispatchEvents();
            }

            _sim.Rng = new UIParticleRandom(Main.RandomSeed != 0 ? Main.RandomSeed : NewSeed());
            _clock.Reset(Emission);
            _time = 0f;
            _arrivedCount = 0;
            _firstArrivedFired = false;
            _lastArrivedFired = false;
            _playing = true;
            _paused = false;
            _finishArmed = true;
            _hasLastEmitterPosition = false;

            bool prewarm = Main.Looping && Main.Prewarm;
            _delayRemaining = prewarm ? 0f : Mathf.Max(0f, Main.StartDelay.Evaluate(0f, _sim.Rng.Next01()));

            Events.OnPlay?.Invoke();
            if (prewarm) RunPrewarm();
            MarkMeshDirty();
        }

        /// <summary>Freezes the simulation (particles stay visible). <see cref="IsPlaying"/> stays true.</summary>
        public void Pause() => _paused = true;

        /// <summary>Continues after <see cref="Pause"/>.</summary>
        public void Resume() => _paused = false;

        /// <summary>Stops emitting. Live particles finish their life unless <paramref name="clear"/> is true.</summary>
        public void Stop(bool clear = false)
        {
            EnsureRuntime();
            _playing = false;
            _paused = false;
            _delayRemaining = 0f;
            _clock.Ended = true;
            if (clear) Clear();
            CheckFinished();
        }

        /// <summary>Removes every live particle and keeps the playing state.</summary>
        public void Clear()
        {
            EnsureRuntime();
            if (_calls != null)
                for (int i = 0; i < _calls.Count; i++) _calls[i].Pending = 0; // cleared flights stop spawning too
            _sim.ClearAll();
            DispatchEvents();
            MarkMeshDirty();
        }

        /// <summary>Emits <paramref name="count"/> particles from the shape now, ignoring the emission module.</summary>
        public void Emit(int count)
        {
            if (count <= 0) return;
            EnsureRuntime();
            UIParticleFrame f = BuildFrame(0f);
            _sim.SpawnFromShape(count, -1f, Vector2.zero, f, -1);
            AfterExternalSpawn();
        }

        /// <summary>Emits <paramref name="count"/> particles at a point in this RectTransform's local space.</summary>
        public void EmitAt(Vector2 localPosition, int count)
        {
            if (count <= 0) return;
            EnsureRuntime();
            UIParticleFrame f = BuildFrame(0f);
            _sim.SpawnAt(localPosition, count, f, -1);
            AfterExternalSpawn();
        }

        /// <summary>
        /// Deterministic fixed-step (1/60 s) advance. <paramref name="restart"/> calls <see cref="Play"/>(true) first.
        /// Works in Edit Mode (tests, editor scrub).
        /// </summary>
        public void Simulate(float seconds, bool restart = true)
        {
            if (restart) Play(true);
            else EnsureRuntime();

            bool wasPaused = _paused;
            _paused = false;
            seconds = Mathf.Max(0f, seconds);
            int steps = Mathf.FloorToInt(seconds / FixedStep + 1e-4f);
            for (int i = 0; i < steps; i++) Step(FixedStep);
            float remainder = seconds - steps * FixedStep;
            if (remainder > 1e-5f) Step(remainder);
            _paused = wasPaused;
            MarkMeshDirty();
        }

        /// <summary>Sets a UI attractor target (takes priority over a world target).</summary>
        public void SetAttractorTarget(RectTransform target)
        {
            EnsureModules();
            Attractor.Target = target;
        }

        /// <summary>Sets a 3D world attractor target projected through <paramref name="worldCamera"/> (Camera.main when null).</summary>
        public void SetAttractorTarget(Transform worldTarget, Camera worldCamera = null)
        {
            EnsureModules();
            Attractor.Target = null;
            Attractor.WorldTarget = worldTarget;
            Attractor.WorldCamera = worldCamera;
        }

        /// <summary>
        /// Coin-collection helper: sets the attractor target, enables the attractor, emits <paramref name="count"/> from the
        /// shape now, invokes <paramref name="onEachArrive"/>(arrivedSoFar) per arrival and <paramref name="onComplete"/> once
        /// all of this call's particles arrived or died. Each call is tracked separately.
        /// </summary>
        public void FlyTo(RectTransform target, int count, Action onComplete = null, Action<int> onEachArrive = null)
        {
            FlyTo(target, count, 0f, onComplete, onEachArrive);
        }

        /// <summary>
        /// Like <see cref="FlyTo(RectTransform,int,Action,Action{int})"/>, but spawns the particles one after another over
        /// <paramref name="spreadSeconds"/> (a stream of coins instead of one burst). 0 = all at once.
        /// </summary>
        public void FlyTo(RectTransform target, int count, float spreadSeconds, Action onComplete = null, Action<int> onEachArrive = null)
        {
            EnsureRuntime();
            SetAttractorTarget(target);
            Attractor.Enabled = true;

            int id = AllocateCall(onComplete, onEachArrive);
            FlyToCall call = _calls[id];
            if (count <= 0)
            {
                CompleteCall(call);
                return;
            }

            int now = spreadSeconds > 0f && count > 1 ? 1 : count;
            UIParticleFrame f = BuildFrame(0f);
            call.Remaining = _sim.SpawnFromShape(now, -1f, Vector2.zero, f, id);
            call.Pending = count - now;
            call.Interval = call.Pending > 0 ? spreadSeconds / (count - 1) : 0f;
            call.Timer = call.Interval;
            if (call.Remaining == 0 && call.Pending == 0) CompleteCall(call);
            AfterExternalSpawn();
        }

        /// <summary>
        /// Moves this emitter onto <paramref name="from"/> (another UI element, e.g. the button that was pressed), then
        /// flies <paramref name="count"/> particles to <paramref name="target"/>. See FlyTo for the callbacks.
        /// </summary>
        public void FlyFromTo(RectTransform from, RectTransform target, int count, float spreadSeconds = 0f, Action onComplete = null, Action<int> onEachArrive = null)
        {
            if (from != null) rectTransform.position = from.TransformPoint(from.rect.center);
            FlyTo(target, count, spreadSeconds, onComplete, onEachArrive);
        }

        /// <summary>
        /// Moves this emitter over a point in the 3D world (an enemy, a chest) as seen by <paramref name="worldCamera"/>
        /// (Camera.main when null), then flies <paramref name="count"/> particles to the UI <paramref name="target"/>.
        /// </summary>
        public void FlyFromWorld(Vector3 worldPosition, Camera worldCamera, RectTransform target, int count, float spreadSeconds = 0f,
            Action onComplete = null, Action<int> onEachArrive = null)
        {
            PlaceAtWorldPoint(worldPosition, worldCamera);
            FlyTo(target, count, spreadSeconds, onComplete, onEachArrive);
        }

        /// <summary>Moves this emitter over <paramref name="worldPosition"/> projected through <paramref name="worldCamera"/> (Camera.main when null).</summary>
        public bool PlaceAtWorldPoint(Vector3 worldPosition, Camera worldCamera = null)
        {
            Camera cam = worldCamera != null ? worldCamera : Camera.main;
            if (cam == null) return false;
            Vector3 screen = cam.WorldToScreenPoint(worldPosition);
            if (screen.z < 0f) return false; // behind the camera

            var parent = rectTransform.parent as RectTransform;
            Canvas rootCanvas = canvas != null ? canvas.rootCanvas : null;
            Camera uiCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
            RectTransform space = parent != null ? parent : rectTransform;
            if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(space, screen, uiCamera, out Vector3 world)) return false;
            rectTransform.position = world;
            return true;
        }

        /// <summary>True while a FlyTo with a spread time still has particles to spawn.</summary>
        public bool HasPendingFlights
        {
            get
            {
                if (_calls == null) return false;
                for (int i = 0; i < _calls.Count; i++)
                    if (_calls[i].Active && _calls[i].Pending > 0) return true;
                return false;
            }
        }

        /// <summary>Fills <paramref name="results"/> with a snapshot of the live particles (positions in local space).</summary>
        public void GetParticles(List<UIParticleInfo> results)
        {
            if (results == null) return;
            results.Clear();
            if (_sim == null) return;
            Matrix4x4 localFromSim = ComputeLocalFromSim(out bool identity);
            Color tint = color;
            for (int i = 0; i < _sim.Count; i++)
            {
                ref UIParticle p = ref _sim.Particles[i];
                results.Add(new UIParticleInfo
                {
                    Position = identity ? p.Position : (Vector2)localFromSim.MultiplyPoint3x4(p.Position),
                    Velocity = identity ? p.DisplayVelocity : (Vector2)localFromSim.MultiplyVector(p.DisplayVelocity),
                    Size = p.Size,
                    Rotation = p.Rotation,
                    Color = p.Color * tint,
                    Age = p.Age,
                    Lifetime = p.Lifetime,
                    Attracting = p.Attract == UIParticleAttractState.Flying
                });
            }
        }

        /// <summary>Advances the simulation in Edit Mode (the editor preview calls it). Delta time is clamped to 0.1 s.</summary>
        public void EditorTick(float deltaTime)
        {
            Step(Mathf.Min(deltaTime, EditorMaxDeltaTime));
        }

        // ============================================================================================= simulation step

        private void Step(float dt)
        {
            EnsureRuntime();
            SyncTrailGraphic();
            if (_paused || dt <= 0f) return;
            StepCore(dt);
        }

        private void StepCore(float dt)
        {
            bool hadParticles = _sim.Count > 0;
            bool pendingFlights = HasPendingFlights;
            if (!_playing && !hadParticles && !pendingFlights)
            {
                CheckFinished();
                return;
            }

            SyncSimulationSpace();
            _simClock += dt;
            UIParticleFrame frame = BuildFrame(dt);

            _sim.Update(frame);
            if (_playing) AdvancePlayback(dt, frame);
            if (pendingFlights) EmitPendingFlights(dt, frame);

            DispatchEvents();
            FlushSubEmits();
            CheckLastArrived();
            CheckFinished();

            if (hadParticles || _sim.Count > 0) MarkMeshDirty();
        }

        private void AdvancePlayback(float dt, in UIParticleFrame frame)
        {
            if (_delayRemaining > 0f)
            {
                _delayRemaining -= dt;
                if (_delayRemaining > 0f)
                {
                    _lastEmitterCanvasPosition = frame.EmitterCanvasPosition;
                    _hasLastEmitterPosition = true;
                    return;
                }
                dt = -_delayRemaining;
                _delayRemaining = 0f;
            }

            _time += dt;
            _clock.Advance(dt, Main, Emission, _sim, frame);

            if (Emission.Enabled && Emission.RateOverDistance > 0f && !_clock.Ended && _hasLastEmitterPosition)
            {
                Vector2 movement = frame.EmitterCanvasPosition - _lastEmitterCanvasPosition;
                float distance = movement.magnitude;
                if (distance > 0f)
                {
                    // Canvas space: spread spawns along the path. Local space: particles move with the emitter anyway.
                    Vector2 simMovement = Main.SimulationSpace == UIParticleSimulationSpace.Canvas ? movement : Vector2.zero;
                    _clock.EmitOverDistance(distance, Emission.RateOverDistance, simMovement, _sim, frame);
                }
            }
            _lastEmitterCanvasPosition = frame.EmitterCanvasPosition;
            _hasLastEmitterPosition = true;
        }

        private void RunPrewarm()
        {
            float duration = Mathf.Max(0.01f, Main.Duration);
            float step = Mathf.Max(FixedStep, duration / 600f);
            float remaining = duration;
            while (remaining > 1e-5f)
            {
                float s = Mathf.Min(step, remaining);
                StepCore(s);
                remaining -= s;
            }
            _time = 0f;
        }

        private void EmitPendingFlights(float dt, in UIParticleFrame frame)
        {
            for (int id = 0; id < _calls.Count; id++)
            {
                FlyToCall call = _calls[id];
                if (!call.Active || call.Pending <= 0) continue;
                call.Timer -= dt;
                while (call.Timer <= 0f && call.Pending > 0)
                {
                    call.Pending--;
                    call.Remaining += _sim.SpawnFromShape(1, -1f, Vector2.zero, frame, id); // 0 when MaxParticles is full: that coin is dropped
                    call.Timer += Mathf.Max(call.Interval, 1e-4f);
                }
                if (call.Pending == 0 && call.Remaining <= 0) CompleteCall(call);
            }
        }

        private void AfterExternalSpawn()
        {
            FlushSubEmits();
            MarkMeshDirty();
        }

        private void MarkMeshDirty()
        {
            SetVerticesDirty();
            if (_trailGraphic != null) _trailGraphic.SetVerticesDirty();
        }

        // ============================================================================================= frame context

        private UIParticleFrame BuildFrame(float dt)
        {
            Matrix4x4 canvasFromLocal = CanvasFromLocal();
            bool canvasSpace = Main.SimulationSpace == UIParticleSimulationSpace.Canvas;

            var f = new UIParticleFrame
            {
                DeltaTime = dt,
                SimTime = _simClock,
                EmitterT = _clock.NormalizedTime(Main),
                SimFromLocal = canvasSpace ? canvasFromLocal : Matrix4x4.identity,
                LocalFromSim = canvasSpace ? canvasFromLocal.inverse : Matrix4x4.identity,
                EmitterCanvasPosition = canvasFromLocal.MultiplyPoint3x4(Vector3.zero)
            };
            f.WorldFromSim = transform.localToWorldMatrix * f.LocalFromSim;
            f.Center = f.SimFromLocal.MultiplyPoint3x4(Vector3.zero);

            if (Attractor.Enabled && TryGetTargetLocal(out Vector2 targetLocal))
            {
                f.HasTarget = true;
                f.Target = f.SimFromLocal.MultiplyPoint3x4(targetLocal);
            }
            return f;
        }

        private Transform RootCanvasTransform()
        {
            Canvas c = canvas;
            if (c == null) return null;
            Canvas root = c.rootCanvas;
            return root != null ? root.transform : c.transform;
        }

        /// <summary>This RectTransform's local space -> root canvas space (world space when there is no canvas).</summary>
        private Matrix4x4 CanvasFromLocal()
        {
            Transform root = RootCanvasTransform();
            return root != null ? root.worldToLocalMatrix * transform.localToWorldMatrix : transform.localToWorldMatrix;
        }

        /// <summary>Simulation space -> this RectTransform's local space (identity in Local space).</summary>
        internal Matrix4x4 ComputeLocalFromSim(out bool identity)
        {
            if (Main == null || _sim == null || _sim.Space != UIParticleSimulationSpace.Canvas)
            {
                identity = true;
                return Matrix4x4.identity;
            }
            identity = false;
            Transform root = RootCanvasTransform();
            return root != null ? transform.worldToLocalMatrix * root.localToWorldMatrix : transform.worldToLocalMatrix;
        }

        private void SyncSimulationSpace()
        {
            UIParticleSimulationSpace wanted = Main.SimulationSpace;
            if (_sim.Space == wanted) return;
            Matrix4x4 canvasFromLocal = CanvasFromLocal();
            _sim.ConvertSpace(wanted == UIParticleSimulationSpace.Canvas ? canvasFromLocal : canvasFromLocal.inverse, wanted);
        }

        private bool TryGetTargetLocal(out Vector2 local)
        {
            local = default;
            UIParticleAttractorModule a = Attractor;
            if (a.Target != null)
            {
                local = rectTransform.InverseTransformPoint(a.Target.position);
                return true;
            }
            if (a.WorldTarget == null) return false;

            Camera worldCamera = a.WorldCamera != null ? a.WorldCamera : Camera.main;
            if (worldCamera == null) return false;
            Vector3 screen = worldCamera.WorldToScreenPoint(a.WorldTarget.position);

            Camera uiCamera = null;
            Canvas c = canvas;
            if (c != null)
            {
                Canvas root = c.rootCanvas != null ? c.rootCanvas : c;
                if (root.renderMode != RenderMode.ScreenSpaceOverlay) uiCamera = root.worldCamera;
            }
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, uiCamera, out local);
        }

        // ============================================================================================= events

        private void DispatchEvents()
        {
            if (_dispatchingEvents || _sim == null) return;
            _dispatchingEvents = true;
            try
            {
                // EventCount is re-read: callbacks may queue more (nested Step / Clear) and they are handled here too.
                for (int i = 0; i < _sim.EventCount; i++)
                {
                    UIParticlePendingEvent ev = _sim.Events[i];
                    if (ev.Kind == UIParticleEventKind.Arrived) HandleArrival(ev.CallId);
                    else if (ev.CallId >= 0) ResolveCall(ev.CallId, false);
                }
            }
            finally
            {
                _sim.EventCount = 0;
                _dispatchingEvents = false;
            }
        }

        private void HandleArrival(int callId)
        {
            _arrivedCount++;
            StartPunch();
            Events.OnParticleArrived?.Invoke(_arrivedCount);
            ParticleArrived?.Invoke(_arrivedCount);
            if (!_firstArrivedFired)
            {
                _firstArrivedFired = true;
                Events.OnFirstParticleArrived?.Invoke();
            }
            if (callId >= 0) ResolveCall(callId, true);
        }

        private void CheckLastArrived()
        {
            if (_sim.SpawnedSinceCheck)
            {
                _sim.SpawnedSinceCheck = false;
                _lastArrivedFired = false;
            }
            if (_lastArrivedFired || _arrivedCount == 0 || IsEmitting || _sim.Unresolved > 0) return;
            if (_playing && _delayRemaining > 0f) return;
            _lastArrivedFired = true;
            Events.OnLastParticleArrived?.Invoke();
        }

        private void CheckFinished()
        {
            if (!_finishArmed || IsEmitting || _sim == null || _sim.Count > 0 || HasPendingFlights) return;
            if (_playing && _delayRemaining > 0f) return;

            _finishArmed = false;
            _playing = false;
            Finished?.Invoke(this);
            Events.OnFinished?.Invoke();
            if (!_playing) ApplyStopAction(); // a callback may have restarted the emitter
        }

        private void ApplyStopAction()
        {
            // Play Mode only: in Edit Mode the preview must never disable or delete scene objects.
            if (!Application.isPlaying) return;
            switch (Main.StopAction)
            {
                case UIParticleStopAction.Disable:
                    gameObject.SetActive(false);
                    break;
                case UIParticleStopAction.Destroy:
                    Destroy(gameObject);
                    break;
            }
        }

        // ============================================================================================= FlyTo calls

        private int AllocateCall(Action onComplete, Action<int> onEachArrive)
        {
            _calls ??= new List<FlyToCall>(4);
            int id = -1;
            for (int i = 0; i < _calls.Count; i++)
            {
                if (_calls[i].Active) continue;
                id = i;
                break;
            }
            if (id < 0)
            {
                id = _calls.Count;
                _calls.Add(new FlyToCall());
            }
            FlyToCall call = _calls[id];
            call.Active = true;
            call.Remaining = 0;
            call.Arrived = 0;
            call.OnComplete = onComplete;
            call.OnEachArrive = onEachArrive;
            return id;
        }

        private void ResolveCall(int id, bool arrived)
        {
            if (_calls == null || id < 0 || id >= _calls.Count) return;
            FlyToCall call = _calls[id];
            if (!call.Active) return;
            if (arrived)
            {
                call.Arrived++;
                call.OnEachArrive?.Invoke(call.Arrived);
            }
            call.Remaining--;
            if (call.Remaining <= 0 && call.Pending <= 0) CompleteCall(call);
        }

        private static void CompleteCall(FlyToCall call)
        {
            if (!call.Active) return;
            Action onComplete = call.OnComplete;
            call.Active = false;
            call.OnComplete = null;
            call.OnEachArrive = null;
            onComplete?.Invoke();
        }

        // ============================================================================================= sub-emitters

        private void EmitAtWorld(Vector3 worldPosition, int count)
        {
            EmitAt(rectTransform.InverseTransformPoint(worldPosition), count);
        }

        /// <summary>
        /// Sends queued sub-emissions. Only the entries present when the flush starts are sent; entries queued during the
        /// flush (e.g. births of an emitter that references itself) wait for the next frame, and chains between emitters
        /// stop at <see cref="MaxSubEmitDepth"/>, so a recursive setup can never loop within one frame.
        /// </summary>
        private void FlushSubEmits()
        {
            if (_flushingSubEmits || _sim == null || _sim.SubEmitCount == 0 || s_SubEmitDepth >= MaxSubEmitDepth) return;
            WarnSelfBirthOnce();
            _flushingSubEmits = true;
            s_SubEmitDepth++;
            int n = _sim.SubEmitCount;
            try
            {
                for (int i = 0; i < n; i++)
                {
                    UIParticlePendingSubEmit e = _sim.SubEmits[i];
                    _sim.SubEmits[i] = default;
                    if (e.Target == null || !e.Target.isActiveAndEnabled) continue;
                    e.Target.EmitAtWorld(e.WorldPosition, e.Count);
                }
            }
            finally
            {
                int rest = _sim.SubEmitCount - n;
                if (rest > 0)
                {
                    Array.Copy(_sim.SubEmits, n, _sim.SubEmits, 0, rest);
                    for (int i = rest; i < _sim.SubEmitCount; i++) _sim.SubEmits[i] = default;
                }
                _sim.SubEmitCount = Mathf.Max(0, rest);
                s_SubEmitDepth--;
                _flushingSubEmits = false;
            }
        }

        private void WarnSelfBirthOnce()
        {
            if (_warnedSelfBirth || !SubEmitters.Enabled || SubEmitters.OnBirth != this) return;
            _warnedSelfBirth = true;
            Debug.LogWarning($"[UIParticleEmitter] '{name}' uses itself as its OnBirth sub-emitter: particle count grows every frame until MaxParticles.", this);
        }

        // ============================================================================================= target punch

        private void StartPunch()
        {
            if (!Application.isPlaying) return;
            RectTransform target = Attractor.Target;
            float amount = Attractor.TargetPunch;
            if (target == null || amount <= 0f) return;

            if (_punchTarget != target)
            {
                ReleasePunch();
                _punchTarget = target;
                if (s_PunchBases.TryGetValue(target, out PunchBase b)) b.Users++;
                else b = new PunchBase { Scale = target.localScale, Users = 1 };
                s_PunchBases[target] = b;
            }
            _punchElapsed = 0f;
            _punchAmount = amount;
            ApplyPunchScale(1f + amount);
        }

        private void UpdatePunch(float dt)
        {
            if (_punchTarget == null)
            {
                if (!ReferenceEquals(_punchTarget, null)) ReleasePunch(); // target destroyed
                return;
            }
            _punchElapsed += dt;
            float k = _punchElapsed / PunchDuration;
            if (k >= 1f) ReleasePunch();
            else ApplyPunchScale(1f + _punchAmount * (1f - k) * (1f - k));
        }

        private void ApplyPunchScale(float factor)
        {
            if (s_PunchBases.TryGetValue(_punchTarget, out PunchBase b)) _punchTarget.localScale = b.Scale * factor;
        }

        /// <summary>Restores the target's base scale (when no other emitter is still punching it).</summary>
        private void ReleasePunch()
        {
            if (ReferenceEquals(_punchTarget, null)) return;
            Transform target = _punchTarget;
            _punchTarget = null;
            if (!s_PunchBases.TryGetValue(target, out PunchBase b)) return;
            b.Users--;
            if (b.Users > 0)
            {
                s_PunchBases[target] = b;
                return;
            }
            s_PunchBases.Remove(target);
            if (target != null) target.localScale = b.Scale;
        }

        // ============================================================================================= trails

        private void SyncTrailGraphic()
        {
            bool want = Trail.Enabled && isActiveAndEnabled;
            if (!want)
            {
                if (!Trail.Enabled && _trailGraphic != null) DestroyTrailGraphic();
                return;
            }

            if (_trailGraphic == null) _trailGraphic = FindOrCreateTrailGraphic();
            if (_trailGraphic != null) _trailGraphic.SyncWithOwner();
        }

        private UIParticleTrailGraphic FindOrCreateTrailGraphic()
        {
            Transform parent = transform.parent;
            if (parent == null)
            {
                if (!_warnedTrailParent)
                {
                    _warnedTrailParent = true;
                    Debug.LogWarning($"[UIParticleEmitter] '{name}' has no parent: trails are drawn by a sibling object and are disabled.", this);
                }
                return null;
            }

            // Reuse an existing one (e.g. after a domain reload the reference is lost but the object survives).
            for (int i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i).TryGetComponent(out UIParticleTrailGraphic existing) && existing.Owner == this)
                    return existing;
            }

            var go = new GameObject(name + " (Trails)", typeof(RectTransform));
            go.hideFlags = HideFlags.DontSave;
            go.layer = gameObject.layer;
            go.transform.SetParent(parent, false);
            var graphic = go.AddComponent<UIParticleTrailGraphic>();
            graphic.Initialize(this);
            return graphic;
        }

        private void DestroyTrailGraphic()
        {
            if (_trailGraphic == null)
            {
                _trailGraphic = null;
                return;
            }
            UIParticleTrailGraphic graphic = _trailGraphic;
            _trailGraphic = null;
            graphic.Detach();
            DestroySafe(graphic.gameObject);
        }

        internal static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
            {
                Destroy(obj);
                return;
            }
#if UNITY_EDITOR
            // DestroyImmediate is not allowed from OnValidate / OnDestroy chains: defer it.
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (obj != null) DestroyImmediate(obj);
            };
#else
            DestroyImmediate(obj);
#endif
        }

        // ============================================================================================= mesh

        /// <summary>One rotated quad per particle, UVs from the sprite (or full texture) and the texture sheet frame.</summary>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_sim == null || _sim.Count == 0 || Main == null) return;

            Matrix4x4 localFromSim = ComputeLocalFromSim(out bool identity);
            Vector4 outer = _sprite != null ? UnityEngine.Sprites.DataUtility.GetOuterUV(_sprite) : new Vector4(0f, 0f, 1f, 1f);

            bool sheet = TextureSheet != null && TextureSheet.Enabled;
            int tilesX = sheet ? Mathf.Max(1, TextureSheet.TilesX) : 1;
            int tilesY = sheet ? Mathf.Max(1, TextureSheet.TilesY) : 1;
            float du = (outer.z - outer.x) / tilesX;
            float dv = (outer.w - outer.y) / tilesY;
            Color tint = color;
            bool stretch = Main.StretchBySpeed && Main.StretchAmount > 0f;
            float stretchPerUnit = Main.StretchAmount / 1000f;
            float maxStretch = Mathf.Max(1f, Main.MaxStretch);

            int count = Mathf.Min(_sim.Count, MaxQuads);
            UIParticle[] particles = _sim.Particles;
            for (int i = 0; i < count; i++)
            {
                ref UIParticle p = ref particles[i];
                Vector2 half = p.Size * 0.5f;
                if (Mathf.Abs(half.x) < 1e-4f && Mathf.Abs(half.y) < 1e-4f) continue;

                Vector2 pos = identity ? p.Position : (Vector2)localFromSim.MultiplyPoint3x4(p.Position);
                float rad = p.Rotation * Mathf.Deg2Rad;
                float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
                if (stretch)
                {
                    // Lay the quad along the velocity and lengthen it with speed.
                    Vector2 velocity = identity ? p.DisplayVelocity : (Vector2)localFromSim.MultiplyVector(p.DisplayVelocity);
                    float speed = velocity.magnitude;
                    if (speed > 1f)
                    {
                        cos = velocity.x / speed;
                        sin = velocity.y / speed;
                        half.x *= Mathf.Min(1f + speed * stretchPerUnit, maxStretch);
                    }
                }
                var ax = new Vector2(cos * half.x, sin * half.x);
                var ay = new Vector2(-sin * half.y, cos * half.y);

                float u0 = outer.x, u1 = outer.z, v0 = outer.y, v1 = outer.w;
                if (sheet)
                {
                    int column = p.Frame % tilesX;
                    int row = p.Frame / tilesX;
                    u0 = outer.x + column * du;
                    u1 = u0 + du;
                    v1 = outer.w - row * dv; // rows start at the top
                    v0 = v1 - dv;
                }

                Color32 c = p.Color * tint;
                int v = vh.currentVertCount;
                vh.AddVert(pos - ax - ay, c, new Vector4(u0, v0, 0f, 0f));
                vh.AddVert(pos - ax + ay, c, new Vector4(u0, v1, 0f, 0f));
                vh.AddVert(pos + ax + ay, c, new Vector4(u1, v1, 0f, 0f));
                vh.AddVert(pos + ax - ay, c, new Vector4(u1, v0, 0f, 0f));
                vh.AddTriangle(v, v + 1, v + 2);
                vh.AddTriangle(v + 2, v + 3, v);
            }
        }

        // ============================================================================================= setup helpers

        /// <summary>Creates any module that is null (e.g. an old prefab saved before a module existed).</summary>
        private void EnsureModules()
        {
            Main ??= new UIParticleMainModule();
            Emission ??= new UIParticleEmissionModule();
            Emission.Bursts ??= Array.Empty<UIParticleBurst>();
            Shape ??= new UIParticleShapeModule();
            Velocity ??= new UIParticleVelocityModule();
            Noise ??= new UIParticleNoiseModule();
            ColorOverLifetime ??= new UIParticleColorOverLifetimeModule();
            SizeOverLifetime ??= new UIParticleSizeOverLifetimeModule();
            Rotation ??= new UIParticleRotationModule();
            TextureSheet ??= new UIParticleTextureSheetModule();
            Attractor ??= new UIParticleAttractorModule();
            Trail ??= new UIParticleTrailModule();
            SubEmitters ??= new UIParticleSubEmitterModule();
            Events ??= new UIParticleEventsModule();
            Events.OnPlay ??= new UnityEvent();
            Events.OnFinished ??= new UnityEvent();
            Events.OnParticleArrived ??= new UIParticleIntEvent();
            Events.OnFirstParticleArrived ??= new UnityEvent();
            Events.OnLastParticleArrived ??= new UnityEvent();
        }

        private void EnsureRuntime()
        {
            EnsureModules();
            if (_sim == null)
            {
                _sim = new UIParticleSimulation(this, Main.SimulationSpace);
                _sim.Rng = new UIParticleRandom(Main.RandomSeed != 0 ? Main.RandomSeed : NewSeed());
            }
            _clock ??= new UIParticleEmissionClock();
            _sim.EnsureCapacity(Main.MaxParticles);
        }

        private uint NewSeed()
        {
            unchecked
            {
                uint seed = (uint)Environment.TickCount ^ ((uint)GetInstanceID() * 2654435761u) ^ (++s_SeedCounter * 0x9E3779B9u);
                return seed != 0 ? seed : 1u;
            }
        }
    }

    /// <summary>Read-only snapshot of one particle (see <see cref="UIParticleEmitter.GetParticles"/>).</summary>
    public struct UIParticleInfo
    {
        /// <summary>This RectTransform's local space.</summary>
        public Vector2 Position;
        /// <summary>Effective velocity of the last step, local space.</summary>
        public Vector2 Velocity;
        public Vector2 Size;
        /// <summary>Degrees.</summary>
        public float Rotation;
        /// <summary>Final color (start x over lifetime x Graphic color).</summary>
        public Color Color;
        public float Age;
        public float Lifetime;
        /// <summary>Flying toward the attractor target.</summary>
        public bool Attracting;
    }
}
