using System;
using UnityEngine;

namespace GameCore.UIParticles.Internal
{
    /// <summary>
    /// Emission timing for one play: position in the duration loop, rate-over-time and rate-over-distance accumulators
    /// and burst schedules. Spawns through <see cref="UIParticleSimulation"/>.
    /// </summary>
    internal sealed class UIParticleEmissionClock
    {
        private const float GoldenRatioFraction = 0.618034f;

        /// <summary>Seconds into the current duration loop.</summary>
        public float LoopTime;
        /// <summary>True once a non-looping emitter passed its duration (or Stop was called).</summary>
        public bool Ended;

        private float _rateAccumulator;
        private float _distanceAccumulator;
        private int _rateSteps;
        private int[] _burstFired = Array.Empty<int>();
        private float[] _burstNext = Array.Empty<float>();

        public float NormalizedTime(UIParticleMainModule main) => LoopTime / Mathf.Max(0.01f, main.Duration);

        public void Reset(UIParticleEmissionModule emission)
        {
            LoopTime = 0f;
            Ended = false;
            _rateAccumulator = 0f;
            _distanceAccumulator = 0f;
            _rateSteps = 0;
            ResetBursts(emission);
        }

        private void ResetBursts(UIParticleEmissionModule emission)
        {
            UIParticleBurst[] bursts = emission.Bursts ?? Array.Empty<UIParticleBurst>();
            if (_burstFired.Length != bursts.Length)
            {
                _burstFired = new int[bursts.Length];
                _burstNext = new float[bursts.Length];
            }
            for (int i = 0; i < bursts.Length; i++)
            {
                _burstFired[i] = 0;
                _burstNext[i] = Mathf.Max(0f, bursts[i].Time);
            }
        }

        /// <summary>Advances emission by <paramref name="dt"/> seconds, wrapping loops and firing rate / bursts per segment.</summary>
        public void Advance(float dt, UIParticleMainModule main, UIParticleEmissionModule emission, UIParticleSimulation sim, in UIParticleFrame frame)
        {
            if (Ended) return;
            float duration = Mathf.Max(0.01f, main.Duration);
            int burstCount = emission.Bursts != null ? emission.Bursts.Length : 0;
            if (burstCount != _burstFired.Length) ResetBursts(emission); // bursts edited while playing

            int guard = 0;
            while (dt > 0f && !Ended && guard++ < 10000)
            {
                if (LoopTime >= duration)
                {
                    if (!main.Looping) { Ended = true; break; }
                    LoopTime -= duration;
                    if (LoopTime >= duration) LoopTime = 0f;
                    ResetBursts(emission);
                }

                float step = Mathf.Min(dt, duration - LoopTime);
                float t0 = LoopTime;
                float t1 = LoopTime + step;
                if (emission.Enabled)
                {
                    UIParticleFrame f = frame;
                    f.EmitterT = t0 / duration;
                    EmitRate(emission, duration, t0, step, sim, f);
                    FireBursts(emission, t0, t1, sim, f);
                }
                LoopTime = t1;
                dt -= step;
            }

            if (!main.Looping && LoopTime >= duration) Ended = true;
        }

        /// <summary>Rate over distance: spreads the particles along the emitter's movement in simulation space.</summary>
        public void EmitOverDistance(float distance, float rate, Vector2 simMovement, UIParticleSimulation sim, in UIParticleFrame frame)
        {
            if (Ended || rate <= 0f || distance <= 0f) return;
            _distanceAccumulator += distance * rate;
            int n = (int)_distanceAccumulator;
            if (n <= 0) return;
            _distanceAccumulator -= n;
            for (int k = 0; k < n; k++)
            {
                float along = (k + 1f) / n;
                sim.SpawnFromShape(1, NextPhase(), -simMovement * (1f - along), frame, -1);
            }
        }

        private void EmitRate(UIParticleEmissionModule emission, float duration, float t0, float step, UIParticleSimulation sim, in UIParticleFrame f)
        {
            float rate = emission.RateOverTime.Evaluate(t0 / duration, sim.Rng.Next01());
            if (rate <= 0f) return;
            _rateAccumulator += rate * step;
            int n = (int)_rateAccumulator;
            if (n <= 0) return;
            _rateAccumulator -= n;
            sim.SpawnFromShape(n, NextPhase(), Vector2.zero, f, -1);
        }

        /// <summary>Low-discrepancy phase so Uniform rate emission sweeps the shape evenly over time.</summary>
        private float NextPhase()
        {
            float u = _rateSteps++ * GoldenRatioFraction;
            if (_rateSteps > 1 << 20) _rateSteps = 0;
            return u - Mathf.Floor(u);
        }

        private void FireBursts(UIParticleEmissionModule emission, float t0, float t1, UIParticleSimulation sim, in UIParticleFrame f)
        {
            UIParticleBurst[] bursts = emission.Bursts;
            if (bursts == null) return;
            for (int i = 0; i < bursts.Length; i++)
            {
                UIParticleBurst burst = bursts[i];
                // A zeroed Probability means "never set" (default struct); treat it as always.
                float probability = burst.Probability <= 0f ? 1f : burst.Probability;
                int cycles = burst.Cycles;
                int guard = 0;
                while (_burstNext[i] < t1 && guard++ < 1000)
                {
                    if (cycles > 0 && _burstFired[i] >= cycles) break;

                    if (probability >= 1f || sim.Rng.Next01() < probability)
                    {
                        int count = sim.Rng.RangeInclusive(burst.CountMin, Mathf.Max(burst.CountMin, burst.CountMax));
                        if (count > 0) sim.SpawnFromShape(count, -1f, Vector2.zero, f, -1);
                    }
                    _burstFired[i]++;

                    if (burst.Interval > 0f) _burstNext[i] += burst.Interval;
                    else if (cycles <= 0) { _burstNext[i] = float.MaxValue; break; } // repeat forever without interval: once per loop
                }
            }
        }
    }
}
