using System;
using UnityEngine;

namespace GameCore.UIParticles.Internal
{
    internal enum UIParticleAttractState : byte
    {
        /// <summary>Not flying (yet).</summary>
        Idle = 0,
        Flying = 1,
        /// <summary>Reached the target and was not killed (KillOnArrive off): sticks to the target.</summary>
        Arrived = 2
    }

    /// <summary>One live particle. Positions and velocities are in simulation space (see <see cref="UIParticleFrame"/>).</summary>
    internal struct UIParticle
    {
        public Vector2 Position;
        /// <summary>The particle's own velocity (start speed, gravity, drag).</summary>
        public Vector2 Velocity;
        /// <summary>Effective velocity of the last step (includes velocity module, noise, flight).</summary>
        public Vector2 DisplayVelocity;
        public float Age;
        public float Lifetime;
        /// <summary>Source of every per-particle random factor (see <see cref="UIParticleRandom.Hash01"/>).</summary>
        public uint Seed;
        public Vector2 StartSize;
        public Vector2 Size;
        /// <summary>Degrees, counter-clockwise, in this RectTransform's local space.</summary>
        public float Rotation;
        public Color StartColor;
        /// <summary>StartColor x ColorOverLifetime (the Graphic color is applied when meshing).</summary>
        public Color Color;
        public int Frame;
        public int TrailSlot;
        /// <summary>FlyTo call this particle belongs to, or -1.</summary>
        public int CallId;
        public UIParticleAttractState Attract;
        public bool Arrived;
        public float AttractStartAge;
        public float FlightAge;
        public float FlightTime;
        public Vector2 FlightOrigin;
        public Vector2 LastTarget;
        /// <summary>-1 or +1: side of the arc / spiral direction.</summary>
        public float CurveSign;
    }

    /// <summary>Per-step context shared by every particle (computed once per frame by the emitter).</summary>
    internal struct UIParticleFrame
    {
        public float DeltaTime;
        /// <summary>Emitter clock (seconds) used by noise scrolling and trail ages.</summary>
        public float SimTime;
        /// <summary>Normalized position in the emitter duration (for start values that use curves).</summary>
        public float EmitterT;
        /// <summary>Identity in Local space; local -> root canvas in Canvas space.</summary>
        public Matrix4x4 SimFromLocal;
        public Matrix4x4 LocalFromSim;
        public Matrix4x4 WorldFromSim;
        /// <summary>Emitter pivot in simulation space (center for Orbital / Radial).</summary>
        public Vector2 Center;
        /// <summary>Emitter pivot in root canvas space (for rate over distance).</summary>
        public Vector2 EmitterCanvasPosition;
        public bool HasTarget;
        /// <summary>Attractor target in simulation space.</summary>
        public Vector2 Target;
    }

    internal enum UIParticleEventKind : byte { Arrived = 0, Died = 1 }

    internal struct UIParticlePendingEvent
    {
        public UIParticleEventKind Kind;
        public int CallId;
    }

    internal struct UIParticlePendingSubEmit
    {
        public UIParticleEmitter Target;
        public Vector3 WorldPosition;
        public int Count;
    }

    /// <summary>
    /// Particle storage and per-particle update, separate from the MonoBehaviour. User callbacks are never invoked from
    /// here: arrivals / deaths and sub-emissions are queued and dispatched by the emitter after the update loop, so
    /// callbacks may freely call Play / Clear / Emit.
    /// </summary>
    internal sealed class UIParticleSimulation
    {
        // Random channels: one stable random factor per particle property.
        private const uint ChLifetime = 1, ChSpeed = 2, ChSize = 3, ChSizeY = 4, ChRotation = 5, ChColor = 6;
        private const uint ChAngularVelocity = 7, ChLinearX = 8, ChLinearY = 9, ChOrbital = 10, ChRadial = 11, ChDrag = 12;
        private const uint ChSpeedModifier = 13, ChNoise = 14, ChColorOverLifetime = 15, ChSizeOverLifetime = 16;
        private const uint ChSizeOverLifetimeY = 17, ChRandomFrame = 18, ChStartFrame = 19, ChTrail = 20;
        private const uint ChAttractDelay = 21, ChFlightTime = 22, ChCurveSign = 23;

        private readonly UIParticleEmitter _owner;

        public UIParticle[] Particles = Array.Empty<UIParticle>();
        public int Count;
        public readonly UIParticleTrails Trails = new UIParticleTrails();
        public UIParticleRandom Rng = new UIParticleRandom(1);
        /// <summary>Space the stored positions are in.</summary>
        public UIParticleSimulationSpace Space;
        /// <summary>Particles emitted that have neither arrived nor died yet.</summary>
        public int Unresolved;
        /// <summary>Set by every spawn; the emitter uses it to re-arm OnLastParticleArrived.</summary>
        public bool SpawnedSinceCheck;

        public UIParticlePendingEvent[] Events = new UIParticlePendingEvent[16];
        public int EventCount;
        public UIParticlePendingSubEmit[] SubEmits = new UIParticlePendingSubEmit[8];
        public int SubEmitCount;

        public UIParticleSimulation(UIParticleEmitter owner, UIParticleSimulationSpace space)
        {
            _owner = owner;
            Space = space;
        }

        // ------------------------------------------------------------------------------------------------- storage

        /// <summary>Resizes the particle array (and trail pool) when MaxParticles / trail settings changed.</summary>
        public void EnsureCapacity(int maxParticles)
        {
            maxParticles = Mathf.Max(1, maxParticles);
            if (Particles.Length != maxParticles)
            {
                var next = new UIParticle[maxParticles];
                if (Count > maxParticles)
                {
                    for (int i = maxParticles; i < Count; i++) Discard(ref Particles[i]);
                    Count = maxParticles;
                }
                Array.Copy(Particles, next, Count);
                Particles = next;
            }

            UIParticleTrailModule trail = _owner.Trail;
            if (trail.Enabled)
            {
                if (Trails.EnsureCapacity(Particles.Length, trail.MaxPoints))
                    for (int i = 0; i < Count; i++) Particles[i].TrailSlot = -1;
            }
            else if (Trails.AllocatedCount > 0)
            {
                for (int i = 0; i < Count; i++) Particles[i].TrailSlot = -1;
                Trails.ReleaseAll();
            }
        }

        /// <summary>Removes every particle without death effects (FlyTo calls still count them as died).</summary>
        public void ClearAll()
        {
            for (int i = 0; i < Count; i++) Discard(ref Particles[i]);
            Count = 0;
        }

        /// <summary>Re-expresses every particle with <paramref name="m"/> (old space -> new space).</summary>
        public void ConvertSpace(Matrix4x4 m, UIParticleSimulationSpace newSpace)
        {
            for (int i = 0; i < Count; i++)
            {
                ref UIParticle p = ref Particles[i];
                p.Position = m.MultiplyPoint3x4(p.Position);
                p.Velocity = m.MultiplyVector(p.Velocity);
                p.DisplayVelocity = m.MultiplyVector(p.DisplayVelocity);
                p.FlightOrigin = m.MultiplyPoint3x4(p.FlightOrigin);
                p.LastTarget = m.MultiplyPoint3x4(p.LastTarget);
                if (p.TrailSlot >= 0) Trails.Transform(p.TrailSlot, m);
            }
            Space = newSpace;
        }

        private void Discard(ref UIParticle p)
        {
            if (p.CallId >= 0) PushEvent(UIParticleEventKind.Died, p.CallId);
            if (!p.Arrived) Unresolved--;
            ReleaseTrail(ref p);
        }

        private void ReleaseTrail(ref UIParticle p)
        {
            if (p.TrailSlot < 0) return;
            Trails.Release(p.TrailSlot);
            p.TrailSlot = -1;
        }

        private void PushEvent(UIParticleEventKind kind, int callId)
        {
            if (EventCount == Events.Length) Array.Resize(ref Events, Events.Length * 2);
            Events[EventCount++] = new UIParticlePendingEvent { Kind = kind, CallId = callId };
        }

        private void PushSubEmit(UIParticleEmitter target, int count, in UIParticleFrame f, Vector2 simPosition)
        {
            if (target == null || count <= 0) return;
            if (SubEmitCount == SubEmits.Length) Array.Resize(ref SubEmits, SubEmits.Length * 2);
            SubEmits[SubEmitCount++] = new UIParticlePendingSubEmit
            {
                Target = target,
                WorldPosition = f.WorldFromSim.MultiplyPoint3x4(simPosition),
                Count = count
            };
        }

        // ------------------------------------------------------------------------------------------------- spawning

        /// <summary>
        /// Emits <paramref name="count"/> particles from the shape as one emission step.
        /// <paramref name="uniformPhase"/> &lt; 0 = none (bursts, Emit); otherwise offsets Uniform placement (rate emission).
        /// </summary>
        public int SpawnFromShape(int count, float uniformPhase, Vector2 simOffset, in UIParticleFrame f, int callId)
        {
            int spawned = 0;
            for (int i = 0; i < count && Count < Particles.Length; i++)
            {
                SampleShape(i, count, uniformPhase, out Vector2 localPosition, out Vector2 localDirection);
                SpawnOne(localPosition, localDirection, simOffset, f, callId);
                spawned++;
            }
            return spawned;
        }

        /// <summary>Emits at a point in local space. Direction = Angle (+/- Spread/2) when the shape uses Angle, otherwise random.</summary>
        public int SpawnAt(Vector2 localPosition, int count, in UIParticleFrame f, int callId)
        {
            UIParticleShapeModule shape = _owner.Shape;
            int spawned = 0;
            for (int i = 0; i < count && Count < Particles.Length; i++)
            {
                Vector2 dir = shape.Enabled && shape.Direction == UIParticleDirectionMode.Angle
                    ? UIParticleMath.FromAngle(shape.Angle + (Rng.Next01() - 0.5f) * shape.Spread)
                    : Rng.OnUnitCircle();
                SpawnOne(localPosition, dir, Vector2.zero, f, callId);
                spawned++;
            }
            return spawned;
        }

        private void SpawnOne(Vector2 localPosition, Vector2 localDirection, Vector2 simOffset, in UIParticleFrame f, int callId)
        {
            UIParticleMainModule main = _owner.Main;
            UIParticleAttractorModule attractor = _owner.Attractor;

            uint seed = Rng.NextUInt();
            float et = f.EmitterT;

            ref UIParticle p = ref Particles[Count++];
            p = default;
            p.Seed = seed;
            p.TrailSlot = -1;
            p.CallId = callId;
            p.Lifetime = Mathf.Max(0.01f, main.StartLifetime.Evaluate(et, H(seed, ChLifetime)));
            p.Position = (Vector2)f.SimFromLocal.MultiplyPoint3x4(localPosition) + simOffset;

            float speed = main.StartSpeed.Evaluate(et, H(seed, ChSpeed));
            p.Velocity = (Vector2)f.SimFromLocal.MultiplyVector(localDirection) * speed;
            p.DisplayVelocity = p.Velocity;

            float width = main.StartSize.Evaluate(et, H(seed, ChSize));
            float height = main.SeparateAxesSize ? main.StartSizeY.Evaluate(et, H(seed, ChSizeY)) : width;
            p.StartSize = new Vector2(width, height);
            p.Rotation = main.StartRotation.Evaluate(et, H(seed, ChRotation));
            p.StartColor = main.StartColor.Evaluate(et, H(seed, ChColor));

            p.CurveSign = H(seed, ChCurveSign) < 0.5f ? -1f : 1f;
            p.AttractStartAge = attractor.StartMode == UIParticleAttractorStart.AfterDelay
                ? Mathf.Max(0f, attractor.Delay.Evaluate(0f, H(seed, ChAttractDelay)))
                : Mathf.Clamp01(attractor.DelayNormalized) * p.Lifetime;
            p.FlightTime = Mathf.Max(0.01f, attractor.FlightTime.Evaluate(0f, H(seed, ChFlightTime)));
            p.LastTarget = f.HasTarget ? f.Target : p.Position;

            EvaluateVisuals(ref p, f, 1f, 0f);
            UpdateTrail(ref p, f);

            Unresolved++;
            SpawnedSinceCheck = true;

            UIParticleSubEmitterModule sub = _owner.SubEmitters;
            if (sub.Enabled && sub.OnBirth != null) PushSubEmit(sub.OnBirth, sub.OnBirthCount, f, p.Position);
        }

        // ------------------------------------------------------------------------------------------------- shape

        private void SampleShape(int index, int count, float phase, out Vector2 position, out Vector2 direction)
        {
            UIParticleShapeModule s = _owner.Shape;
            if (!s.Enabled)
            {
                position = Vector2.zero;
                direction = Rng.OnUnitCircle();
                return;
            }

            Vector2 outward;
            bool edge = s.EmitFrom == UIParticleEmitFrom.Edge;
            switch (s.Shape)
            {
                case UIParticleShapeType.Circle:
                {
                    float arc = Mathf.Clamp(s.Arc, 0f, 360f);
                    float u = s.Uniform ? UniformParam(index, count, phase, arc >= 359.999f) : Rng.Next01();
                    float angle = (s.ArcStart + arc * u) * Mathf.Deg2Rad;
                    outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    float radius = s.Radius;
                    if (!edge)
                    {
                        // Uniform by area inside the ring [inner, 1] x Radius.
                        float inner = 1f - Mathf.Clamp01(s.RadiusThickness);
                        radius *= Mathf.Sqrt(Mathf.Lerp(inner * inner, 1f, Rng.Next01()));
                    }
                    position = outward * radius;
                    break;
                }
                case UIParticleShapeType.Rectangle:
                    SampleRect(new Rect(-s.Size * 0.5f, s.Size), edge, s.Uniform, index, count, phase, out position, out outward);
                    break;
                case UIParticleShapeType.Line:
                {
                    float u = s.Uniform ? UniformParam(index, count, phase, false) : Rng.Next01();
                    position = new Vector2((u - 0.5f) * s.Size.x, 0f);
                    // "Outward" for a line is its normal (local +Y); a direction from the center would be horizontal.
                    outward = Vector2.up;
                    break;
                }
                case UIParticleShapeType.RectTransform:
                    SampleRect(_owner.rectTransform.rect, edge, s.Uniform, index, count, phase, out position, out outward);
                    break;
                default: // Point
                    position = Vector2.zero;
                    outward = Rng.OnUnitCircle();
                    break;
            }

            position += s.Offset;
            direction = ResolveDirection(s, outward);
        }

        private void SampleRect(Rect r, bool edge, bool uniform, int index, int count, float phase, out Vector2 position, out Vector2 outward)
        {
            if (edge)
            {
                float w = Mathf.Abs(r.width), h = Mathf.Abs(r.height);
                float perimeter = 2f * (w + h);
                if (perimeter <= 0f) position = r.center;
                else
                {
                    float u = uniform ? UniformParam(index, count, phase, true) : Rng.Next01();
                    float d = u * perimeter;
                    if (d < w) position = new Vector2(r.xMin + d, r.yMin);
                    else if ((d -= w) < h) position = new Vector2(r.xMax, r.yMin + d);
                    else if ((d -= h) < w) position = new Vector2(r.xMax - d, r.yMax);
                    else position = new Vector2(r.xMin, r.yMax - (d - w));
                }
            }
            else
            {
                position = new Vector2(Mathf.Lerp(r.xMin, r.xMax, Rng.Next01()), Mathf.Lerp(r.yMin, r.yMax, Rng.Next01()));
            }

            outward = position - r.center;
            float m = outward.magnitude;
            outward = m > 1e-4f ? outward / m : Rng.OnUnitCircle();
        }

        /// <summary>Even placement parameter in [0, 1) (closed shapes) or [0, 1] (open arcs and lines).</summary>
        private static float UniformParam(int index, int count, float phase, bool closed)
        {
            if (closed)
            {
                float u = Mathf.Max(0f, phase) + (float)index / Mathf.Max(1, count);
                return u - Mathf.Floor(u);
            }
            if (count <= 1) return phase >= 0f ? phase : 0.5f;
            return (float)index / (count - 1);
        }

        private Vector2 ResolveDirection(UIParticleShapeModule s, Vector2 outward)
        {
            float jitter = (Rng.Next01() - 0.5f) * s.Spread;
            switch (s.Direction)
            {
                case UIParticleDirectionMode.Angle: return UIParticleMath.FromAngle(s.Angle + jitter);
                case UIParticleDirectionMode.Random: return Rng.OnUnitCircle();
                case UIParticleDirectionMode.Inward: return UIParticleMath.Rotate(-outward, jitter);
                default: return UIParticleMath.Rotate(outward, jitter);
            }
        }

        // ------------------------------------------------------------------------------------------------- update

        /// <summary>Advances every live particle by <see cref="UIParticleFrame.DeltaTime"/> and removes the dead (swap-remove).</summary>
        public void Update(in UIParticleFrame f)
        {
            // Backwards so the element swapped into slot i has already been updated this step.
            for (int i = Count - 1; i >= 0; i--)
            {
                if (!UpdateParticle(ref Particles[i], f)) continue;
                Particles[i] = Particles[Count - 1];
                Count--;
            }
        }

        /// <summary>
        /// Update order (fixed):
        /// 1. age; 2. attractor start check; 3a. flight (path, size over flight, arrival) or
        /// 3b. physics: drag -> gravity -> speed modifier + linear velocity -> orbital -> radial -> noise -> integrate;
        /// 4. size, rotation, color, texture sheet frame; 5. trail history; 6. death.
        /// Returns true when the particle must be removed.
        /// </summary>
        private bool UpdateParticle(ref UIParticle p, in UIParticleFrame f)
        {
            float dt = f.DeltaTime;
            p.Age += dt;
            if (f.HasTarget) p.LastTarget = f.Target;

            UIParticleAttractorModule attractor = _owner.Attractor;
            if (p.Attract == UIParticleAttractState.Idle && attractor.Enabled && f.HasTarget && p.Age >= p.AttractStartAge)
                BeginFlight(ref p);

            if (p.Attract == UIParticleAttractState.Flying)
                return StepFlight(ref p, f, attractor);

            if (p.Attract == UIParticleAttractState.Arrived)
            {
                Vector2 old = p.Position;
                p.Position = p.LastTarget;
                p.DisplayVelocity = dt > 0f ? (p.Position - old) / dt : Vector2.zero;
            }
            else
            {
                Integrate(ref p, f);
            }

            EvaluateVisuals(ref p, f, 1f, dt);
            UpdateTrail(ref p, f);

            if (p.Age < p.Lifetime) return false;
            Die(ref p, f);
            return true;
        }

        private void Integrate(ref UIParticle p, in UIParticleFrame f)
        {
            float dt = f.DeltaTime;
            float t = Life(p);
            uint seed = p.Seed;
            UIParticleVelocityModule vel = _owner.Velocity;
            UIParticleNoiseModule noise = _owner.Noise;

            if (vel.Enabled)
            {
                float drag = vel.Drag.Evaluate(t, H(seed, ChDrag));
                if (drag > 0f) p.Velocity *= 1f / (1f + drag * dt);
            }

            p.Velocity += _owner.Main.Gravity * dt;

            Vector2 effective = p.Velocity;
            Vector2 displacement = Vector2.zero;
            if (vel.Enabled)
            {
                effective *= vel.SpeedModifier.Evaluate(t, H(seed, ChSpeedModifier));
                var linear = new Vector2(vel.LinearX.Evaluate(t, H(seed, ChLinearX)), vel.LinearY.Evaluate(t, H(seed, ChLinearY)));
                if (linear.x != 0f || linear.y != 0f) effective += (Vector2)f.SimFromLocal.MultiplyVector(linear);

                float orbital = vel.Orbital.Evaluate(t, H(seed, ChOrbital));
                if (orbital != 0f)
                {
                    Vector2 rel = p.Position - f.Center;
                    displacement += UIParticleMath.Rotate(rel, orbital * dt) - rel;
                }

                float radial = vel.Radial.Evaluate(t, H(seed, ChRadial));
                if (radial != 0f)
                {
                    Vector2 rel = p.Position - f.Center;
                    float m = rel.magnitude;
                    if (m > 1e-4f) displacement += rel * (radial * dt / m);
                }
            }

            if (noise.Enabled && noise.Strength != 0f)
            {
                float strength = noise.Strength * noise.StrengthOverLifetime.Evaluate(t, H(seed, ChNoise));
                if (strength != 0f)
                    displacement += UIParticleNoise.Sample(p.Position, f.SimTime, noise.Frequency, noise.Octaves, noise.ScrollSpeed) * (strength * dt);
            }

            p.Position += effective * dt + displacement;
            p.DisplayVelocity = dt > 0f ? effective + displacement / dt : effective;
        }

        private static void BeginFlight(ref UIParticle p)
        {
            p.Attract = UIParticleAttractState.Flying;
            p.FlightOrigin = p.Position;
            p.FlightAge = 0f;
            // Extend the life once so the particle never dies mid-flight.
            float needed = p.Age + p.FlightTime + 1e-3f;
            if (p.Lifetime < needed) p.Lifetime = needed;
        }

        private bool StepFlight(ref UIParticle p, in UIParticleFrame f, UIParticleAttractorModule attractor)
        {
            float dt = f.DeltaTime;
            p.FlightAge += dt;
            float k = Mathf.Clamp01(p.FlightAge / p.FlightTime);
            AnimationCurve ease = attractor.Ease;
            float e = ease != null && ease.length > 0 ? ease.Evaluate(k) : k;

            Vector2 old = p.Position;
            p.Position = EvaluatePath(p, attractor, e);
            if (dt > 0f) p.DisplayVelocity = (p.Position - old) / dt;

            AnimationCurve sizeCurve = attractor.SizeOverFlight;
            float sizeScale = sizeCurve != null && sizeCurve.length > 0 ? sizeCurve.Evaluate(k) : 1f;
            EvaluateVisuals(ref p, f, sizeScale, dt);
            UpdateTrail(ref p, f);

            return k >= 1f && Arrive(ref p, f, attractor);
        }

        private static Vector2 EvaluatePath(in UIParticle p, UIParticleAttractorModule attractor, float e)
        {
            Vector2 a = p.FlightOrigin;
            Vector2 b = p.LastTarget;
            switch (attractor.Path)
            {
                case UIParticleAttractorPath.Arc:
                {
                    Vector2 d = b - a;
                    // Perpendicular with the same length as d, so the bend is Curvature x distance.
                    Vector2 control = (a + b) * 0.5f + new Vector2(-d.y, d.x) * (attractor.Curvature * p.CurveSign);
                    float u = 1f - e;
                    return u * u * a + 2f * u * e * control + e * e * b;
                }
                case UIParticleAttractorPath.Spiral:
                {
                    // Corkscrew along the straight line: the particle circles a point that moves from origin to target.
                    // The circle's radius (Curvature x distance) grows then shrinks to zero (sin envelope), so the path
                    // leaves the origin and lands on the target exactly and never swings far off screen.
                    Vector2 d = b - a;
                    float distance = d.magnitude;
                    if (distance < 1e-4f) return b;
                    Vector2 side = new Vector2(-d.y, d.x) / distance;
                    float radius = Mathf.Max(0.05f, attractor.Curvature) * distance * Mathf.Sin(Mathf.PI * Mathf.Clamp01(e));
                    float angle = attractor.SpiralTurns * 360f * e * p.CurveSign;
                    return Vector2.LerpUnclamped(a, b, e) + UIParticleMath.Rotate(side, angle) * radius;
                }
                case UIParticleAttractorPath.Wave:
                {
                    // Snake across the flight line; the sin(pi*e) envelope starts and lands exactly on the line.
                    Vector2 d = b - a;
                    float distance = d.magnitude;
                    if (distance < 1e-4f) return b;
                    Vector2 side = new Vector2(-d.y, d.x) / distance;
                    float waves = Mathf.Max(0.5f, attractor.SpiralTurns);
                    float amplitude = Mathf.Max(0.02f, attractor.Curvature) * distance * Mathf.Sin(Mathf.PI * Mathf.Clamp01(e));
                    float offset = Mathf.Sin(e * Mathf.PI * 2f * waves) * amplitude * p.CurveSign;
                    return Vector2.LerpUnclamped(a, b, e) + side * offset;
                }
                default:
                    return Vector2.LerpUnclamped(a, b, e);
            }
        }

        /// <summary>Returns true when the particle must be removed (KillOnArrive).</summary>
        private bool Arrive(ref UIParticle p, in UIParticleFrame f, UIParticleAttractorModule attractor)
        {
            p.Position = p.LastTarget;
            PushEvent(UIParticleEventKind.Arrived, p.CallId);
            p.CallId = -1;
            if (!p.Arrived)
            {
                p.Arrived = true;
                Unresolved--;
            }

            UIParticleSubEmitterModule sub = _owner.SubEmitters;
            if (sub.Enabled && sub.OnArrive != null) PushSubEmit(sub.OnArrive, sub.OnArriveCount, f, p.Position);

            if (attractor.KillOnArrive)
            {
                ReleaseTrail(ref p);
                return true;
            }
            p.Attract = UIParticleAttractState.Arrived;
            return false;
        }

        private void Die(ref UIParticle p, in UIParticleFrame f)
        {
            UIParticleSubEmitterModule sub = _owner.SubEmitters;
            if (!p.Arrived && sub.Enabled && sub.OnDeath != null) PushSubEmit(sub.OnDeath, sub.OnDeathCount, f, p.Position);
            if (p.CallId >= 0) PushEvent(UIParticleEventKind.Died, p.CallId);
            if (!p.Arrived) Unresolved--;
            ReleaseTrail(ref p);
        }

        // ------------------------------------------------------------------------------------------------- visuals

        private void EvaluateVisuals(ref UIParticle p, in UIParticleFrame f, float sizeScale, float rotationDeltaTime)
        {
            float t = Life(p);
            uint seed = p.Seed;

            Vector2 size = p.StartSize;
            UIParticleSizeOverLifetimeModule sol = _owner.SizeOverLifetime;
            if (sol.Enabled)
            {
                float sx = sol.Size.Evaluate(t, H(seed, ChSizeOverLifetime));
                float sy = sol.SeparateAxes ? sol.SizeY.Evaluate(t, H(seed, ChSizeOverLifetimeY)) : sx;
                size.x *= sx;
                size.y *= sy;
            }
            p.Size = size * sizeScale;

            UIParticleRotationModule rotation = _owner.Rotation;
            if (rotation.Enabled && rotationDeltaTime > 0f)
                p.Rotation += rotation.AngularVelocity.Evaluate(t, H(seed, ChAngularVelocity)) * rotationDeltaTime;
            if (_owner.Main.AlignToDirection)
            {
                Vector2 v = f.LocalFromSim.MultiplyVector(p.DisplayVelocity);
                if (v.sqrMagnitude > 1e-6f) p.Rotation = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
            }

            Color color = p.StartColor;
            UIParticleColorOverLifetimeModule col = _owner.ColorOverLifetime;
            if (col.Enabled) color *= col.Color.Evaluate(t, H(seed, ChColorOverLifetime));
            p.Color = color;

            UIParticleTextureSheetModule sheet = _owner.TextureSheet;
            p.Frame = sheet.Enabled ? ComputeFrame(p, t, sheet) : 0;
        }

        private static int ComputeFrame(in UIParticle p, float t, UIParticleTextureSheetModule sheet)
        {
            int total = Mathf.Max(1, sheet.TilesX) * Mathf.Max(1, sheet.TilesY);
            int frames = sheet.FrameCount > 0 ? Mathf.Min(sheet.FrameCount, total) : total;
            int frame;
            switch (sheet.Mode)
            {
                case UIParticleSheetMode.FramesPerSecond:
                    frame = (int)(p.Age * Mathf.Max(0f, sheet.FramesPerSecond));
                    break;
                case UIParticleSheetMode.RandomFrame:
                    frame = (int)(H(p.Seed, ChRandomFrame) * frames);
                    break;
                default:
                {
                    int cycles = Mathf.Max(1, sheet.Cycles);
                    float x = t * cycles;
                    frame = x >= cycles ? frames - 1 : (int)((x - Mathf.Floor(x)) * frames);
                    break;
                }
            }
            if (sheet.RandomStartFrame && sheet.Mode != UIParticleSheetMode.RandomFrame)
                frame += (int)(H(p.Seed, ChStartFrame) * frames);
            frame %= frames;
            return frame < 0 ? 0 : frame;
        }

        private void UpdateTrail(ref UIParticle p, in UIParticleFrame f)
        {
            UIParticleTrailModule trail = _owner.Trail;
            if (!trail.Enabled || Trails.Capacity == 0) return;
            if (H(p.Seed, ChTrail) >= trail.Ratio)
            {
                ReleaseTrail(ref p);
                return;
            }
            if (p.TrailSlot < 0)
            {
                p.TrailSlot = Trails.Allocate();
                if (p.TrailSlot < 0) return;
            }
            Trails.Push(p.TrailSlot, p.Position, f.SimTime, Mathf.Max(0f, trail.MinVertexDistance));
            Trails.Expire(p.TrailSlot, f.SimTime, Mathf.Max(0.001f, trail.Lifetime));
        }

        private static float Life(in UIParticle p) => p.Lifetime > 0f ? Mathf.Clamp01(p.Age / p.Lifetime) : 1f;

        private static float H(uint seed, uint channel) => UIParticleRandom.Hash01(seed, channel);
    }

    internal static class UIParticleMath
    {
        /// <summary>Rotates <paramref name="v"/> counter-clockwise by <paramref name="degrees"/>.</summary>
        public static Vector2 Rotate(Vector2 v, float degrees)
        {
            if (degrees == 0f) return v;
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>Unit vector at <paramref name="degrees"/> (0 = right, 90 = up).</summary>
        public static Vector2 FromAngle(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        }
    }
}
