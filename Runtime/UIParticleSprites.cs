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

        private static Sprite s_Coin;
        private static Sprite s_Star;
        private static Sprite s_Diamond;
        private static Sprite s_Heart;

        /// <summary>Coin face: white disc with a shaded rim and an inner ring (tint it gold, silver...).</summary>
        public static Sprite Coin => s_Coin != null ? s_Coin : (s_Coin = CreateCoin());

        /// <summary>Five-point star (white, tint it).</summary>
        public static Sprite Star => s_Star != null ? s_Star : (s_Star = CreateShape("GameCore UIParticle Star", 64, StarInside));

        /// <summary>Gem / diamond (white with a lighter top facet, tint it).</summary>
        public static Sprite Diamond => s_Diamond != null ? s_Diamond : (s_Diamond = CreateShape("GameCore UIParticle Diamond", 64, DiamondShade));

        /// <summary>Heart (white, tint it).</summary>
        public static Sprite Heart => s_Heart != null ? s_Heart : (s_Heart = CreateShape("GameCore UIParticle Heart", 64, HeartInside));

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
                case UIParticlePresets.Preset.CoinCollect:
                    return Coin;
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

        private static Sprite CreateCoin()
        {
            return CreateShape("GameCore UIParticle Coin", 64, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y); // x, y in -1..1
                if (d > 1f) return -1f;
                if (d > 0.84f) return 0.72f;                 // rim
                if (d > 0.70f && d < 0.76f) return 0.80f;    // inner ring
                return x + y > 0.55f ? 0.92f : 1f;          // face, with a soft lower-right shade
            });
        }

        private static float StarInside(float x, float y)
        {
            const float outer = 0.98f, inner = 0.42f, arm = Mathf.PI * 2f / 5f;
            float angle = Mathf.Atan2(y, x) - Mathf.PI * 0.5f; // first tip points up
            float sector = Mathf.Repeat(angle, arm) / arm;     // 0 at a tip, 0.5 between two tips
            float fromTip = Mathf.Min(sector, 1f - sector) * 2f;
            float edge = Mathf.Lerp(outer, inner, fromTip);
            return Mathf.Sqrt(x * x + y * y) <= edge ? 1f : -1f;
        }

        private static float DiamondShade(float x, float y)
        {
            // Crown (top 35%) is a trapezoid, pavilion (bottom) a triangle to the point.
            const float crown = 0.3f;
            if (y > crown)
            {
                float half = Mathf.Lerp(1f, 0.55f, (y - crown) / (1f - crown));
                if (y > 0.92f || Mathf.Abs(x) > half) return -1f;
                return 1f;
            }
            float halfBottom = Mathf.Lerp(0f, 1f, (y + 1f) / (crown + 1f));
            if (Mathf.Abs(x) > halfBottom) return -1f;
            return x < 0f ? 0.86f : 0.74f; // two shaded facets
        }

        private static float HeartInside(float x, float y)
        {
            // Classic implicit heart: (x² + y² - 1)³ - x² y³ <= 0, scaled into the square.
            float hx = x * 1.2f;
            float hy = y * 1.25f + 0.15f;
            float a = hx * hx + hy * hy - 1f;
            return a * a * a - hx * hx * hy * hy * hy <= 0f ? 1f : -1f;
        }

        /// <summary>
        /// Rasterizes a shape: <paramref name="shade"/> gets x, y in -1..1 (y up) and returns the gray level 0..1 inside the
        /// shape or a negative value outside. 4x4 supersampling gives anti-aliased edges.
        /// </summary>
        private static Sprite CreateShape(string name, int size, System.Func<float, float, float> shade)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            const int ss = 4;
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float coverage = 0f, gray = 0f;
                    for (int sy = 0; sy < ss; sy++)
                    {
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float x = ((px + (sx + 0.5f) / ss) / size) * 2f - 1f;
                            float y = ((py + (sy + 0.5f) / ss) / size) * 2f - 1f;
                            float v = shade(x * 1.04f, y * 1.04f); // small margin so edges never touch the border
                            if (v < 0f) continue;
                            coverage += 1f;
                            gray += v;
                        }
                    }
                    float a = coverage / (ss * ss);
                    byte g = (byte)(coverage > 0f ? Mathf.Clamp01(gray / coverage) * 255f : 255f);
                    pixels[py * size + px] = new Color32(g, g, g, (byte)(a * 255f));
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
