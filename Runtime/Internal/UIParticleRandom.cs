using UnityEngine;

namespace GameCore.UIParticles.Internal
{
    /// <summary>
    /// Small xorshift32 generator. Used instead of <see cref="UnityEngine.Random"/> so a seeded emitter is reproducible
    /// and the global random state is never touched.
    /// </summary>
    internal struct UIParticleRandom
    {
        private const uint FallbackSeed = 0x6E624EB7u;
        private uint _state;

        public UIParticleRandom(uint seed)
        {
            _state = seed != 0 ? seed : FallbackSeed;
        }

        /// <summary>Next raw 32-bit value (never 0).</summary>
        public uint NextUInt()
        {
            if (_state == 0) _state = FallbackSeed;
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float Next01() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>Uniform float in [min, max).</summary>
        public float Range(float min, float max) => min + (max - min) * Next01();

        /// <summary>Uniform int in [min, max] (inclusive). Swaps the bounds when max &lt; min.</summary>
        public int RangeInclusive(int min, int max)
        {
            if (max < min) { int t = min; min = max; max = t; }
            uint span = (uint)(max - min) + 1u;
            if (span == 0) return min + (int)NextUInt();
            return min + (int)(NextUInt() % span);
        }

        /// <summary>Random unit vector.</summary>
        public Vector2 OnUnitCircle()
        {
            float a = Next01() * (Mathf.PI * 2f);
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        /// <summary>
        /// Stateless hash of (seed, channel) to [0, 1). Gives every particle a stable random factor per property
        /// without storing one float per property.
        /// </summary>
        public static float Hash01(uint seed, uint channel)
        {
            uint h = seed ^ (channel * 0x9E3779B9u);
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return (h >> 8) * (1f / 16777216f);
        }
    }
}
