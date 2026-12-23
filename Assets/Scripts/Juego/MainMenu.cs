using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Pantalla de inicio: el espacio con tripulantes flotando, el título y las páginas de cada botón.
public partial class GameUi
{
    enum Page { Home, Online, Local, Help }
    Page page; GameObject[] pages; GameObject roomPage; Cine intro; RectTransform logo;
    Text menuError, pageTitle, pageHint; Button createButton, joinButton; InputField nameField, codeField; readonly List<Image> menuColors = new List<Image>(); RectTransform menuCrew; int menuColor = -1; Look menuLook;

    void BuildMenu()
    {
        menu = Screen("Inicio", Paint.C(0x080C22)); Transform m = menu.transform; m.gameObject.AddComponent<MenuSky>(); pages = new GameObject[4]; for (int i = 0; i < 4; i++) pages[i] = Ui.Fill(Ui.Empty(m, ((Page)i).ToString())).gameObject;

        logo = Ui.At(Ui.Empty(m, "Título"), 0.5f, 1, 0, -38, 1100, 150); Text t = Ui.Label(logo, "AMONGUS <color=#FF3B46>3D</color>", 104, TextAnchor.MiddleCenter); t.font = Ui.Comic; t.fontStyle = FontStyle.Bold; t.horizontalOverflow = HorizontalWrapMode.Overflow; Ui.Fill(t.rectTransform);
        foreach (float w in new[] { 3f, 7f }) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = Paint.Ink; o.effectDistance = new Vector2(w, -w); }

        // portada
        Transform h = pages[0].transform; Text sub = Ui.Label(h, "Confía en todos... menos en uno", 20, TextAnchor.MiddleCenter, new Color(0.75f, 0.83f, 1)); sub.gameObject.AddComponent<Outline>().effectColor = Paint.Ink; Ui.At(sub, 0.5f, 1, 0, -186, 700, 30);
        Big(h, "JUGAR EN LÍNEA", "Con amigos en cualquier lugar", Paint.C(0x2BD45A), 10, 10, () => Go(Page.Online)); Big(h, "RED LOCAL", "En la misma casa o por VPN", Paint.C(0x3FA0FF), 1, -100, () => Go(Page.Local));
        float x = -158; foreach (var (name, tint, act) in new (string, Color, Action)[] { ("CÓMO JUGAR", Paint.C(0xFFC233), () => Go(Page.Help)), ("OPCIONES", Paint.C(0xB57BFF), () => pauseOpen = true), ("SALIR", Paint.C(0xFF4650), Application.Quit) }) { Ui.At(Framed(h, name, tint, 18, act), 0.5f, 0.5f, x, -196, 148, 54); x += 158; }
        Ui.At(Ui.Label(m, "Jadx y Luito Corporation", 15, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.5f)), 0, 0, 20, 12, 400, 24); Ui.At(Ui.Label(m, "v" + Application.version, 15, TextAnchor.MiddleRight, new Color(1, 1, 1, 0.5f)), 1, 0, -20, 12, 200, 24);

        // crear o entrar: la misma tarjeta para internet y red local
        RectTransform g = Ui.Fill(Ui.Empty(m, "Sala")); roomPage = g.gameObject; Image card = Frame(g); Ui.At(card, 0.5f, 0.5f, 0, -74, 780, 440); Transform c = card.transform;
        pageTitle = Ui.Label(c, "", 28, TextAnchor.MiddleLeft); pageTitle.font = Ui.Comic; Ui.At(pageTitle, 0, 1, 30, -14, 480, 42); Ui.At(Framed(c, "VOLVER", Paint.C(0xFF4650), 17, () => Go(Page.Home)), 1, 1, -22, -16, 124, 40);
        menuCrew = Ui.At(Ui.Empty(c, "Vista"), 0, 1, 24, -62, 150, 176); Ui.At(Ui.Label(c, "Tu nombre", 17), 0, 1, 190, -66, 300, 24); nameField = Ui.Field(c, "Jugador", 12); Ui.At(nameField, 0, 1, 190, -92, 560, 42); nameField.text = s.MyName; nameField.onEndEdit.AddListener(v => { s.MyName = v; nameField.text = s.MyName; });
        for (int i = 0; i < Palette.Colors.Length; i++)
        {
            int k = i; Button b = Ui.Button(c, "", () => s.MyColor = k, Color.white); Ui.At(b, 0, 1, 190 + i % 8 * 48, -146 - i / 8 * 44, 38, 38); b.image.sprite = Ui.Circle; b.image.type = Image.Type.Simple;
            Image f = Ui.Dot(b.transform, Palette.Get(i)); f.raycastTarget = false; Ui.Fill(f.rectTransform, 4); menuColors.Add(b.image);
        }
        Image line = Ui.Box(c, new Color(1, 1, 1, 0.14f), false); Ui.At(line, 0.5f, 1, 0, -246, 720, 2);
        createButton = Framed(c, "CREAR SALA", Paint.C(0x2BD45A), 24, () => Host(page == Page.Online)); Ui.At(createButton, 0, 1, 30, -262, 350, 108); Ui.At(Ui.Label(c, "¿Te pasaron un código?", 17), 0, 1, 400, -258, 350, 26);
        codeField = Ui.Field(c, "Código", 9, 26); Ui.At(codeField, 0, 1, 400, -288, 206, 52); codeField.onValueChanged.AddListener(v => { if (v != v.ToUpperInvariant()) codeField.text = v.ToUpperInvariant(); }); joinButton = Framed(c, "ENTRAR", Paint.C(0x3FA0FF), 20, Join); Ui.At(joinButton, 0, 1, 616, -288, 134, 52);
        pageHint = Ui.Label(c, "", 14, TextAnchor.UpperLeft, new Color(0.7f, 0.77f, 0.88f)); Ui.At(pageHint, 0, 1, 400, -346, 350, 40); menuError = Ui.Label(c, "", 16, TextAnchor.MiddleCenter); Ui.At(menuError, 0.5f, 0, 0, 8, 730, 48);

        // cómo jugar
        Image help = Frame(pages[3].transform); Ui.At(help, 0.5f, 0.5f, 0, -74, 900, 440); Transform q = help.transform; Text ht = Ui.Label(q, "CÓMO JUGAR", 28); ht.font = Ui.Comic; Ui.At(ht, 0, 1, 30, -14, 480, 42); Ui.At(Framed(q, "VOLVER", Paint.C(0xFF4650), 17, () => Go(Page.Home)), 1, 1, -22, -16, 124, 40);
        void Team(float px, string name, Color tint, Look who, string text)
        {
            Image b = Ui.Box(q, Color.Lerp(tint, Ui.Dark, 0.75f)); b.raycastTarget = false; Ui.At(b, 0, 1, px, -70, 412, 164); Ui.At(Ui.Crew(b.transform, who), 0, 0.5f, 10, 0, 104, 140);
            Ui.At(Ui.Label(b.transform, $"<b>{name}</b>", 22, TextAnchor.UpperLeft, tint), 0, 1, 124, -14, 270, 30); Ui.At(Ui.Label(b.transform, text, 16, TextAnchor.UpperLeft), 0, 1, 124, -46, 276, 112);
        }
        Team(30, "Tripulantes", Paint.C(0x5FC8FF), Wear(10, 2), "Hagan todas las tareas o descubran a los impostores. Si ven un cadáver, repórtenlo y voten."); Team(458, "Impostores", Paint.C(0xFF5560), Wear(0, 7), "Finge que haces tareas, sabotea, usa las ventilaciones y elimina a todos sin que te descubran.");
        if (TouchPad.On)
        {
            string[,] tips = { { "Izquierda", "Arrastra el dedo para caminar" }, { "Derecha", "Arrastra el dedo para mirar" }, { "Botones", "Usar, reportar, mapa y lo de tu papel" }, { "MIC", "Prende o apaga tu micrófono" }, { "VISTA", "Primera o tercera persona" }, { "MENÚ", "Opciones y salir de la sala" } };
            for (int i = 0; i < 6; i++) { Image cap = Ui.Box(q, Color.white); cap.raycastTarget = false; Ui.At(cap, 0, 1, 30 + i % 2 * 428, -252 - i / 2 * 56, 104, 42); Ui.Fill(Ui.Label(cap.transform, $"<b>{tips[i, 0]}</b>", 17, TextAnchor.MiddleCenter, Paint.Ink).rectTransform); Ui.At(Ui.Label(q, tips[i, 1], 17), 0, 1, 144 + i % 2 * 428, -252 - i / 2 * 56, 306, 42); }
        }
        string[,] keys = { { "WASD", "Moverse" }, { "E", "Usar" }, { "R", "Reportar" }, { "Q", "Matar" }, { "F", "Ventilación" }, { "G", "Habilidad" }, { "Tab", "Mapa o menú" }, { "M", "Micrófono" }, { "O", "Perspectiva" }, { "Esc", "Opciones" }, { "Enter", "Empezar" }, { "C", "Copiar código" } };
        for (int i = 0; i < 12 && !TouchPad.On; i++) { Image cap = Ui.Box(q, Color.white); cap.raycastTarget = false; Ui.At(cap, 0, 1, 30 + i % 4 * 214, -252 - i / 4 * 56, 62, 42); Ui.Fill(Ui.Label(cap.transform, $"<b>{keys[i, 0]}</b>", 17, TextAnchor.MiddleCenter, Paint.Ink).rectTransform); Ui.At(Ui.Label(q, keys[i, 1], 17), 0, 1, 102 + i % 4 * 214, -252 - i / 4 * 56, 138, 42); }
        Go(Page.Home); if (Stage.CanDraw && !Application.isBatchMode) intro = Cine.Intro(root);
    }

    /// Tarjeta oscura con borde claro.
    static Image Frame(Transform p) { Image i = Ui.Box(p, Color.white), d = Ui.Box(i.transform, Paint.C(0x0B1020)); d.raycastTarget = false; Ui.Fill(d.rectTransform, 4); return i; }
    /// Botón negro con borde de color que crece y se ilumina al pasar el mouse.
    static Button Framed(Transform p, string text, Color tint, int size, Action click)
    {
        Button b = Ui.Button(p, text, click, tint, size); b.GetComponentInChildren<Text>().fontStyle = FontStyle.Bold; Image d = Ui.Box(b.transform, Paint.C(0x0B1020)); d.raycastTarget = false; Ui.Fill(d.rectTransform, 4); d.transform.SetAsFirstSibling();
        var h = b.gameObject.AddComponent<MenuHover>(); h.inside = d; h.tint = tint; return b;
    }
    static void Big(Transform p, string title, string hint, Color tint, int color, float y, Action click)
    {
        Button b = Framed(p, "", tint, 30, click); b.name = "Botón " + title; Ui.At(b, 0.5f, 0.5f, 0, y, 464, 98); Ui.At(Ui.Crew(b.transform, Wear(color, color == 1 ? 17 : 4)), 0, 0.5f, 18, 2, 70, 84);
        Text t = Ui.Label(b.transform, title, 31); t.font = Ui.Comic; t.horizontalOverflow = HorizontalWrapMode.Overflow; Ui.At(t, 0, 0.5f, 106, 13, 340, 42); Ui.At(Ui.Label(b.transform, hint, 16, TextAnchor.MiddleLeft, new Color(0.8f, 0.87f, 0.95f)), 0, 0.5f, 107, -20, 340, 24);
    }

    void Go(Page p)
    {
        page = p; s.error = ""; codeField.text = ""; for (int i = 0; i < pages.Length; i++) pages[i].SetActive(i == (int)p); bool net = p == Page.Online; roomPage.SetActive(net || p == Page.Local); logo.localScale = Vector3.one * (p == Page.Home ? 1 : 0.72f); logo.anchoredPosition = new Vector2(0, p == Page.Home ? -38 : 2);
        pageTitle.text = net ? "JUGAR EN LÍNEA" : "RED LOCAL"; pageTitle.color = net ? Paint.C(0x2BD45A) : Paint.C(0x3FA0FF); pageHint.text = net ? "El código de internet tiene 6 caracteres." : "El código de red local tiene 7 letras. Deben estar en la misma red o VPN.";
        createButton.SetText("CREAR SALA\n<size=15>" + (net ? "y pasarle el código a tus amigos" : "para los que están en tu red") + "</size>");
    }
    void Host(bool net) { s.MyName = nameField.text; s.Host(net); }
    void Join() { s.MyName = nameField.text; s.Join(codeField.text); }
    void UpdateMenu()
    {
        logo.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * 1.1f) * 0.8f);
        if (page == Page.Home && !string.IsNullOrEmpty(s.error)) { string e = s.error; Go(Page.Online); s.error = e; } // si te sacaron de una sala, se ve por qué
        createButton.interactable = joinButton.interactable = !s.busy; menuError.text = s.busy ? "Conectando..." : s.error; menuError.color = s.busy ? Color.white : new Color(1, 0.6f, 0.5f);
        Look mine = s.MyLook; if (menuColor == s.MyColor && mine.Equals(menuLook)) return;
        menuColor = s.MyColor; menuLook = mine; for (int i = 0; i < menuColors.Count; i++) menuColors[i].color = i == menuColor ? Color.white : new Color(1, 1, 1, 0);
        Ui.Clear(menuCrew); Ui.Fill(Ui.Crew(menuCrew, mine));
    }
}

public class MenuHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Image inside; public Color tint; bool over; Button button;
    void Awake() => button = GetComponent<Button>();
    public void OnPointerEnter(PointerEventData e) { if (button.interactable) Sfx.Play("clic", 0.18f); over = true; }
    public void OnPointerExit(PointerEventData e) => over = false;
    void OnDisable() { over = false; transform.localScale = Vector3.one; }
    void Update()
    {
        bool on = over && button.interactable; float k = 1 - Mathf.Exp(-16 * Time.unscaledDeltaTime); transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * (on ? 1.045f : 1), k); inside.color = Color.Lerp(inside.color, on ? Color.Lerp(tint, Paint.Ink, 0.55f) : Paint.C(0x0B1020), k);
    }
}

/// Estrellas y tripulantes que cruzan flotando por detrás del menú.
public class MenuSky : MonoBehaviour
{
    class Floater { public Tripulante crew; public Vector3 at, v, spin; public Quaternion turn; }
    static readonly float[] Depth = { 0, 5, -1.5f, 7, 2.5f, 4 }, Height = { 1.4f, 3.6f, -2.7f, -3.4f, 2.2f, -0.6f };
    readonly List<(RectTransform r, float v)> stars = new List<(RectTransform, float)>(); readonly List<Floater> all = new List<Floater>(); Stage stage; int next;
    static float Rnd(float a, float b) => UnityEngine.Random.Range(a, b);
    static float Edge(float z) => (12 + z) * 0.56f + 1.6f;
    void Start()
    {
        for (int i = 0; i < 130; i++) { float z = Rnd(0, 1); Image d = Ui.Dot(transform, new Color(1, 1, 1, 0.2f + 0.7f * z)); d.raycastTarget = false; stars.Add((Ui.At(d, 0.5f, 0.5f, Rnd(-900, 900), Rnd(-480, 480), 1.5f + 3 * z, 1.5f + 3 * z), 4 + 26 * z)); d.transform.SetSiblingIndex(i); }
        foreach (var (tint, x, y, w) in new[] { (Paint.C(0x6A35D8, 0.42f), -420, 170, 1300), (Paint.C(0x1F6BE0, 0.4f), 460, -190, 1400) }) { Image g = Ui.Box(transform, tint, false, "Nebulosa"); g.sprite = Art.Glow; g.raycastTarget = false; Ui.At(g, 0.5f, 0.5f, x, y, w, w * 0.62f); g.transform.SetSiblingIndex(0); }
        if (!Stage.CanDraw) return;
        stage = Stage.Create(1920, 1080, new Vector3(0, 0, -12), Vector3.zero, 34); RawImage view = stage.Show(transform); Cine.Cover(view); view.transform.SetSiblingIndex(stars.Count + 2); for (int i = 0; i < Depth.Length; i++) Launch(i);
    }
    void Launch(int slot)
    {
        // Cada uno tiene su altura y su distancia: unos cerca y otros lejos.
        bool first = all.Count <= slot; int n = next++; float z = Depth[slot], dir = slot % 2 == 0 ? 1 : -1, from = first ? Rnd(-0.85f, 0.4f) : -1;
        var look = new Look { color = (byte)((n * 7 + 3) % Palette.Colors.Length), hat = (byte)(1 + (n * 5 + 2) % 20) }; Tripulante t = stage.Crew(look, Vector3.zero, 0, 1.25f, Mathf.Lerp(1, 0.55f, Mathf.Clamp01(z / 7))); t.Pose(0.4f + n, 0.8f);
        var f = new Floater { crew = t, at = new Vector3(dir * from * Edge(z), Height[slot] + Rnd(-0.5f, 0.5f), z), v = new Vector3(dir * Rnd(0.45f, 0.85f), Rnd(-0.06f, 0.06f), 0), spin = new Vector3(Rnd(-14, 14), Rnd(-10, 10), -dir * Rnd(14, 34)), turn = Quaternion.Euler(Rnd(-20, 20), 180 + Rnd(-50, 50), Rnd(0, 360)) };
        if (first) all.Add(f); else all[slot] = f;
    }
    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f); foreach (var d in stars) { Vector2 p = d.r.anchoredPosition; p.x -= d.v * dt; if (p.x < -900) p.x = 900; d.r.anchoredPosition = p; }
        for (int i = 0; i < all.Count; i++)
        {
            Floater f = all[i]; f.at += f.v * dt; f.turn = Quaternion.Euler(f.spin * dt) * f.turn; if (Mathf.Abs(f.at.x) > Edge(f.at.z) + 0.1f && f.at.x * f.v.x > 0) { Destroy(f.crew.gameObject); Launch(i); f = all[i]; }
            f.crew.transform.localRotation = f.turn; f.crew.transform.localPosition = f.at - f.turn * new Vector3(0, 0.8f, 0);
        }
    }
}
