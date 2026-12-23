using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// Relleno de una figura: liso, degradado o metal.
public class Tone
{
    public readonly Func<float, float, float, float, Color> At; // u, v dentro de la figura; x, y del dibujo
    public Tone(Func<float, float, float, float, Color> f) => At = f;
    public static implicit operator Tone(Color c) => new Tone((u, v, x, y) => c);
    public static Tone V(Color top, Color bottom) => new Tone((u, v, x, y) => Color.Lerp(bottom, top, v));
    public static Tone H(Color left, Color right) => new Tone((u, v, x, y) => Color.Lerp(left, right, u));
    /// Cilindro tumbado o de pie: claro en el centro y oscuro en los bordes.
    public static Tone Tube(Color c, bool standing) => new Tone((u, v, x, y) => { float k = standing ? u : v; float l = 0.55f + 0.6f * Mathf.Sin(Mathf.Clamp01(standing ? k * 1.15f : k) * Mathf.PI); return Paint.Mul(c, l); });
    public static Tone Ball(Color c) => new Tone((u, v, x, y) => { float d = new Vector2(u - 0.36f, v - 0.68f).magnitude; return Color.Lerp(Color.Lerp(c, Color.white, 0.55f), Paint.Mul(c, 0.45f), Mathf.Clamp01(d * 1.25f)); });
    public static Tone Metal(Color c) => new Tone((u, v, x, y) =>
    {
        float n = (Mathf.PerlinNoise(x * 0.012f + 3, y * 1.9f) - 0.5f) * 0.09f + (Mathf.PerlinNoise(x * 0.03f + 9, y * 0.03f + 5) - 0.5f) * 0.12f + (v - 0.5f) * 0.14f;
        return new Color(c.r + n, c.g + n, c.b + n, c.a);
    });
}

/// Dibuja figuras suaves con contorno y sombra, para que todo tenga el mismo estilo de caricatura.
public class Paint
{
    public static readonly Color Ink = new Color(0.05f, 0.05f, 0.075f);
    public readonly float w, h; readonly int W, H; readonly float s; readonly Color[] px; readonly float[] mask;

    public Paint(float w, float h, float scale) { this.w = w; this.h = h; s = scale; W = Mathf.CeilToInt(w * s); H = Mathf.CeilToInt(h * s); px = new Color[W * H]; mask = new float[W * H]; }
    public static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
    public static Color C(int rgb, float a = 1) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);

    void Draw(float x0, float y0, float x1, float y1, Func<float, float, float> sd, Tone fill, float line, bool clip)
    {
        if (!clip) Array.Clear(mask, 0, mask.Length);
        float m = Mathf.Max(0, line) + 1.5f / s; int ax = Mathf.Max(0, Mathf.FloorToInt((x0 - m) * s)), bx = Mathf.Min(W - 1, Mathf.CeilToInt((x1 + m) * s)), ay = Mathf.Max(0, Mathf.FloorToInt((y0 - m) * s)), by = Mathf.Min(H - 1, Mathf.CeilToInt((y1 + m) * s));
        for (int y = ay; y <= by; y++) for (int x = ax; x <= bx; x++)
        {
            int i = y * W + x; float k = clip ? mask[i] : 1; if (k <= 0) continue;
            float X = (x + 0.5f) / s, Y = (y + 0.5f) / s, d = sd(X, Y) * s; if (d > line * s + 1) continue;
            float a = Mathf.Clamp01(0.5f - d); Color c = a > 0 ? fill.At((X - x0) / (x1 - x0), (Y - y0) / (y1 - y0), X, Y) : Color.clear;
            if (line > 0) Blend(i, Ink, Mathf.Clamp01(0.5f - d + line * s) * k * (c.a < 0.99f ? 1 - a : 1)); // si el relleno es transparente, el borde no lo tapa
            if (a <= 0) continue;
            if (!clip) mask[i] = a;
            Blend(i, c, a * k * c.a);
        }
    }
    void Blend(int i, Color c, float a)
    {
        if (a <= 0) return;
        Color b = px[i]; float o = a + b.a * (1 - a), q = b.a * (1 - a); px[i] = new Color((c.r * a + b.r * q) / o, (c.g * a + b.g * q) / o, (c.b * a + b.b * q) / o, o);
    }

    /// Con clip, la figura solo se ve dentro de la anterior (sombras y brillos).
    public Paint Box(float cx, float cy, float bw, float bh, float r, Tone fill, float line = 0, bool clip = false, float angle = 0)
    {
        float a = -angle * Mathf.Deg2Rad, co = Mathf.Cos(a), si = Mathf.Sin(a), hx = bw / 2 - r, hy = bh / 2 - r, ex = Mathf.Abs(bw / 2 * co) + Mathf.Abs(bh / 2 * si), ey = Mathf.Abs(bw / 2 * si) + Mathf.Abs(bh / 2 * co);
        Draw(cx - ex, cy - ey, cx + ex, cy + ey, (x, y) =>
        {
            x -= cx; y -= cy; float X = Mathf.Abs(x * co - y * si) - hx, Y = Mathf.Abs(x * si + y * co) - hy, ox = Mathf.Max(X, 0), oy = Mathf.Max(Y, 0);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(X, Y), 0) - r;
        }, fill, line, clip); return this;
    }
    public Paint Oval(float cx, float cy, float rx, float ry, Tone fill, float line = 0, bool clip = false)
    {
        float m = Mathf.Min(rx, ry);
        Draw(cx - rx, cy - ry, cx + rx, cy + ry, (x, y) => { float X = (x - cx) / rx, Y = (y - cy) / ry, l = Mathf.Sqrt(X * X + Y * Y); if (l < 0.001f) return -m; float gx = X / rx, gy = Y / ry; return l * (l - 1) / Mathf.Sqrt(gx * gx + gy * gy); }, fill, line, clip); return this;
    }
    static Vector2[] Pts(float[] v, bool closed, bool smooth)
    {
        int n = v.Length / 2; var p = new Vector2[n]; for (int i = 0; i < n; i++) p[i] = new Vector2(v[i * 2], v[i * 2 + 1]); if (!smooth) return p;
        var o = new List<Vector2>(); Vector2 G(int i) => closed ? p[(i + n) % n] : p[Mathf.Clamp(i, 0, n - 1)];
        for (int i = 0; i < (closed ? n : n - 1); i++) for (int k = 0; k < 7; k++)
        {
            float t = k / 7f; Vector2 a = G(i - 1), b = G(i), c = G(i + 1), d = G(i + 2); o.Add(0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t));
        }
        if (!closed) o.Add(p[n - 1]); return o.ToArray();
    }
    static float Seg(float x, float y, Vector2 a, Vector2 b) { float dx = b.x - a.x, dy = b.y - a.y, px = x - a.x, py = y - a.y, t = Mathf.Clamp01((px * dx + py * dy) / Mathf.Max(0.0001f, dx * dx + dy * dy)); px -= dx * t; py -= dy * t; return px * px + py * py; }
    public Paint Poly(Tone fill, float line, bool clip, bool smooth, params float[] xy)
    {
        Vector2[] p = Pts(xy, true, smooth); int n = p.Length;
        Draw(p.Min(q => q.x), p.Min(q => q.y), p.Max(q => q.x), p.Max(q => q.y), (x, y) =>
        {
            float d = float.MaxValue; bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++) { d = Mathf.Min(d, Seg(x, y, p[i], p[j])); if (p[i].y > y != p[j].y > y && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside; }
            return inside ? -Mathf.Sqrt(d) : Mathf.Sqrt(d);
        }, fill, line, clip); return this;
    }
    public Paint Stroke(Tone fill, float width, float line, bool clip, bool smooth, params float[] xy)
    {
        Vector2[] p = Pts(xy, false, smooth); float r = width / 2;
        Draw(p.Min(q => q.x) - r, p.Min(q => q.y) - r, p.Max(q => q.x) + r, p.Max(q => q.y) + r, (x, y) => { float d = float.MaxValue; for (int i = 1; i < p.Length; i++) d = Mathf.Min(d, Seg(x, y, p[i - 1], p[i])); return Mathf.Sqrt(d) - r; }, fill, line, clip); return this;
    }
    public Paint Glow(float cx, float cy, float r, Color c, bool clip = false)
    { Draw(cx - r, cy - r, cx + r, cy + r, (x, y) => (x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r ? -9 : 9, new Tone((u, v, x, y) => { float d = Mathf.Clamp01(1 - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r); return new Color(c.r, c.g, c.b, c.a * d * d); }), 0, clip); return this; }

    // ---- piezas comunes
    public Paint Screw(float x, float y, float r = 7) { Oval(x, y, r, r, Tone.Ball(C(0x9AA3AD)), 1.6f); return Stroke(C(0x2A2E35), r * 0.35f, 0, true, false, x - r * 0.6f, y - r * 0.5f, x + r * 0.6f, y + r * 0.5f); }
    /// Chapa con borde biselado y tornillos que llena todo el dibujo.
    public Paint Plate(Color c, float r = 18, bool screws = true)
    {
        Box(w / 2, h / 2, w - 6, h - 6, r, Mul(c, 1.35f), 3); Box(w / 2, h / 2 - 2, w - 10, h - 10, r - 2, Mul(c, 0.6f), 0, true); Box(w / 2, h / 2, w - 16, h - 16, r - 5, Tone.Metal(c), 0, true);
        if (screws) foreach (float x in new[] { 20f, w - 20 }) foreach (float y in new[] { 20f, h - 20 }) Screw(x, y);
        return this;
    }
    /// Hueco hundido: sombra arriba y luz abajo.
    public Paint Hole(float cx, float cy, float bw, float bh, float r, Color c)
    { Box(cx, cy, bw + 8, bh + 8, r + 4, Tone.V(new Color(0, 0, 0, 0.55f), new Color(1, 1, 1, 0.28f))); Box(cx, cy, bw, bh, r, Tone.V(Mul(c, 0.55f), c), 2); return Box(cx, cy + bh / 2 - 4, bw, 14, 6, new Color(0, 0, 0, 0.35f), 0, true); }
    public Paint Glass(float cx, float cy, float bw, float bh, float r) { Box(cx, cy, bw, bh, r, new Color(0.75f, 0.9f, 1, 0.10f)); return Poly(new Color(1, 1, 1, 0.13f), 0, true, false, cx - bw * 0.42f, cy - bh / 2, cx - bw * 0.22f, cy - bh / 2, cx + bw * 0.05f, cy + bh / 2, cx - bw * 0.15f, cy + bh / 2); }
    public Paint Hazard(float cx, float cy, float bw, float bh, float r, float line)
    { return Box(cx, cy, bw, bh, r, new Tone((u, v, x, y) => Mathf.Repeat(x + y, 36) < 18 ? C(0xF2B01E) : C(0x1B1B1F)), line); }

    public Texture2D Texture(bool repeat = false)
    {
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp }; var c = new Color32[px.Length];
        for (int i = 0; i < c.Length; i++) c[i] = px[i]; t.SetPixels32(c); t.Apply(); return t;
    }
}

/// Dibujos del juego. Cada uno se pinta una vez y se guarda.
public static class Art
{
    static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>(); static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
    static Color C(int rgb, float a = 1) => Paint.C(rgb, a); static Color Mul(Color c, float k) => Paint.Mul(c, k);

    public static Sprite Get(string key, float w, float h, Action<Paint> draw, float scale = 1.5f, float border = 0)
    {
        if (sprites.TryGetValue(key, out Sprite s) && s != null) return s;
        var p = new Paint(w, h, scale); draw(p); Texture2D t = p.Texture(); s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), Vector2.one / 2, 100 * scale, 0, SpriteMeshType.FullRect, Vector4.one * border * scale); s.hideFlags = HideFlags.HideAndDontSave; return sprites[key] = s;
    }
    static Texture2D Tex(string key, float w, float h, Action<Paint> draw, float scale = 1) { if (textures.TryGetValue(key, out Texture2D t) && t != null) return t; var p = new Paint(w, h, scale); draw(p); return textures[key] = p.Texture(true); }

    /// Tecla con relieve que se tiñe de cualquier color.
    public static Sprite Key => Get("tecla", 64, 64, p => { p.Box(32, 32, 58, 58, 13, Color.white * 0.62f + Color.black, 3); p.Box(32, 35, 58, 52, 13, Tone.V(Color.white, C(0xD4D4DA)), 0, true); p.Box(32, 54, 46, 5, 2.5f, new Color(1, 1, 1, 0.9f), 0, true); }, 1.5f, 20);
    public static Sprite Glow => Get("brillo", 128, 128, p => p.Glow(64, 64, 63, Color.white), 1);
    public static Sprite Frame(float w, float h) => Get($"marco{w}x{h}", w, h, p => { p.Plate(C(0x6C7683), 24); p.Box(w / 2, h / 2 - 18, w - 34, h - 84, 12, new Color(0, 0, 0, 0.16f)); }, 1);

    /// Rayas de velocidad horizontales, para las escenas de reunión y de muerte.
    public static Texture2D Streaks => Tex("rayas", 512, 360, p =>
    {
        var r = new System.Random(7); p.Box(256, 180, 520, 370, 0, C(0x0B0103));
        for (int i = 0; i < 190; i++) { float y = (float)r.NextDouble() * 360, k = 1 - Mathf.Abs(y - 180) / 180, x = (float)r.NextDouble() * 512, l = 140 + (float)r.NextDouble() * 420, t = 1 + (float)r.NextDouble() * 5 * k; Color c = Color.Lerp(C(0x3A0207), C(r.Next(6) == 0 ? 0xFF8D8D : 0xD01222), k * (float)r.NextDouble()); c.a = 0.35f + 0.6f * k; for (int q = -1; q < 2; q++) p.Box(x + q * 512, y, l, t, t / 2, new Tone((u, v, X, Y) => new Color(c.r, c.g, c.b, c.a * Mathf.Sin(u * Mathf.PI)))); }
    });
    public static Texture2D Hazard => Tex("franjas", 96, 48, p => p.Box(48, 24, 100, 52, 0, new Tone((u, v, x, y) => Mathf.Repeat(x - y, 96) < 48 ? C(0xF4DC12) : C(0x0B0A05))));
    public static Texture2D HazardPad => Tex("base_boton", 160, 160, p => { p.Hazard(80, 80, 170, 170, 0, 0); p.Box(80, 80, 112, 112, 6, Tone.Metal(C(0xAEB6BF)), 4); });
    public static Sprite Burst => Get("estallido", 200, 200, p => { float[] Star(float a, float b) => Enumerable.Range(0, 18).SelectMany(i => { float g = i * Mathf.PI / 9 + 0.1f, q = i % 2 == 0 ? a * (0.8f + 0.2f * (i % 4)) / 1.2f : b; return new[] { 100 + Mathf.Cos(g) * q, 100 + Mathf.Sin(g) * q }; }).ToArray(); p.Poly(C(0xFF7A1A), 4, false, false, Star(92, 44)); p.Poly(C(0xFFE45C), 0, false, false, Star(72, 34)); }, 1);

    public static Sprite Skull => Get("calavera", 150, 130, p =>
    {
        p.Poly(C(0xAEB4BB), 5, false, false, 60, 30, 92, 30, 62, 6); p.Oval(75, 76, 62, 46, Tone.V(C(0xC9CED4), C(0x9DA4AC)), 5); p.Box(75, 34, 34, 12, 0, C(0xA3AAB2));
        p.Box(75, 60, 34, 26, 7, Color.white, 4); p.Oval(75, 84, 31, 27, Color.white, 4); p.Box(75, 64, 28, 22, 5, Color.white);
        foreach (float x in new[] { 63f, 87f }) { p.Stroke(Paint.Ink, 5, 0, false, false, x - 6, 78, x + 6, 90); p.Stroke(Paint.Ink, 5, 0, false, false, x - 6, 90, x + 6, 78); }
        p.Poly(Paint.Ink, 0, false, false, 71, 72, 79, 72, 75, 78); foreach (float x in new[] { 67f, 75, 83 }) p.Stroke(Paint.Ink, 2.5f, 0, false, false, x, 48, x, 58);
    });
    public static Sprite Cross => Get("equis", 80, 80, p => { p.Stroke(C(0xD3121F), 15, 4, false, true, 12, 66, 38, 42, 68, 12); p.Stroke(C(0xD3121F), 15, 4, false, true, 12, 14, 42, 40, 68, 68); p.Stroke(C(0xFF5A60), 4, 0, true, true, 14, 18, 42, 44, 66, 70); p.Stroke(C(0xD3121F), 13, 0, false, true, 14, 64, 38, 42, 66, 14); });
    public static Sprite Voted => Get("voto_sello", 70, 70, p => { p.Oval(35, 35, 30, 30, Color.white, 3); p.Oval(35, 35, 30, 30, C(0xE02130)); p.Oval(35, 35, 24, 24, Color.white); p.Stroke(C(0xE02130), 8, 0, false, false, 22, 35, 32, 25, 50, 47); });

    public static Sprite Icon(string n) => Get("icono_" + n, 100, 100, p =>
    {
        Color red = C(0xD8232F), steel = C(0xC9D2DC), skin = C(0xEDF1F6);
        switch (n)
        {
            case "usar":
                p.Box(52, 14, 62, 16, 6, C(0x6E7884), 4); p.Oval(52, 26, 22, 9, red, 4); p.Box(56, 58, 44, 34, 12, skin, 4); p.Box(44, 44, 13, 36, 6, skin, 4); p.Box(40, 66, 30, 13, 6, skin, 4, false, 25); p.Box(57, 58, 38, 28, 9, skin); p.Box(62, 80, 30, 22, 5, C(0x4D8BD6), 4);
                foreach (float x in new[] { 60f, 70 }) p.Stroke(Paint.Ink, 2.5f, 0, false, false, x, 44, x, 56); break;
            case "reportar":
                p.Box(38, 30, 15, 34, 5, C(0x59636F), 4, false, -14); p.Poly(Tone.V(skin, C(0xAEB8C4)), 4, false, false, 22, 44, 22, 66, 46, 70, 82, 90, 82, 22, 46, 40); p.Box(20, 55, 18, 26, 6, red, 4); p.Oval(83, 56, 8, 34, red, 4);
                break;
            case "matar":
                p.Poly(Tone.H(Color.white, C(0x96A3B2)), 4, false, false, 88, 92, 60, 78, 34, 48, 46, 36, 78, 62); p.Poly(new Color(0.85f, 0.05f, 0.1f, 0.9f), 0, true, true, 92, 96, 66, 84, 64, 72, 74, 66, 76, 56, 94, 70); p.Box(36, 38, 34, 10, 4, C(0x5C4126), 4, false, -45); p.Box(22, 24, 12, 32, 5, C(0x7A5632), 4, false, -45); break;
            case "mapa":
                p.Poly(C(0xDCC48F), 4, false, false, 10, 22, 36, 14, 64, 24, 90, 14, 90, 78, 64, 88, 36, 78, 10, 86); p.Poly(new Color(0, 0, 0, 0.16f), 0, true, false, 36, 8, 64, 18, 64, 94, 36, 84); p.Stroke(C(0x7A5A2C), 4, 0, true, true, 18, 34, 34, 48, 50, 40, 66, 58); p.Stroke(red, 7, 0, true, false, 64, 54, 80, 70); p.Stroke(red, 7, 0, true, false, 64, 70, 80, 54); break;
            case "ventilacion":
                p.Box(50, 50, 84, 66, 8, Tone.Metal(C(0x8D98A5)), 4); p.Box(50, 50, 66, 48, 3, C(0x14171C), 3); for (int i = 0; i < 4; i++) p.Box(50, 68 - i * 12, 66, 6, 1, Tone.V(C(0xC5CDD6), C(0x717C89)), 1.5f); foreach (float x in new[] { 13f, 87 }) foreach (float y in new[] { 23f, 77 }) p.Screw(x, y, 3.5f); break;
            case "sabotaje":
                p.Oval(50, 50, 42, 42, Tone.V(C(0xFF5A4A), C(0xA80F1C)), 4); p.Poly(C(0xFFE14A), 4, false, false, 58, 84, 28, 46, 48, 46, 40, 16, 73, 56, 53, 56); break;
            case "Scientist":
                p.Box(50, 50, 80, 62, 10, C(0x39424E), 4); p.Box(50, 52, 66, 44, 4, C(0x0B2B22), 2); p.Stroke(C(0x4BFF9A), 5, 0, true, false, 14, 50, 32, 50, 40, 68, 50, 34, 58, 58, 64, 50, 88, 50); break;
            case "Shapeshifter": case "Phantom":
                { bool f = n == "Phantom"; p.Poly(f ? C(0xDDE6F7) : C(0x8C4BD8), 4, false, true, 24, 20, 22, 60, 50, 92, 78, 60, 76, 20, 64, 28, 50, 18, 36, 28); p.Box(58, 60, 38, 20, 10, C(0x8FD3F5), 4); p.Box(62, 65, 18, 5, 2, Color.white); if (!f) { p.Stroke(Color.white, 5, 3, false, true, 14, 36, 8, 52, 18, 70); p.Stroke(Color.white, 5, 3, false, true, 88, 72, 94, 50, 84, 34); } break; }
            case "GuardianAngel": p.Poly(Tone.V(C(0xBDF3FF), C(0x3FA8E0)), 4, false, false, 50, 92, 84, 78, 80, 40, 50, 10, 20, 40, 16, 78); p.Poly(new Color(1, 1, 1, 0.35f), 0, true, false, 50, 96, 50, 6, 10, 30, 10, 84); break;
            case "Tracker": p.Oval(50, 50, 40, 40, C(0x123A2A), 4); foreach (float r in new[] { 30f, 17 }) { p.Oval(50, 50, r, r, C(0x3CFF8D)); p.Oval(50, 50, r - 3, r - 3, C(0x123A2A)); } p.Poly(new Color(0.3f, 1, 0.6f, 0.45f), 0, false, false, 50, 50, 84, 72, 62, 89); p.Oval(66, 62, 6, 6, red, 2); break;
            case "Detective": p.Stroke(C(0x6A4424), 13, 4, false, false, 22, 20, 42, 42); p.Oval(59, 59, 30, 30, C(0xD9A531), 4); p.Oval(59, 59, 22, 22, Tone.V(C(0xE6F8FF), C(0x8FC7E8)), 3); p.Stroke(Color.white, 5, 0, true, true, 46, 62, 52, 72, 62, 75); break;
            default: p.Oval(50, 50, 36, 36, steel, 4); break;
        }
    }, 1.3f);

    // ---- basura y hojas
    public static readonly string[] Trash = { "banana", "lata", "papel", "manzana", "botella", "hueso", "caja", "bolsa" };
    public static Sprite Junk(string n) => Get("basura_" + n, 90, 90, p =>
    {
        switch (n)
        {
            case "banana": foreach (var q in new[] { new[] { 45f, 74, 22, 60, 8, 30, 20, 34, 40, 52 }, new[] { 45f, 74, 70, 62, 84, 32, 72, 34, 52, 52 }, new[] { 41f, 74, 36, 44, 42, 12, 54, 14, 56, 46, 50, 74 } }) p.Poly(Tone.V(C(0xFFE36B), C(0xE0A81B)), 3.5f, false, true, q); p.Box(45, 77, 10, 13, 3, C(0x6B4A16), 3); p.Oval(48, 34, 3, 6, C(0x7A5412, 0.7f)); break;
            case "lata": p.Box(45, 44, 42, 66, 7, Tone.Tube(C(0xD8202E), true), 3.5f); p.Poly(C(0xFFFFFF, 0.9f), 0, true, true, 20, 34, 40, 46, 70, 38, 70, 52, 42, 60, 20, 48); p.Oval(45, 77, 20, 6, Tone.V(C(0xE9EEF3), C(0x98A2AE)), 3); p.Oval(45, 77, 7, 2.5f, C(0x40474F)); p.Box(45, 14, 38, 6, 2, C(0xA6AFB9), 0, true); break;
            case "papel": p.Poly(Tone.V(C(0xF7F7F2), C(0xB9BCC2)), 3.5f, false, false, 14, 36, 26, 14, 52, 10, 76, 24, 80, 50, 66, 74, 40, 80, 18, 62); p.Poly(C(0xA2A7B0, 0.6f), 0, true, false, 52, 10, 46, 40, 76, 24); p.Stroke(C(0x8C919B), 2.5f, 0, true, false, 18, 62, 44, 54, 46, 40, 24, 30); p.Stroke(C(0x8C919B), 2.5f, 0, true, false, 44, 54, 66, 74); p.Stroke(C(0x8C919B), 2.5f, 0, true, false, 46, 40, 78, 48); break;
            case "manzana": p.Poly(C(0xF6E9BE), 3.5f, false, true, 28, 68, 38, 46, 28, 20, 45, 24, 62, 20, 52, 46, 62, 68, 45, 62); p.Poly(C(0xD42A2A), 3.5f, false, true, 22, 70, 45, 62, 68, 70, 60, 80, 45, 74, 30, 80); p.Poly(C(0xB92020), 3.5f, false, true, 24, 20, 45, 26, 66, 20, 58, 10, 45, 14, 32, 10); p.Stroke(C(0x5B3A1A), 5, 2, false, true, 45, 74, 50, 86); p.Oval(45, 46, 3, 5, C(0x4A2B12)); break;
            case "botella": p.Box(45, 34, 34, 54, 9, Tone.Tube(C(0x3BA86A), true), 3.5f); p.Poly(Tone.Tube(C(0x3BA86A), true), 3.5f, false, false, 29, 58, 61, 58, 52, 72, 38, 72); p.Box(45, 60, 29, 8, 2, Tone.Tube(C(0x3BA86A), true)); p.Box(45, 78, 15, 11, 3, C(0xE6E9EE), 3); p.Box(45, 34, 33, 22, 0, C(0xF2F0DF)); p.Box(45, 36, 22, 4, 1, C(0xD14A3A)); break;
            case "hueso": foreach (float x in new[] { 16f, 74 }) foreach (float y in new[] { 37f, 53 }) p.Oval(x, y, 10, 10, C(0xF3EEDC), 3.5f); p.Box(45, 45, 60, 14, 3, C(0xF3EEDC), 3.5f); p.Box(45, 45, 66, 12, 3, C(0xF3EEDC)); p.Box(45, 40, 56, 4, 2, C(0xCFC7AC)); break;
            case "caja": p.Poly(C(0xC08A4E), 3.5f, false, false, 14, 16, 62, 10, 62, 58, 14, 64); p.Poly(C(0x8F6233), 3.5f, false, false, 62, 10, 80, 24, 80, 70, 62, 58); p.Poly(C(0xDDAA6B), 3.5f, false, false, 14, 64, 62, 58, 80, 70, 34, 78); p.Poly(C(0xEBD9A8), 0, false, false, 33, 61, 43, 60, 42, 36, 33, 38); break;
            case "bolsa": p.Poly(Tone.V(C(0x4A505C), C(0x1F232B)), 3.5f, false, true, 45, 66, 22, 58, 10, 30, 22, 10, 68, 10, 80, 30, 68, 58); p.Poly(C(0x343A45), 3.5f, false, true, 45, 64, 30, 80, 44, 76, 62, 82, 54, 66); p.Stroke(C(0x7C8594), 4, 0, false, true, 24, 34, 28, 48, 38, 56); break;
            case "roca": p.Poly(Tone.V(C(0xA8937A), C(0x4E4238)), 4, false, true, 10, 44, 16, 70, 40, 82, 66, 78, 82, 54, 78, 26, 54, 9, 26, 14); foreach (var q in new[] { (34f, 56f, 11f), (60f, 40f, 8f), (38f, 28f, 6f), (62f, 64f, 5f) }) { p.Oval(q.Item1, q.Item2, q.Item3, q.Item3 * 0.85f, C(0x43382F)); p.Oval(q.Item1 + 1, q.Item2 - 2, q.Item3 * 0.8f, q.Item3 * 0.6f, C(0x6C5B4B)); } break;
            default: // hojas
                int k = n[n.Length - 1] - '0'; Color g = new[] { C(0x5FA33A), C(0xC98A22), C(0x9C5A1E), C(0x3F8A3F) }[k % 4];
                p.Poly(Tone.V(Mul(g, 1.25f), Mul(g, 0.7f)), 3, false, true, 45, 88, 26, 66, 20, 42, 45, 14, 70, 42, 64, 66); p.Poly(new Color(0, 0, 0, 0.14f), 0, true, true, 45, 92, 45, 10, 80, 30, 80, 70); p.Stroke(Mul(g, 0.45f), 3, 0, false, true, 45, 2, 45, 40, 44, 80); for (int i = 0; i < 4; i++) { float y = 28 + i * 13, r = 17 - Mathf.Abs(i - 1) * 3; p.Stroke(Mul(g, 0.5f), 1.8f, 0, true, false, 45, y, 45 - r, y + 12); p.Stroke(Mul(g, 0.5f), 1.8f, 0, true, false, 45, y, 45 + r, y + 12); } break;
        }
    });
}

/// Cable con volumen: una curva con brillo arriba, sombra abajo y contorno.
public class Cable : MaskableGraphic
{
    public Vector2 from, to; public float width = 22, pull = 90, sag = 0;
    static readonly (float at, float light, float white)[] Cut = { (-0.62f, 0, 0), (-0.5f, 0, 0), (-0.49f, 0.45f, 0), (-0.2f, 0.85f, 0), (0.08f, 1, 0.05f), (0.2f, 1, 0.55f), (0.3f, 1, 0.1f), (0.49f, 0.7f, 0), (0.5f, 0, 0), (0.62f, 0, 0) };
    public void Set(Vector2 a, Vector2 b) { from = a; to = b; SetVerticesDirty(); }
    public static Cable Make(Transform parent, Vector2 a, Vector2 b, Color c, float width = 22, float pull = 90, float sag = 0)
    { var k = Ui.Empty(parent, "Cable").gameObject.AddComponent<Cable>(); Ui.At(k, 0.5f, 0.5f, 0, 0, 10, 10); k.color = c; k.raycastTarget = false; k.width = width; k.pull = pull; k.sag = sag; k.Set(a, b); return k; }
    public Vector2 At(float t) { Vector2 p = from + new Vector2(pull, -sag), q = to - new Vector2(pull, sag); float u = 1 - t; return u * u * u * from + 3 * u * u * t * p + 3 * u * t * t * q + t * t * t * to; }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear(); const int n = 30; int m = Cut.Length;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n; Vector2 p = At(t), d = At(Mathf.Min(1, t + 0.01f)) - At(Mathf.Max(0, t - 0.01f)); d = d.sqrMagnitude < 0.0001f ? Vector2.right : d.normalized; var o = new Vector2(-d.y, d.x);
            foreach (var c in Cut) { Color k = c.light == 0 ? Paint.Ink : Color.Lerp(Paint.Mul(color, c.light), Color.white, c.white); k.a = color.a; vh.AddVert(p + o * width * c.at, k, Vector2.zero); }
            if (i > 0) for (int j = 0; j < m - 1; j++) { int a = (i - 1) * m + j, b = i * m + j; vh.AddTriangle(a, a + 1, b + 1); vh.AddTriangle(a, b + 1, b); }
        }
    }
}
