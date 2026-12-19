using System.Collections.Generic;
using UnityEngine;

namespace StubbornGull
{
    /// <summary>
    /// Loads Kenney Pirate Pack sprites from Resources/Pirate and generates the few simple shapes
    /// the pack does not have (circles, rings, panels, arrows). Everything is cached.
    /// </summary>
    public static class SpriteLibrary
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Load(string path)
        {
            if (cache.TryGetValue(path, out var s)) return s;
            s = Resources.Load<Sprite>("Pirate/" + path);
            if (s == null)
            {
                Debug.LogWarning("[SpriteLibrary] Missing sprite: " + path);
                s = Circle(32, false);
            }
            cache[path] = s;
            return s;
        }

        /// <summary>Damage stage 0 = intact, 1 = damaged, 2 = badly damaged, 3 = wreck.</summary>
        public static Sprite Ship(ShipColor color, int stage)
        {
            int n = (int)color + 6 * Mathf.Clamp(stage, 0, 3) + 1;
            return Load("Ships/ship (" + n + ")");
        }

        public static Sprite Tile(int index) => Load("Tiles/tile_" + index.ToString("00"));
        public static Sprite Part(string name) => Load("ShipParts/" + name);
        public static Sprite Fx(string name) => Load("Effects/" + name);

        // ------------------------------------------------------------------ generated shapes

        static Texture2D NewTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        static Sprite Make(string key, Texture2D tex, float ppu, Vector4 border)
        {
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu, 0,
                SpriteMeshType.FullRect, border);
            s.name = key;
            cache[key] = s;
            return s;
        }

        /// <summary>Filled circle. soft = alpha fades toward the edge (good for foam and glows).</summary>
        public static Sprite Circle(int size, bool soft)
        {
            string key = "gen_circle_" + size + "_" + soft;
            if (cache.TryGetValue(key, out var s)) return s;
            var tex = NewTex(size, size);
            float r = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = soft ? Mathf.Clamp01(1f - d) : Mathf.Clamp01((1f - d) * r);
                if (soft) a *= a;
                px[y * size + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels32(px);
            return Make(key, tex, size, Vector4.zero);
        }

        public static Sprite Ring(int size, float thickness)
        {
            string key = "gen_ring_" + size + "_" + thickness;
            if (cache.TryGetValue(key, out var s)) return s;
            var tex = NewTex(size, size);
            float r = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float edge = Mathf.Abs(d - (r - thickness * 0.5f - 1f));
                float a = Mathf.Clamp01(thickness * 0.5f - edge + 0.5f);
                px[y * size + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels32(px);
            return Make(key, tex, size, Vector4.zero);
        }

        /// <summary>Rounded rectangle, 9-sliced so UI Images can stretch it.</summary>
        public static Sprite RoundedRect(int radius)
        {
            string key = "gen_rrect_" + radius;
            if (cache.TryGetValue(key, out var s)) return s;
            int size = radius * 2 + 4;
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float a = Mathf.Clamp01(radius - d + 0.5f);
                px[y * size + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels32(px);
            return Make(key, tex, 100, new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        }

        /// <summary>An arrow pointing up (+Y).</summary>
        public static Sprite Arrow(int size)
        {
            string key = "gen_arrow_" + size;
            if (cache.TryGetValue(key, out var s)) return s;
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size - 0.5f;  // -0.5..0.5
                float v = (y + 0.5f) / size;         // 0..1
                bool head = v > 0.5f && Mathf.Abs(u) < (1f - v) * 0.9f;
                bool shaft = v <= 0.55f && v > 0.05f && Mathf.Abs(u) < 0.12f;
                px[y * size + x] = (head || shaft) ? new Color(1, 1, 1, 1) : new Color(1, 1, 1, 0);
            }
            tex.SetPixels32(px);
            return Make(key, tex, size, Vector4.zero);
        }

        /// <summary>A small curved wave crest, for drifting surface detail.</summary>
        public static Sprite Wave()
        {
            const string key = "gen_wave";
            if (cache.TryGetValue(key, out var s)) return s;
            int w = 48, h = 16;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                float curve = 4f + Mathf.Sin(u * Mathf.PI) * 7f;
                float d = Mathf.Abs(y - curve);
                float a = Mathf.Clamp01(1.8f - d) * Mathf.Sin(u * Mathf.PI);
                px[y * w + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels32(px);
            return Make(key, tex, 64, Vector4.zero);
        }

        /// <summary>Just the outline of a rounded rectangle (9-sliced), for hairline card borders.</summary>
        public static Sprite RoundedOutline(int radius, float thickness)
        {
            string key = "gen_rout_" + radius + "_" + thickness;
            if (cache.TryGetValue(key, out var s)) return s;
            int size = radius * 2 + 4;
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float outer = Mathf.Clamp01(radius - d + 0.5f);
                float inner = Mathf.Clamp01(radius - thickness - d + 0.5f);
                px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(outer - inner));
            }
            tex.SetPixels32(px);
            return Make(key, tex, 100, new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        }

        /// <summary>Horizontal alpha gradient: opaque on the left, clear on the right.</summary>
        public static Sprite GradientH()
        {
            const string key = "gen_gradh";
            if (cache.TryGetValue(key, out var s)) return s;
            int w = 256;
            var tex = NewTex(w, 4);
            var px = new Color32[w * 4];
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)(w - 1);
                float a = 1f - Mathf.SmoothStep(0f, 1f, t);
                for (int y = 0; y < 4; y++) px[y * w + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels32(px);
            return Make(key, tex, 100, Vector4.zero);
        }

        /// <summary>Vertical alpha gradient: clear at the top, opaque at the bottom.</summary>
        public static Sprite GradientV()
        {
            const string key = "gen_gradv";
            if (cache.TryGetValue(key, out var s)) return s;
            int h = 256;
            var tex = NewTex(4, h);
            var px = new Color32[4 * h];
            for (int y = 0; y < h; y++)
            {
                float a = 1f - Mathf.SmoothStep(0f, 1f, y / (float)(h - 1));
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels32(px);
            return Make(key, tex, 100, Vector4.zero);
        }

        /// <summary>A chevron pointing up, for off-screen markers.</summary>
        public static Sprite Chevron(int size)
        {
            string key = "gen_chev_" + size;
            if (cache.TryGetValue(key, out var s)) return s;
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            float th = size * 0.16f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) - size * 0.5f;
                float v = (y + 0.5f) - size * 0.3f;
                // Two strokes forming a "^": distance to the lines y = |x| * 0.9
                float d = Mathf.Abs(v - (size * 0.45f - Mathf.Abs(u) * 0.9f)) / 1.35f;
                float a = Mathf.Clamp01(th * 0.5f - d + 0.5f) * (Mathf.Abs(u) < size * 0.42f ? 1f : 0f);
                px[y * size + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels32(px);
            return Make(key, tex, size, Vector4.zero);
        }

        /// <summary>A plain white square, used for bars and backgrounds.</summary>
        public static Sprite White()
        {
            const string key = "gen_white";
            if (cache.TryGetValue(key, out var s)) return s;
            var tex = NewTex(4, 4);
            var px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            return Make(key, tex, 4, Vector4.zero);
        }
    }
}
