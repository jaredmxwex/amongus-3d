using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// Todas las pantallas: inicio, sala, partida, reunión y final.
public partial class GameUi : MonoBehaviour
{
    public static GameUi I { get; private set; }
    public Minigame Game { get; private set; }
    public bool Blocking => lobbyOpen || pauseOpen || panel != null || cine != null || !s.InRoom || s.phase == Phase.Reveal || s.phase == Phase.Meeting || s.phase == Phase.Eject || s.phase == Phase.End;

    Session s; RectTransform root;
    GameObject menu, lobby, hud, reveal, meeting, eject, end, pause, panel; Cine cine;
    bool lobbyOpen, pauseOpen; int panelTask = -1; string panelKind = ""; float panelCloses = -1; Action panelTick;
    Phase lastPhase; bool lastRoom, lastAlive = true; string toast = ""; float toastUntil; float phaseStart;
    Texture2D plan;

    void Awake() => I = this;
    void OnDestroy()
    {
        if (I == this) I = null;
        if (s == null) return;
        s.KilledEvent -= OnKilled; s.ProtectedEvent -= OnProtected;
    }

    void Start()
    {
        gameObject.AddComponent<Sfx>(); s = Session.I; s.KilledEvent += OnKilled; s.ProtectedEvent += OnProtected;
        var c = new GameObject("Interfaz", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); c.transform.SetParent(transform, false);
        c.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; var sc = c.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1280, 720); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; root = (RectTransform)c.transform;
        if (EventSystem.current == null) { var e = new GameObject("Eventos", typeof(EventSystem)); e.transform.SetParent(transform, false); e.AddComponent<InputSystemUIInputModule>().AssignDefaultActions(); }
        plan = Resources.Load<Texture2D>("PlanoSkeld");
        BuildHud(); BuildLobby(); BuildReveal(); BuildMeeting(); BuildEject(); BuildEnd(); BuildMenu(); BuildPause(); BuildTouch(); if (intro != null) intro.transform.SetAsLastSibling();
    }

    GameObject Screen(string name, Color bg) { Image i = Ui.Box(root, bg, false, name); Ui.Fill(i.rectTransform); i.raycastTarget = bg.a > 0.01f; i.gameObject.SetActive(false); return i.gameObject; }
    public void Toast(string t, float seconds = 3) { toast = t; toastUntil = Time.unscaledTime + seconds; }

    void OnKilled(int victim, int killer, int how)
    {
        if (victim != s.myId) return;
        ClosePanel(); if (cine != null) Destroy(cine.gameObject);
        Look Seen(int id) => !s.players.TryGetValue(id, out Session.Player q) ? 0 : s.players.TryGetValue(q.disguise, out Session.Player d) ? d.look : q.look;
        cine = Cine.Kill(root, Seen(killer), s.Me?.look ?? 0, how); string k = s.players.TryGetValue(killer, out Session.Player p) ? p.name : "Alguien";
        Toast(k + " te eliminó. Ahora eres un fantasma: termina tus tareas.", 9);
    }
    void OnProtected(int id) { if (id == s.myId) Toast("Un ángel guardián te protegió"); else if (s.Impostor) Toast("Tu víctima estaba protegida"); }

    // ------------------------------------------------------------ bucle
    void Update()
    {
        if (s.InRoom != lastRoom) { lastRoom = s.InRoom; ClosePanel(); lobbyOpen = false; pauseOpen = false; if (!s.InRoom && cine != null) Destroy(cine.gameObject); if (s.InRoom) { if (intro != null) Destroy(intro.gameObject); string e = s.error; Go(Page.Home); s.error = e; } }
        if (s.phase != lastPhase)
        {
            lastPhase = s.phase; phaseStart = Time.unscaledTime; ClosePanel(); pauseOpen = false; lobbyOpen = false;
            if (s.phase == Phase.Reveal) { SampleGame.ResetSample(); FillReveal(); }
            if (s.phase == Phase.Meeting) { chosen = -1; meetingSeen = -1; FillIntro(); }
            if (s.phase == Phase.Eject) FillEject();
            if (s.phase == Phase.End) FillEnd(); if (s.phase == Phase.Playing || s.phase == Phase.Lobby) { Ui.Clear(reveal.transform); Ui.Clear(eject.transform); } if (s.phase == Phase.Lobby) Ui.Clear(end.transform.GetChild(0));
        }
        if (panel != null && panelCloses > 0 && Time.unscaledTime > panelCloses) ClosePanel(); panelTick?.Invoke();
        Keys();

        bool inGame = s.InRoom, voting = s.phase == Phase.Meeting || s.phase == Phase.Eject && Time.unscaledTime - phaseStart < 4.5f;
        menu.SetActive(!inGame); lobby.SetActive(inGame && s.phase == Phase.Lobby && lobbyOpen); hud.SetActive(inGame && (s.phase == Phase.Lobby && !lobbyOpen || s.phase == Phase.Playing));
        reveal.SetActive(inGame && s.phase == Phase.Reveal); meeting.SetActive(inGame && voting); eject.SetActive(inGame && s.phase == Phase.Eject && !voting); end.SetActive(inGame && s.phase == Phase.End);
        pause.SetActive(pauseOpen);
        if (menu.activeSelf) UpdateMenu(); if (lobby.activeSelf) UpdateLobby(); if (hud.activeSelf) UpdateHud(); if (meeting.activeSelf) UpdateMeeting(); if (pause.activeSelf) UpdatePause();
        if (end.activeSelf) endBack.gameObject.SetActive(s.IsHost);
        if (mapMe != null && FirstPerson.I != null) mapMe.anchoredPosition = MapPoint(SkeldMap.ToPlan(FirstPerson.I.transform.position));

        UpdateTouch();
        if (!Application.isBatchMode && !TouchPad.On)
        {
            CursorLockMode want = Blocking ? CursorLockMode.None : CursorLockMode.Locked;
            if (Cursor.lockState != want && Application.isFocused) { Cursor.lockState = want; Cursor.visible = Blocking; }
        }
    }

    void Keys()
    {
        Keyboard k = Keyboard.current; if (k == null) return;
        if (intro != null) return; // cualquier tecla salta la presentación
        if (k.escapeKey.wasPressedThisFrame) { if (!s.InRoom && page != Page.Home && !pauseOpen) { if (!s.busy) Go(Page.Home); } else if (panel != null) ClosePanel(); else if (s.phase == Phase.Lobby && s.InRoom && lobbyOpen && !pauseOpen) CloseLobby(); else pauseOpen = !pauseOpen; return; }
        if (Ui.Typing) return;
        foreach (var (key, name) in new[] { (k.mKey, "M"), (k.tabKey, "Tab"), (k.oKey, "O"), (k.eKey, "E"), (k.qKey, "Q"), (k.rKey, "R"), (k.fKey, "F"), (k.gKey, "G"), (k.cKey, "C"), (k.enterKey, "Enter"), (k.digit1Key, "1"), (k.digit2Key, "2"), (k.digit3Key, "3") }) if (key.wasPressedThisFrame) Press(name);
    }

    /// Lo que hace cada tecla, o su botón en la pantalla táctil.
    public void Press(string key)
    {
        if (!s.InRoom) return;
        if (key == "M")
        {
            if (VoiceCapture.I.Denied) { VoiceCapture.I.AskAgain(); return; }
            VoiceCapture.Muted = !VoiceCapture.Muted; Toast(VoiceCapture.Muted ? "Micrófono apagado" : "Micrófono encendido", 1.5f); return;
        }
        if (pauseOpen) return;
        if (s.phase == Phase.Lobby) { LobbyKeys(key); return; }
        if (s.phase != Phase.Playing || cine != null) return;
        if (key == "Tab") { if (panelKind == "map") ClosePanel(); else if (panel == null) OpenMap(); return; }
        if (panel != null) return;
        if (s.vent >= 0)
        {
            int[] links = SkeldMap.Vents[s.vent].links; int i = "123".IndexOf(key);
            if (i >= 0 && i < links.Length) { int v = links[i]; s.Send(M.Vent, w => w.Write((sbyte)v)); } else if (key == "F") s.Send(M.Vent, w => w.Write((sbyte)-1));
            return;
        }
        switch (key) { case "O": TogglePerspective(); break; case "E": Use(); break; case "Q": Kill(); break; case "R": Report(); break; case "F": Vent(); break; case "G": Ability(); break; }
    }

    // ------------------------------------------------------------ acciones
    public void TogglePerspective() { FirstPerson f = FirstPerson.I; if (f.Scan != ScanStep.None || s.vent >= 0) return; f.Outside = !f.Outside; Toast(f.Outside ? "Tercera persona" : "Primera persona", 1.2f); }
    public void Use() { int t = FirstPerson.I.TargetStation; if (t >= 0) OpenStation(t); }
    public void Kill() { int t = FirstPerson.I.TargetPlayer; if (s.Impostor && s.Alive && t >= 0 && Session.Now >= s.killReady) s.Send(M.Kill, w => w.Write((byte)t)); }
    public void Report() { int t = FirstPerson.I.TargetBody; if (t >= 0) s.Send(M.Report, w => w.Write((byte)t)); }
    public void Vent() { int t = FirstPerson.I.TargetVent; if (t >= 0 && (s.Impostor || Session.Now >= s.abilityReady)) s.Send(M.Vent, w => w.Write((sbyte)t)); }
    public void Ability()
    {
        if (s.role == Role.Phantom && s.Alive && (Invisible || Session.Now >= s.abilityReady)) { s.Send(M.Ability, w => w.Write((byte)s.myId)); Sfx.Play("desaparecer"); return; }
        int near = FirstPerson.I.TargetBody; if (s.role == Role.Detective && s.Alive && near >= 0) { s.Send(M.Ability, w => w.Write((byte)near)); Sfx.Play("pista"); return; }
        if (Session.Now < s.abilityReady) return;
        if ((s.role == Role.Tracker || s.role == Role.Detective) && s.Alive) { int t = FirstPerson.I.TargetPlayer; if (t >= 0) { s.Send(M.Ability, w => w.Write((byte)t)); Sfx.Play("pista"); } }
        else if (s.role == Role.GuardianAngel && !s.Alive) { int t = FirstPerson.I.TargetPlayer; if (t >= 0) s.Send(M.Ability, w => w.Write((byte)t)); }
        else if (s.role == Role.Scientist && s.Alive) { s.Send(M.Ability, w => w.Write((byte)s.myId)); OpenVitals(); }
        else if (s.role == Role.Shapeshifter && s.Alive) OpenDisguise();
    }

    bool Invisible => s.Me != null && (s.Me.flags & MoveFlags.Hidden) != 0;

    public void OpenStation(int station)
    {
        Mini m = SkeldMap.Stations[station].mini; if (m == Mini.Cameras) { OpenCameras(); return; } if (m == Mini.Admin) { OpenAdmin(); return; }
        RectTransform body = m == Mini.Scan ? Panel("scan", "", 380, 320) : Panel("game", "", 680, 490); Text title = body.parent.Find("Titulo").GetComponent<Text>();
        panelTask = GameWorld.NeedsFix(station, s) || m == Mini.Emergency ? -1 : GameWorld.TaskAt(station, s); // después de Panel, que cierra el anterior
        Game = Minigame.Create(m, body, station, () => { int t = panelTask; ClosePanel(); if (t >= 0) s.Send(M.TaskStep, w => w.Write((byte)t)); });
        title.text = Game.Title;
    }

    RectTransform Panel(string kind, string title, float w, float h)
    {
        ClosePanel(); bool scan = kind == "scan"; panelKind = scan ? "game" : kind; Image shade = Ui.Box(root, new Color(0, 0, 0, scan ? 0 : 0.45f), false, "Panel"); if (scan) kind = "game"; Ui.Fill(shade.rectTransform); panel = shade.gameObject;
        Image card = Ui.Box(shade.transform, Ui.Dark); if (kind == "game") { card.sprite = Art.Frame(w, h); card.type = Image.Type.Simple; card.color = Color.white; } if (scan) Ui.At(card, 1, 0.5f, -24, 40, w, h); else Ui.At(card, 0.5f, 0.5f, 0, 0, w, h);
        Text t = Ui.Label(card.transform, title, 24, TextAnchor.MiddleLeft, kind == "game" ? Color.white : Ui.Yellow); t.name = "Titulo"; t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f); Ui.At(t, 0, 1, kind == "game" ? 40 : 24, -10, w - 120, 36);
        Ui.At(Ui.Button(card.transform, "X", ClosePanel, Ui.Red, 20), 1, 1, -10, -10, 40, 36);
        RectTransform body = Ui.Empty(card.transform, "Contenido"); Ui.At(body, 0.5f, 0, 0, 14, w - 40, h - 70); body.pivot = new Vector2(0.5f, 0.5f); body.anchoredPosition = new Vector2(0, 14 + (h - 70) / 2); return body;
    }
    public void ClosePanel() { if (panel != null) { if (panelKind == "game") Sfx.Play("cerrar", 0.5f); panel.SetActive(false); Destroy(panel); } panel = null; Game = null; panelKind = ""; panelTask = -1; panelCloses = -1; panelTick = null; mapMe = null; if (SecurityCams.I != null) SecurityCams.I.Stop(); }

    // ------------------------------------------------------------ partida
    /// Botón con dibujo, tecla y espera, como los del juego original.
    class Act { public GameObject go; public Image icon; public Text label, key, wait; }
    Text hudView, hudTasks, hudRoom, hudHelp, hudToast, hudMic, hudAlarm, hudCenter; Image hudFlash, hudDot, micBar; RectTransform hudBar; Image hudBarBack; readonly List<Act> acts = new List<Act>(); int used; RectTransform markTrack, markAlert; Text markTrackText, markAlertText; float trackNext; int trackShown = -1; Vector3 trackPos;
    void BuildHud()
    {
        hud = Screen("Partida", Color.clear); Transform h = hud.transform; safe = Ui.Fill(Ui.Empty(h, "Zona segura")); if (TouchPad.On) safe.gameObject.AddComponent<SafeArea>();
        hudFlash = Ui.Box(h, Color.clear, false); Ui.Fill(hudFlash.rectTransform); hudFlash.raycastTarget = false; hudFlash.transform.SetAsFirstSibling(); hudDot = Ui.Dot(h, new Color(1, 1, 1, 0.8f)); hudDot.raycastTarget = false; Ui.At(hudDot, 0.5f, 0.5f, 0, 0, 6, 6);
        h = safe; hudBarBack = TaskBar(h, out hudBar); Ui.At(hudBarBack, 0, 1, 16, -12, 440, 42);
        hudTasks = Out(h, 17, TextAnchor.UpperLeft); Ui.At(hudTasks, 0, 1, 20, -62, 440, 340); hudRoom = Out(h, 20, TextAnchor.UpperCenter); Ui.At(hudRoom, 0.5f, 1, 0, -14, 360, 60);
        hudHelp = Out(h, 18, TextAnchor.LowerRight); Ui.At(hudHelp, 1, 0, -24, 20, 460, 100); hudView = Out(h, 16, TextAnchor.LowerLeft); Ui.At(hudView, 0, 0, 20, 52, 300, 24); hudToast = Out(h, 22, TextAnchor.MiddleCenter); Ui.At(hudToast, 0.5f, 0.5f, 0, 130, 900, 60);
        hudCenter = Out(h, 22, TextAnchor.MiddleCenter); Ui.At(hudCenter, 0.5f, 0.5f, 0, -70, 700, 60); hudAlarm = Out(h, 28, TextAnchor.UpperCenter); Ui.At(hudAlarm, 0.5f, 1, 0, -70, 700, 80); hudAlarm.color = new Color(1, 0.3f, 0.3f);
        hudMic = Out(h, 16, TextAnchor.LowerLeft); Ui.At(hudMic, 0, 0, 20, 30, 500, 50); Image mb = Ui.Box(h, new Color(0, 0, 0, 0.6f), false); Ui.At(mb, 0, 0, 20, 16, 160, 8); micBar = Ui.Box(mb.transform, Ui.Green, false); Ui.At(micBar, 0, 0.5f, 0, 0, 0, 8);
        for (int i = 0; i < 6; i++)
        {
            RectTransform r = Ui.At(Ui.Empty(h, "Acción"), 1, 0, -18 - i % 3 * 112, 16 + i / 3 * 116, 104, 108); var a = new Act { go = r.gameObject, icon = Ui.Box(r, Color.white, false) }; a.icon.raycastTarget = false; Ui.At(a.icon, 0.5f, 1, 0, 0, 86, 86);
            a.label = Out(r, 15, TextAnchor.LowerCenter); a.label.fontStyle = FontStyle.Bold; Ui.At(a.label, 0.5f, 0, 0, 0, 120, 24); a.wait = Out(r, 40, TextAnchor.MiddleCenter); a.wait.fontStyle = FontStyle.Bold; Ui.At(a.wait, 0.5f, 1, 0, 0, 86, 86);
            Image k = Ui.Box(r, new Color(0.05f, 0.06f, 0.09f, 0.9f)); k.raycastTarget = false; Ui.At(k, 0, 1, 2, 2, 34, 26); a.key = Ui.Label(k.transform, "", 15, TextAnchor.MiddleCenter, Ui.Yellow); Ui.Fill(a.key.rectTransform); acts.Add(a);
        }
        h = hud.transform; markTrack = Marker(h, new Color(0.2f, 1, 0.5f, 0.9f), out markTrackText); markAlert = Marker(h, Ui.Red, out markAlertText);
    }
    /// Barra como la del juego original: marco claro, tramos verdes y el texto encima.
    Image TaskBar(Transform p, out RectTransform fill)
    {
        Image f = Ui.Box(p, Color.white, false, "Barra de tareas"); f.raycastTarget = false; f.sprite = Art.Get("barra", 440, 42, q => { q.Box(220, 21, 432, 34, 5, Paint.C(0xAEB9C4), 3); q.Box(220, 21, 422, 24, 3, Paint.C(0x6E7985), 2); q.Box(220, 21, 416, 18, 1, Paint.C(0x2F4A35)); });
        RectTransform zone = Ui.At(Ui.Empty(f.transform, "Zona"), 0.5f, 0.5f, 0, 0, 416, 18); Image g = Ui.Box(zone, Color.white, false); g.raycastTarget = false; g.sprite = Art.Get("barra_verde", 20, 18, q => q.Box(10, 9, 30, 30, 0, Tone.V(Paint.C(0x6BE36B), Paint.C(0x2FA23C)))); fill = g.rectTransform; fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
        for (int i = 1; i < 12; i++) { Image l = Ui.Box(zone, new Color(0.06f, 0.16f, 0.08f, 0.75f), false); l.raycastTarget = false; Ui.At(l, 0, 0.5f, i * 416 / 12f, 0, 2, 18); }
        Text t = Out(f.transform, 15, TextAnchor.MiddleCenter); t.text = "TOTAL DE TAREAS COMPLETADAS"; t.fontStyle = FontStyle.Bold; Ui.Fill(t.rectTransform); return f;
    }
    RectTransform Marker(Transform h, Color c, out Text t)
    {
        RectTransform r = Ui.At(Ui.Empty(h, "Señal"), 0.5f, 0.5f, 0, 0, 160, 56); Image d = Ui.Dot(r, c); d.raycastTarget = false; Ui.At(d, 0.5f, 1, 0, 0, 24, 24); Image e = Ui.Dot(d.transform, Color.white); e.raycastTarget = false; Ui.At(e, 0.5f, 0.5f, 0, 0, 9, 9); t = Out(r, 15, TextAnchor.LowerCenter); Ui.Fill(t.rectTransform); r.gameObject.SetActive(false); return r;
    }
    void Aim(RectTransform m, bool on, Vector3 world)
    {
        m.gameObject.SetActive(on); if (!on) return; Vector3 v = FirstPerson.I.cam.WorldToViewportPoint(world); if (v.z < 0) { v.x = v.x < 0.5f ? 0.95f : 0.05f; v.y = 0.35f; }
        m.anchoredPosition = new Vector2((Mathf.Clamp(v.x, 0.06f, 0.94f) - 0.5f) * root.rect.width, (Mathf.Clamp(v.y, 0.12f, 0.85f) - 0.5f) * root.rect.height);
    }
    static Text Out(Transform p, int size, TextAnchor a) { Text t = Ui.Label(p, "", size, a); t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f); return t; }
    static string Wait(float ready) { float w = ready - Session.Now; return w > 0 ? $" ({Mathf.CeilToInt(w)})" : ""; }
    void Show(string icon, string key, string label, bool on, float ready = 0)
    {
        if (used >= acts.Count) return; Act a = acts[used++]; a.go.SetActive(true); Sprite sp = Art.Icon(icon); if (a.icon.sprite != sp) a.icon.sprite = sp; float w = ready - Session.Now;
        a.icon.color = on && w <= 0 ? Color.white : new Color(0.62f, 0.62f, 0.66f, 0.5f); a.label.text = label; a.label.color = on && w <= 0 ? Color.white : new Color(0.7f, 0.72f, 0.76f); a.key.text = key; a.wait.text = w > 0 ? Mathf.CeilToInt(w).ToString() : "";
    }

    void UpdateHud()
    {
        FirstPerson f = FirstPerson.I; VoiceCapture v = VoiceCapture.I; bool play = s.phase == Phase.Playing;
        hudToast.text = Time.unscaledTime < toastUntil && cine == null ? toast : ""; hudFlash.color = Color.clear;
        hudMic.text = v == null || v.Device == "" ? "Sin micrófono" : VoiceCapture.Muted ? "Micrófono apagado (M)" : VoiceCapture.PushToTalk ? "Mantén V para hablar" : v.Talking ? "Hablando..." : "Micrófono encendido (M para apagar)"; if (TouchPad.On) hudMic.text = v != null && v.Denied ? "Falta el permiso del micrófono: toca SIN MIC" : VoiceCapture.PushToTalk && !VoiceCapture.Muted && v != null && v.Device != "" ? "Mantén HABLAR" : NoKeys(hudMic.text);
        micBar.rectTransform.sizeDelta = new Vector2(v == null ? 0 : 160 * Mathf.Clamp01(v.Level * 6), 8); micBar.color = v != null && v.Talking ? Ui.Green : Ui.Grey;
        int barMode = s.settings.Int(Opt.TaskBar); float fill = barMode == 0 ? s.taskBar : s.taskBarShown; bool bar = play && barMode != 2; // 1: solo avanza al llegar una reunión
        hudBarBack.gameObject.SetActive(bar); if (bar) hudBar.anchorMax = new Vector2(fill < hudBar.anchorMax.x ? fill : Mathf.MoveTowards(hudBar.anchorMax.x, fill, Time.unscaledDeltaTime * 0.5f), 1);
        foreach (Act a in acts) a.go.SetActive(false); used = 0;
        Session.Player tr = null; bool tracking = play && Session.Now < s.trackUntil && s.players.TryGetValue(s.trackId, out tr); Aim(markTrack, tracking, trackPos + Vector3.up * 1.6f); if (tracking && (Session.Now >= trackNext || trackShown != s.trackId)) { trackNext = Session.Now + s.settings[Opt.TrackerDelay]; trackShown = s.trackId; trackPos = tr.pos; } if (tracking) markTrackText.text = $"{tr.name} · {Vector3.Distance(trackPos, f.transform.position):0} m";
        bool alert = play && Session.Now < s.alertUntil; Aim(markAlert, alert, s.alertPos + Vector3.up); if (alert) markAlertText.text = "¡ALBOROTO! " + SkeldMap.RoomAt(s.alertPos);
        if (!play)
        {
            LobbyHud(f); return;
        }
        hudHelp.text = ""; hudView.text = TouchPad.On || s.vent >= 0 || f.Scan != ScanStep.None ? "" : "O  Cambiar perspectiva"; hudRoom.text = $"<color=#{ColorUtility.ToHtmlStringRGB(Roles.Tint(s.role))}>{Roles.Name(s.role)}</color>{(s.Alive ? "" : " (muerto)")}\n{SkeldMap.RoomAt(f.transform.position)}";

        var t = new System.Text.StringBuilder();
        if (s.Impostor) t.Append("<color=#ff6666>Elimina a la tripulación y sabotea la nave</color>\nTareas falsas:\n");
        if (s.sabotage == Sabotage.Comms && !s.Impostor) t.Append("<color=#ff5555>Comunicaciones caídas: arréglalas para ver tus tareas</color>\n");
        else foreach (TaskInstance k in s.tasks)
        {
            int st = k.Complete ? k.route[k.route.Length - 1] : k.Station; string line = $"{SkeldMap.Stations[st].room}: {k.Name}{(k.route.Length > 1 ? $" ({k.done}/{k.route.Length})" : "")}";
            t.Append(k.Complete ? $"<color=#55dd66>{line}</color>\n" : k.done > 0 ? $"<color=#ffdd55>{line}</color>\n" : line + "\n");
        }
        if (s.role == Role.Detective) { t.Append("\n<color=#ffcc55>Notas del caso</color>\n"); if (s.notes.Count == 0) t.Append("Todavía no tienes pistas\n"); foreach (string n in s.notes.Skip(Mathf.Max(0, s.notes.Count - 4))) t.Append("• " + n + "\n"); }
        hudTasks.text = t.ToString();

        float left = s.sabotageEnds - Session.Now;
        hudAlarm.text = s.sabotage switch
        {
            Sabotage.Reactor => $"¡FUSIÓN DEL REACTOR! {Mathf.CeilToInt(left)} s\n<size=18>Hacen falta 2 manos en el Reactor</size>", Sabotage.Oxygen => $"¡SE ACABA EL OXÍGENO! {Mathf.CeilToInt(left)} s\n<size=18>Consolas en Oxígeno y Administración</size>",
            Sabotage.Lights => "Luces saboteadas\n<size=18>Arréglalas en Electricidad</size>", Sabotage.Comms => "Comunicaciones saboteadas\n<size=18>Arréglalas en Comunicaciones</size>", _ => "",
        };
        if (s.sabotage == Sabotage.Reactor || s.sabotage == Sabotage.Oxygen) hudFlash.color = new Color(1, 0, 0, 0.12f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3)));
        else if (Invisible) hudFlash.color = new Color(0.45f, 0.55f, 1, 0.16f);

        if (s.vent >= 0) { int[] links = SkeldMap.Vents[s.vent].links; hudCenter.text = "En la ventilación: " + string.Join("   ", links.Select((l, i) => $"[{i + 1}] {SkeldMap.Vents[l].room}")) + "\n[F] Salir"; if (TouchPad.On) hudCenter.text = "En la ventilación: " + SkeldMap.Vents[s.vent].room; return; }
        string who = f.TargetPlayer >= 0 && s.players.TryGetValue(f.TargetPlayer, out Session.Player tp) ? (s.players.TryGetValue(tp.disguise, out Session.Player fake) ? fake.name : tp.name) : ""; bool ready = Session.Now >= s.abilityReady;
        hudCenter.text = f.TargetBody >= 0 ? "[R] Reportar cuerpo" + (s.role == Role.Detective && s.Alive ? "   [G] Examinar" : "") : f.TargetStation >= 0 ? "[E] " + (SkeldMap.Stations[f.TargetStation].mini == Mini.Emergency ? "Botón de emergencia" : SkeldMap.Stations[f.TargetStation].mini == Mini.Cameras ? "Ver las cámaras" : SkeldMap.Stations[f.TargetStation].mini == Mini.Admin ? "Ver la mesa de Administración" : GameWorld.NeedsFix(f.TargetStation, s) ? "Arreglar" : s.tasks.Find(t => t.Station == f.TargetStation)?.Name ?? "Usar")
            : who == "" ? "" : s.Impostor ? (Session.Now >= s.killReady && !Invisible ? "[Q] Matar a " + who : "") : !ready ? "" : s.role == Role.Tracker ? "[G] Rastrear a " + who : s.role == Role.Detective && s.notes.Count > 0 ? "[G] Interrogar a " + who : s.role == Role.GuardianAngel ? "[G] Proteger a " + who : "";
        hudCenter.text = NoKeys(hudCenter.text); Show("usar", "E", "USAR", f.TargetStation >= 0); if (s.Alive) Show("reportar", "R", "REPORTAR", f.TargetBody >= 0); if (s.Impostor && s.Alive) Show("matar", "Q", "MATAR", f.TargetPlayer >= 0 && !Invisible, s.killReady);
        Show(s.Impostor ? "sabotaje" : "mapa", "Tab", s.Impostor ? "SABOTAJE" : "MAPA", true); if (s.Alive && (s.Impostor || s.role == Role.Engineer)) Show("ventilacion", "F", "VENTILAR", f.TargetVent >= 0, s.Impostor ? 0 : s.abilityReady);
        if (s.role == Role.GuardianAngel ? s.Alive : !s.Alive) return;
        switch (s.role)
        {
            case Role.Scientist: Show("Scientist", "G", "SIGNOS", true, s.abilityReady); break;
            case Role.Shapeshifter: Show("Shapeshifter", "G", "CAMBIAR", true, s.abilityReady); break;
            case Role.GuardianAngel: Show("GuardianAngel", "G", "PROTEGER", who != "", s.abilityReady); break;
            case Role.Tracker: Show("Tracker", "G", "RASTREAR", who != "", s.abilityReady); break;
            case Role.Detective: Show("Detective", "G", f.TargetBody >= 0 ? "EXAMINAR" : "INTERROGAR", f.TargetBody >= 0 || who != "" && s.notes.Count > 0, f.TargetBody >= 0 ? 0 : s.abilityReady); break;
            case Role.Phantom: Show("Phantom", "G", Invisible ? "APARECER" : "INVISIBLE", true, Invisible ? 0 : s.abilityReady); break;
        }
    }

    // ------------------------------------------------------------ mapa, sabotajes, signos vitales y disfraz
    RectTransform mapMe;
    static Vector2 MapPoint(Vector2 p) => new Vector2((p.x - 650) * 0.8f, (385 - p.y) * 0.8f + 20);
    public void OpenMap()
    {
        RectTransform b = Panel("map", s.Impostor ? "Mapa y sabotajes" : "Mapa", 1120, 700); var img = Ui.Empty(b, "Plano").gameObject.AddComponent<RawImage>(); img.texture = plan; img.color = plan != null ? new Color(0.55f, 0.7f, 1, 0.75f) : new Color(0.1f, 0.15f, 0.3f); Ui.At(img, 0.5f, 0.5f, 0, 20, 1040, 616);
        foreach (var r in SkeldMap.Rooms) { Text t = Out(b, 15, TextAnchor.MiddleCenter); t.text = r.name; Vector2 p = MapPoint(new Vector2(r.x, r.y)); Ui.At(t, 0.5f, 0.5f, p.x, p.y, 150, 24); }
        if (!s.Impostor && s.sabotage != Sabotage.Comms) foreach (TaskInstance t in s.tasks) if (!t.Complete) { StationDef d = SkeldMap.Stations[t.Station]; Vector2 p = MapPoint(new Vector2(d.x, d.y)); Image q = Ui.Dot(b, Ui.Yellow); Ui.At(q, 0.5f, 0.5f, p.x, p.y, 20, 20); Ui.Fill(Ui.Label(q.transform, "!", 16, TextAnchor.MiddleCenter, Color.black).rectTransform); }
        if (FirstPerson.I != null) mapMe = Ui.At(Ui.Crew(b, s.Me?.look ?? 0), 0.5f, 0.5f, 0, 0, 34, 44);
        var live = new List<Action>(); panelTick = () => { foreach (Action a in live) a(); };
        if (Session.Now < s.trackUntil && s.players.TryGetValue(s.trackId, out Session.Player tr)) { Image halo = Ui.Dot(b, new Color(0.2f, 1, 0.5f, 0.5f)); Ui.At(halo, 0.5f, 0.5f, 0, 0, 40, 40); Ui.Fill(Ui.Crew(halo.transform, tr.look)); live.Add(() => { halo.gameObject.SetActive(Session.Now < s.trackUntil); halo.rectTransform.anchoredPosition = MapPoint(SkeldMap.ToPlan(trackPos)); }); }
        if (Session.Now < s.alertUntil) { Image al = Ui.Dot(b, Ui.Red); Vector2 p = MapPoint(SkeldMap.ToPlan(s.alertPos)); Ui.At(al, 0.5f, 0.5f, p.x, p.y, 34, 34); Ui.Fill(Ui.Label(al.transform, "!", 26, TextAnchor.MiddleCenter).rectTransform); live.Add(() => { al.gameObject.SetActive(Session.Now < s.alertUntil); al.rectTransform.localScale = Vector3.one * (1 + 0.25f * Mathf.Sin(Time.unscaledTime * 9)); }); }
        if (!s.Impostor) return;
        var names = new[] { (Sabotage.Lights, "Luces"), (Sabotage.Reactor, "Reactor"), (Sabotage.Oxygen, "Oxígeno"), (Sabotage.Comms, "Comunicaciones") };
        for (int i = 0; i < 4; i++)
        {
            Sabotage k = names[i].Item1; Button x = Ui.Button(b, "Sabotear: " + names[i].Item2, () => { s.Send(M.Sabotage, w => w.Write((byte)k)); ClosePanel(); }, Ui.Red, 17); Ui.At(x, 0.5f, 0, -390 + i * 260, -4, 250, 40); string label = "Sabotear: " + names[i].Item2; live.Add(() => { x.interactable = s.sabotage == Sabotage.None && Session.Now >= s.sabotageReady; x.SetText(label + Wait(s.sabotageReady)); });
        }
        for (int i = 0; i < SkeldMap.DoorRooms.Length; i++)
        {
            int k = i; var r = SkeldMap.Rooms.First(q => q.name == SkeldMap.DoorRooms[k]); Vector2 p = MapPoint(new Vector2(r.x, r.y)); Button x = Ui.Button(b, "Puertas", () => s.Send(M.CloseDoors, w => w.Write((byte)k)), Ui.Red, 14); Ui.At(x, 0.5f, 0.5f, p.x, p.y - 28, 96, 28);
            live.Add(() => { bool shut = Session.Now < s.doorUntil[k]; x.interactable = Session.Now >= s.doorReady[k] && s.sabotage != Sabotage.Reactor && s.sabotage != Sabotage.Oxygen; x.SetText(shut ? "Cerradas" : "Puertas" + Wait(s.doorReady[k])); });
        }
    }

    public void OpenCameras()
    {
        RectTransform b = Panel("cams", "Cámaras de seguridad", 1140, 700); RenderTexture[] t = SecurityCams.I.Watch(); Sfx.Play("camara");
        for (int i = 0; i < t.Length; i++)
        {
            Image f = Ui.Box(b, Color.black); Ui.At(f, 0.5f, 0.5f, (i % 2 * 2 - 1) * 276, i < 2 ? 160 : -156, 544, 308); var img = Ui.Empty(f.transform, "Imagen").gameObject.AddComponent<RawImage>(); img.texture = t[i]; Ui.Fill(img.rectTransform, 3);
            Text n = Out(f.transform, 16, TextAnchor.LowerLeft); n.text = SkeldMap.Cameras[i].name; Ui.At(n, 0, 0, 12, 8, 400, 24); Text lost = Ui.Label(f.transform, "SIN SEÑAL", 34, TextAnchor.MiddleCenter, Ui.Red); Ui.Fill(lost.rectTransform);
            panelTick += () => { bool off = s.sabotage == Sabotage.Comms; img.enabled = !off; lost.enabled = off; };
        }
    }

    /// Cuánta gente hay en cada sala, sin decir quién es. Los cuerpos sin reportar también cuentan.
    public static Dictionary<string, int> CountRooms(Session s)
    {
        var n = new Dictionary<string, int>(); void Add(Vector3 p) { string r = SkeldMap.RoomAt(p); if (r != "Pasillo") n[r] = n.TryGetValue(r, out int k) ? k + 1 : 1; }
        foreach (Session.Player p in s.players.Values) if (p.connected && p.alive) Add(p.id == s.myId && FirstPerson.I != null ? FirstPerson.I.transform.position : p.pos);
        foreach (Vector3 c in s.bodies.Values) Add(c);
        return n;
    }
    public void OpenAdmin()
    {
        RectTransform b = Panel("admin", "Mesa de Administración", 1120, 700); var img = Ui.Empty(b, "Plano").gameObject.AddComponent<RawImage>(); img.texture = plan; img.color = new Color(0.35f, 0.9f, 0.6f, 0.75f); Ui.At(img, 0.5f, 0.5f, 0, 20, 1040, 616);
        foreach (var r in SkeldMap.Rooms) { Text t = Out(b, 15, TextAnchor.MiddleCenter); t.text = r.name; Vector2 p = MapPoint(new Vector2(r.x, r.y)); Ui.At(t, 0.5f, 0.5f, p.x, p.y, 150, 24); }
        RectTransform marks = Ui.Fill(Ui.Empty(b, "Gente")); Text lost = Ui.Label(b, "SIN SEÑAL", 60, TextAnchor.MiddleCenter, Ui.Red); Ui.Fill(lost.rectTransform); float next = 0; Sfx.Play("camara");
        panelTick = () =>
        {
            bool off = s.sabotage == Sabotage.Comms; lost.enabled = off; marks.gameObject.SetActive(!off); if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.3f; Ui.Clear(marks); Dictionary<string, int> n = CountRooms(s);
            foreach (var r in SkeldMap.Rooms) if (n.TryGetValue(r.name, out int k)) { Vector2 p = MapPoint(new Vector2(r.x, r.y)); for (int i = 0; i < k; i++) Ui.At(Ui.Dot(marks, Ui.Yellow), 0.5f, 0.5f, p.x + (i % 5 - (Mathf.Min(k, 5) - 1) / 2f) * 20, p.y - 24 - i / 5 * 20, 17, 17); }
        };
    }

    void PlayerGrid(RectTransform b, Func<Session.Player, string> note, Func<Session.Player, bool> show, Action<Session.Player> click)
    {
        int i = 0;
        foreach (Session.Player p in s.players.Values.Where(show).OrderBy(p => p.id))
        {
            Button c = Ui.Button(b, "", click == null ? null : () => click(p), Ui.Card); Ui.At(c, 0, 1, i % 3 * 206, -(i / 3) * 66, 200, 60); i++; Ui.At(Ui.Crew(c.transform, p.look), 0, 0.5f, 6, 0, 42, 54); Ui.At(Ui.Label(c.transform, p.name + "\n" + note(p), 15), 0, 0.5f, 52, 0, 146, 50);
        }
    }
    public void OpenVitals() { float end = Time.unscaledTime + s.settings[Opt.ScientistBattery]; PlayerGrid(Panel("vitals", "Signos vitales", 680, 450), p => !p.connected ? "<color=#999999>Desconectado</color>" : p.alive ? "<color=#55dd66>Vivo</color>" : "<color=#ff5555>Muerto</color>", _ => true, null); panelCloses = end; }
    public void OpenDisguise() => PlayerGrid(Panel("shift", "¿En quién te conviertes?", 680, 450), _ => "", p => p.id != s.myId && p.connected, p => { s.Send(M.Ability, w => w.Write(p.id)); ClosePanel(); });

    // ------------------------------------------------------------ presentación del papel
    void BuildReveal() => reveal = Screen("Papel", new Color(0, 0, 0, 1));
    void FillReveal() { Ui.Clear(reveal.transform); Cine.Reveal(reveal.transform, s); }

    // ------------------------------------------------------------ reunión
    RectTransform meetingGrid; Text meetingTitle, meetingNote, meetingTimer; Button skipButton; int meetingSeen = -1, chosen = -1; readonly List<(int id, Image halo)> talkers = new List<(int, Image)>();
    /// Animación de «reunión urgente» o «cadáver encontrado».
    void FillIntro()
    {
        if (cine != null) Destroy(cine.gameObject); Look Seen(int id) => s.players.TryGetValue(id, out Session.Player p) ? p.look : 0;
        cine = s.meetingBody == 255 ? Cine.Urgent(root, Seen(s.meetingBy)) : Cine.Found(root, Seen(s.meetingBody).color);
    }
    void BuildMeeting()
    {
        meeting = Screen("Reunion", new Color(0, 0, 0, 0.45f)); Image c = Ui.Box(meeting.transform, Color.white, false, "Tableta"); Ui.At(c, 0.5f, 0.5f, 0, 0, 1120, 704);
        c.sprite = Art.Get("tableta", 1120, 704, p =>
        {
            p.Box(14, 352, 22, 130, 8, Tone.H(Paint.C(0x2E7F8C), Paint.C(0x58BAC4)), 4); p.Box(564, 352, 1084, 692, 56, Tone.V(Paint.C(0x9BEBEC), Paint.C(0x3C9FAE)), 5); p.Box(564, 352, 1066, 674, 48, Tone.V(Paint.C(0x7FD9DD), Paint.C(0x4FB4C0)), 0, true); p.Box(564, 352, 1004, 614, 30, Tone.V(Paint.C(0x3A424C), Paint.C(0x262C34)), 5);
            for (int i = 0; i < 4; i++) p.Box(98 + i * 13, 623 + i * 4, 9, 10 + i * 8, 2, Paint.C(0xDCE6EC), 2); p.Box(1012, 633, 52, 24, 5, Paint.C(0xDCE6EC), 3); p.Box(1042, 633, 7, 12, 2, Paint.C(0xDCE6EC), 2); p.Box(1004, 633, 30, 16, 2, Paint.C(0x56C65E));
        }, 1);
        Transform t = c.transform; meetingTitle = Out(t, 31, TextAnchor.MiddleCenter); Ui.At(meetingTitle, 0.5f, 1, 4, -44, 760, 44); meetingNote = Out(t, 14, TextAnchor.MiddleCenter); meetingNote.color = new Color(1, 0.85f, 0.45f); Ui.At(meetingNote, 0.5f, 1, 4, -84, 960, 22);
        meetingGrid = Ui.At(Ui.Empty(t, "Jugadores"), 0.5f, 1, 4, -110, 960, 470);
        skipButton = Ui.Button(t, "ABSTENERSE", () => { if (chosen == GameServer.Skip) Vote(GameServer.Skip); else chosen = GameServer.Skip; }, Ui.Grey, 18); Ui.At(skipButton, 0, 0, 82, 56, 250, 40); meetingTimer = Out(t, 20, TextAnchor.MiddleRight); Ui.At(meetingTimer, 1, 0, -82, 56, 620, 40);
    }
    public void Vote(int target) { s.Send(M.Vote, w => w.Write((byte)target)); Sfx.Play("seleccion"); chosen = -1; meetingSeen = -1; }
    void UpdateMeeting()
    {
        bool open = Session.Now >= s.votingOpens, closed = s.phase == Phase.Eject, can = open && !closed && s.Alive && s.Me != null && !s.Me.voted; float a = s.votingOpens - Session.Now, b = s.phaseEnds - Session.Now;
        skipButton.gameObject.SetActive(can); skipButton.image.color = chosen == GameServer.Skip ? Ui.Green : Ui.Grey; skipButton.SetText(chosen == GameServer.Skip ? "¿SEGURO? CONFIRMAR" : "ABSTENERSE");
        meetingTimer.text = closed ? "Resultado de la votación" : !open ? $"La votación empieza en {Mathf.CeilToInt(a)} s" : s.phaseEnds < float.MaxValue ? $"La votación termina en {Mathf.Max(0, Mathf.CeilToInt(b))} s" : can ? "Elige a quién expulsar" : "Esperando a los demás";
        foreach (var k in talkers) { bool talks = k.id == s.myId ? VoiceCapture.I != null && VoiceCapture.I.Talking : s.players.TryGetValue(k.id, out Session.Player q) && (q.flags & MoveFlags.Talking) != 0; if (k.halo != null) k.halo.enabled = talks; }
        string who = s.players.TryGetValue(s.meetingBy, out Session.Player by) ? by.name : "Alguien"; meetingTitle.text = "¿Quién es el impostor?";
        meetingNote.text = s.role == Role.Detective && s.notes.Count > 0 ? "Pistas: " + string.Join("  ·  ", s.notes.Skip(Mathf.Max(0, s.notes.Count - 2))) : s.meetingBody == 255 ? who + " convocó la reunión" : who + " encontró el cuerpo de " + (s.players.TryGetValue(s.meetingBody, out Session.Player dead) ? dead.name : "alguien");
        int key = s.voteVersion * 1000 + s.rosterVersion * 10 + (can ? 1 : 0) + (closed ? 2 : 0) + (chosen + 1) * 1000000; if (meetingSeen == key) return;
        meetingSeen = key; Ui.Clear(meetingGrid); talkers.Clear(); int i = 0;
        foreach (Session.Player p in s.players.Values.OrderBy(p => p.alive ? 0 : 1).ThenBy(p => p.id))
        {
            bool gone = !p.alive || !p.connected; if (closed && s.result != null && s.result.ejected == p.id) gone = false; bool pick = chosen == p.id && can;
            RectTransform r = Ui.At(Ui.Empty(meetingGrid, p.name), 0, 1, 16 + i % 3 * 318, -4 - i / 3 * 93, 300, 84); i++; Image halo = Ui.Box(r, new Color(0.2f, 1, 0.4f)); halo.raycastTarget = false; halo.enabled = false; Ui.Fill(halo.rectTransform, -6); talkers.Add((p.id, halo));
            Image line = Ui.Box(r, pick ? Ui.Yellow : Paint.Ink); line.raycastTarget = false; Ui.Fill(line.rectTransform, pick ? -5 : -3);
            Button c = Ui.Button(r, "", () => { chosen = chosen == p.id ? -1 : p.id; meetingSeen = -1; }, gone ? new Color(0.42f, 0.45f, 0.5f) : pick ? new Color(1, 0.97f, 0.8f) : new Color(0.95f, 0.97f, 0.99f)); Ui.Fill((RectTransform)c.transform); c.interactable = can && !gone; ColorBlock cb = c.colors; cb.disabledColor = Color.white; c.colors = cb; if (p.look.plate > 0) { c.image.sprite = Cosmetics.Plate(p.look.plate); c.image.type = Image.Type.Simple; c.image.color = gone ? new Color(0.45f, 0.45f, 0.5f) : Color.white; }
            RawImage bust = Ui.Bust(r, p.look); Ui.At(bust, 0, 0.5f, -14, 3, 94, 77); if (gone) bust.color = new Color(0.45f, 0.45f, 0.5f);
            Text n = Out(r, 23, TextAnchor.MiddleCenter); n.font = Ui.Comic; n.GetComponent<Outline>().effectDistance = new Vector2(2, -2); n.resizeTextForBestFit = true; n.resizeTextMinSize = 11; n.resizeTextMaxSize = 23; n.text = p.name; n.color = gone ? new Color(0.75f, 0.75f, 0.78f) : p.mate && s.Impostor ? new Color(1, 0.35f, 0.35f) : Color.white; Ui.At(n, 0, 0.5f, 78, closed ? 14 : 0, 170, 40);
            if (!p.connected) { Text d = Out(r, 13, TextAnchor.LowerCenter); d.text = "Desconectado"; Ui.At(d, 0, 0, 78, 6, 170, 18); }
            if (p.id == s.meetingBy) { Image m = Ui.Box(r, Color.white, false); m.raycastTarget = false; m.sprite = Art.Icon("reportar"); Ui.At(m, 1, 1, 8, 10, 42, 42); }
            if (gone && !p.alive) { Image x = Ui.Box(r, Color.white, false); x.raycastTarget = false; x.sprite = Art.Cross; Ui.At(x, 0, 0.5f, 0, 0, 74, 74); }
            if (p.voted && !closed && !gone) { Image m = Ui.Box(r, Color.white, false); m.raycastTarget = false; m.sprite = Art.Voted; Ui.At(m, 1, 0, -4, 4, 42, 42); }
            if (pick) Ui.At(Ui.Button(r, "VOTAR", () => Vote(p.id), Ui.Green, 16), 1, 0.5f, -8, 0, 82, 48);
            if (closed && s.result != null) Votes(r, p.id, 84);
        }
        if (closed && s.result != null) { RectTransform r = Ui.At(Ui.Empty(meetingGrid, "Abstenciones"), 0, 1, 16, -490, 500, 36); Text l = Out(r, 16, TextAnchor.MiddleLeft); l.text = "Se abstuvieron:"; Ui.At(l, 0, 0.5f, 0, 0, 130, 28); Votes(r, GameServer.Skip, 132); }
    }
    void Votes(Transform t, int target, float x)
    {
        var l = s.result.votes.Where(v => v.target == target).ToList(); float step = Mathf.Min(26, 200f / Mathf.Max(1, l.Count));
        for (int n = 0; n < l.Count; n++) Ui.At(Ui.Crew(t, l[n].voter != 255 && s.players.TryGetValue(l[n].voter, out Session.Player p) ? p.look : 14), 0, 0, x + n * step, 3, 26, 33);
    }

    // ------------------------------------------------------------ expulsión
    void BuildEject() => eject = Screen("Expulsion", new Color(0.004f, 0.006f, 0.02f, 1));
    void FillEject()
    {
        Ui.Clear(eject.transform); Session.VoteInfo r = s.result; if (r == null) return; string t = r.tie ? "Nadie fue expulsado (empate)" : "Nadie fue expulsado (se abstuvieron)"; Look? who = null;
        if (r.ejected >= 0 && s.players.TryGetValue(r.ejected, out Session.Player p)) { who = p.look; t = !r.confirm ? p.name + " fue expulsado" : r.wasImpostor ? p.name + " era un impostor" : p.name + " no era un impostor"; }
        Cine.Eject(eject.transform, who, t, !r.confirm || s.practice ? "" : r.left == 1 ? "Queda 1 impostor" : $"Quedan {r.left} impostores");
    }

    // ------------------------------------------------------------ final
    Button endBack;
    void BuildEnd()
    {
        end = Screen("Final", new Color(0.004f, 0.006f, 0.02f, 1)); RectTransform c = Ui.Fill(Ui.Empty(end.transform, "Resultado")); c.SetAsFirstSibling();
        endBack = Ui.Button(end.transform, "Volver a la sala", () => s.Send(M.ToLobby), Ui.Green, 22); Ui.At(endBack, 0.5f, 0, -130, 36, 240, 56); Ui.At(Ui.Button(end.transform, "Salir", () => s.Leave(), Ui.Red, 22), 0.5f, 0, 130, 36, 240, 56);
    }
    void FillEnd() { Ui.Clear(end.transform.GetChild(0)); StartCoroutine(EndLineup()); }
    // Los papeles de todos llegan justo después del cambio de fase.
    System.Collections.IEnumerator EndLineup() { yield return new WaitForSecondsRealtime(0.2f); if (s.phase == Phase.End) Cine.End(end.transform.GetChild(0), s); }

    // ------------------------------------------------------------ opciones
    Button micButton, pushButton, muteButton, leaveButton; Image level, mark;
    void BuildPause()
    {
        pause = Screen("Opciones", new Color(0, 0, 0, 0.6f)); Image c = Ui.Box(pause.transform, new Color(Ui.Dark.r, Ui.Dark.g, Ui.Dark.b, 1)); Ui.At(c, 0.5f, 0.5f, 0, 0, 600, 560); Transform t = c.transform; Ui.At(Ui.Label(t, "Opciones", 28, TextAnchor.MiddleLeft, Ui.Yellow), 0, 1, 28, -16, 300, 40);
        void Row(string n, float y, float min, float max, float v, Action<float> set) { Ui.At(Ui.Label(t, n, 18), 0, 1, 28, y, 250, 34); Ui.At(Ui.Slider(t, min, max, v, set), 1, 1, -28, y - 4, 280, 26); }
        Row("Volumen de los efectos", -400, 0, 1, Sfx.Volume, v => { Sfx.Volume = v; Sfx.Play("clic"); }); Row(TouchPad.On ? "Sensibilidad al mirar" : "Sensibilidad del mouse", -72, 0.2f, 3, FirstPerson.Sensitivity, v => FirstPerson.Sensitivity = v); Row("Volumen de las voces", -118, 0, 1, VoiceCapture.Volume, v => VoiceCapture.Volume = v); Row("Sensibilidad del micrófono", -164, 0, 1, 1 - VoiceCapture.Threshold / 0.06f, v => VoiceCapture.Threshold = (1 - v) * 0.06f + 0.001f);
        Ui.At(Ui.Label(t, "Nivel del micrófono", 18), 0, 1, 28, -210, 250, 34); Image b = Ui.Box(t, Color.black, false); Ui.At(b, 1, 1, -28, -220, 280, 14); level = Ui.Box(b.transform, Ui.Green, false); Ui.At(level, 0, 0.5f, 0, 0, 0, 14); mark = Ui.Box(b.transform, Color.white, false); Ui.At(mark, 0, 0.5f, 0, 0, 3, 20);
        micButton = Ui.Button(t, "", () => VoiceCapture.I.NextDevice(), Ui.Grey, 16); Ui.At(micButton, 0.5f, 1, 0, -260, 544, 40);
        pushButton = Ui.Button(t, "", () => VoiceCapture.PushToTalk = !VoiceCapture.PushToTalk, Ui.Grey, 16); Ui.At(pushButton, 0, 1, 28, -312, 266, 40); muteButton = Ui.Button(t, "", () => VoiceCapture.Muted = !VoiceCapture.Muted, Ui.Grey, 16); Ui.At(muteButton, 1, 1, -28, -312, 266, 40);
        if (TouchPad.On) { Button q = null; string Name() => MobileQuality.Saver ? "Calidad: ahorro de batería" : "Calidad: automática"; q = Ui.Button(t, Name(), () => { MobileQuality.Saver = !MobileQuality.Saver; q.SetText(Name()); }, Ui.Grey, 16); Ui.At(q, 0.5f, 1, 0, -356, 544, 36); }
        else Ui.At(Ui.Button(t, "Pantalla completa / ventana", () => UnityEngine.Screen.fullScreen = !UnityEngine.Screen.fullScreen, Ui.Grey, 16), 0.5f, 1, 0, -356, 544, 36);
        Ui.At(Ui.Button(t, "Cerrar", () => pauseOpen = false, Ui.Green, 20), 0, 0, 28, 24, 266, 50); leaveButton = Ui.Button(t, "Salir de la sala", () => { pauseOpen = false; s.Leave(); }, Ui.Red, 20); Ui.At(leaveButton, 1, 0, -28, 24, 266, 50);
    }
    void UpdatePause()
    {
        VoiceCapture v = VoiceCapture.I; leaveButton.gameObject.SetActive(s.InRoom); level.rectTransform.sizeDelta = new Vector2(280 * Mathf.Clamp01(v.Level * 6), 14); mark.rectTransform.anchoredPosition = new Vector2(280 * Mathf.Clamp01(VoiceCapture.Threshold * 6), 0);
        micButton.SetText("Micrófono: " + (v.Device == "" ? (s.InRoom ? "ninguno detectado" : "se activa al entrar a una sala") : v.Device)); pushButton.SetText(VoiceCapture.PushToTalk ? TouchPad.On ? "Hablar: mantener botón" : "Hablar: mantener V" : "Hablar: automático"); muteButton.SetText(VoiceCapture.Muted ? "Micrófono: apagado" : "Micrófono: encendido");
    }
}
