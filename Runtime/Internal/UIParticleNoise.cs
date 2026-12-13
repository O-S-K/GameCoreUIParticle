using UnityEngine;

namespace GameCore.UIParticles.Internal
{
    /// <summary>
    /// 2D flow noise built on <see cref="Mathf.PerlinNoise"/>. The result is the curl of a scrolling Perlin potential,
    /// which gives swirling, divergence-free motion (particles flow around each other instead of clumping).
    /// </summary>
    internal static class UIParticleNoise
    {
        /// <summary>
        /// Canvas units are large (hundreds per screen), so positions are scaled down before sampling:
        /// Frequency 1 = one noise feature per ~100 canvas units.
        /// </summary>
        private const float SpaceScale = 0.01f;
        private const float Epsilon = 0.05f;
        /// <summary>Brings the finite-difference gradient roughly into [-1, 1].</summary>
        private const float Gain = 0.35f;
        /// <summary>Keeps sample coordinates positive and away from the lattice origin.</summary>
        private const float Origin = 517.31f;

        /// <summary>
        /// Flow vector (magnitude &lt;= 1) at <paramref name="position"/> (canvas units) and <paramref name="time"/> (seconds).
        /// </summary>
        public static Vector2 Sample(Vector2 position, float time, float frequency, int octaves, float scrollSpeed)
        {
            octaves = Mathf.Clamp(octaves, 1, 3);
            float baseX = position.x * frequency * SpaceScale;
            float baseY = position.y * frequency * SpaceScale;
            float scroll = time * scrollSpeed;

            Vector2 sum = Vector2.zero;
            float amplitude = 1f;
            float totalAmplitude = 0f;
            float octaveFrequency = 1f;
            for (int o = 0; o < octaves; o++)
            {
                float x = baseX * octaveFrequency + Origin + o * 31.7f + scroll;
                float y = baseY * octaveFrequency + Origin + o * 17.3f - scroll * 0.61f;
                sum += Curl(x, y) * amplitude;
                totalAmplitude += amplitude;
                amplitude *= 0.5f;
                octaveFrequency *= 2f;
            }

            Vector2 result = sum / totalAmplitude;
            float sqr = result.sqrMagnitude;
            if (sqr > 1f) result /= Mathf.Sqrt(sqr);
            return result;
        }

        /// <summary>Scalar Perlin value in [-1, 1] (useful for jitter).</summary>
        public static float SampleScalar(float x, float y) => Mathf.PerlinNoise(x + Origin, y + Origin) * 2f - 1f;

        private static Vector2 Curl(float x, float y)
        {
            float up = Mathf.PerlinNoise(x, y + Epsilon);
            float down = Mathf.PerlinNoise(x, y - Epsilon);
            float right = Mathf.PerlinNoise(x + Epsilon, y);
            float left = Mathf.PerlinNoise(x - Epsilon, y);
            const float inv = 1f / (2f * Epsilon);
            float dNdy = (up - down) * inv;
            float dNdx = (right - left) * inv;
            return new Vector2(dNdy, -dNdx) * Gain;
        }
    }
}
