using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// Animación a pantalla completa. Se borra sola al terminar (o nunca, si dura 0).
public partial class Cine : MonoBehaviour
{
    public float length; public Action<float> tick; float start; public RectTransform r; readonly HashSet<string> did = new HashSet<string>();
    public float T => Time.unscaledTime - start;
    void OnEnable() => start = Time.unscaledTime;
    void Update() { if (length > 0 && T >= length) { gameObject.SetActive(false); Destroy(gameObject); return; } tick?.Invoke(T); }
    /// Ejecuta algo una sola vez al llegar a un momento.
    public bool Once(string key, bool when) => when && did.Add(key);
    public static Cine Make(Transform parent, string name, float length) { RectTransform r = Ui.Fill(Ui.Empty(parent, name)); var c = r.gameObject.AddComponent<Cine>(); c.r = r; c.length = length; return c; }

    static float K(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));
    static float Out(float k) => 1 - (1 - k) * (1 - k) * (1 - k);
    static float Pop(float k) => k >= 1 ? 1 : 1 + 2.7f * Mathf.Pow(k - 1, 3) + 1.7f * Mathf.Pow(k - 1, 2);
    static Color C(int rgb, float a = 1) => Paint.C(rgb, a);

    static RawImage Streaks(Transform p) { var i = Ui.Empty(p, "Rayas").gameObject.AddComponent<RawImage>(); i.texture = Art.Streaks; Ui.Fill(i.rectTransform); return i; }
    static void Scroll(RawImage i, float t) => i.uvRect = new Rect(t * 2.6f, 0, 1.2f, 1);
    static RawImage Stripes(Transform p, float y)
    {
        Image b = Ui.Box(p, Color.black, false, "Franja"); Ui.At(b, 0.5f, y, 0, 0, 1400, 62); var i = Ui.Empty(b.transform, "Rayas").gameObject.AddComponent<RawImage>(); i.texture = Art.Hazard; i.uvRect = new Rect(0, 0, 15, 1); Ui.At(i, 0.5f, 0.5f, 0, 0, 1400, 44); return i;
    }
    /// Franja blanca con el texto rojo que entra corriendo, frena y sale.
    static Action<float> Banner(Transform p, string text, float y, float length)
    {
        Image band = Ui.Box(p, Color.black, false, "Banda"); Ui.At(band, 0.5f, 0.5f, 0, y, 1500, 152); Image white = Ui.Box(band.transform, Color.white, false); Ui.At(white, 0.5f, 0.5f, 0, 0, 1500, 138); band.gameObject.AddComponent<RectMask2D>();
        Text t = Ui.Label(band.transform, text, 92, TextAnchor.MiddleCenter, C(0xD8101E)); t.font = Ui.Comic; t.horizontalOverflow = HorizontalWrapMode.Overflow; Ui.At(t, 0.5f, 0.5f, 0, 0, 1300, 130);
        foreach (float w in new[] { 3f, 5f }) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = C(0x3A0308); o.effectDistance = new Vector2(w, -w); o.useGraphicAlpha = false; }
        return k =>
        {
            band.rectTransform.localScale = new Vector3(1, Out(K(k, 0, 0.14f)) * (1 - K(k, length - 0.16f, length)), 1);
            t.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(1500, 26, Out(K(k, 0.08f, 0.42f))) - 18 * k - 1700 * Mathf.Pow(K(k, length - 0.5f, length - 0.1f), 2), 0);
        };
    }
    static RawImage View(Stage s, Transform p) { RawImage i = s.Show(p); Ui.At(i, 0.5f, 0.5f, 0, 0, 1280, 720); return i; }

    // ------------------------------------------------------------ reunión urgente
    public static Cine Urgent(Transform parent, Look look)
    {
        Cine c = Make(parent, "Reunión urgente", GameServer.MeetingIntro - 0.2f); RawImage bg = Streaks(c.r); Action<float> banner = Banner(c.r, "REUNIÓN URGENTE", 215, c.length);
        Stage s = Stage.Create(1280, 720, new Vector3(0, 2.5f, -6.4f), new Vector3(0, 1.4f, 0), 30); RawImage view = View(s, c.r); RawImage low = Stripes(c.r, 0);
        Color skin = Palette.Get(look.color); Tripulante crew = s.Crew(look, new Vector3(-0.35f, -0.12f, 1.1f), 172, 1.35f);
        s.Part(PrimitiveType.Cylinder, null, new Vector3(0, 0.22f, 0), new Vector3(4.3f, 0.2f, 2.5f), C(0x2B5C92)); s.Part(PrimitiveType.Cylinder, null, new Vector3(0, 0.45f, 0), new Vector3(4.5f, 0.05f, 2.7f), C(0x5FA4DC)); s.Part(PrimitiveType.Cylinder, null, new Vector3(0, 0.49f, 0), new Vector3(4.1f, 0.03f, 2.35f), C(0x82BEEC), default, false);
        Vector3 at = new Vector3(0.3f, 0.52f, -0.45f); s.Part(PrimitiveType.Cube, null, at + Vector3.up * 0.06f, new Vector3(1.15f, 0.14f, 1.15f), Color.white, new Vector3(0, 8, 0), true, Art.HazardPad);
        s.Part(PrimitiveType.Cylinder, null, at + Vector3.up * 0.16f, new Vector3(0.72f, 0.05f, 0.72f), C(0x3A4048)); Transform button = s.Part(PrimitiveType.Cylinder, null, at + Vector3.up * 0.25f, new Vector3(0.6f, 0.08f, 0.6f), C(0xF01B24));
        s.Part(PrimitiveType.Cube, null, at + new Vector3(0.1f, 0.62f, 0.72f), new Vector3(1.0f, 0.9f, 0.05f), new Color(0.75f, 0.92f, 1, 0.35f), new Vector3(14, 8, 0)); // tapa abierta
        Transform burst = s.Part(PrimitiveType.Quad, null, at + new Vector3(0, 0.45f, 0.12f), Vector3.one * 2.4f, Color.white, new Vector3(14, 0, 0), false, Art.Burst.texture, true); burst.gameObject.SetActive(false);
        Transform arm = s.Arm(null, skin, 0.3f), hand = s.Hand(null, skin, false, 2.0f); Vector3 shoulder = new Vector3(0.22f, 1.03f, 0.72f);
        c.tick = t =>
        {
            Scroll(bg, t); banner(t); low.uvRect = new Rect(-t * 1.2f, 0, 15, 1); float up = Out(K(t, 0, 0.34f)), down = Mathf.Pow(K(t, 0.4f, 0.52f), 2), hit = K(t, 0.52f, 0.95f);
            Vector3 h = Vector3.Lerp(Vector3.Lerp(new Vector3(0.6f, 1.2f, 0.2f), new Vector3(0.75f, 2.2f, 0.1f), up), at + new Vector3(0, 0.4f, 0.06f), down); hand.localPosition = h; hand.localRotation = Quaternion.Euler(Mathf.Lerp(-55, 4, down), 186, 0); Stage.Stretch(arm, shoulder, h + new Vector3(0, 0.03f, 0.16f));
            button.localPosition = at + Vector3.up * (down > 0.9f ? 0.19f : 0.25f); burst.gameObject.SetActive(t > 0.52f); float b = 2.1f * Pop(K(t, 0.52f, 0.7f)) + 0.08f * Mathf.Sin(t * 30); burst.localScale = new Vector3(b, b, 1);
            crew.transform.localRotation = Quaternion.Euler(-8 * up * (1 - down) + 9 * down, 172, 0); float shake = t > 0.52f ? (1 - hit) * 16 : 0; view.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(t * 91) * shake, Mathf.Cos(t * 77) * shake - 14);
        };
        return c;
    }

    // ------------------------------------------------------------ cadáver encontrado
    public static void Tint(GameObject corpse, Color c, bool outline)
    {
        foreach (Renderer r in corpse.GetComponentsInChildren<Renderer>()) { if (r.sharedMaterial.name.StartsWith("Jugador")) { var b = new MaterialPropertyBlock(); b.SetColor("_BaseColor", c); r.SetPropertyBlock(b); } if (outline) Stage.Outline(r, 0.03f); }
    }
    public static Cine Found(Transform parent, int color)
    {
        Cine c = Make(parent, "Cadáver encontrado", GameServer.MeetingIntro - 0.2f); RawImage bg = Streaks(c.r); Action<float> banner = Banner(c.r, "CADÁVER ENCONTRADO", 215, c.length);
        Stage s = Stage.Create(1280, 720, new Vector3(0, 2.7f, -6.4f), new Vector3(0, 0.95f, 0), 30); RawImage view = View(s, c.r); RawImage low = Stripes(c.r, 0);
        GameObject body = Instantiate(Session.I.corpsePrefab, s.transform); body.transform.localPosition = new Vector3(-0.1f, 0, 0); body.transform.localRotation = Quaternion.Euler(0, 128, 0); body.transform.localScale = Vector3.one * 1.5f; Tint(body, Palette.Get(color), true);
        Transform pool = s.Part(PrimitiveType.Cylinder, null, new Vector3(0, -0.06f, 0), new Vector3(3.2f, 0.01f, 2.2f), new Color(0, 0, 0, 0.45f));
        Image skull = Ui.Box(c.r, Color.white, false); skull.sprite = Art.Skull; Ui.At(skull, 0.5f, 0.5f, 225, -70, 210, 182); skull.rectTransform.pivot = new Vector2(0.25f, 0.05f);
        c.tick = t =>
        {
            Scroll(bg, t); banner(t); low.uvRect = new Rect(-t * 1.2f, 0, 15, 1); float k = Out(K(t, 0.05f, 0.35f)); body.transform.localPosition = new Vector3(Mathf.Lerp(-4.5f, -0.1f, k) + t * 0.04f, 0, 0); pool.localPosition = new Vector3(body.transform.localPosition.x, -0.06f, 0);
            skull.rectTransform.localScale = Vector3.one * Mathf.Max(0, Pop(K(t, 0.45f, 0.75f))); skull.rectTransform.localRotation = Quaternion.Euler(0, 0, 4 * Mathf.Sin(t * 5)); float shake = (1 - K(t, 0.3f, 0.6f)) * K(t, 0.2f, 0.3f) * 12; view.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(t * 91) * shake, Mathf.Cos(t * 77) * shake);
        };
        return c;
    }

    // ------------------------------------------------------------ muertes
    public const int Kills = 4;
    /// 0: giro de cuello, 1: pistola, 2: lengua, 3: cuchillo. Los golpes van a tiempo con los sonidos muerte_1 a muerte_4.
    public static Cine Kill(Transform parent, Look killer, Look victim, int how)
    {
        const float length = 2.5f; Cine c = Make(parent, "Muerte", length); Image shade = Ui.Box(c.r, new Color(0, 0, 0, 0.82f), false); Ui.Fill(shade.rectTransform);
        Image strip = Ui.Box(c.r, Color.black, false, "Ventana"); Ui.At(strip, 0.5f, 0.5f, 0, 0, 1500, 440); strip.gameObject.AddComponent<RectMask2D>(); RawImage bg = Streaks(strip.transform);
        Stage s = Stage.Create(1280, 720, new Vector3(0, 1.5f, -7.5f), new Vector3(0, 0.95f, 0), 29); RawImage view = View(s, strip.transform); const float size = 1.45f;
        Color skin = Palette.Get(killer.color); float ax = how == 0 ? -0.95f : how == 3 ? -1.05f : -1.75f, bx = how == 0 ? 0.1f : how == 3 ? 0.55f : 1.15f;
        Tripulante a = s.Crew(killer, new Vector3(ax, 0, how == 0 ? 0.35f : 0), 112, size), b = s.Crew(victim, new Vector3(bx, 0, 0), how == 0 ? 130 : 246, size);
        Transform arm = null, arm2 = null, hand = null, hand2 = null, tool = null, flash = null, jaw = null; Vector3 shoulder = new Vector3(ax + 0.5f, 1.0f, -0.35f);
        if (how != 2) { arm = s.Arm(null, skin, 0.25f); hand = s.Hand(null, skin, true, 1.5f); }
        if (how == 0) { arm2 = s.Arm(null, skin, 0.25f); hand2 = s.Hand(null, skin, true, 1.5f); }
        if (how == 1)
        {
            tool = s.Group(hand, new Vector3(0, 0.02f, 0.1f)); s.Part(PrimitiveType.Cube, tool, new Vector3(0, 0.12f, 0.2f), new Vector3(0.12f, 0.14f, 0.5f), C(0x2B3038)); s.Part(PrimitiveType.Cube, tool, new Vector3(0, 0.12f, 0.3f), new Vector3(0.13f, 0.06f, 0.36f), C(0x8C98A6), default, false); s.Part(PrimitiveType.Cube, tool, new Vector3(0, -0.05f, 0), new Vector3(0.11f, 0.26f, 0.13f), C(0x4A3222), new Vector3(-12, 0, 0));
            flash = s.Part(PrimitiveType.Quad, null, Vector3.zero, Vector3.one * 1.3f, Color.white, default, false, Art.Burst.texture, true); flash.gameObject.SetActive(false);
        }
        if (how == 2)
        {
            // La panza del impostor se abre como una boca y lanza la lengua.
            jaw = s.Group(a.transform, new Vector3(0, 0.63f, 0.365f)); s.Part(PrimitiveType.Cube, jaw, Vector3.zero, new Vector3(0.66f, 0.34f, 0.04f), C(0x5A0710), default, false); for (int i = 0; i < 5; i++) foreach (int q in new[] { -1, 1 }) s.Part(PrimitiveType.Cube, jaw, new Vector3(-0.26f + i * 0.13f, q * 0.15f, 0.03f), new Vector3(0.085f, 0.085f, 0.04f), C(0xFFF6DC), new Vector3(0, 0, 45), false);
            arm = s.Arm(null, C(0xE8668C), 0.2f); tool = s.Part(PrimitiveType.Cube, null, Vector3.zero, new Vector3(0.3f, 0.3f, 0.3f), C(0xF59AB4), new Vector3(45, 0, 45));
        }
        if (how == 3) { tool = s.Group(hand, new Vector3(0, 0, 0.08f)); s.Part(PrimitiveType.Cube, tool, new Vector3(0, 0, 0.12f), new Vector3(0.3f, 0.12f, 0.06f), C(0x3B2A1C)); s.Part(PrimitiveType.Cube, tool, new Vector3(0, 0.0f, 0.42f), new Vector3(0.14f, 0.035f, 0.56f), C(0xDFE8F2)); s.Part(PrimitiveType.Cube, tool, new Vector3(0, 0, 0.7f), new Vector3(0.1f, 0.033f, 0.1f), C(0xDFE8F2), new Vector3(0, 45, 0)); }

        float[] hits = how == 0 ? new[] { 0.68f } : how == 1 ? new[] { 0.56f } : how == 2 ? new[] { 0.62f } : new[] { 0.32f, 0.58f, 0.8f, 1.0f, 1.23f, 1.45f }; float fall = how == 0 ? 1.0f : how == 1 ? 1.1f : how == 2 ? 1.2f : 1.55f; float landed = fall + 0.28f;
        var rng = new System.Random(killer.color * 31 + victim.color); var drops = new List<(Transform t, float at, Vector3 v)>(); Vector3 wound = new Vector3(bx - (how == 0 ? 0 : 0.35f), how == 0 ? 1.35f : 1.0f, -0.3f);
        if (how != 0) foreach (float h in hits) for (int i = 0; i < (hits.Length > 1 ? 5 : 16); i++) { float d = 0.06f + (float)rng.NextDouble() * 0.12f; Transform q = s.Part(PrimitiveType.Sphere, null, wound, Vector3.one * d, C(0xC40A18), default, false); q.gameObject.SetActive(false); drops.Add((q, h, new Vector3(((float)rng.NextDouble() - (how == 3 ? 0.55f : 0.15f)) * 3.6f, (float)rng.NextDouble() * 3.4f, ((float)rng.NextDouble() - 0.6f) * 1.5f))); }

        c.tick = t =>
        {
            Scroll(bg, t * 1.3f); strip.rectTransform.sizeDelta = new Vector2(1500, 440 * Out(K(t, 0, 0.13f)) * (1 - Mathf.Pow(K(t, length - 0.2f, length), 2))); shade.color = new Color(0, 0, 0, 0.82f * K(t, 0, 0.1f));
            float last = hits.Where(h => h <= t).DefaultIfEmpty(-9).Max(), sting = Mathf.Clamp01(1 - (t - last) / 0.16f), down = Mathf.Pow(K(t, fall, landed), 2), thud = t > landed ? Mathf.Clamp01(1 - (t - landed) / 0.2f) : 0;
            float yaw = how == 0 ? 130 + 430 * Out(K(t, 0.62f, 0.86f)) : 246; float push = how == 1 ? 0.5f * Out(K(t, 0.56f, 0.8f)) : how == 2 ? 0.25f * Out(K(t, 0.62f, 0.7f)) : sting * 0.12f;
            b.transform.localPosition = new Vector3(bx + push - (how == 1 || how == 2 ? 0.8f * down : 0), 0.44f * size * down, 0); b.transform.localRotation = Quaternion.Euler(0, 0, -90 * down - 14 * sting) * Quaternion.Euler(0, yaw, 0);
            if (how == 0)
            {
                float reach = Out(K(t, 0.12f, 0.4f)), twist = Out(K(t, 0.6f, 0.82f)), away = K(t, 0.95f, 1.2f); Vector3 l = Vector3.Lerp(shoulder, new Vector3(bx - 0.25f + twist * 0.5f, 1.55f, -0.62f), reach * (1 - away)), r = Vector3.Lerp(shoulder + Vector3.forward * 0.9f, new Vector3(bx + 0.35f - twist * 0.6f, 1.5f, 0.6f - twist * 0.3f), reach * (1 - away));
                hand.localPosition = l; hand2.localPosition = r; hand.localRotation = Quaternion.Euler(0, 90, 40); hand2.localRotation = Quaternion.Euler(0, 90, -40); Stage.Stretch(arm, shoulder, l); Stage.Stretch(arm2, shoulder + Vector3.forward * 0.9f, r); a.transform.localRotation = Quaternion.Euler(0, 112 + 22 * twist * (1 - away), 0);
            }
            else if (how == 1)
            {
                Vector3 h = Vector3.Lerp(shoulder + new Vector3(0.1f, -0.45f, 0), new Vector3(ax + 1.3f - sting * 0.28f, 1.2f + sting * 0.16f, -0.35f), Out(K(t, 0.12f, 0.42f))); hand.localPosition = h; hand.localRotation = Quaternion.Euler(Mathf.Lerp(60, 0, Out(K(t, 0.12f, 0.42f))) - sting * 28, 90, 0); Stage.Stretch(arm, shoulder, h);
                flash.gameObject.SetActive(t > 0.56f && t < 0.7f); flash.localPosition = h + new Vector3(0.95f, 0.2f, -0.1f); a.transform.localRotation = Quaternion.Euler(-6 * sting, 112, 0);
            }
            else if (how == 2)
            {
                jaw.localScale = new Vector3(1, Mathf.Max(0.02f, Out(K(t, 0.25f, 0.45f)) * (1 - K(t, 1.1f, 1.3f))), 1); float go = Mathf.Pow(K(t, 0.52f, 0.62f), 2) * (1 - Out(K(t, 0.92f, 1.12f))); Vector3 from = new Vector3(ax + 0.5f, 0.92f, -0.2f), tip = Vector3.Lerp(from, new Vector3(bx + 0.95f, 1.0f, -0.12f), go);
                arm.gameObject.SetActive(go > 0.01f); tool.gameObject.SetActive(go > 0.01f); Stage.Stretch(arm, from, tip); tool.localPosition = tip; a.transform.localRotation = Quaternion.Euler(-12 * Out(K(t, 0.25f, 0.45f)) + 18 * go, 112, 0);
            }
            else
            {
                float next = hits.Where(h => h > t).DefaultIfEmpty(9).Min(), wind = next > 8 ? 0 : 1 - Mathf.Clamp01((next - t) / 0.2f), stab = t < last + 0.05f ? 1 : next < 8 ? (next - t < 0.07f ? 1 - (next - t) / 0.07f : 0) : Mathf.Clamp01(1 - (t - last) / 0.3f); if (wind > 0 && wind < 0.6f) stab = 0;
                Vector3 h1 = Vector3.Lerp(new Vector3(ax + 0.45f, 1.62f, -0.85f), new Vector3(bx - 0.95f, 1.12f, -0.7f), stab); hand.localPosition = h1; hand.localRotation = Quaternion.Euler(Mathf.Lerp(-35, 18, stab), 90, 0); Stage.Stretch(arm, shoulder, h1); a.transform.localRotation = Quaternion.Euler(-6 + 14 * stab, 112, 0);
            }
            foreach (var d in drops) { float q = t - d.at; d.t.gameObject.SetActive(q > 0); if (q > 0) { Vector3 p = wound + d.v * q + Vector3.down * 4.6f * q * q; p.y = Mathf.Max(0.03f, p.y); if (p.y <= 0.03f) { float g = (d.v.y + Mathf.Sqrt(d.v.y * d.v.y + 18.4f * (wound.y - 0.03f))) / 9.2f; p = wound + d.v * g + Vector3.down * 4.6f * g * g; } d.t.localPosition = p; } }
            float shake = sting * 13 + thud * 10; view.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(t * 97) * shake, Mathf.Cos(t * 83) * shake);
        };
        Sfx.Play("muerte_" + (how + 1)); return c;
    }

    // ------------------------------------------------------------ filas de personajes
    static Stage Lineup(Transform parent, List<Session.Player> l, float y, float h, Func<Session.Player, string> note, float shade, out RawImage view)
    {
        int side = l.Count / 2; float far = side * 0.4f, need = side * 0.8f + 0.95f; Vector3 eye = new Vector3(0, 1.3f, -7.5f); float fov = 2 * Mathf.Atan(Mathf.Max(1.3f / 7.5f, need / (7.5f + far) * h / 1280)) * Mathf.Rad2Deg;
        Stage s = Stage.Create(1280, (int)h, eye, new Vector3(0, 0.85f, 0), fov); view = s.Show(parent); Ui.At(view, 0.5f, 0.5f, 0, y, 1280, h);
        for (int i = 0; i < l.Count; i++)
        {
            int k = (i + 1) / 2, sign = i % 2 == 0 ? 1 : -1; Vector3 p = new Vector3(sign * k * 0.8f, 0, k * 0.4f); s.Crew(l[i].look, p, 180 - sign * Mathf.Min(k, 1) * 16 + (k == 0 ? -14 : 0), 1, Mathf.Max(0.42f, 1 - shade * k));
            s.Part(PrimitiveType.Cylinder, null, p + Vector3.down * 0.01f, new Vector3(1.05f, 0.004f, 0.8f), new Color(0, 0, 0, 0.5f));
            Vector2 v = s.Project(p + Vector3.down * 0.1f); Text t = Ui.Label(parent, l[i].name + note(l[i]), l.Count > 9 ? 13 : 17, TextAnchor.UpperCenter); Ui.At(t, 0.5f, 0.5f, (v.x - 0.5f) * 1280, y + (v.y - 0.5f) * h - 26, 150, 46); t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
        }
        return s;
    }
    static void Glow(Transform p, Color c, float y, float w, float h) { Image g = Ui.Box(p, c, false, "Resplandor"); g.sprite = Art.Glow; g.raycastTarget = false; Ui.At(g, 0.5f, 0.5f, 0, y, w, h); }

    public static Cine Reveal(Transform parent, Session s)
    {
        Cine c = Make(parent, "Papel", 0); Color tint = Roles.Tint(s.role); Glow(c.r, tint * new Color(1, 1, 1, 0.55f), -70, 1500, 560); Glow(c.r, tint * new Color(1, 1, 1, 0.5f), -235, 1250, 110);
        var l = s.players.Values.Where(p => p.connected && (!s.Impostor || p.mate)).OrderBy(p => p.id == s.myId ? -1 : p.id).ToList(); Lineup(c.r, l, -95, 470, _ => "", 0.1f, out RawImage view);
        Text t = Ui.Label(c.r, Roles.Name(s.role), 92, TextAnchor.MiddleCenter, tint); t.font = Ui.Comic; Ui.At(t, 0.5f, 0.5f, 0, 262, 1200, 120); t.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);
        string n = s.practice ? "Modo práctica: la partida no termina por número de jugadores" : s.impostorCount == 1 ? "Hay <color=#ff3b3b>1 impostor</color> entre nosotros" : $"Hay <color=#ff3b3b>{s.impostorCount} impostores</color> entre nosotros";
        Text h = Ui.Label(c.r, Roles.Hint(s.role) + "\n" + n, 24, TextAnchor.MiddleCenter); Ui.At(h, 0.5f, 0.5f, 0, 172, 1100, 70); var black = Ui.Box(c.r, Color.black, false); Ui.Fill(black.rectTransform); black.raycastTarget = false;
        c.tick = k => { black.color = new Color(0, 0, 0, 1 - K(k, 0.15f, 1.1f)); t.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.5f, 1, Out(K(k, 0.15f, 0.9f))); view.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1, Out(K(k, 0.15f, 2.5f))); };
        return c;
    }

    public static Cine End(Transform parent, Session s)
    {
        bool won = s.Impostor == s.impostorsWon; Cine c = Make(parent, "Final", 0); Color tint = won ? new Color(0.25f, 0.65f, 1) : new Color(1, 0.15f, 0.18f); Glow(c.r, tint * new Color(1, 1, 1, 0.5f), -40, 1500, 560); Glow(c.r, tint * new Color(1, 1, 1, 0.45f), -175, 1250, 110);
        string R(Session.Player p) => $"<color=#{ColorUtility.ToHtmlStringRGB(Roles.Tint(p.revealed))}>{Roles.Name(p.revealed)}</color>"; var winners = s.players.Values.Where(p => Roles.IsImpostor(p.revealed) == s.impostorsWon).OrderBy(p => p.id == s.myId ? -1 : p.id).ToList(); if (winners.Count > 0) Lineup(c.r, winners, -22, 400, p => "\n" + R(p), 0.1f, out _);
        Text t = Ui.Label(c.r, won ? "Victoria" : "Derrota", 92, TextAnchor.MiddleCenter, tint); t.font = Ui.Comic; Ui.At(t, 0.5f, 0.5f, 0, 270, 1000, 116); t.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);
        Ui.At(Ui.Label(c.r, s.endReason + (s.IsHost ? "" : "\nEl anfitrión puede volver a la sala"), 22, TextAnchor.MiddleCenter), 0.5f, 0.5f, 0, 186, 1000, 56);
        var rest = s.players.Values.Where(p => Roles.IsImpostor(p.revealed) != s.impostorsWon).OrderBy(p => p.id).ToList(); if (rest.Count > 0) Ui.At(Ui.Label(c.r, "Perdieron: " + string.Join(", ", rest.Select(p => $"{p.name} ({R(p)})")), 16, TextAnchor.MiddleCenter, new Color(0.8f, 0.83f, 0.88f)), 0.5f, 0, 0, 94, 1180, 34);
        c.tick = k => t.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.5f, 1, Out(K(k, 0, 0.5f))); return c;
    }

    // ------------------------------------------------------------ expulsión
    public static Cine Eject(Transform parent, Look? who, string text, string second)
    {
        Cine c = Make(parent, "Expulsión", 0); var stars = new List<(RectTransform r, float v)>(); for (int i = 0; i < 110; i++) { float z = UnityEngine.Random.value; Image d = Ui.Dot(c.r, new Color(1, 1, 1, 0.25f + 0.7f * z)); d.raycastTarget = false; stars.Add((Ui.At(d, 0.5f, 0.5f, UnityEngine.Random.Range(-660, 660), UnityEngine.Random.Range(-360, 360), 2 + 4 * z, 2 + 4 * z), 10 + 60 * z)); }
        Tripulante crew = null; if (who != null) { Stage s = Stage.Create(1280, 720, new Vector3(0, 0, -9), Vector3.zero, 32); View(s, c.r); crew = s.Crew(who.Value, new Vector3(-9, 0, 0), 150, 1.15f); crew.Pose(0.4f, 0.8f); }
        Text t = Ui.Label(c.r, "", 38, TextAnchor.MiddleCenter), u = Ui.Label(c.r, "", 25, TextAnchor.MiddleCenter, new Color(0.85f, 0.88f, 0.95f)); Ui.At(t, 0.5f, 0.5f, 0, -50, 1200, 60); Ui.At(u, 0.5f, 0.5f, 0, -106, 1100, 44); int shown = 0;
        foreach (Text q in new[] { t, u }) q.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
        c.tick = k =>
        {
            foreach (var d in stars) { Vector2 p = d.r.anchoredPosition; p.x -= d.v * Time.unscaledDeltaTime; if (p.x < -660) p.x = 660; d.r.anchoredPosition = p; }
            if (crew != null) { Quaternion q = Quaternion.Euler(0, 0, -115 * k) * Quaternion.Euler(0, 150, 0); crew.transform.localRotation = q; crew.transform.localPosition = new Vector3(Mathf.Lerp(-6.2f, 6.6f, k / 4.4f), 1.25f, 0) - q * new Vector3(0, 0.8f, 0); }
            int n = Mathf.Clamp((int)((k - 0.7f) * 26), 0, text.Length); if (n != shown) { if (n > 0 && text[n - 1] != ' ') Sfx.Play("tecla", 0.55f); shown = n; t.text = text.Substring(0, n); } u.text = k > 1 + text.Length / 26f ? second : "";
        };
        return c;
    }
}
