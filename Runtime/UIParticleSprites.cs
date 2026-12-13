using UnityEngine;

namespace GameCore.UIParticles
{
    /// <summary>
    /// Small procedural sprites (generated once, then cached) so effects work without importing any texture:
    /// <see cref="Disc"/> for coins / dots, <see cref="Glow"/> for sparkles and dust, <see cref="Square"/> for confetti.
    /// Use your own art for shipped visuals; these are for prototypes, samples and tests.
    /// </summary>
    public static class UIParticleSprites
    {
        private static Sprite s_Disc;
        private static Sprite s_Glow;
        private static Sprite s_Square;

        /// <summary>Hard-edged white circle (64 px, anti-aliased edge).</summary>
        public static Sprite Disc => s_Disc != null ? s_Disc : (s_Disc = CreateDisc("GameCore UIParticle Disc", 64, soft: false));

        /// <summary>Soft white radial glow (64 px).</summary>
        public static Sprite Glow => s_Glow != null ? s_Glow : (s_Glow = CreateDisc("GameCore UIParticle Glow", 64, soft: true));

        /// <summary>Solid white square (8 px).</summary>
        public static Sprite Square => s_Square != null ? s_Square : (s_Square = CreateSquare());

        /// <summary>The sprite a preset looks best with.</summary>
        public static Sprite ForPreset(UIParticlePresets.Preset preset)
        {
            switch (preset)
            {
                case UIParticlePresets.Preset.Confetti:
                case UIParticlePresets.Preset.ConfettiBurst:
                    return Square;
                case UIParticlePresets.Preset.Sparkle:
                case UIParticlePresets.Preset.MagicDust:
                case UIParticlePresets.Preset.Snow:
                case UIParticlePresets.Preset.Explosion:
                case UIParticlePresets.Preset.Fireworks:
                    return Glow;
                default:
                    return Disc;
            }
        }

        private static Sprite CreateDisc(string name, int size, bool soft)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            float radius = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - radius;
                    float dy = y + 0.5f - radius;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = soft ? Mathf.Pow(Mathf.Clamp01(1f - d / radius), 1.6f) : Mathf.Clamp01(radius - 0.5f - d);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private static Sprite CreateSquare()
        {
            const int size = 8;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "GameCore UIParticle Square",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
