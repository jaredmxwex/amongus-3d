using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Base de los minijuegos: un panel de 640 x 420 con el origen en el centro.
public abstract class Minigame : MonoBehaviour
{
    public RectTransform area; public int station; public Action done; public bool Finished { get; private set; }
    protected Text info; float closeAt = -1;
    public virtual string Title => "";
    protected abstract void Build();
    protected virtual void Tick() { }
    /// Resuelve el minijuego con clics simulados (solo para pruebas).
    public abstract IEnumerator Solve();

    void Awake() { area = (RectTransform)transform; info = Ui.Label(area, "", 19, TextAnchor.MiddleCenter); info.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f); Ui.At(info, 0.5f, 0, 0, 6, 620, 34); }
    public void Begin() { Build(); info.transform.SetAsLastSibling(); }
    void Update() { if (!Finished) Tick(); else if (closeAt >= 0 && Time.unscaledTime > closeAt) { closeAt = -1; done?.Invoke(); } }
    protected void Finish(string text = "¡Tarea completada!") { if (Finished) return; Finished = true; if (text != "") Sfx.Play("tarea", 0.7f); info.text = text; info.color = new Color(0.4f, 1, 0.5f); closeAt = Time.unscaledTime + 0.7f; }

    protected Image Box(float x, float y, float w, float h, Color c, bool round = true, Transform parent = null) { Image i = Ui.Box(parent != null ? parent : area, c, round); Ui.At(i, 0.5f, 0.5f, x, y, w, h); return i; }
    protected Image Dot(float x, float y, float d, Color c, Transform parent = null) { Image i = Ui.Dot(parent != null ? parent : area, c); Ui.At(i, 0.5f, 0.5f, x, y, d, d); return i; }
    protected Button Btn(string t, float x, float y, float w, float h, Action a, Color? c = null, int size = 18) { Button b = Ui.Button(area, t, a, c, size); b.image.sprite = Art.Key; b.image.type = Image.Type.Sliced; b.GetComponentInChildren<Text>().gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f); Ui.At(b, 0.5f, 0.5f, x, y, w, h); return b; }
    protected Text Txt(string t, float x, float y, float w, float h, int size = 18, Color? c = null) { Text l = Ui.Label(area, t, size, TextAnchor.MiddleCenter, c); l.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f); Ui.At(l, 0.5f, 0.5f, x, y, w, h); return l; }
    protected static Color P(int rgb, float a = 1) => Paint.C(rgb, a);
    protected static Look MyLook => Session.I != null && Session.I.Me != null ? Session.I.Me.look : default;
    /// Dibujo detallado; solo recibe clics si hit es verdadero.
    protected Image Pic(Sprite s, float x, float y, float w, float h, Transform parent = null, bool hit = false) { Image i = Ui.Box(parent != null ? parent : area, Color.white, false, "Dibujo"); i.sprite = s; i.raycastTarget = hit; Ui.At(i, 0.5f, 0.5f, x, y, w, h); return i; }
    protected Image Pic(string key, float x, float y, float w, float h, Action<Paint> draw, Transform parent = null, bool hit = false) => Pic(Art.Get("mini_" + key, w, h, draw), x, y, w, h, parent, hit);
    /// Fondo de todo el panel; en el dibujo, el origen es la esquina inferior izquierda.
    protected void Back(string key, Action<Paint> draw) => Pic(Art.Get("fondo_" + key, 640, 420, draw, 1), 0, 0, 640, 420);
    /// Líquido que sube: su altura visible es la del recorte.
    protected RectTransform Fluid(string key, float x, float y, float w, float h, Action<Paint> draw, out Image img)
    { RectTransform r = Ui.At(Ui.Empty(area, "Líquido"), 0.5f, 0.5f, x, y, w, h); r.pivot = new Vector2(0.5f, 0); r.anchoredPosition = new Vector2(x, y - h / 2); r.gameObject.AddComponent<RectMask2D>(); img = Pic(key, 0, 0, w, h, draw, r); Ui.At(img, 0.5f, 0, 0, 0, w, h); return r; }
    /// Destello que se apaga solo.
    protected void Flash(Vector2 at, Color c, float size) { Image i = Pic(Art.Glow, at.x, at.y, size, size); i.color = c; StartCoroutine(Fade(i)); }
    static IEnumerator Fade(Image i) { for (float t = 0; t < 0.45f; t += Time.unscaledDeltaTime) { if (i == null) yield break; Color c = i.color; c.a = 1 - t / 0.45f; i.color = c; yield return null; } if (i != null) Destroy(i.gameObject); }
    protected static Image Line(Image i, Vector2 a, Vector2 b, float w)
    {
        i.rectTransform.anchoredPosition = (a + b) / 2; i.rectTransform.sizeDelta = new Vector2(Vector2.Distance(a, b), w);
        i.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg); return i;
    }
    protected static int[] Shuffle(int n) => Enumerable.Range(0, n).OrderBy(_ => UnityEngine.Random.value).ToArray();
    protected static float Rnd(float a, float b) => UnityEngine.Random.Range(a, b);

    // ---- clics simulados
    PointerEventData Ev(Vector2 p) => new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(p)), button = PointerEventData.InputButton.Left };
    protected void Click(Component c) => ExecuteEvents.Execute(c.gameObject, Ev(Vector2.zero), ExecuteEvents.pointerClickHandler);
    protected void Down(Component c, Vector2 p) => ExecuteEvents.Execute(c.gameObject, Ev(p), ExecuteEvents.pointerDownHandler);
    protected void Move(Component c, Vector2 p) => ExecuteEvents.Execute(c.gameObject, Ev(p), ExecuteEvents.dragHandler);
    protected void Up(Component c, Vector2 p) => ExecuteEvents.Execute(c.gameObject, Ev(p), ExecuteEvents.pointerUpHandler);

    static Type For(Mini m)
    {
        switch (m)
        {
            case Mini.Wiring: return typeof(WiringGame);
            case Mini.SwipeCard: return typeof(CardGame);
            case Mini.Download: case Mini.Upload: return typeof(DataGame);
            case Mini.Garbage: return typeof(LeverGame);
            case Mini.DivertPower: return typeof(DivertGame);
            case Mini.AcceptPower: return typeof(AcceptGame);
            case Mini.Calibrate: return typeof(CalibrateGame);
            case Mini.Align: return typeof(AlignGame);
            case Mini.FuelFill: case Mini.FuelEngine: return typeof(FuelGame);
            case Mini.Sample: return typeof(SampleGame);
            case Mini.Scan: return typeof(ScanGame);
            case Mini.Chart: return typeof(ChartGame);
            case Mini.Steering: return typeof(SteeringGame);
            case Mini.Filter: return typeof(FilterGame);
            case Mini.StartReactor: return typeof(SimonGame);
            case Mini.Manifolds: return typeof(ManifoldGame);
            case Mini.Shields: return typeof(ShieldGame);
            case Mini.Asteroids: return typeof(AsteroidGame);
            case Mini.Emergency: return typeof(EmergencyGame);
            case Mini.FixLights: return typeof(LightsGame);
            case Mini.FixReactor: return typeof(HandGame);
            case Mini.FixOxygen: return typeof(KeypadGame);
            default: return typeof(CommsGame);
        }
    }

    public static Minigame Create(Mini m, RectTransform area, int station, Action done)
    {
        var g = (Minigame)area.gameObject.AddComponent(For(m)); g.area = area; g.station = station; g.done = done; g.Begin(); return g;
    }
}

public class WiringGame : Minigame
{
    public override string Title => "Arreglar cables";
    static readonly Color[] C = { P(0xE02626), P(0x2A52F0), P(0xFFE21F), P(0xE83FE0) };
    int[] right; readonly Cable[] lines = new Cable[4]; readonly Image[] starts = new Image[4], tips = new Image[4]; readonly bool[] ok = new bool[4];
    static Vector2 L(int i) => new Vector2(-235, 130 - i * 80);
    static Vector2 R(int i) => new Vector2(235, 130 - i * 80);
    static void Tip(Paint p) { p.Box(14, 11, 26, 13, 3, Tone.V(P(0xFFC58A), P(0x8F4C1C)), 2); for (int i = 0; i < 3; i++) p.Box(14, 6.5f + i * 4.2f, 25, 1.1f, 0, P(0x6B3510), 0, true); }
    protected override void Build()
    {
        Back("cables", p =>
        {
            p.Hole(320, 230, 600, 340, 12, P(0x2B3038)); for (int i = 0; i < 11; i++) p.Box(80 + i * 48, 230, 3, 336, 0, new Color(0, 0, 0, 0.16f));
            foreach (float x in new[] { 42f, 598 }) { p.Box(x, 230, 46, 330, 6, Tone.Metal(P(0x68727F)), 3); for (int i = 0; i < 4; i++) { p.Box(x, 340 - i * 80, 40, 44, 5, Tone.V(P(0x1A1D23), P(0x3D444E)), 2.5f); p.Screw(x, 300 - i * 80, 5); } }
            p.Hazard(320, 74, 120, 16, 3, 2); p.Poly(P(0xFFD21F), 3, false, false, 292, 366, 348, 366, 320, 396); p.Poly(Paint.Ink, 0, false, false, 324, 392, 312, 379, 320, 379, 316, 369, 329, 382, 321, 382);
        });
        info.text = "Arrastra cada cable hasta el de su mismo color"; right = Shuffle(4);
        for (int i = 0; i < 4; i++)
        {
            int k = i; Cable.Make(area, new Vector2(-300, L(i).y), L(i), C[i], 24, 20); Cable.Make(area, new Vector2(300, R(i).y), R(i) + Vector2.right * 14, C[right[i]], 24, -20); Pic("punta", R(i).x + 4, R(i).y, 28, 22, Tip);
        }
        for (int i = 0; i < 4; i++)
        {
            int k = i; lines[i] = Cable.Make(area, L(i), L(i) + Vector2.right * 26, C[i], 24, 10); tips[i] = Pic("punta", 0, 0, 28, 22, Tip); End(i, L(i) + Vector2.right * 26);
            starts[i] = Box(L(i).x + 18, L(i).y, 84, 54, Color.clear, false);
            Drag.On(starts[i], area, _ => { if (!ok[k]) Sfx.Play("interruptor", 0.4f); }, p => { if (!ok[k]) End(k, p); }, p =>
            {
                if (ok[k]) return;
                int j = Array.IndexOf(right, k);
                if (Vector2.Distance(p, R(j)) < 45) { ok[k] = true; End(k, R(j) - Vector2.right * 6); Sfx.Play("chispa", 0.7f); Flash(R(j), C[k], 130); if (ok.All(x => x)) Finish(); }
                else End(k, L(k) + Vector2.right * 26);
            });
        }
    }
    void End(int i, Vector2 p) { float d = Vector2.Distance(p, L(i)); lines[i].pull = Mathf.Clamp(d * 0.42f, 6, 150); lines[i].Set(L(i), p); tips[i].rectTransform.anchoredPosition = p + Vector2.right * 8; }
    public override IEnumerator Solve()
    {
        for (int i = 0; i < 4; i++) { Vector2 t = R(Array.IndexOf(right, i)); Down(starts[i], L(i)); Move(starts[i], t); yield return null; Up(starts[i], t); }
    }
}

public class CardGame : Minigame
{
    public override string Title => "Pasar la tarjeta";
    Image card, red, green; float start = -1, offset; Text screen;
    protected override void Build()
    {
        info.text = "Desliza la tarjeta a la derecha, ni muy rápido ni muy lento";
        Pic("lector_atras", 0, 40, 620, 60, p => p.Box(310, 30, 610, 52, 8, Tone.V(P(0x0C0E12), P(0x262B33)), 3));
        card = Pic("tarjeta", -220, -70, 170, 108, p =>
        {
            p.Box(85, 54, 164, 102, 10, Tone.V(P(0xF4F8FC), P(0xC3CFDB)), 3); p.Box(85, 92, 164, 20, 4, P(0x2D7FC1), 0, true); p.Box(42, 42, 56, 64, 5, P(0x9FB4C6), 2.5f); p.Box(115, 64, 70, 8, 2, P(0x5C6B7A)); p.Box(107, 48, 54, 6, 2, P(0x8C9AA8)); p.Box(112, 35, 64, 6, 2, P(0x8C9AA8)); for (int i = 0; i < 14; i++) p.Box(82 + i * 5, 16, i % 3 == 0 ? 3 : 1.6f, 14, 0, P(0x20262D));
        }, null, true); Ui.At(Ui.Bust(card.transform, MyLook), 0, 0.5f, 10, -11, 66, 54);
        Pic("lector", 0, 120, 620, 120, p => { p.Box(310, 60, 610, 112, 14, Tone.Metal(P(0x7C8794)), 4); p.Box(310, 10, 606, 12, 4, P(0x39414B), 0, true); p.Hole(230, 66, 360, 48, 6, P(0x0E2A18)); p.Box(520, 24, 150, 8, 3, P(0x2B3139)); p.Poly(P(0x2B3139), 0, false, false, 590, 36, 590, 12, 608, 24); }); screen = Txt("INSERTE LA TARJETA", -80, 126, 340, 40, 21, P(0x57FF8B)); screen.alignment = TextAnchor.MiddleLeft;
        red = Dot(190, 126, 34, P(0x4A1216)); green = Dot(240, 126, 34, P(0x123A1E));
        Pic("cartera", -220, -135, 230, 84, p => { p.Box(115, 42, 222, 76, 12, Tone.V(P(0x8A5A34), P(0x54331A)), 3.5f); p.Box(115, 66, 206, 4, 2, P(0x3B220F)); for (int i = 0; i < 15; i++) p.Box(16 + i * 14, 12, 8, 2, 1, P(0xC99A66)); p.Box(190, 40, 30, 24, 6, P(0xC9A13A), 2.5f); });
        Drag.On(card, area, p => { offset = card.rectTransform.anchoredPosition.x - p.x; start = -1; }, p =>
        {
            if (Finished) return;
            float x = Mathf.Clamp(p.x + offset, -220, 220); card.rectTransform.anchoredPosition = new Vector2(x, 24);
            if (start < 0 && x > -190) start = Time.unscaledTime;
        }, p =>
        {
            if (Finished) return;
            float x = card.rectTransform.anchoredPosition.x, t = Time.unscaledTime - start; card.rectTransform.anchoredPosition = new Vector2(-220, -70); string bad = "";
            if (start < 0 || x < 200) bad = "LECTURA INCOMPLETA";
            else if (t < 0.35f) bad = "MUY RÁPIDO. OTRA VEZ";
            else if (t > 1.6f) bad = "MUY LENTO. OTRA VEZ";
            else { screen.text = "ACEPTADA. GRACIAS"; green.color = P(0x3CFF6E); red.color = P(0x4A1216); Finish(); return; }
            screen.text = bad; red.color = P(0xFF3030); Sfx.Play("error", 0.6f);
        });
    }
    public override IEnumerator Solve()
    {
        Vector2 a = new Vector2(-220, -70); Down(card, a); float t = Time.unscaledTime;
        while (Time.unscaledTime - t < 0.8f) { Move(card, a + Vector2.right * 440 * (Time.unscaledTime - t) / 0.8f); yield return null; }
        Move(card, a + Vector2.right * 440); Up(card, a + Vector2.right * 440);
    }
}

public class DataGame : Minigame
{
    bool Upload => SkeldMap.Stations[station].mini == Mini.Upload;
    public override string Title => Upload ? "Subir datos" : "Descargar datos";
    Button go; RectTransform bar; Runner runner; Text time; readonly Image[] flaps = new Image[2]; float start = -1;
    static void Folder(Paint p, bool front)
    {
        if (!front) { p.Box(44, 92, 70, 26, 6, P(0xC88F22), 3); p.Box(75, 56, 140, 92, 8, Tone.V(P(0xDDA530), P(0xB57A18)), 3); p.Box(75, 66, 118, 76, 3, Color.white, 2); for (int i = 0; i < 5; i++) p.Box(70, 92 - i * 11, 88, 4, 1, P(0xAEBCCB)); }
        else p.Poly(Tone.V(P(0xFFD768), P(0xE0A62C)), 3, false, false, 5, 6, 145, 6, 145, 74, 5, 74);
    }
    protected override void Build()
    {
        Back("datos", p => { p.Hole(320, 258, 610, 280, 14, P(0x123048)); for (int i = 0; i < 9; i++) p.Box(320, 146 + i * 28, 600, 1.5f, 0, P(0x2E6C94, 0.35f)); for (int i = 0; i < 20; i++) p.Box(40 + i * 30, 258, 1.5f, 272, 0, P(0x2E6C94, 0.35f)); p.Box(320, 176, 600, 5, 2, P(0x5FC6F0, 0.7f)); });
        for (int i = 0; i < 2; i++) { float x = i == 0 ? -225 : 225; Pic("carpeta_atras", x, 22, 150, 110, p => Folder(p, false)); }
        if (Stage.CanDraw) runner = Runner.Make(area, MyLook, 0, 25, 420, 160);
        for (int i = 0; i < 2; i++) { float x = i == 0 ? -225 : 225; flaps[i] = Pic("carpeta_frente", x, 4, 150, 80, p => Folder(p, true)); flaps[i].rectTransform.pivot = new Vector2(0.5f, 0); flaps[i].rectTransform.anchoredPosition = new Vector2(x, -35); }
        Txt(Upload ? "Mi tableta" : SkeldMap.Stations[station].room, -225, 112, 170, 30, 18); Txt(Upload ? "Central" : "Mi tableta", 225, 112, 170, 30, 18); time = Txt("", 0, 150, 560, 26, 16, P(0x9FE3FF));
        Pic("progreso", 0, -95, 520, 34, p => p.Hole(260, 17, 508, 22, 6, P(0x0C1418))); Image b = Pic("progreso_verde", -252, -95, 504, 18, p => p.Box(252, 9, 520, 18, 0, new Tone((u, v, x, y) => Color.Lerp(P(0x1F9E3F), P(0x7CF58D), v * 0.8f + (Mathf.Repeat(x + y, 26) < 13 ? 0.2f : 0)))));
        bar = b.rectTransform; b.type = Image.Type.Filled; b.fillMethod = Image.FillMethod.Horizontal; b.fillAmount = 0; bar.pivot = new Vector2(0, 0.5f); go = Btn(Upload ? "Subir" : "Descargar", 0, -145, 200, 46, () => { start = Time.unscaledTime; go.gameObject.SetActive(false); });
    }
    protected override void Tick()
    {
        float t = start < 0 ? 0 : (Time.unscaledTime - start) / 8; if (runner != null) runner.run = start >= 0; for (int i = 0; i < 2; i++) flaps[i].rectTransform.localScale = new Vector3(1, Mathf.MoveTowards(flaps[i].rectTransform.localScale.y, start >= 0 ? 0.55f : 1, Time.unscaledDeltaTime * 3), 1);
        if (start < 0) return;
        bar.GetComponent<Image>().fillAmount = t; info.text = $"{Mathf.Clamp(Mathf.FloorToInt(t * 100), 0, 100)} %"; time.text = "Tiempo estimado: " + (t < 0.18f ? "9 h 41 min 12 s" : t < 0.35f ? "47 min 3 s" : $"{Mathf.CeilToInt(8 * (1 - t))} s");
        if (t >= 1) { time.text = "Completado"; if (runner != null) runner.run = false; Finish(); }
    }
    public override IEnumerator Solve() { Click(go); while (!Finished) yield return null; }
}

public class LeverGame : Minigame
{
    bool Leaves => SkeldMap.Stations[station].room == "Oxígeno";
    public override string Title => Leaves ? "Vaciar el conducto" : "Vaciar la basura";
    class Piece { public RectTransform r; public Vector2 v; public float spin, wait; }
    Image lever; RectTransform bin, armPic; readonly RectTransform[] hatch = new RectTransform[2]; readonly List<Piece> junk = new List<Piece>(); float held, open; bool pulled; const float Top = 120, Low = -80;
    protected override void Build()
    {
        info.text = "Baja la palanca y mantenla abajo"; Back("basurero", p => { p.Hole(230, 235, 360, 330, 16, P(0x1B1E24)); p.Hole(530, 235, 60, 290, 14, P(0x15181D)); p.Hazard(530, 64, 130, 18, 4, 2.5f); });
        bin = Box(-90, 25, 344, 314, Color.white, false).rectTransform; bin.GetComponent<Image>().sprite = Art.Get("tolva", 344, 314, p => { p.Box(172, 157, 350, 320, 0, Tone.V(P(0x515B66), P(0x1D2127))); for (int i = 0; i < 6; i++) p.Box(172, 30 + i * 52, 344, 3, 0, new Color(0, 0, 0, 0.3f)); p.Box(172, 10, 344, 20, 0, P(0x060708)); }, 1); bin.gameObject.AddComponent<RectMask2D>();
        for (int i = 0; i < 2; i++) { hatch[i] = Pic("compuerta", i == 0 ? -172 : 172, -138, 172, 20, p => { p.Hazard(86, 10, 168, 15, 2, 2.5f); }, bin).rectTransform; hatch[i].pivot = new Vector2(i == 0 ? 0 : 1, 0.5f); hatch[i].anchoredPosition = new Vector2(i == 0 ? -172 : 172, -138); }
        for (int i = 0; i < 26; i++)
        {
            string n = Leaves && i % 6 != 0 ? "hoja" + i % 4 : Art.Trash[i % Art.Trash.Length]; float d = Rnd(66, 88); int row = i / 6; Image j = Pic(Art.Junk(n), Mathf.Clamp(-132 + i % 6 * 53 + Rnd(-16, 16), -134, 134), -100 + row * 42 + Rnd(-8, 8), d, d, bin);
            j.rectTransform.localRotation = Quaternion.Euler(0, 0, Rnd(0, 360)); junk.Add(new Piece { r = j.rectTransform, spin = Rnd(-260, 260), wait = row * 0.1f + Rnd(0, 0.15f) });
        }
        Pic("vidrio", -90, 25, 344, 314, p => p.Glass(172, 157, 344, 314, 6)); armPic = Pic("barra_palanca", 210, 20, 16, 100, p => p.Box(8, 50, 12, 96, 5, Tone.Tube(P(0xB7C1CC), true), 2)).rectTransform;
        lever = Pic("mango", 210, Top, 112, 46, p => { p.Box(56, 23, 106, 38, 17, Tone.V(P(0xFF5B55), P(0xA5121C)), 3.5f); p.Box(50, 32, 74, 6, 3, new Color(1, 1, 1, 0.4f)); for (int i = 0; i < 5; i++) p.Box(36 + i * 10, 18, 3, 16, 1, new Color(0, 0, 0, 0.25f)); }, null, true);
        Drag.On(lever, area, null, p => Set(p.y), p => { if (!Finished) { Set(Top); held = 0; } }); Set(Top);
    }
    void Set(float y) { if (Finished) return; y = Mathf.Clamp(y, Low, Top); lever.rectTransform.anchoredPosition = new Vector2(210, y); armPic.anchoredPosition = new Vector2(210, (y + 20) / 2); armPic.sizeDelta = new Vector2(16, Mathf.Abs(y - 20) + 14); bool was = pulled; pulled = y < -60; if (pulled && !was) Sfx.Play("basura"); }
    protected override void Tick()
    {
        open = Mathf.MoveTowards(open, pulled ? 1 : 0, Time.unscaledDeltaTime * 6); hatch[0].localRotation = Quaternion.Euler(0, 0, -82 * open); hatch[1].localRotation = Quaternion.Euler(0, 0, 82 * open); bin.anchoredPosition = new Vector2(-90, 25) + (pulled ? UnityEngine.Random.insideUnitCircle * 2.5f : Vector2.zero);
        if (!pulled) return;
        held += Time.unscaledDeltaTime;
        foreach (Piece j in junk)
        {
            if (held < j.wait + 0.1f) continue; j.v += Vector2.down * 1500 * Time.unscaledDeltaTime; Vector2 q = j.r.anchoredPosition + j.v * Time.unscaledDeltaTime; if (Mathf.Abs(q.x) > 140) q.x = Mathf.MoveTowards(q.x, 0, 4);
            j.r.anchoredPosition = q; j.r.Rotate(0, 0, j.spin * Time.unscaledDeltaTime);
        }
        if (held > 1.8f) Finish();
    }
    public override IEnumerator Solve() { Down(lever, new Vector2(210, Top)); Move(lever, new Vector2(210, Low)); while (!Finished) yield return null; Up(lever, new Vector2(210, Low)); }
}

public class DivertGame : Minigame
{
    public override string Title => "Desviar energía";
    static readonly string[] Dest = { "Motor superior", "Motor inferior", "Armas", "Escudos", "Navegación", "Comunicaciones", "Oxígeno", "Seguridad" }, Short = { "MOTOR\nSUP.", "MOTOR\nINF.", "ARMAS", "ESCUDOS", "NAVEG.", "COMUNIC.", "OXÍGENO", "SEGUR." };
    Image knob, lamp; float x;
    protected override void Build()
    {
        string dest = "";
        if (Session.I != null) { int t = GameWorld.TaskAt(station, Session.I); if (t >= 0 && Session.I.tasks[t].route.Length > 1) dest = SkeldMap.Stations[Session.I.tasks[t].route[1]].room; }
        info.text = dest == "" ? "Sube el control encendido" : "Sube el control encendido: energía para " + dest;
        int lit = Array.IndexOf(Dest, dest); if (lit < 0) lit = UnityEngine.Random.Range(0, 8);
        Back("energia", p => { p.Box(320, 232, 610, 350, 12, Tone.Metal(P(0x59636F)), 3); for (int i = 0; i < 8; i++) { float q = 75 + i * 70; p.Hole(q, 238, 14, 236, 7, P(0x111317)); for (int k = 0; k < 9; k++) p.Box(q + 21, 135 + k * 26, k % 4 == 0 ? 14 : 8, 2.5f, 1, P(0x222831)); } });
        for (int i = 0; i < 8; i++)
        {
            float px = -245 + i * 70; Txt(Short[i], px, -108, 72, 36, 11); Image l = Dot(px, 168, 18, i == lit ? P(0xFFD83B) : P(0x3A2A12)); if (i == lit) lamp = l;
            Image k = Pic(i == lit ? "perilla_on" : "perilla_off", px, i == lit ? -70 : -30, 56, 34, p => { Color c = i == lit ? P(0xFFC21F) : P(0x808C99); p.Box(28, 17, 50, 28, 6, Tone.V(c, Paint.Mul(c, 0.55f)), 3); p.Box(28, 17, 44, 4, 2, i == lit ? P(0xFFF4B0) : P(0xD4DCE4)); }, null, i == lit); if (i == lit) { knob = k; x = px; }
        }
        Drag.On(knob, area, null, p =>
        {
            if (Finished) return;
            float y = Mathf.Clamp(p.y, -70, 125); knob.rectTransform.anchoredPosition = new Vector2(x, y); if (y > 118) { Flash(new Vector2(x, 130), P(0xFFE45C), 220); Sfx.Play("chispa"); Finish("Energía desviada"); }
        });
    }
    protected override void Tick() => lamp.color = Color.Lerp(P(0x8A6A10), P(0xFFE45C), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6));
    public override IEnumerator Solve() { Down(knob, new Vector2(x, -70)); yield return null; Move(knob, new Vector2(x, 130)); Up(knob, new Vector2(x, 130)); }
}

public class AcceptGame : Minigame
{
    public override string Title => "Recibir energía";
    Button fuse; readonly Cable[] exits = new Cable[3]; bool on;
    protected override void Build()
    {
        info.text = "Gira el interruptor"; Back("recibir", p => { p.Hole(320, 238, 600, 320, 12, P(0x2A2F37)); p.Box(320, 238, 236, 236, 20, Tone.Metal(P(0x667180)), 3); foreach (float a in new[] { 220f, 420 }) foreach (float b in new[] { 138f, 338 }) p.Screw(a, b); });
        Cable.Make(area, new Vector2(-300, 30), new Vector2(-84, 28), P(0xFFD52E), 26, 60, 18); for (int i = 0; i < 3; i++) exits[i] = Cable.Make(area, new Vector2(84, 28), new Vector2(300, 118 - i * 90), P(0x5A5230), 22, 90);
        Pic("disco", 0, 28, 180, 180, p => { p.Oval(90, 90, 86, 86, Tone.V(P(0xC6CFD8), P(0x4F5965)), 4); p.Oval(90, 90, 70, 70, Tone.V(P(0x3A424C), P(0x6E7A87)), 2.5f); for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6; p.Oval(90 + Mathf.Cos(a) * 78, 90 + Mathf.Sin(a) * 78, 2.5f, 2.5f, P(0x20252B)); } });
        fuse = Btn("", 0, 28, 34, 140, () =>
        {
            if (on) return;
            on = true; fuse.transform.localRotation = Quaternion.Euler(0, 0, 90); foreach (Cable c in exits) c.color = P(0xFFD52E); Flash(new Vector2(0, 28), P(0xFFE45C), 300); Sfx.Play("chispa"); Finish("Energía recibida");
        }, Color.white);
        fuse.image.sprite = Art.Get("fusible", 34, 140, p => { p.Box(17, 70, 30, 134, 8, Tone.Tube(P(0xE5B32B), true), 3); p.Box(17, 70, 22, 74, 4, P(0xFFF0B0)); p.Stroke(P(0xC9740E), 3, 0, false, true, 17, 36, 11, 52, 23, 66, 11, 82, 17, 104); }); fuse.image.type = Image.Type.Simple;
        // La zona de clic es todo el círculo, para que sea fácil acertar.
        fuse.image.raycastPadding = new Vector4(-72, -10, -72, -10);
    }
    public override IEnumerator Solve() { yield return null; Click(fuse); }
}

public class CalibrateGame : Minigame
{
    public override string Title => "Calibrar el distribuidor";
    readonly RectTransform[] dial = new RectTransform[3]; readonly Image[] lamp = new Image[3]; readonly Button[] btn = new Button[3]; readonly float[] angle = { 40, 200, 300 }; int stage;
    static readonly Color[] C = { P(0xFFD52E), P(0x4D7DFF), P(0x62E8FF) };
    protected override void Build()
    {
        info.text = "Pulsa cuando la muesca blanca llegue a la derecha"; Back("calibrar", p => { for (int i = 0; i < 3; i++) { float y = 335 - i * 105; p.Hole(320, y, 600, 92, 12, P(0x282D35)); p.Stroke(Tone.V(Paint.Mul(C[i], 1.1f), Paint.Mul(C[i], 0.45f)), 9, 2, false, false, 214, y, 252, y); p.Hole(340, y, 150, 40, 8, P(0x0E1013)); } });
        for (int i = 0; i < 3; i++)
        {
            int k = i; float y = 125 - i * 105; Color q = C[i]; dial[i] = Pic("dial" + i, -160, y, 86, 86, p => { p.Oval(43, 43, 39, 39, Tone.V(Paint.Mul(q, 0.95f), Paint.Mul(q, 0.4f)), 3); p.Oval(43, 43, 25, 25, Tone.Ball(P(0x59636F)), 2.5f); for (int a = 0; a < 8; a++) p.Oval(43 + Mathf.Cos(a * 0.785f + 0.39f) * 32, 43 + Mathf.Sin(a * 0.785f + 0.39f) * 32, 2.5f, 2.5f, Paint.Ink); p.Box(72, 43, 22, 12, 3, Color.white, 2); }).rectTransform;
            lamp[i] = Box(20, y, 138, 28, P(0x16191E)); lamp[i].raycastTarget = false; btn[i] = Btn("FIJAR", 190, y, 120, 54, () => Press(k), Paint.Mul(q, 0.85f));
        }
    }
    void Press(int k)
    {
        if (Finished || k != stage) return;
        if (Mathf.Abs(Mathf.DeltaAngle(angle[k], 0)) < 22) { lamp[k].color = C[k]; angle[k] = 0; dial[k].localRotation = Quaternion.identity; Sfx.Play("chispa", 0.6f); Flash(new Vector2(-95, 125 - k * 105), C[k], 120); if (++stage == 3) Finish(); }
        else { stage = 0; foreach (Image l in lamp) l.color = P(0x16191E); Sfx.Play("error", 0.6f); info.text = "Fallaste: empieza de nuevo"; }
    }
    protected override void Tick()
    {
        for (int i = stage; i < 3; i++) { angle[i] = (angle[i] + (130 + i * 30) * Time.unscaledDeltaTime) % 360; dial[i].localRotation = Quaternion.Euler(0, 0, angle[i]); }
        for (int i = 0; i < 3; i++) btn[i].interactable = i == stage;
    }
    public override IEnumerator Solve() { while (!Finished) { if (Mathf.Abs(Mathf.DeltaAngle(angle[stage], 0)) < 14) Click(btn[stage]); yield return null; } }
}

public class AlignGame : Minigame
{
    public override string Title => "Alinear el motor";
    Image handle, flame; RectTransform engine; float value;
    protected override void Build()
    {
        info.text = "Deja el motor justo en la línea"; value = (UnityEngine.Random.value < 0.5f ? -1 : 1) * Rnd(0.45f, 1);
        Back("motor_fondo", p => { p.Hole(240, 232, 440, 330, 14, P(0x0D1B2A)); var r = new System.Random(4); for (int i = 0; i < 60; i++) p.Oval(30 + r.Next(420), 75 + r.Next(315), 1.2f, 1.2f, new Color(1, 1, 1, 0.2f + 0.6f * (float)r.NextDouble())); p.Hole(550, 232, 18, 290, 8, P(0x14171C)); for (int i = 0; i <= 10; i++) p.Box(520, 105 + i * 25.4f, i == 5 ? 26 : 14, 3, 1, i == 5 ? P(0xFFD52E) : P(0x232830)); });
        engine = Ui.At(Ui.Empty(area, "Motor"), 0.5f, 0.5f, -70, 22, 10, 10); flame = Pic("llama", -158, 0, 120, 70, p => { p.Poly(P(0xFF8A1E, 0.85f), 0, false, true, 118, 62, 60, 58, 4, 35, 60, 12, 118, 8); p.Poly(P(0xFFE86B), 0, false, true, 118, 50, 70, 46, 34, 35, 70, 24, 118, 20); }, engine);
        Pic("motor", 10, 0, 280, 130, p =>
        {
            p.Poly(Tone.V(P(0x8C98A6), P(0x2F363F)), 4, false, false, 62, 96, 62, 34, 8, 12, 8, 118); for (int i = 0; i < 3; i++) p.Box(20 + i * 15, 65, 4, 100 - i * 14, 1, P(0x20262D)); p.Box(150, 65, 180, 96, 18, Tone.Tube(P(0xC23B33), false), 4); p.Box(244, 65, 46, 70, 16, Tone.Tube(P(0x8995A3), false), 4);
            foreach (float x in new[] { 92f, 150, 208 }) { p.Box(x, 65, 11, 104, 4, Tone.Tube(P(0x9AA6B3), false), 2.5f); } p.Box(121, 70, 34, 30, 5, P(0x2A3038), 2.5f); p.Box(121, 70, 24, 20, 3, P(0x4BE08A)); p.Hazard(180, 40, 38, 14, 2, 2);
        }, engine);
        for (int i = 0; i < 11; i++) Box(-275 + i * 41, 22, 24, 4, new Color(1, 0.85f, 0.2f, 0.85f), false).raycastTarget = false;
        handle = Pic("mando", 230, 0, 96, 46, p => { p.Box(48, 23, 90, 38, 8, Tone.V(P(0x68A7FF), P(0x1D48A0)), 3.5f); p.Box(48, 23, 80, 5, 2, Color.white); }, null, true);
        Drag.On(handle, area, null, p => { if (!Finished) Set(Mathf.Clamp((p.y - 20) / 125, -1, 1)); }, p => { if (Mathf.Abs(value) < 0.07f) { Set(0); Finish("Motor alineado"); } });
        Set(value);
    }
    void Set(float v) { value = v; handle.rectTransform.anchoredPosition = new Vector2(230, 20 + v * 125); engine.localRotation = Quaternion.Euler(0, 0, v * 25); }
    protected override void Tick() => flame.rectTransform.localScale = new Vector3(Rnd(0.85f, 1.12f), Rnd(0.9f, 1.05f), 1);
    public override IEnumerator Solve() { Down(handle, handle.rectTransform.anchoredPosition); yield return null; Move(handle, new Vector2(230, 22)); Up(handle, new Vector2(230, 22)); }
}

public class FuelGame : Minigame
{
    bool Fill => SkeldMap.Stations[station].mini == Mini.FuelFill;
    public override string Title => Fill ? "Llenar el bidón" : "Cargar combustible";
    RectTransform level; Image button, red, green; Drag drag; float amount;
    static readonly float[] Can = { 16, 12, 196, 12, 200, 24, 200, 196, 168, 236, 60, 236, 14, 200, 12, 24 }, Tank = { 40, 14, 176, 14, 204, 60, 204, 190, 176, 236, 40, 236, 12, 190, 12, 60 };
    protected override void Build()
    {
        info.text = "Mantén pulsado el botón"; float[] shape = Fill ? Can : Tank; string n = Fill ? "bidon" : "tanque"; Back("combustible", p => { p.Hole(215, 238, 390, 320, 14, P(0x22272E)); p.Box(215, 92, 380, 26, 4, Tone.Metal(P(0x6B7683)), 2.5f); p.Box(510, 238, 190, 320, 14, Tone.Metal(P(0x5C6672)), 3); });
        if (Fill) Pic("manguera", -20, 150, 120, 90, p => { p.Stroke(P(0x2B3036), 17, 3, false, true, 118, 78, 80, 80, 40, 68, 34, 34); p.Box(34, 24, 26, 34, 4, Tone.Tube(P(0xC23B33), true), 3); }); else Pic("tubo", -105, 168, 46, 60, p => p.Box(23, 30, 34, 56, 4, Tone.Tube(P(0x8995A3), true), 3));
        Pic(n + "_atras", -105, 22, 212, 250, p => p.Poly(P(0x0F1216), 4, false, false, shape)); level = Fluid(n + "_lleno", -105, 22, 212, 250, p => p.Poly(new Tone((u, v, x, y) => Color.Lerp(P(0xC96A0B), P(0xFFC93C), v + 0.12f * Mathf.Sin(x * 0.09f + y * 0.05f))), 0, false, false, shape), out _);
        Pic(n + "_frente", -105, 22, 212, 250, p =>
        {
            p.Poly(new Color(0.8f, 0.2f, 0.15f, 0.18f), 4, false, false, shape); p.Poly(new Color(1, 1, 1, 0.16f), 0, true, false, 34, 0, 62, 0, 62, 250, 34, 250); for (int i = 1; i < 8; i++) p.Box(190, 14 + i * 27, i % 2 == 0 ? 26 : 16, 3, 1, Color.white, 0, true);
            p.Box(100, 110, 92, 66, 8, P(0xF2B01E), 3); p.Poly(P(0x2A1A05), 0, false, true, 100, 136, 82, 108, 88, 88, 100, 84, 112, 88, 118, 108);
        });
        Pic("boton_base", 190, 0, 150, 150, p => { p.Oval(75, 75, 70, 70, Tone.V(P(0x2A3038), P(0x7B8793)), 3.5f); }); button = Pic("boton_rojo", 190, 0, 116, 116, p => { p.Oval(58, 58, 53, 53, Tone.Ball(Color.white), 3.5f); }, null, true); Txt(Fill ? "LLENAR" : "CARGAR", 190, 0, 120, 40, 19); red = Dot(160, 120, 28, P(0xFF3030)); green = Dot(220, 120, 28, P(0x123A1E)); drag = Drag.On(button, area); Show();
    }
    void Show() => level.sizeDelta = new Vector2(212, 250 * (0.05f + 0.92f * amount));
    protected override void Tick()
    {
        bool h = drag.Held; button.color = h ? P(0x8F1A1A) : P(0xE62B2B); button.rectTransform.localScale = Vector3.one * (h ? 0.94f : 1); red.color = h ? P(0x4A1216) : P(0xFF3030); green.color = h ? P(0x3CFF6E) : P(0x123A1E); if (!h) return;
        amount = Mathf.Min(1, amount + Time.unscaledDeltaTime / 4); Show(); info.text = $"{Mathf.FloorToInt(amount * 100)} %"; if (amount >= 1) Finish(Fill ? "Bidón lleno: llévalo a un motor" : "Motor cargado");
    }
    public override IEnumerator Solve() { Down(button, new Vector2(190, 0)); while (!Finished) yield return null; Up(button, new Vector2(190, 0)); }
}

public class SampleGame : Minigame
{
    public override string Title => "Analizar la muestra";
    public const float Wait = 60;
    static float readyAt = -1; static int bad; // sigue en marcha aunque se cierre el panel
    readonly Image[] tube = new Image[5]; readonly RectTransform[] fill = new RectTransform[5]; readonly Button[] pick = new Button[5]; Button go; Image needle, drop; string note = "Pon en marcha el análisis";
    public static void ResetSample() => readyAt = -1;
    protected override void Build()
    {
        Back("muestras", p => { p.Hole(320, 250, 600, 300, 14, P(0x25323B)); p.Box(320, 382, 590, 16, 4, Tone.Metal(P(0x8D99A6)), 2.5f); p.Box(320, 138, 560, 44, 8, Tone.Metal(P(0x7E8B99)), 3); p.Box(320, 262, 560, 16, 4, Tone.Metal(P(0x6E7A87)), 2.5f); });
        for (int i = 0; i < 5; i++)
        {
            int k = i; float x = -220 + i * 110; fill[i] = Fluid("liquido", x, 10, 44, 170, p => p.Box(22, 85, 34, 162, 16, Tone.V(Color.white, Color.white * 0.75f + Color.black * 0.25f)), out tube[i]);
            Pic("tubo_vidrio", x, 10, 52, 178, p => { p.Box(26, 88, 38, 168, 18, new Color(0.8f, 0.95f, 1, 0.16f), 3); p.Box(26, 172, 46, 9, 4, P(0xDCEBF2), 2.5f); p.Box(16, 92, 5, 120, 2, new Color(1, 1, 1, 0.5f)); for (int q = 0; q < 5; q++) p.Box(36, 50 + q * 18, 10, 2, 0, new Color(1, 1, 1, 0.7f)); });
            pick[i] = Btn("Elegir", x, -110, 92, 38, () => Pick(k), null, 15);
        }
        needle = Pic("dosificador", -220, 145, 44, 78, p => { p.Box(22, 54, 34, 40, 6, Tone.Tube(P(0xB9C5D0), true), 3); p.Poly(P(0x7D8996), 2.5f, false, false, 14, 34, 30, 34, 25, 12, 19, 12); p.Box(22, 60, 18, 18, 3, P(0x4AB3FF), 2); }); drop = Dot(0, 0, 11, P(0x4AA8FF)); drop.raycastTarget = false;
        go = Btn("Iniciar análisis", 0, -110, 240, 46, () => { readyAt = Time.unscaledTime + Wait; bad = UnityEngine.Random.Range(0, 5); });
    }
    void Pick(int k)
    {
        if (Finished || readyAt < 0 || Time.unscaledTime < readyAt) return;
        readyAt = -1; if (k == bad) Finish("Anomalía encontrada"); else { Sfx.Play("error", 0.6f); note = "Esa no era. Repite el análisis"; }
    }
    protected override void Tick()
    {
        bool running = readyAt >= 0, ready = running && Time.unscaledTime >= readyAt; go.gameObject.SetActive(!running); float t = running ? Wait - (readyAt - Time.unscaledTime) : 0, pour = t / 0.8f;
        for (int i = 0; i < 5; i++) { pick[i].gameObject.SetActive(ready); fill[i].sizeDelta = new Vector2(44, running ? 100 * Mathf.Clamp01(pour - i) : 0); tube[i].color = ready && i == bad ? P(0xFF3A3A) : Color.Lerp(P(0x2E7CF0), P(0x55B4FF), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3 + i)); }
        bool pouring = running && pour < 5; float at = Mathf.Clamp(Mathf.Floor(pour), 0, 4); needle.rectTransform.anchoredPosition = Vector2.MoveTowards(needle.rectTransform.anchoredPosition, new Vector2(pouring ? -220 + at * 110 : 285, 145), Time.unscaledDeltaTime * 1400); drop.enabled = pouring; drop.rectTransform.anchoredPosition = needle.rectTransform.anchoredPosition + Vector2.down * (34 + Mathf.Repeat(Time.unscaledTime * 420, 130));
        info.text = ready ? "Elige la muestra distinta" : running ? $"Analizando... {Mathf.CeilToInt(readyAt - Time.unscaledTime)} s. Puedes irte y volver" : note;
    }
    public override IEnumerator Solve() { Click(go); yield return null; readyAt = Time.unscaledTime; yield return null; yield return null; Click(pick[bad]); }
}

/// Escáner médico: el personaje camina hasta el círculo del mapa y se escanea ahí, a la vista de todos.
public class ScanGame : Minigame
{
    public const float Seconds = 10;
    public override string Title => "Escáner médico";
    float start = -1; Text data; Image bar; FirstPerson f;
    protected override void Build()
    {
        f = FirstPerson.I; Pic(Art.Get("escaner_datos", 320, 196, p => { p.Hole(160, 98, 318, 194, 12, P(0x0B2A1C)); for (int i = 1; i < 6; i++) p.Box(160, i * 33, 306, 1.2f, 0, P(0x2FAE68, 0.22f)); }), 0, 34, 320, 196);
        data = Txt("", 8, 34, 290, 172, 20, P(0x7CFFA6)); data.alignment = TextAnchor.UpperLeft; Pic(Art.Get("escaner_hueco", 320, 24, p => p.Hole(160, 12, 318, 22, 6, P(0x0B1A12))), 0, -82, 320, 24);
        bar = Pic("escaner_barra", 0, -82, 308, 14, p => p.Box(154, 7, 320, 16, 0, Tone.V(P(0x8CFFB2), P(0x1FA353)))); bar.type = Image.Type.Filled; bar.fillMethod = Image.FillMethod.Horizontal; bar.fillAmount = 0; Ui.At(info, 0.5f, 0, 0, 4, 330, 34); info.fontSize = 16;
    }
    protected override void Tick()
    {
        Session.Player other = Busy(); if (f.Scan == ScanStep.None && start < 0) { if (other == null) f.BeginScan(station); else { info.text = "Esperando a que " + other.name + " termine"; return; } }
        if (f.Scan == ScanStep.Walk) { if (other != null && other.id < Session.I.myId) f.EndScan(); info.text = "Caminando al escáner..."; return; }
        if (f.Scan == ScanStep.Off && start < 0) return;
        if (f.Scan != ScanStep.On) { start = -1; return; }
        if (start < 0) { start = Time.time; Sfx.Play("pista", 0.6f); } float t = Time.time - start;
        Session.Player me = Session.I.Me; string color = me == null ? "---" : Palette.Colors[me.color].name;
        string full = $"ID: {color.Substring(0, 3).ToUpper()}P{me?.id ?? 0}\nNombre: {me?.name ?? "---"}\nAltura: 1,40 m\nPeso: 42 kg\nColor: {color}\nSangre: {new[] { "O-", "A-", "B-", "AB-", "O+", "A+", "B+", "AB+" }[(me?.id ?? 0) % 8]}";
        data.text = full.Substring(0, Mathf.Min(full.Length, (int)(full.Length * t / 8))); bar.fillAmount = t / Seconds; info.text = (Session.I.settings.On(Opt.VisualTasks) ? "Los demás te ven. " : "") + $"Faltan {Mathf.Max(0, Mathf.CeilToInt(Seconds - t))} s";
        if (t >= Seconds) Finish("Escaneo completado");
    }
    /// Otro jugador que está en el escáner o va caminando hacia él.
    static Session.Player Busy() { foreach (Session.Player p in Session.I.players.Values) if (p.id != Session.I.myId && p.connected && p.alive && (p.flags & (MoveFlags.Scanning | MoveFlags.ToScan)) != 0) return p; return null; }
    void OnDestroy() { if (f != null) f.EndScan(); }
    public override IEnumerator Solve() { while (!Finished) yield return null; }
}

public class ChartGame : Minigame
{
    public override string Title => "Trazar el rumbo";
    readonly Vector2[] pts = new Vector2[5]; readonly Image[] marks = new Image[5]; Image ship; int next = 1;
    protected override void Build()
    {
        info.text = "Lleva la nave por todos los puntos"; Back("mapa_estelar", p =>
        {
            p.Hole(320, 235, 610, 330, 14, P(0x0B1C3C)); p.Glow(170, 300, 190, P(0x3B5BD6, 0.45f), true); p.Box(320, 235, 610, 330, 14, Color.clear); p.Glow(470, 180, 170, P(0x8C2FB0, 0.4f), true); var r = new System.Random(9); for (int i = 0; i < 110; i++) { float s = 0.7f + (float)r.NextDouble() * 1.3f; p.Oval(24 + r.Next(590), 78 + r.Next(314), s, s, new Color(1, 1, 1, 0.3f + 0.6f * (float)r.NextDouble())); }
            for (int i = 1; i < 10; i++) p.Box(15 + i * 61, 235, 1.2f, 326, 0, P(0x5FA8FF, 0.22f)); for (int i = 1; i < 6; i++) p.Box(320, 70 + i * 55, 606, 1.2f, 0, P(0x5FA8FF, 0.22f)); p.Oval(545, 345, 24, 24, Tone.Ball(P(0xD98B4A)), 2.5f); p.Stroke(P(0xF0D6A8), 4, 1, false, true, 508, 336, 545, 338, 584, 358); p.Oval(70, 110, 18, 18, Tone.Ball(P(0x4FB8A0)), 2.5f);
        });
        for (int i = 0; i < 5; i++) pts[i] = new Vector2(-240 + i * 120, Rnd(-80, 130));
        for (int i = 0; i < 4; i++) for (int k = 1; k < 8; k++) { Image l = Box(0, 0, 9, 4, new Color(1, 1, 1, 0.6f), false); l.raycastTarget = false; Vector2 d = (pts[i + 1] - pts[i]).normalized * 5, q = Vector2.Lerp(pts[i], pts[i + 1], k / 8f); Line(l, q - d, q + d, 4); }
        for (int i = 0; i < 5; i++) marks[i] = Pic("baliza", pts[i].x, pts[i].y, 40, 40, p => { p.Oval(20, 20, 17, 17, Color.white, 2.5f); p.Oval(20, 20, 11, 11, P(0x16233C)); p.Oval(20, 20, 6, 6, Color.white); }); for (int i = 0; i < 5; i++) marks[i].color = i == 0 ? P(0x56F07C) : P(0x8FA6C8);
        ship = Pic("nave", pts[0].x, pts[0].y, 66, 56, p => { p.Poly(P(0xFF9A2E), 0, false, true, 14, 36, 2, 28, 14, 20); p.Poly(Tone.V(P(0xF2F6FA), P(0x8796A6)), 3, false, true, 62, 28, 42, 40, 14, 40, 14, 16, 42, 16); p.Poly(P(0xC6303A), 3, false, false, 28, 38, 10, 53, 12, 36); p.Poly(P(0xC6303A), 3, false, false, 28, 18, 10, 3, 12, 20); p.Oval(42, 28, 7, 6, P(0x62C6F5), 2); }, null, true); Turn(1);
        Drag.On(ship, area, null, p =>
        {
            if (Finished) return;
            Vector2 a = pts[next - 1], b = pts[next]; float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude); ship.rectTransform.anchoredPosition = Vector2.Lerp(a, b, t);
            if (t <= 0.96f) return;
            marks[next].color = P(0x56F07C); Flash(pts[next], P(0x56F07C), 90); if (next == 4) Finish("Rumbo trazado"); else Turn(++next);
        });
    }
    void Turn(int to) { Vector2 d = pts[to] - pts[to - 1]; ship.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg); }
    public override IEnumerator Solve() { Down(ship, pts[0]); for (int i = 1; i < 5; i++) { Move(ship, pts[i]); yield return null; } Up(ship, pts[4]); }
}

public class SteeringGame : Minigame
{
    public override string Title => "Estabilizar la dirección";
    Image aim; RectTransform halo; static readonly Vector2 Centre = new Vector2(0, 25);
    protected override void Build()
    {
        info.text = "Centra la mira"; Back("direccion", p =>
        {
            p.Oval(320, 235, 168, 168, Tone.V(P(0x8D99A6), P(0x3F4853)), 4); p.Oval(320, 235, 152, 152, Tone.V(P(0x0E2B4A), P(0x0A1526)), 3); p.Glow(380, 290, 120, P(0x3B7BD6, 0.4f), true); p.Oval(320, 235, 152, 152, Color.clear); var r = new System.Random(3); for (int i = 0; i < 70; i++) p.Oval(170 + r.Next(300), 85 + r.Next(300), 1.2f, 1.2f, new Color(1, 1, 1, 0.5f), 0, true); p.Oval(250, 170, 26, 26, Tone.Ball(P(0xC97B5A)), 0, true);
            Color c = P(0x49C6FF, 0.75f); p.Box(320, 235, 300, 2, 0, c); p.Box(320, 235, 2, 300, 0, c); for (int i = -6; i <= 6; i++) { p.Box(320 + i * 22, 235, 2, 12, 0, c); p.Box(320, 235 + i * 22, 12, 2, 0, c); } foreach (float x in new[] { 70f, 570 }) { p.Hole(x, 235, 90, 240, 10, P(0x0B2233)); for (int i = 0; i < 8; i++) p.Box(x, 135 + i * 28, 60 - i % 3 * 14, 10, 2, i > 5 ? P(0xFF7A3B) : P(0x39D0A0)); }
        });
        halo = Pic("aro_mira", 0, 25, 40, 40, p => { p.Oval(20, 20, 18, 18, P(0x49FF9A)); }).rectTransform; halo.GetComponent<Image>().color = new Color(1, 1, 1, 0.35f);
        float a = Rnd(0, Mathf.PI * 2); aim = Pic("mira", Mathf.Cos(a) * 115, Mathf.Sin(a) * 115 + 25, 84, 84, p =>
        {
            Color y = P(0xFFD52E); for (int i = 0; i < 28; i++) { float g = i * Mathf.PI / 14; p.Oval(42 + Mathf.Cos(g) * 30, 42 + Mathf.Sin(g) * 30, 4, 4, y); } foreach (var q in new[] { (42f, 73f, 5f, 18f), (42f, 11f, 5f, 18f), (11f, 42f, 18f, 5f), (73f, 42f, 18f, 5f) }) p.Box(q.Item1, q.Item2, q.Item3, q.Item4, 1, y, 1.5f); p.Oval(42, 42, 5, 5, P(0xFF3A3A), 1.5f);
        }, null, true);
        Drag.On(aim, area, null, p => { if (!Finished) aim.rectTransform.anchoredPosition = Centre + Vector2.ClampMagnitude(p - Centre, 130); },
            p => { if (Vector2.Distance(aim.rectTransform.anchoredPosition, Centre) < 14) { Flash(Centre, P(0x49FF9A), 260); Finish("Dirección estable"); } });
    }
    protected override void Tick() => halo.localScale = Vector3.one * (1 + 0.25f * Mathf.Sin(Time.unscaledTime * 5));
    public override IEnumerator Solve() { Down(aim, aim.rectTransform.anchoredPosition); yield return null; Move(aim, Centre); Up(aim, Centre); }
}

public class FilterGame : Minigame
{
    public override string Title => "Limpiar el filtro de O2";
    readonly List<Image> leaves = new List<Image>(); readonly List<RectTransform> sucked = new List<RectTransform>(); RectTransform fan; int left = 6;
    protected override void Build()
    {
        info.text = "Arrastra las hojas al conducto de la izquierda"; Back("filtro", p =>
        {
            p.Hole(360, 235, 540, 330, 14, P(0xA9C6D6)); for (int i = 0; i < 22; i++) p.Box(100 + i * 25, 235, 2.5f, 326, 0, P(0x6F93A6, 0.5f)); for (int i = 0; i < 13; i++) p.Box(360, 82 + i * 25, 536, 2.5f, 0, P(0x6F93A6, 0.5f)); p.Box(360, 235, 540, 330, 14, Tone.H(new Color(0, 0.1f, 0.2f, 0.35f), new Color(1, 1, 1, 0.12f)));
            p.Box(52, 235, 92, 336, 12, Tone.Metal(P(0x6B7683)), 3.5f); p.Oval(52, 235, 40, 120, Tone.H(P(0x050608), P(0x23282F)), 3);
        });
        fan = Pic("ventilador", -268, 25, 78, 78, p => { for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2; float c = Mathf.Cos(a), s = Mathf.Sin(a); p.Poly(Tone.V(P(0x8B97A4), P(0x4A545F)), 2.5f, false, true, 39, 39, 39 + c * 34 - s * 12, 39 + s * 34 + c * 12, 39 + c * 34 + s * 6, 39 + s * 34 - c * 6); } p.Oval(39, 39, 8, 8, Tone.Ball(P(0xC23B33)), 2); }).rectTransform;
        for (int i = 0; i < 6; i++)
        {
            float d = Rnd(84, 112); Image l = Pic(Art.Junk("hoja" + i % 4), Rnd(-120, 240), Rnd(-90, 130), d, d, null, true); l.rectTransform.localRotation = Quaternion.Euler(0, 0, Rnd(0, 360)); leaves.Add(l);
            Drag.On(l, area, null, p =>
            {
                if (!l.raycastTarget) return;
                l.rectTransform.anchoredPosition = p; if (p.x < -215) { l.raycastTarget = false; sucked.Add(l.rectTransform); Sfx.Play("cerrar", 0.5f); if (--left == 0) Finish("Filtro limpio"); }
            });
        }
    }
    void LateUpdate()
    {
        if (fan == null) return; fan.Rotate(0, 0, -500 * Time.unscaledDeltaTime);
        foreach (RectTransform r in sucked) { r.anchoredPosition = Vector2.MoveTowards(r.anchoredPosition, new Vector2(-268, 25), Time.unscaledDeltaTime * 420); r.localScale = Vector3.one * Mathf.MoveTowards(r.localScale.x, 0, Time.unscaledDeltaTime * 2.6f); r.Rotate(0, 0, 700 * Time.unscaledDeltaTime); }
    }
    protected override void Tick() { for (int i = 0; i < leaves.Count; i++) if (leaves[i].raycastTarget) leaves[i].rectTransform.Rotate(0, 0, Mathf.Sin(Time.unscaledTime * 2 + i * 1.7f) * 7 * Time.unscaledDeltaTime); }
    public override IEnumerator Solve() { foreach (Image l in leaves) { Down(l, l.rectTransform.anchoredPosition); Move(l, new Vector2(-260, 20)); yield return null; } }
}

public class SimonGame : Minigame
{
    public override string Title => "Iniciar el reactor";
    readonly int[] seq = new int[5]; readonly Image[] show = new Image[9], lamps = new Image[5]; readonly Button[] keys = new Button[9]; int round = 1, at; bool playing; static readonly Color Off = P(0x14212E), Lit = P(0x4FB4FF);
    protected override void Build()
    {
        Back("reactor", p => { foreach (float x in new[] { 160f, 480 }) p.Hole(x, 235, 264, 264, 14, P(0x1E242C)); for (int i = 0; i < 5; i++) foreach (float x in new[] { 160f, 480 }) p.Hole(x - 80 + i * 40, 390, 22, 12, 4, P(0x0D1013)); });
        for (int i = 0; i < 5; i++) { seq[i] = UnityEngine.Random.Range(0, 9); lamps[i] = Box(-240 + i * 40, 180, 22, 12, P(0x123A1E)); lamps[i].raycastTarget = false; }
        for (int i = 0; i < 9; i++)
        {
            int k = i; float x = (i % 3 - 1) * 80, y = 25 + (1 - i / 3) * 80; show[i] = Pic("pantalla", -160 + x, y, 72, 72, p => { p.Box(36, 36, 66, 66, 8, Color.white, 2.5f); p.Poly(new Color(1, 1, 1, 0.25f), 0, true, false, 4, 70, 34, 70, 4, 30); }); show[i].color = Off; keys[i] = Btn("", 160 + x, y, 74, 74, () => Press(k), P(0x9AA6B3));
        }
        StartCoroutine(Play(""));
    }
    IEnumerator Play(string before)
    {
        playing = true; at = 0; info.text = before + $"Memoriza: {round} de 5"; for (int i = 0; i < 5; i++) lamps[i].color = i < round ? P(0x3CFF6E) : P(0x123A1E); yield return new WaitForSecondsRealtime(0.5f);
        for (int i = 0; i < round; i++) { show[seq[i]].color = Lit; Sfx.Play("tecla", 0.5f); yield return new WaitForSecondsRealtime(0.32f); show[seq[i]].color = Off; yield return new WaitForSecondsRealtime(0.14f); }
        info.text = "Repite la secuencia"; playing = false;
    }
    void Press(int k)
    {
        if (playing || Finished) return;
        if (k != seq[at]) { round = 1; Sfx.Play("error", 0.6f); StartCoroutine(Play("Fallaste. ")); return; }
        Flash(((RectTransform)keys[k].transform).anchoredPosition, Lit, 110); if (++at < round) return;
        if (round == 5) { Finish("Reactor iniciado"); return; }
        round++; StartCoroutine(Play(""));
    }
    protected override void Tick() { foreach (Button b in keys) b.interactable = !playing; }
    public override IEnumerator Solve() { while (!Finished) { yield return null; if (!playing && keys[0].interactable) Click(keys[seq[at]]); } }
}

public class ManifoldGame : Minigame
{
    public override string Title => "Desbloquear los colectores";
    readonly Button[] b = new Button[10]; int next; static readonly Color Blue = P(0x5E8FE0);
    protected override void Build()
    {
        Back("colectores", p => { p.Box(320, 235, 612, 270, 14, Tone.Metal(P(0x535D69)), 3); p.Hole(320, 235, 570, 232, 12, P(0x1A1E24)); p.Hazard(320, 386, 560, 14, 3, 2); });
        info.text = "Pulsa los números del 1 al 10 en orden"; int[] o = Shuffle(10);
        for (int i = 0; i < 10; i++) { int n = o[i]; b[n] = Btn((n + 1).ToString(), -220 + i % 5 * 110, i < 5 ? 80 : -30, 102, 102, () => Press(n), Blue, 38); }
    }
    void Press(int n)
    {
        if (Finished) return;
        if (n == next) { b[n].image.color = P(0x53C26A); if (++next == 10) Finish(); }
        else if (n > next) { next = 0; foreach (Button x in b) x.image.color = Blue; Sfx.Play("error", 0.6f); info.text = "Fallaste: empieza de nuevo"; }
    }
    public override IEnumerator Solve() { for (int i = 0; i < 10; i++) { Click(b[i]); yield return null; } }
}

public class ShieldGame : Minigame
{
    public override string Title => "Preparar los escudos";
    readonly Button[] b = new Button[7]; readonly bool[] on = new bool[7];
    static float[] Hex(float c, float r) => Enumerable.Range(0, 6).SelectMany(i => new[] { c + Mathf.Cos(i * Mathf.PI / 3) * r, c + Mathf.Sin(i * Mathf.PI / 3) * r }).ToArray();
    protected override void Build()
    {
        Back("escudos", p => { p.Oval(320, 235, 172, 172, Tone.V(P(0x8D99A6), P(0x3F4853)), 4); p.Oval(320, 235, 158, 158, Tone.V(P(0x0F1B26), P(0x1E3A4E)), 3); p.Glow(320, 235, 158, P(0x3FA8E0, 0.5f), true); });
        info.text = "Enciende todos los escudos rojos"; for (int i = 0; i < 7; i++) on[i] = UnityEngine.Random.value < 0.4f; on[UnityEngine.Random.Range(0, 7)] = false;
        for (int i = 0; i < 7; i++)
        {
            int k = i; float a = i * 60 * Mathf.Deg2Rad, r = i == 6 ? 0 : 98;
            b[i] = Btn("", Mathf.Sin(a) * r, 25 + Mathf.Cos(a) * r, 112, 112, () => { if (Finished) return; on[k] = !on[k]; Show(); if (on.All(x => x)) Finish("Escudos listos"); });
            b[i].image.sprite = Art.Get("hexagono", 112, 112, p => { p.Poly(Tone.V(Color.white, new Color(0.62f, 0.62f, 0.68f)), 3.5f, false, false, Hex(56, 52)); p.Poly(new Color(1, 1, 1, 0.35f), 0, true, false, 20, 70, 92, 70, 78, 104, 34, 104); p.Poly(new Color(0, 0, 0, 0.1f), 0, true, false, Hex(56, 34)); }); b[i].image.type = Image.Type.Simple; b[i].image.alphaHitTestMinimumThreshold = 0.5f;
        }
        Show();
    }
    void Show() { for (int i = 0; i < 7; i++) b[i].image.color = on[i] ? P(0xBFE9FF) : P(0xE0303C); }
    public override IEnumerator Solve() { for (int i = 0; i < 7; i++) if (!on[i]) { Click(b[i]); yield return null; } }
}

public class AsteroidGame : Minigame
{
    public override string Title => "Destruir asteroides";
    class Rock { public Image i; public Vector2 v; public float spin; }
    readonly List<Rock> rocks = new List<Rock>(); readonly List<(Image i, float end)> fx = new List<(Image, float)>(); int hits; float next; RectTransform sky, cross;
    protected override void Build()
    {
        Back("espacio", p => { p.Hole(320, 235, 612, 332, 14, P(0x0A2018)); p.Glow(440, 300, 200, P(0x1F7A5A, 0.5f), true); p.Box(320, 235, 612, 332, 14, Color.clear); var r = new System.Random(5); for (int i = 0; i < 120; i++) { float s = 0.7f + (float)r.NextDouble() * 1.3f; p.Oval(20 + r.Next(600), 74 + r.Next(322), s, s, new Color(0.8f, 1, 0.9f, 0.3f + 0.6f * (float)r.NextDouble())); } });
        Image s = Box(0, 25, 606, 326, Color.white, false); s.raycastTarget = false; s.color = Color.clear; s.gameObject.AddComponent<RectMask2D>(); sky = s.rectTransform; Pic("visor_armas", 0, 25, 612, 332, p => { Color c = P(0x3CFF9A, 0.35f); p.Box(306, 166, 606, 1.5f, 0, c); p.Box(306, 166, 1.5f, 326, 0, c); for (int i = 0; i < 4; i++) { float x = i % 2 == 0 ? 24 : 588, y = i < 2 ? 22 : 310; p.Box(x, y, 34, 4, 1, c); p.Box(x + (i % 2 == 0 ? -15 : 15), y, 4, 34, 1, c); } });
        cross = Pic("mira_armas", 0, 25, 60, 60, p => { Color c = P(0xFF4A4A); for (int i = 0; i < 24; i++) { float a = i * Mathf.PI / 12; p.Oval(30 + Mathf.Cos(a) * 20, 30 + Mathf.Sin(a) * 20, 2.2f, 2.2f, c); } p.Box(30, 30, 56, 2.5f, 0, c); p.Box(30, 30, 2.5f, 56, 0, c); }).rectTransform; info.text = "Destruidos: 0 de 20";
    }
    void Hit(Rock r)
    {
        if (Finished || !rocks.Remove(r)) return; Vector2 at = r.i.rectTransform.anchoredPosition + new Vector2(0, 25); float size = r.i.rectTransform.sizeDelta.x; cross.anchoredPosition = at; Destroy(r.i.gameObject); Sfx.Play("laser", 0.5f); Sfx.Play("explosion", 0.4f);
        foreach (float x in new[] { -300f, 300 }) { Image l = Box(0, 0, 1, 5, P(0x7CFFB0), false); l.raycastTarget = false; Line(l, new Vector2(x, -138), at, 5); fx.Add((l, Time.unscaledTime + 0.09f)); } Image b = Pic(Art.Burst, at.x, at.y, size * 1.5f, size * 1.5f); fx.Add((b, Time.unscaledTime + 0.22f));
        hits++; info.text = $"Destruidos: {hits} de 20"; if (hits >= 20) Finish("Zona despejada");
    }
    void LateUpdate() { for (int i = fx.Count - 1; i >= 0; i--) if (Time.unscaledTime > fx[i].end) { Destroy(fx[i].i.gameObject); fx.RemoveAt(i); } }
    protected override void Tick()
    {
        if (Time.unscaledTime > next && rocks.Count < 6)
        {
            next = Time.unscaledTime + 0.35f; var n = new Rock { v = new Vector2(-Rnd(110, 220), Rnd(-35, 35)), spin = Rnd(-90, 90) }; float d = Rnd(62, 100);
            n.i = Pic(Art.Junk("roca"), 345, Rnd(-110, 110), d, d, sky, true); Drag.On(n.i, area, _ => Hit(n)); rocks.Add(n);
        }
        for (int i = rocks.Count - 1; i >= 0; i--)
        {
            Rock r = rocks[i]; r.i.rectTransform.anchoredPosition += r.v * Time.unscaledDeltaTime; r.i.rectTransform.Rotate(0, 0, r.spin * Time.unscaledDeltaTime);
            if (r.i.rectTransform.anchoredPosition.x < -350) { Destroy(r.i.gameObject); rocks.RemoveAt(i); }
        }
    }
    public override IEnumerator Solve() { while (!Finished) { if (rocks.Count > 0) Down(rocks[0].i, Vector2.zero); yield return null; } }
}

public class EmergencyGame : Minigame
{
    public override string Title => "Reunión de emergencia";
    Button b;
    protected override void Build()
    {
        Pic("base_emergencia", 0, 32, 330, 330, p => { p.Hazard(165, 165, 318, 318, 20, 4); p.Box(165, 165, 262, 262, 14, Tone.Metal(P(0x9BA5AF)), 4); foreach (float x in new[] { 48f, 282 }) foreach (float y in new[] { 48f, 282 }) p.Screw(x, y, 8); p.Oval(165, 165, 116, 116, Tone.V(P(0x1B1E23), P(0x5B6570)), 4); });
        b = Btn("REUNIÓN", 0, 32, 200, 200, () => { Session.I.Send(M.Emergency); Finish(""); }, Color.white, 27); b.image.sprite = Art.Get("boton_emergencia", 200, 200, p => { p.Oval(100, 92, 94, 90, P(0x7A0A12), 4); p.Oval(100, 104, 92, 88, Tone.V(P(0xFF4A4A), P(0xC01220)), 0); p.Oval(86, 138, 46, 22, new Color(1, 1, 1, 0.35f)); }); b.image.type = Image.Type.Simple;
        Text t = b.GetComponentInChildren<Text>(); t.font = Ui.Comic; t.gameObject.AddComponent<Outline>().effectColor = P(0x5A0810);
    }
    protected override void Tick()
    {
        Session s = Session.I; float w = s.emergencyReady - Session.Now; bool crisis = s.sabotage == Sabotage.Reactor || s.sabotage == Sabotage.Oxygen; b.interactable = s.meetings > 0 && w <= 0 && !crisis;
        info.text = crisis ? "No se puede durante una emergencia de la nave" : s.meetings <= 0 ? "Ya no te quedan reuniones" : w > 0 ? $"Disponible en {Mathf.CeilToInt(w)} s" : $"Reuniones que te quedan: {s.meetings}";
    }
    public override IEnumerator Solve() { yield return null; while (!b.interactable) yield return null; Click(b); }
}

public class LightsGame : Minigame
{
    public override string Title => "Arreglar las luces";
    readonly Button[] b = new Button[5]; readonly Image[] lamp = new Image[5]; int seen;
    protected override void Build()
    {
        Back("luces_panel", p => { p.Hole(320, 238, 600, 320, 12, P(0x262B33)); for (int i = 0; i < 5; i++) { float x = 120 + i * 100; p.Box(x, 262, 84, 210, 8, Tone.Metal(P(0x7B8794)), 3); p.Hole(x, 262, 30, 120, 8, P(0x0E1013)); p.Screw(x, 354, 5); p.Screw(x, 170, 5); p.Hole(x, 112, 46, 46, 22, P(0x101512)); p.Box(x + 30, 320, 4, 14, 1, P(0x39FF7A)); p.Box(x + 30, 204, 4, 14, 1, P(0xE03A3A)); } });
        info.text = "Enciende los 5 interruptores"; seen = Session.I.lights;
        for (int i = 0; i < 5; i++)
        {
            int k = i; float x = -200 + i * 100; lamp[i] = Pic("foco", x, -98, 42, 42, p => p.Oval(21, 21, 18, 18, Tone.Ball(Color.white), 2.5f));
            b[i] = Btn("", x, 52, 62, 62, () => Session.I.Send(M.Fix, w => { w.Write((byte)station); w.Write((byte)(k + 1)); }), Color.white); b[i].image.sprite = Art.Get("palanca_luz", 62, 62, p => { p.Box(31, 31, 54, 38, 8, Tone.V(P(0xF2F5F8), P(0x7C8894)), 3); for (int q = 0; q < 4; q++) p.Box(31, 20 + q * 7, 40, 2.5f, 1, P(0x56616D)); }); b[i].image.type = Image.Type.Simple;
        }
    }
    static bool On(int i) => (Session.I.lights & 1 << i) != 0;
    protected override void Tick()
    {
        if (Session.I.lights != seen) { seen = Session.I.lights; Sfx.Play("interruptor"); }
        for (int i = 0; i < 5; i++) { var r = (RectTransform)b[i].transform; r.anchoredPosition = Vector2.MoveTowards(r.anchoredPosition, new Vector2(-200 + i * 100, On(i) ? 92 : 12), Time.unscaledDeltaTime * 900); lamp[i].color = On(i) ? P(0x4BFF7C) : P(0x1C3A26); }
        if (Session.I.sabotage != Sabotage.Lights) Finish("Luces arregladas");
    }
    public override IEnumerator Solve()
    {
        // Da otra vuelta si algún interruptor no respondió.
        while (Session.I.sabotage == Sabotage.Lights) for (int i = 0; i < 5 && Session.I.sabotage == Sabotage.Lights; i++)
            if (!On(i)) { Click(b[i]); float t = Time.unscaledTime + 1; while (!On(i) && Session.I.sabotage == Sabotage.Lights && Time.unscaledTime < t) yield return null; }
        while (!Finished) yield return null;
    }
}

public class HandGame : Minigame
{
    public override string Title => "Detener la fusión del reactor";
    Image pad, print; RectTransform beam; readonly Image[] lamps = new Image[2]; Drag d; bool sent;
    protected override void Build()
    {
        Back("reactor_mano", p => { p.Hazard(320, 238, 310, 336, 18, 4); p.Box(320, 238, 270, 300, 14, Tone.Metal(P(0x7B8794)), 4); p.Hole(320, 238, 220, 262, 12, P(0x0A1C26)); foreach (float x in new[] { 90f, 550 }) { p.Box(x, 238, 110, 200, 12, Tone.Metal(P(0x68727F)), 3); p.Hole(x, 260, 60, 60, 29, P(0x101318)); } });
        pad = Box(0, 28, 214, 256, new Color(0.1f, 0.4f, 0.5f, 0.35f)); print = Pic("huella", 0, 28, 190, 230, p =>
        {
            Tone c = Tone.V(Color.white, new Color(0.75f, 0.75f, 0.8f)); p.Box(98, 72, 104, 104, 34, c); float[] x = { 56, 84, 112, 138 }, h = { 168, 200, 206, 184 }, o = { 34, 70, 118, 162 }; for (int i = 0; i < 4; i++) p.Stroke(c, 25, 0, false, false, x[i], 96, o[i], h[i]); p.Stroke(c, 26, 0, false, false, 136, 60, 176, 108);
            Color l = new Color(0, 0.1f, 0.15f, 0.35f); for (int i = 0; i < 4; i++) { float a = 0.36f; p.Stroke(l, 2.5f, 0, false, false, Mathf.Lerp(x[i], o[i], a) - 10, Mathf.Lerp(96, h[i], a), Mathf.Lerp(x[i], o[i], a) + 10, Mathf.Lerp(96, h[i], a)); } p.Stroke(l, 3, 0, false, true, 56, 92, 90, 78, 140, 90); p.Stroke(l, 3, 0, false, true, 60, 70, 92, 60, 118, 30); p.Stroke(l, 3, 0, false, true, 116, 94, 104, 60, 84, 28);
        });
        beam = Pic(Art.Glow, 0, 28, 230, 26).rectTransform; for (int i = 0; i < 2; i++) lamps[i] = Dot(i == 0 ? -230 : 230, 50, 48, P(0x4A1216)); for (int i = 0; i < 2; i++) Txt("MANO " + (i + 1), i == 0 ? -230 : 230, -10, 100, 30, 17); d = Drag.On(pad, area);
    }
    void Send(bool on) { if (sent == on) return; sent = on; if (Session.I != null && Session.I.InRoom) Session.I.Send(M.Fix, w => { w.Write((byte)station); w.Write((byte)(on ? 1 : 0)); }); }
    protected override void Tick()
    {
        Send(d.Held); int n = (Session.I.hands & 1) + (Session.I.hands >> 1 & 1); Color c = d.Held ? P(0x3CFF9A) : P(0x49B6E8); print.color = c; beam.GetComponent<Image>().color = c; beam.anchoredPosition = new Vector2(0, 28 + 112 * Mathf.Sin(Time.unscaledTime * (d.Held ? 5 : 1.6f)));
        for (int i = 0; i < 2; i++) lamps[i].color = i < n ? P(0x3CFF6E) : Color.Lerp(P(0x4A1216), P(0xFF3030), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8)); info.text = $"Mantén la mano pulsada. Manos puestas: {n} de 2";
        if (Session.I.sabotage != Sabotage.Reactor) { sent = false; Finish("Reactor estable"); }
    }
    void OnDestroy() => Send(false);
    public override IEnumerator Solve() { Down(pad, new Vector2(0, 30)); while (!Finished) yield return null; }
}

public class KeypadGame : Minigame
{
    public override string Title => "Restablecer el oxígeno";
    string code, typed = ""; Text screen; readonly Button[] k = new Button[10];
    protected override void Build()
    {
        code = UnityEngine.Random.Range(10000, 99999).ToString(); Pic("teclado", -100, 18, 320, 384, p => { p.Box(160, 192, 312, 376, 20, Tone.Metal(P(0x66717E)), 4); p.Hole(160, 330, 264, 56, 8, P(0x0D2A18)); for (int i = 0; i < 3; i++) p.Screw(26, 60 + i * 120, 5); });
        Image n0 = Pic("nota", 195, 50, 190, 180, p => { p.Box(95, 86, 170, 160, 2, new Color(0, 0, 0, 0.3f)); p.Box(91, 92, 170, 160, 2, Tone.V(P(0xFFF49A), P(0xF2D95A)), 2); p.Box(91, 166, 70, 22, 1, new Color(0.9f, 0.92f, 0.95f, 0.75f)); for (int i = 0; i < 5; i++) p.Box(91, 40 + i * 22, 150, 1.5f, 0, P(0x9C8A30, 0.4f)); }); n0.rectTransform.localRotation = Quaternion.Euler(0, 0, -5); Text note = Ui.Label(n0.transform, "Código de hoy:\n<size=40>" + code + "</size>", 21, TextAnchor.MiddleCenter, P(0x2B3A78)); note.fontStyle = FontStyle.BoldAndItalic; Ui.Fill(note.rectTransform, 10);
        screen = Txt("", -100, 156, 260, 50, 34, P(0x57FF8B));
        for (int i = 0; i < 10; i++) { int n = (i + 1) % 10; float x = i == 9 ? -100 : -188 + i % 3 * 88, y = i == 9 ? -132 : 84 - i / 3 * 72; k[n] = Btn(n.ToString(), x, y, 80, 66, () => Press(n), P(0xD3DBE3), 28); }
    }
    void Press(int n)
    {
        if (Finished) return;
        typed += n; screen.text = typed; if (typed.Length < 5) return;
        if (typed == code) { Session.I.Send(M.Fix, w => { w.Write((byte)station); w.Write((byte)1); }); Finish("Correcto. Si sigue la alarma, falta la otra consola"); }
        else { typed = ""; screen.text = "ERROR"; Sfx.Play("error", 0.6f); }
    }
    public override IEnumerator Solve() { foreach (char c in code) { Click(k[c - '0']); yield return null; } }
}

public class CommsGame : Minigame
{
    public override string Title => "Arreglar las comunicaciones";
    Image dial; Wave wave; float value, target, good;
    protected override void Build()
    {
        target = Rnd(0.15f, 0.85f); value = target > 0.5f ? 0 : 1; Back("radio", p =>
        {
            p.Hole(320, 298, 560, 170, 14, P(0x0B2A1C)); for (int i = 1; i < 14; i++) p.Box(40 + i * 40, 298, 1.2f, 166, 0, P(0x2FAE68, 0.35f)); for (int i = 1; i < 5; i++) p.Box(320, 213 + i * 34, 556, 1.2f, 0, P(0x2FAE68, 0.35f)); p.Hole(320, 130, 470, 12, 6, P(0x0D1013)); for (int i = 0; i <= 22; i++) p.Box(100 + i * 20, 172, 2.5f, i % 5 == 0 ? 20 : 11, 0, P(0x1D2229));
            foreach (float x in new[] { 44f, 596 }) for (int i = 0; i < 5; i++) p.Box(x, 100 + i * 15, 46, 6, 3, P(0x1B1F25));
        });
        wave = Ui.Empty(area, "Onda").gameObject.AddComponent<Wave>(); wave.raycastTarget = false; wave.color = P(0x57FF8B); Ui.At(wave, 0.5f, 0.5f, 0, 88, 540, 150);
        dial = Pic("perilla_radio", -220 + 440 * value, -80, 84, 84, p => { p.Oval(42, 42, 38, 38, Tone.V(P(0x2A3038), P(0x59636F)), 3); for (int i = 0; i < 20; i++) { float a = i * Mathf.PI / 10; p.Stroke(P(0x14171C), 3, 0, false, false, 42 + Mathf.Cos(a) * 31, 42 + Mathf.Sin(a) * 31, 42 + Mathf.Cos(a) * 37, 42 + Mathf.Sin(a) * 37); } p.Oval(42, 42, 25, 25, Tone.Ball(P(0x8D99A6)), 2); p.Box(42, 58, 5, 16, 2, P(0xFF4A3A)); }, null, true);
        Drag.On(dial, area, null, p => { if (Finished) return; value = Mathf.Clamp01((p.x + 220) / 440); dial.rectTransform.anchoredPosition = new Vector2(-220 + 440 * value, -80); dial.rectTransform.localRotation = Quaternion.Euler(0, 0, -value * 540); });
    }
    protected override void Tick()
    {
        float off = Mathf.Abs(value - target); wave.noise = Mathf.Min(34, off * 100); wave.SetVerticesDirty();
        bool clean = off < 0.03f; good = clean ? good + Time.unscaledDeltaTime : 0; wave.color = clean ? P(0x57FF8B) : P(0xFFC23B); info.text = clean ? "Señal limpia, no la muevas..." : "Busca la frecuencia sin ruido";
        if (Session.I.sabotage != Sabotage.Comms) { Finish("Comunicaciones restablecidas"); return; }
        if (good > 1.2f) { Session.I.Send(M.Fix, w => { w.Write((byte)station); w.Write((byte)1); }); good = -2; }
    }
    public override IEnumerator Solve() { Down(dial, dial.rectTransform.anchoredPosition); Move(dial, new Vector2(-220 + 440 * target, -80)); while (!Finished) yield return null; }
}

/// Línea de osciloscopio.
public class Wave : MaskableGraphic
{
    public float noise;
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear(); const int n = 130; var q = new Vector2[n]; for (int i = 0; i < n; i++) q[i] = new Vector2(-268 + i * 536f / (n - 1), 44 * Mathf.Sin(i * 0.16f + Time.unscaledTime * 6) + UnityEngine.Random.Range(-noise, noise));
        for (int i = 0; i < n; i++) { Vector2 d = (q[Mathf.Min(n - 1, i + 1)] - q[Mathf.Max(0, i - 1)]).normalized, o = new Vector2(-d.y, d.x) * 2.4f; vh.AddVert(q[i] + o, color, Vector2.zero); vh.AddVert(q[i] - o, color, Vector2.zero); if (i > 0) { int a = i * 2; vh.AddTriangle(a - 2, a - 1, a + 1); vh.AddTriangle(a - 2, a + 1, a); } }
    }
}
