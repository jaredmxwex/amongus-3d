using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Piezas para armar la interfaz desde código.
public static class Ui
{
    static Font font, comic; static Sprite round, circle;
    public static readonly Color Dark = new Color(0.07f, 0.09f, 0.14f, 0.985f), Card = new Color(0.14f, 0.18f, 0.26f, 1), Blue = new Color(0.16f, 0.5f, 0.78f), Green = new Color(0.16f, 0.6f, 0.3f), Red = new Color(0.8f, 0.17f, 0.2f), Grey = new Color(0.3f, 0.35f, 0.43f), Yellow = new Color(1, 0.85f, 0.2f);
    /// Las letras van dentro del juego: la de Unity depende de la Arial de Windows, y en Linux (Wine) no salía ningún texto.
    public static Font Font => font != null ? font : font = Own("LiberationSans");
    static Font Own(string n) => Resources.Load<Font>("Fuentes/" + n) is Font f && f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    /// Letra gruesa de los títulos.
    public static Font Comic => comic != null ? comic : comic = Own("ArchivoBlack");
    public static Sprite Round => round != null ? round : round = Make(48, 12);
    public static Sprite Circle => circle != null ? circle : circle = Make(96, 48);

    static Sprite Make(int n, float r)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave }; var px = new Color32[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float dx = Mathf.Max(0, Mathf.Abs(x + 0.5f - n / 2f) - (n / 2f - r)), dy = Mathf.Max(0, Mathf.Abs(y + 0.5f - n / 2f) - (n / 2f - r));
            px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy))));
        }
        t.SetPixels32(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one / 2, 100, 0, SpriteMeshType.FullRect, Vector4.one * Mathf.Min(r, n / 2f - 1));
    }

    public static bool Typing => EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null && EventSystem.current.currentSelectedGameObject.TryGetComponent(out InputField f) && f.isFocused;

    /// Ancla y pivote en (ax, ay), de 0 a 1; posición y tamaño en unidades de 1280 x 720.
    public static RectTransform At(Component c, float ax, float ay, float x, float y, float w, float h)
    {
        var r = (RectTransform)c.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(ax, ay); r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); return r;
    }
    public static RectTransform Fill(RectTransform r, float m = 0) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.one * m; r.offsetMax = -Vector2.one * m; return r; }
    public static RectTransform Empty(Transform parent, string name) { var g = new GameObject(name, typeof(RectTransform)); g.transform.SetParent(parent, false); return (RectTransform)g.transform; }

    public static Image Box(Transform parent, Color c, bool rounded = true, string name = "Caja")
    {
        var i = Empty(parent, name).gameObject.AddComponent<Image>(); i.color = c; if (rounded) { i.sprite = Round; i.type = Image.Type.Sliced; } return i;
    }
    public static Image Dot(Transform parent, Color c) { Image i = Box(parent, c, false, "Círculo"); i.sprite = Circle; return i; }

    public static Text Label(Transform parent, string text, int size = 18, TextAnchor align = TextAnchor.MiddleLeft, Color? color = null)
    {
        var t = Empty(parent, "Texto").gameObject.AddComponent<Text>(); t.font = Font; t.text = text; t.fontSize = size; t.alignment = align; t.color = color ?? Color.white; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
    }

    public static Button Button(Transform parent, string text, Action click, Color? color = null, int size = 18)
    {
        Image i = Box(parent, color ?? Blue, true, "Botón " + text); var b = i.gameObject.AddComponent<Button>(); b.targetGraphic = i;
        ColorBlock cb = b.colors; cb.highlightedColor = new Color(0.85f, 0.85f, 0.85f); cb.pressedColor = new Color(0.65f, 0.65f, 0.65f); cb.selectedColor = Color.white; cb.disabledColor = new Color(1, 1, 1, 0.35f); b.colors = cb;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        if (click != null) b.onClick.AddListener(() => { try { Sfx.Play("clic", 0.5f); } catch (Exception e) { Debug.LogException(e); } click(); } /* sin sonido, el botón igual funciona */);
        Fill(Label(b.transform, text, size, TextAnchor.MiddleCenter).rectTransform, 3); return b;
    }
    public static void SetText(this Button b, string s) { Text t = b.GetComponentInChildren<Text>(); if (t.text != s) t.text = s; }

    public static InputField Field(Transform parent, string hint, int limit, int size = 20)
    {
        Image i = Box(parent, new Color(0.03f, 0.04f, 0.07f)); var f = i.gameObject.AddComponent<InputField>(); f.targetGraphic = i;
        Text p = Label(i.transform, hint, size, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.35f)), t = Label(i.transform, "", size); Fill(p.rectTransform, 10); Fill(t.rectTransform, 10);
        t.supportRichText = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; f.textComponent = t; f.placeholder = p; f.characterLimit = limit; f.navigation = new Navigation { mode = Navigation.Mode.None }; return f;
    }

    public static Slider Slider(Transform parent, float min, float max, float value, Action<float> change)
    {
        RectTransform r = Empty(parent, "Deslizador"); var s = r.gameObject.AddComponent<Slider>();
        Image bg = Box(r, new Color(0.03f, 0.04f, 0.07f)); bg.rectTransform.anchorMin = new Vector2(0, 0.35f); bg.rectTransform.anchorMax = new Vector2(1, 0.65f); bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
        RectTransform area = Fill(Empty(r, "Zona")); area.offsetMin = new Vector2(10, 0); area.offsetMax = new Vector2(-10, 0);
        Image h = Dot(area, Color.white); h.rectTransform.sizeDelta = new Vector2(22, 0); s.handleRect = h.rectTransform; s.targetGraphic = h;
        s.minValue = min; s.maxValue = max; s.value = value; s.navigation = new Navigation { mode = Navigation.Mode.None }; s.onValueChanged.AddListener(v => change(v)); return s;
    }

    /// Lista con desplazamiento; devuelve el contenedor donde van los elementos.
    public static RectTransform Scroll(Transform parent, out ScrollRect scroll)
    {
        Image view = Box(parent, new Color(0, 0, 0, 0.3f), true, "Lista"); view.gameObject.AddComponent<RectMask2D>(); scroll = view.gameObject.AddComponent<WheelScroll>();
        RectTransform c = Empty(view.transform, "Contenido"); c.anchorMin = new Vector2(0, 1); c.anchorMax = Vector2.one; c.pivot = new Vector2(0.5f, 1); c.offsetMin = c.offsetMax = Vector2.zero;
        scroll.content = c; scroll.horizontal = false; scroll.scrollSensitivity = 30; scroll.movementType = ScrollRect.MovementType.Clamped; return c;
    }
    public static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) { t.GetChild(i).gameObject.SetActive(false); UnityEngine.Object.Destroy(t.GetChild(i).gameObject); } }

    /// Retrato del personaje 3D de ese color, sin deformarse.
    public static RectTransform Crew(Transform parent, Look look, float alpha = 1, bool tiny = false)
    {
        RectTransform r = Empty(parent, "Tripulante"); var i = Empty(r, "Retrato").gameObject.AddComponent<RawImage>(); i.texture = Portrait.Get(look, tiny); i.raycastTarget = false; i.color = i.texture == null ? Palette.Get(look.color) : new Color(1, 1, 1, alpha);
        var f = i.gameObject.AddComponent<AspectRatioFitter>(); f.aspectMode = AspectRatioFitter.AspectMode.FitInParent; f.aspectRatio = 0.78f; return r;
    }
    /// Solo la cabeza y el visor, para las tarjetas de la votación.
    public static RawImage Bust(Transform parent, Look look)
    {
        var i = Empty(parent, "Busto").gameObject.AddComponent<RawImage>(); i.texture = Portrait.Get(look); i.raycastTarget = false; i.uvRect = new Rect(0, 0.3f, 1, 0.64f); i.color = i.texture == null ? Palette.Get(look.color) : Color.white; return i;
    }
}

/// Lista que se mueve con la rueda (o con el dedo, en celular). Con mouse no se arrastra: si no, mover un poco el mouse al hacer clic anulaba el botón.
public class WheelScroll : ScrollRect
{
    Image bar;
    public override void OnInitializePotentialDrag(PointerEventData e) { if (TouchPad.On) base.OnInitializePotentialDrag(e); else e.pointerDrag = null; }
    public override void OnBeginDrag(PointerEventData e) { if (TouchPad.On) base.OnBeginDrag(e); }
    public override void OnDrag(PointerEventData e) { if (TouchPad.On) base.OnDrag(e); }
    protected override void LateUpdate()
    {
        base.LateUpdate(); if (!Application.isPlaying || content == null) return; float view = ((RectTransform)transform).rect.height, all = content.rect.height; bool need = all > view + 2;
        if (bar == null) { if (!need) return; bar = Ui.Box(transform, new Color(1, 1, 1, 0.45f), true, "Barra"); bar.raycastTarget = false; }
        bar.gameObject.SetActive(need); if (need) { float h = Mathf.Max(40, view * view / all); Ui.At(bar, 1, 1, -3, -(view - h) * Mathf.Clamp01(1 - verticalNormalizedPosition), 6, h); bar.transform.SetAsLastSibling(); }
    }
}

/// Avisa cuando se aprieta, se arrastra o se suelta un elemento, con la posición dentro del panel.
public class Drag : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IInitializePotentialDragHandler
{
    public void OnInitializePotentialDrag(PointerEventData e) { if (TouchPad.On) e.useDragThreshold = false; }
    public RectTransform area; public Action<Vector2> down, move, up; public bool Held { get; private set; }
    Vector2 Pos(PointerEventData e) { RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out Vector2 p); return p; }
    public void OnPointerDown(PointerEventData e) { Held = true; down?.Invoke(Pos(e)); }
    public void OnDrag(PointerEventData e) => move?.Invoke(Pos(e));
    public void OnPointerUp(PointerEventData e) { Held = false; up?.Invoke(Pos(e)); }
    void OnDisable() => Held = false;
    public static Drag On(Component c, RectTransform area, Action<Vector2> down = null, Action<Vector2> move = null, Action<Vector2> up = null)
    { var d = c.gameObject.AddComponent<Drag>(); d.area = area; d.down = down; d.move = move; d.up = up; return d; }
}
