using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.View
{
    /// <summary>Draws the few sprites the game needs in code, so there are no art assets.</summary>
    public static class Sprites
    {
        private const int Size = 64;
        private const int Radius = 16;

        private static Sprite _rounded;
        private static readonly Dictionary<Symbol, Sprite> Symbols = new Dictionary<Symbol, Sprite>();

        /// <summary>A 9-sliced rounded square.</summary>
        public static Sprite Rounded
        {
            get
            {
                if (_rounded == null)
                {
                    _rounded = Draw((u, v) =>
                    {
                        float half = Size / 2f;
                        float x = Mathf.Max(Mathf.Abs(u * half) - (half - Radius), 0f);
                        float y = Mathf.Max(Mathf.Abs(v * half) - (half - Radius), 0f);
                        return x * x + y * y <= Radius * Radius;
                    }, new Vector4(Radius + 2, Radius + 2, Radius + 2, Radius + 2));
                }

                return _rounded;
            }
        }

        private static Sprite _studs;

        /// <summary>Four round studs. Drawn once per cell on top of a block; white, so the game can fade it.</summary>
        public static Sprite Studs
        {
            get
            {
                if (_studs == null)
                {
                    _studs = Draw((u, v) =>
                        InCircle(u, v, -0.5f, -0.5f) || InCircle(u, v, 0.5f, -0.5f)
                        || InCircle(u, v, -0.5f, 0.5f) || InCircle(u, v, 0.5f, 0.5f), Vector4.zero);
                }

                return _studs;
            }
        }

        private static bool InCircle(float u, float v, float cx, float cy)
        {
            const float radius = 0.27f;
            return (u - cx) * (u - cx) + (v - cy) * (v - cy) <= radius * radius;
        }

        public static Sprite For(Symbol symbol)
        {
            if (Symbols.TryGetValue(symbol, out Sprite sprite) && sprite != null)
                return sprite;

            sprite = Draw((u, v) => Inside(symbol, u, v), Vector4.zero);
            Symbols[symbol] = sprite;
            return sprite;
        }

        // u and v run from -1 to 1 across the sprite, with v pointing up.
        private static bool Inside(Symbol symbol, float u, float v)
        {
            float au = Mathf.Abs(u);
            float av = Mathf.Abs(v);
            float r = Mathf.Sqrt(u * u + v * v);

            switch (symbol)
            {
                case Symbol.Square: return au <= 0.68f && av <= 0.68f;
                case Symbol.Triangle: return v >= -0.65f && au <= (0.8f - v) * 0.58f;
                case Symbol.Diamond: return au + av <= 0.9f;
                case Symbol.Cross: return (au <= 0.26f && av <= 0.8f) || (av <= 0.26f && au <= 0.8f);
                case Symbol.Ring: return r <= 0.85f && r >= 0.48f;
                default: return r <= 0.8f;
            }
        }

        private static Sprite Draw(Func<float, float, bool> inside, Vector4 border)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    // 2x2 samples per pixel give smooth edges.
                    int hits = 0;
                    for (int sy = 0; sy < 2; sy++)
                    {
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float u = (x + 0.25f + sx * 0.5f) / Size * 2f - 1f;
                            float v = (y + 0.25f + sy * 0.5f) / Size * 2f - 1f;
                            if (inside(u, v)) hits++;
                        }
                    }

                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(hits * 255 / 4));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
        }
    }
}
