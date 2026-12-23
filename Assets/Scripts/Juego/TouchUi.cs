using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// Controles de celular: palanca para caminar, arrastrar para mirar y botones en vez de teclas.
public class TouchPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    /// Verdadero en celulares. En la PC solo si se abre con -tactil, para probar.
    public static readonly bool On = Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "-tactil") >= 0;
    public static Vector2 Move { get; private set; }
    static Vector2 look; const float Reach = 78;
    /// Cuánto se arrastró para mirar desde la última vez, en unidades de 1280 x 720.
    public static Vector2 TakeLook() { Vector2 v = look; look = Vector2.zero; return v; }

    RectTransform ring, knob; Canvas canvas; int moveId = int.MinValue, lookId = int.MinValue; Vector2 origin;
    static readonly Vector2 Home = new Vector2(150, 150);

    public static TouchPad Make(Transform parent, Transform safe)
    {
        Image i = Ui.Box(parent, Color.clear, false, "Zona táctil"); Ui.Fill(i.rectTransform); i.raycastTarget = true; i.transform.SetAsFirstSibling(); var p = i.gameObject.AddComponent<TouchPad>();
        Image r = Ui.Dot(safe, new Color(1, 1, 1, 0.16f)); r.name = "Palanca"; r.raycastTarget = false; p.ring = Ui.At(r, 0, 0, 0, 0, 190, 190); p.ring.pivot = Vector2.one / 2; p.ring.anchoredPosition = Home;
        Image k = Ui.Dot(r.transform, new Color(1, 1, 1, 0.55f)); k.raycastTarget = false; p.knob = Ui.At(k, 0.5f, 0.5f, 0, 0, 84, 84); p.canvas = parent.GetComponentInParent<Canvas>(true); return p;
    }

    Vector2 Local(Vector2 screen) { RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)ring.parent, screen, null, out Vector2 q); return q - ((RectTransform)ring.parent).rect.min; }
    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
    public void OnPointerDown(PointerEventData e)
    {
        if (e.position.x < Screen.width * 0.42f) { if (moveId != int.MinValue) return; moveId = e.pointerId; origin = Local(e.position); ring.anchoredPosition = origin; }
        else if (lookId == int.MinValue) lookId = e.pointerId;
    }
    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId == moveId) { Vector2 d = Vector2.ClampMagnitude(Local(e.position) - origin, Reach); knob.anchoredPosition = d; float m = d.magnitude / Reach; Move = m < 0.12f ? Vector2.zero : d.normalized * Mathf.Min(1, m * 1.25f); }
        else if (e.pointerId == lookId) look += e.delta / canvas.scaleFactor;
    }
    public void OnPointerUp(PointerEventData e) { if (e.pointerId == moveId) Release(); else if (e.pointerId == lookId) lookId = int.MinValue; }
    void Release() { moveId = int.MinValue; Move = Vector2.zero; if (knob != null) knob.anchoredPosition = Vector2.zero; if (ring != null) ring.anchoredPosition = Home; }
    void OnDisable() { Release(); lookId = int.MinValue; look = Vector2.zero; }
    void OnApplicationFocus(bool f) { if (!f) OnDisable(); }
}

/// Marco que deja libre la muesca y las esquinas redondas de la pantalla.
public class SafeArea : MonoBehaviour
{
    Rect last;
    void OnEnable() => last = default;
    void Update()
    {
        Rect a = Screen.safeArea; if (a == last || Screen.width == 0) return; last = a; var r = (RectTransform)transform;
        r.anchorMin = new Vector2(a.xMin / Screen.width, a.yMin / Screen.height); r.anchorMax = new Vector2(a.xMax / Screen.width, a.yMax / Screen.height); r.offsetMin = r.offsetMax = Vector2.zero;
    }
}

/// Baja un poco la nitidez del 3D cuando el celular no llega a una velocidad cómoda, y la sube si le sobra.
public class MobileQuality : MonoBehaviour
{
    public static bool Saver { get => PlayerPrefs.GetInt("cel_ahorro", 0) == 1; set { PlayerPrefs.SetInt("cel_ahorro", value ? 1 : 0); if (I != null) I.Apply(); } }
    public static float Scale { get; private set; } = 0.85f; public static float Fps { get; private set; }
    static MobileQuality I; const float Min = 0.5f; float ceiling = 0.9f, time; int frames;

    void Awake() { I = this; Screen.sleepTimeout = SleepTimeout.NeverSleep; Apply(); }
    void Apply() { ceiling = Saver ? 0.6f : 0.9f; Application.targetFrameRate = Saver ? 30 : 60; Set(Saver ? 0.6f : 0.85f); time = 0; frames = 0; }
    void Set(float v) { Scale = Mathf.Clamp(v, Min, 1); if (UniversalRenderPipeline.asset != null) UniversalRenderPipeline.asset.renderScale = Scale; }
    void Update()
    {
        if (Time.unscaledDeltaTime > 0.5f) { time = 0; frames = 0; return; } // una carga no cuenta
        time += Time.unscaledDeltaTime; frames++; if (time < 3) return; Fps = frames / time; time = 0; frames = 0; float goal = Application.targetFrameRate;
        if (Fps < goal * 0.6f && Scale > Min) { ceiling = Mathf.Max(Min, Scale - 0.05f); Set(Scale - 0.1f); } else if (Fps > goal * 0.93f && Scale < ceiling) Set(Scale + 0.05f);
    }
}

public partial class GameUi
{
    RectTransform safe; GameObject bar; Button micTouch, talkTouch, viewTouch, copyTouch, roomTouch, startTouch; readonly List<Button> ventTouch = new List<Button>();

    void BuildTouch()
    {
        if (!TouchPad.On) return; gameObject.AddComponent<MobileQuality>();
        int near = Mathf.RoundToInt((UnityEngine.Screen.dpi > 0 ? UnityEngine.Screen.dpi : 300) * 0.06f); EventSystem.current.pixelDragThreshold = Mathf.Max(10, near); // un dedo siempre se mueve un poco al tocar
        TouchPad.Make(hud.transform, safe); foreach (Act a in acts) { Act k = a; a.icon.raycastTarget = true; Button b = a.icon.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.navigation = new Navigation { mode = Navigation.Mode.None }; b.onClick.AddListener(() => Press(k.key.text)); a.key.transform.parent.gameObject.SetActive(false); }
        foreach (Act a in acts) a.go.transform.SetAsLastSibling();
        Ui.At(hudMic, 0.5f, 0, 0, 30, 500, 26).pivot = new Vector2(0.5f, 0); hudMic.alignment = TextAnchor.LowerCenter; Ui.At(micBar.transform.parent.GetComponent<Image>(), 0.5f, 0, 0, 16, 160, 8);

        // Barra de arriba: se ve en la sala, en la partida y en las reuniones.
        RectTransform frame = Ui.Fill(Ui.Empty(root, "Barra táctil")); frame.gameObject.AddComponent<SafeArea>(); bar = frame.gameObject;
        Button Top(string t, float x, Action act) { Button b = Ui.Button(frame, t, act, new Color(0.1f, 0.13f, 0.2f, 0.85f), 16); b.GetComponentInChildren<Text>().fontStyle = FontStyle.Bold; Ui.At(b, 1, 1, x, -10, 78, 54); return b; }
        Top("MENÚ", -12, () => pauseOpen = true); micTouch = Top("MIC", -98, () => Press("M")); viewTouch = Top("VISTA", -184, () => Press("O")); copyTouch = Top("COPIAR", -270, () => Press("C"));
        talkTouch = Ui.Button(frame, "HABLAR", null, Ui.Blue, 20); Ui.At(talkTouch, 1, 1, -12, -74, 164, 62); Drag hold = Drag.On(talkTouch, frame); hold.down = _ => VoiceCapture.Held = true; hold.up = _ => VoiceCapture.Held = false;
        roomTouch = Ui.Button(safe, "MENÚ DE\nLA SALA", () => Press("Tab"), Ui.Blue, 18); Ui.At(roomTouch, 1, 0, -18, 18, 130, 88); startTouch = Ui.Button(safe, "", () => Press("Enter"), Ui.Green, 20); Ui.At(startTouch, 1, 0, -158, 18, 170, 88);
        for (int i = 0; i < 4; i++) { int k = i; Button b = Ui.Button(safe, "", () => Press(k == 3 ? "F" : (k + 1).ToString()), i == 3 ? Ui.Red : Ui.Blue, 18); ventTouch.Add(b); }
    }

    void UpdateTouch()
    {
        if (!TouchPad.On) return; bool room = s.InRoom, talk = room && s.phase != Phase.Reveal && cine == null; bar.SetActive(talk && panel == null && !lobbyOpen && !pauseOpen && s.phase != Phase.End);
        if (bar.activeSelf)
        {
            bool walk = hud.activeSelf; viewTouch.gameObject.SetActive(walk); copyTouch.gameObject.SetActive(walk && s.phase == Phase.Lobby); bool dead = VoiceCapture.I == null || VoiceCapture.I.Device == ""; bool push = VoiceCapture.PushToTalk && !VoiceCapture.Muted;
            micTouch.SetText(dead ? "SIN MIC" : VoiceCapture.Muted ? "MIC NO" : "MIC SÍ"); micTouch.image.color = dead || VoiceCapture.Muted ? Ui.Red : VoiceCapture.I.Talking ? Ui.Green : new Color(0.1f, 0.13f, 0.2f, 0.85f);
            talkTouch.gameObject.SetActive(push); talkTouch.image.color = VoiceCapture.Held ? Ui.Green : Ui.Blue;
        }
        if (!bar.activeSelf || !talkTouch.gameObject.activeSelf) VoiceCapture.Held = false;
        if (!hud.activeSelf) return; bool lob = s.phase == Phase.Lobby; roomTouch.gameObject.SetActive(lob); startTouch.gameObject.SetActive(lob && s.IsHost); if (lob) startTouch.SetText(Counting ? "EMPEZANDO" : Here >= 4 ? "EMPEZAR" : "PRACTICAR");
        int[] links = !lob && s.vent >= 0 ? SkeldMap.Vents[s.vent].links : null; int n = links == null ? 0 : links.Length;
        for (int i = 0; i < 4; i++)
        {
            bool on = links != null && (i == 3 || i < n); ventTouch[i].gameObject.SetActive(on); if (!on) continue; int at = i == 3 ? n : i; ventTouch[i].SetText(i == 3 ? "SALIR" : SkeldMap.Vents[links[i]].room);
            Ui.At(ventTouch[i], 0.5f, 0, (at - n / 2f) * 178, 90, 168, 66);
        }
    }

    /// Sin teclado no hay que mostrar «[E]» ni «(M)».
    static string NoKeys(string t) => !TouchPad.On ? t : Regex.Replace(Regex.Replace(t, @"\[\w+\] ?", ""), @" \(M[^)]*\)", "");
}
