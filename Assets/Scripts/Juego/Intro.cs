using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// Presentación al abrir el juego: los dos dueños parados juntos y arriba "Jadx y Luito Corporation".
public partial class Cine
{
    static readonly Look[] Owners = { new Look { color = 0, hat = 2 }, new Look { color = 1, hat = 17 } };
    static readonly Color[] OwnerTints = { Paint.C(0xFF4650), Paint.C(0x4C8DFF) };
    public const float IntroLength = 4.2f, IntroOut = 3.3f;

    /// Palabra con cada letra suelta, centrada en x.
    static List<Text> Word(Transform p, string word, int size, float x, float y, Color tint, float gap = 0)
    {
        var l = new List<Text>(); var w = new List<float>(); float all = 0;
        foreach (char ch in word)
        {
            Text t = Ui.Label(p, ch.ToString(), size, TextAnchor.MiddleCenter, tint); t.font = Ui.Comic; t.fontStyle = FontStyle.Bold; t.horizontalOverflow = HorizontalWrapMode.Overflow; float k = t.preferredWidth + gap; w.Add(k); all += k; l.Add(t);
            foreach (float o in size > 60 ? new[] { 3f, 6f } : new[] { 2.5f }) { var e = t.gameObject.AddComponent<Outline>(); e.effectColor = Paint.Ink; e.effectDistance = new Vector2(o, -o); }
        }
        float at = x - all / 2; for (int i = 0; i < l.Count; i++) { Ui.At(l[i], 0.5f, 0.5f, at + w[i] / 2, y, w[i], size * 1.4f); at += w[i]; }
        return l;
    }
    /// La escena 3D cubre toda la pantalla, sea cual sea su forma.
    public static void Cover(RawImage view) { Ui.Fill(view.rectTransform); var f = view.gameObject.AddComponent<AspectRatioFitter>(); f.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; f.aspectRatio = 16 / 9f; }

    public static Cine Intro(Transform parent)
    {
        Cine c = Make(parent, "Presentación", 0); Image back = Ui.Box(c.r, C(0x05070F), false, "Fondo"); Ui.Fill(back.rectTransform); RectTransform all = Ui.Fill(Ui.Empty(c.r, "Todo"));
        for (int i = 0; i < 90; i++) { float z = Random.value; Image d = Ui.Dot(all, new Color(1, 1, 1, 0.2f + 0.6f * z)); d.raycastTarget = false; Ui.At(d, 0.5f, 0.5f, Random.Range(-900, 900), Random.Range(-420, 420), 2 + 3 * z, 2 + 3 * z); }
        Glow(all, C(0x3A6BFF, 0.4f), -110, 1300, 680);

        const float size = 1.5f; Stage s = Stage.Create(1920, 1080, new Vector3(0, 1.75f, -9), new Vector3(0, 1.9f, 0), 30); RawImage view = s.Show(all); Cover(view);
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -0.86f : 0.86f; s.Crew(Owners[i], new Vector3(x, 0, 0), 180, size);
            s.Part(PrimitiveType.Cylinder, null, new Vector3(x, 0.005f, 0), new Vector3(1.7f, 0.004f, 1.2f), new Color(0, 0, 0, 0.55f));
        }
        Word(all, "JADX", 96, -257, 232, OwnerTints[0], 12); Word(all, "Y", 62, -24, 224, Color.white); Word(all, "LUITO", 96, 232, 232, OwnerTints[1], 12); Word(all, "CORPORATION", 50, 0, 136, C(0xFFE27A), 16);
        Image black = Ui.Box(c.r, Color.black, false, "Negro"); Ui.Fill(black.rectTransform);

        float k = 0;
        c.tick = _ =>
        {
            k += Mathf.Min(Time.deltaTime, 0.05f); // reloj propio: si el equipo se traba al abrir, no se pierde nada
            bool press = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame || Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame; if (press && k > 0.3f && k < IntroOut) k = IntroOut;
            if (c.Once("sonido", k > 0.35f && k < IntroOut)) Sfx.Play("fanfarria", 0.7f);
            all.localScale = Vector3.one * (1 + 0.012f * k); black.color = new Color(0, 0, 0, k < IntroOut + 0.1f ? 1 - K(k, 0.1f, 0.6f) + K(k, IntroOut - 0.3f, IntroOut) : 1 - K(k, IntroOut + 0.2f, IntroLength));
            if (k > IntroOut + 0.05f && all.gameObject.activeSelf) { all.gameObject.SetActive(false); back.gameObject.SetActive(false); black.raycastTarget = false; }
            if (k >= IntroLength) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
        };
        c.tick(0); return c;
    }
}
