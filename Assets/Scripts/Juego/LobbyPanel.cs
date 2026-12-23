using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// Menú de la nave antes de la partida: sala, personalizar, ajustes y papeles.
public partial class GameUi
{
    static readonly Color[] TabTints = { Paint.C(0x2A8BE0), Paint.C(0xD64FB4), Paint.C(0xF0861C), Paint.C(0x8A4FE0) };
    static readonly string[] TabNames = { "SALA", "PERSONALIZAR", "AJUSTES", "PAPELES" }, Parts = { "Color", "Sombrero", "Visera", "Traje", "Mascota", "Placa", "Caminar" };
    static readonly string[] RoleSections = { "Ingeniero", "Científico", "Ángel guardián", "Rastreador", "Alborotador", "Detective", "Cambiaformas", "Fantasma", "Víbora" };
    static readonly Role[] RoleOrder = { Role.Engineer, Role.Scientist, Role.GuardianAngel, Role.Tracker, Role.Noisemaker, Role.Detective, Role.Shapeshifter, Role.Phantom, Role.Viper };
    RectTransform tabBody; readonly Button[] tabs = new Button[4]; int tab = -1, part, lobbySeen; bool lobbyWasHost; float copied; int lastCount = -1;
    readonly List<Action> settingRows = new List<Action>(); Action lobbyTick; Coroutine thumbs; Wardrobe wardrobe;

    int Here => s.players.Values.Count(p => p.connected);
    public bool Counting => s.startsAt > Session.Now;

    void BuildLobby()
    {
        lobby = Screen("Sala", new Color(0, 0, 0, 0.35f)); Image card = Ui.Box(lobby.transform, Ui.Dark); Ui.At(card, 0.5f, 0.5f, 0, 0, 1200, 690);
        for (int i = 0; i < 4; i++) { int k = i; tabs[i] = Ui.Button(card.transform, TabNames[i], () => OpenLobby(k, part), Ui.Grey, 19); Ui.At(tabs[i], 0, 1, 20 + i * 236, -16, 228, 48); }
        Ui.At(Ui.Button(card.transform, TouchPad.On ? "Cerrar" : "Cerrar (Tab)", CloseLobby, Ui.Red, 17), 1, 1, -20, -16, 180, 48); tabBody = Ui.At(Ui.Empty(card.transform, "Contenido"), 0.5f, 0, 0, 18, 1160, 596);
    }

    public void OpenLobby(int which, int apart = 0)
    {
        if (!s.InRoom || s.phase != Phase.Lobby) return; lobbyOpen = true; tab = which; part = apart; lobbySeen = s.rosterVersion; lobbyWasHost = s.IsHost;
        Ui.Clear(tabBody); settingRows.Clear(); lobbyTick = null; wardrobe = null; if (thumbs != null) StopCoroutine(thumbs); thumbs = null; for (int i = 0; i < 4; i++) tabs[i].image.color = i == tab ? TabTints[i] : Color.Lerp(TabTints[i], Ui.Dark, 0.68f);
        if (tab == 0) RoomTab(); else if (tab == 1) WardrobeTab(); else if (tab == 2) SettingsTab(); else RolesTab();
    }
    public void CloseLobby() { lobbyOpen = false; tab = -1; Ui.Clear(tabBody); lobbyTick = null; if (thumbs != null) StopCoroutine(thumbs); thumbs = null; Portrait.DropSmall(); }

    void UpdateLobby()
    {
        if (lobbyWasHost != s.IsHost || tab < 0 || tab == 0 && lobbySeen != s.rosterVersion) OpenLobby(Mathf.Max(0, tab), part);
        foreach (Action a in settingRows) a(); lobbyTick?.Invoke();
    }

    void LobbyKeys(string k)
    {
        if (k == "Tab") { if (lobbyOpen) CloseLobby(); else OpenLobby(0); return; }
        if (lobbyOpen) return; int t = FirstPerson.I.TargetThing;
        if (k == "E" && t >= 0) OpenLobby(LobbyShip.Things[t].tab, LobbyShip.Things[t].part);
        if (k == "O") TogglePerspective();
        if (k == "C") { GUIUtility.systemCopyBuffer = s.code; Toast("Código copiado: " + s.code, 2); }
        if (k == "Enter" && s.IsHost) { if (Here >= 4 || Counting) StartGame(false); else OpenLobby(0); }
    }

    void LobbyHud(FirstPerson f)
    {
        hudRoom.text = $"<size=30><color=#FFD933>{s.code}</color></size>\nJugadores: {Here} de {s.settings.Int(Opt.MaxPlayers)}"; hudTasks.text = ""; hudView.text = "";
        int left = Counting ? Mathf.CeilToInt(s.startsAt - Session.Now) : 0; if (left != lastCount) { if (left > 0) Sfx.Play("tecla", 0.8f); lastCount = left; }
        hudAlarm.text = left > 0 ? $"\n<size=44><color=#ffffff>Empieza en {left}</color></size>" : ""; hudCenter.text = f.TargetThing >= 0 ? "[E] " + LobbyShip.Things[f.TargetThing].name : "";
        hudHelp.text = (s.IsHost ? Here >= 4 ? "Enter  Empezar\n" : "Enter  Practicar (faltan jugadores)\n" : "") + "Tab  Menú de la sala    C  Copiar código\nO  Cambiar perspectiva    Esc  Opciones"; if (TouchPad.On) { hudHelp.text = ""; hudCenter.text = NoKeys(hudCenter.text); if (f.TargetThing >= 0) ShowUse(); }
    }

    void ShowUse() { used = 3; Show("usar", "E", "USAR", true); } // arriba de los botones de la sala

    void StartGame(bool impostor) => s.Send(M.Start, w => w.Write(impostor));
    Text Head(Transform p, string t, float x, float y, float w = 400) { Text l = Ui.Label(p, t, 19, TextAnchor.MiddleLeft, Ui.Yellow); Ui.At(l, 0, 1, x, y, w, 28); return l; }

    // ------------------------------------------------------------ sala
    void RoomTab()
    {
        Transform b = tabBody; int n = Here, max = s.settings.Int(Opt.MaxPlayers); bool enough = n >= 4; Text count = Head(b, "", 0, 0, 640); settingRows.Add(() => count.text = $"Jugadores: {Here} de {s.settings.Int(Opt.MaxPlayers)}" + (enough ? "" : "   (mínimo 4; con menos es práctica)")); int i = 0;
        foreach (Session.Player p in s.players.Values.Where(p => p.connected).OrderBy(p => p.id))
        {
            Image c = Ui.Box(b, Color.white, false, p.name); c.raycastTarget = false; c.sprite = Cosmetics.Plate(p.look.plate); if (p.look.plate == 0) c.color = new Color(0.32f, 0.38f, 0.48f); Ui.At(c, 0, 1, i % 3 * 218, -36 - i / 3 * 111, 210, 103); i++;
            Ui.At(Ui.Crew(c.transform, p.look), 0, 0.5f, 4, 0, 78, 99); Text t = Out(c.transform, 18, TextAnchor.MiddleLeft); t.text = p.name + (p.host ? "\n<size=13><color=#FFD933>Anfitrión</color></size>" : ""); t.color = p.id == s.myId ? Ui.Yellow : Color.white; Ui.At(t, 0, 0.5f, 84, 0, 122, 60);
        }
        RectTransform r = Ui.At(Ui.Empty(b, "Datos"), 1, 1, 0, 0, 480, 596); Head(r, "Código de la sala", 0, 0); Text code = Ui.Label(r, s.code, 56); code.fontStyle = FontStyle.Bold; Ui.At(code, 0, 1, 0, -28, 330, 66);
        Ui.At(Ui.Button(r, "Copiar", () => { GUIUtility.systemCopyBuffer = s.code; copied = Time.unscaledTime + 2; }, Ui.Blue), 1, 1, 0, -38, 130, 48); Text net = Ui.Label(r, "", 15, TextAnchor.MiddleLeft, new Color(0.7f, 0.8f, 0.9f)); Ui.At(net, 0, 1, 0, -98, 330, 42);
        Button swap = Ui.Button(r, "Cambiar red", s.NextNetwork, Ui.Grey, 15); Ui.At(swap, 1, 1, 0, -102, 130, 34); swap.gameObject.SetActive(s.CanSwitchNetwork);
        Head(r, "Resumen de los ajustes", 0, -156); Text sum = Ui.Label(r, "", 17, TextAnchor.UpperLeft); sum.lineSpacing = 1.12f; Ui.At(sum, 0, 1, 0, -188, 480, 250);
        if (s.IsHost)
        {
            Button go = Ui.Button(r, "", () => StartGame(false), Ui.Green, 22), imp = Ui.Button(r, "Practicar como impostor", () => StartGame(true), Ui.Red, 18); Ui.At(go, 0, 0, 0, 66, enough ? 480 : 236, 62); Ui.At(imp, 1, 0, 0, 66, 236, 62);
            lobbyTick += () => { bool on = Counting; go.SetText(on ? $"Cancelar ({Mathf.CeilToInt(s.startsAt - Session.Now)})" : enough ? "EMPEZAR PARTIDA" : "Practicar como tripulante"); go.image.color = on ? Ui.Red : Ui.Green; imp.gameObject.SetActive(!enough && !on); ((RectTransform)go.transform).sizeDelta = new Vector2(enough || on ? 480 : 236, 62); };
        }
        else { Text wait = Ui.Label(r, "", 20, TextAnchor.MiddleCenter); Ui.At(wait, 0.5f, 0, 0, 66, 480, 62); lobbyTick += () => wait.text = Counting ? $"La partida empieza en {Mathf.CeilToInt(s.startsAt - Session.Now)}" : "Esperando a que el anfitrión empiece"; }
        Ui.At(Ui.Button(r, "Salir de la sala", () => s.Leave(), Ui.Grey), 0, 0, 0, 0, 480, 50);
        lobbyTick += () => { if (!s.InRoom) return; code.text = s.code; net.text = copied > Time.unscaledTime ? "¡Código copiado! Pásaselo a tus amigos" : s.online ? "Sala por internet" : s.IsHost ? $"Red: {s.networkName}\nTus amigos deben estar en esta misma red o VPN" : "Sala en red local o VPN"; sum.text = Summary(); };
    }
    string Summary()
    {
        GameSettings g = s.settings; string V(Opt o) => GameSettings.Table[(int)o].Show(g[o]); var roles = GameSettings.RoleCounts.Where(o => g.Int(o) > 0 && g.Int(o + 1) > 0).Select(o => $"{GameSettings.Table[(int)o].section} {V(o + 1)}").ToList();
        return $"Impostores: {V(Opt.Impostors)}    Espera para matar: {V(Opt.KillCooldown)}\nVelocidad: {V(Opt.PlayerSpeed)}    Distancia para matar: {V(Opt.KillDistance)}\nVisión: tripulantes {V(Opt.CrewVision)}, impostores {V(Opt.ImpostorVision)}\nTareas: {V(Opt.CommonTasks)} comunes, {V(Opt.LongTasks)} largas, {V(Opt.ShortTasks)} cortas\nReuniones: {V(Opt.EmergencyMeetings)}    Votación: {V(Opt.VotingTime)}\nTarea visual (escáner): {V(Opt.VisualTasks)}\nPapeles: {(roles.Count == 0 ? "ninguno" : string.Join(", ", roles))}";
    }

    // ------------------------------------------------------------ ajustes
    static Look Wear(int color, int hat, int visor = 0, int skin = 0) => new Look { color = (byte)color, hat = (byte)hat, visor = (byte)visor, skin = (byte)skin };
    static readonly (string name, string hint, Color tint, Look who)[] Groups = {
        ("Impostores", "Cuántos hay, cómo ven y cómo matan", Paint.C(0xE03A44), Wear(0, 7)), ("Jugadores", "Velocidad y visión de la tripulación", Paint.C(0x18B4C8), Wear(10, 2)), ("Reuniones", "Botón de emergencia, discusión y votos", Paint.C(0xF08A24), Wear(4, 18, 0, 3)),
        ("Tareas", "Cuántas tareas y la barra de progreso", Paint.C(0x35B04C), Wear(11, 6, 0, 6)), ("Voz", "Hasta dónde se oye a los demás", Paint.C(0x9A58E8), Wear(8, 17)), ("Sala", "Cuánta gente cabe", Paint.C(0x3A7CF0), Wear(1, 3, 0, 4)) };
    static readonly Color[] PresetTints = { Paint.C(0x2E9E48), Paint.C(0x2F7DE0), Paint.C(0x9A4FDC), Paint.C(0xE0642A) };
    static readonly Color[] RoleTints = { Paint.C(0xE8912A), Paint.C(0x2FA8D8), Paint.C(0xD9B73A), Paint.C(0x3D74E8), Paint.C(0xE05AA8), Paint.C(0xA87444), Paint.C(0xC8323E), Paint.C(0x7A62D8), Paint.C(0x4FA32E) };
    static readonly Look[] RoleLooks = { Wear(4, 6, 0, 6), Wear(10, 0, 1, 2), Wear(7, 9), Wear(1, 2), Wear(3, 4), Wear(9, 15, 4), Wear(0, 16), Wear(8, 21), Wear(11, 14) };
    int group, roleShown;

    void Change(Opt o, float d) { s.settings[o] += d; s.SendSettings(); }
    static List<Opt> Of(string section) => Enumerable.Range(0, GameSettings.Table.Length).Where(i => GameSettings.Table[i].section == section).Select(i => (Opt)i).ToList();
    /// Impostores que de verdad saldrían con la gente que hay ahora.
    int MaxImpostors => Here >= 9 ? 3 : Here >= 7 ? 2 : 1;

    /// Botón de la columna izquierda, con el personaje vestido según el apartado.
    Text Side(float y, float h, string name, Color tint, Look who, bool on, Action pick)
    {
        Button b = Ui.Button(tabBody, "", pick, on ? tint : Color.Lerp(tint, Ui.Dark, 0.66f)); Ui.At(b, 0, 1, 0, y, 290, h); b.name = "Apartado " + name; Image edge = Ui.Box(b.transform, tint); edge.raycastTarget = false; Ui.At(edge, 0, 0.5f, 0, 0, 8, h);
        Ui.At(Ui.Crew(b.transform, who, 1, true), 0, 0.5f, 12, 0, h * 0.8f, h - 4); Text t = Out(b.transform, 20, TextAnchor.MiddleLeft); t.text = name; t.fontStyle = FontStyle.Bold; Ui.At(t, 0, 0.5f, h * 0.8f + 20, 0, 250 - h * 0.8f, h); return t;
    }
    /// Tarjeta de la derecha: franja de color, título, descripción y los ajustes.
    void Sheet(float top, string title, string hint, Color tint, Look who, List<Opt> options)
    {
        float h = 596 - top; Image card = Ui.Box(tabBody, Color.Lerp(tint, Ui.Dark, 0.8f)); card.raycastTarget = false; Ui.At(card, 1, 1, 0, -top, 856, h); Image head = Ui.Box(card.transform, tint); head.raycastTarget = false; Ui.At(head, 0.5f, 1, 0, 0, 856, 74);
        Ui.At(Ui.Crew(head.transform, who), 1, 0, -18, 2, 72, 92); Text t = Out(head.transform, 27, TextAnchor.MiddleLeft); t.text = title.ToUpper(); t.fontStyle = FontStyle.Bold; Ui.At(t, 0, 1, 20, -6, 700, 36); Ui.At(Ui.Label(head.transform, hint, 16), 0, 1, 20, -42, 720, 24);
        float step = Mathf.Min(62, (h - 92) / options.Count); for (int i = 0; i < options.Count; i++) Row(card.transform, options[i], -84 - i * step, step - 7, tint, i % 2 == 0);
    }
    void Row(Transform p, Opt o, float y, float h, Color tint, bool light)
    {
        GameSettings.Info t = GameSettings.Table[(int)o]; Image back = Ui.Box(p, new Color(1, 1, 1, light ? 0.09f : 0.05f)); back.raycastTarget = false; Ui.At(back, 0.5f, 1, 0, y, 832, h); Text name = Ui.Label(back.transform, t.name, 19); Ui.At(name, 0, 0.5f, 18, 0, 430, h); float bh = Mathf.Min(42, h - 6);
        if (t.choices != null)
        {
            // Opciones con nombre: un botón que pasa a la siguiente.
            Button b = Ui.Button(back.transform, "", () => { s.settings[o] = (s.settings.Int(o) + 1) % t.choices.Length; s.SendSettings(); }, Color.white, 19); b.name = "Elegir " + o; Ui.At(b, 1, 0.5f, -14, 0, 240, bh); b.enabled = s.IsHost;
            settingRows.Add(() => { b.SetText(t.Show(s.settings[o])); bool yes = t.choices.Length == 2; b.image.color = yes ? s.settings.On(o) ? Paint.C(0x2E9E48) : Paint.C(0xB0333C) : tint; }); return;
        }
        Image pill = Ui.Box(back.transform, new Color(0, 0, 0, 0.4f)); pill.raycastTarget = false; Ui.At(pill, 1, 0.5f, -64, 0, 140, bh); Image fill = Ui.Box(pill.transform, tint); fill.raycastTarget = false; Text val = Out(pill.transform, 20, TextAnchor.MiddleCenter); val.fontStyle = FontStyle.Bold; Ui.Fill(val.rectTransform);
        settingRows.Add(() =>
        {
            float v = s.settings[o]; string q = t.Show(v); if (val.text != q) val.text = q; Ui.At(fill, 0, 0, 3, 2, Mathf.Lerp(10, 134, Mathf.InverseLerp(t.min, t.max, v)), 6);
            if (o == Opt.Impostors) { string n = v > MaxImpostors ? $"{t.name}  <size=14><color=#FFD933>con {Here} {(Here == 1 ? "jugador" : "jugadores")} sale {MaxImpostors} (2 desde 7, 3 desde 9)</color></size>" : t.name; if (name.text != n) name.text = n; }
        });
        if (!s.IsHost) return; Step(back.transform, o, -t.step, "−", -214, bh, tint); Step(back.transform, o, t.step, "+", -14, bh, tint);
    }
    /// Botón de subir o bajar. Si se deja apretado, sigue solo.
    void Step(Transform p, Opt o, float d, string sign, float x, float h, Color tint)
    {
        GameSettings.Info t = GameSettings.Table[(int)o]; bool repeated = false; float next = 0; Button b = Ui.Button(p, sign, () => { if (!repeated) Change(o, d); repeated = false; }, tint, 26); b.name = (d < 0 ? "Menos " : "Mas ") + o; Ui.At(b, 1, 0.5f, x, 0, 44, h);
        Drag hold = Drag.On(b, (RectTransform)b.transform, _ => { repeated = false; next = Time.unscaledTime + 0.45f; });
        settingRows.Add(() => { b.interactable = d < 0 ? s.settings[o] > t.min + 0.001f : s.settings[o] < t.max - 0.001f; if (hold.Held && Time.unscaledTime > next) { repeated = true; next = Time.unscaledTime + 0.09f; if (b.interactable) { Change(o, d); Sfx.Play("clic", 0.3f); } } });
    }

    void SettingsTab()
    {
        for (int i = 0; i < Groups.Length; i++) { int k = i; var g = Groups[i]; Side(-i * 76, 70, g.name, g.tint, g.who, i == group, () => { group = k; OpenLobby(2); }); }
        Text who = Ui.Label(tabBody, s.IsHost ? "Los cambios llegan a todos al instante y quedan guardados." : "Solo el anfitrión puede cambiar los ajustes.", 15, TextAnchor.UpperLeft, s.IsHost ? new Color(0.75f, 0.82f, 0.92f) : Ui.Yellow); Ui.At(who, 0, 1, 6, -472, 278, 60);
        if (s.IsHost) { Head(tabBody, "Armados", 304, 2, 200); for (int i = 0; i < GameSettings.Presets.Length; i++) { int k = i; Button q = Ui.Button(tabBody, $"<b>{GameSettings.Presets[i].name}</b>\n<size=12>{GameSettings.Presets[i].hint}</size>", () => { s.settings.Preset(k, Here); s.SendSettings(); }, PresetTints[i], 17); q.name = "Armado " + i; Ui.At(q, 0, 1, 304 + i * 215, -28, 209, 54); } }
        var n = Groups[group]; Sheet(s.IsHost ? 94 : 0, n.name, n.hint, n.tint, n.who, Of(n.name));
    }
    void RolesTab()
    {
        for (int i = 0; i < RoleSections.Length; i++)
        {
            int k = i; Opt c = GameSettings.RoleCounts[i]; Text t = Side(-i * 66, 61, RoleSections[i], RoleTints[i], RoleLooks[i], i == roleShown, () => { roleShown = k; OpenLobby(3); }); t.fontSize = 18;
            settingRows.Add(() => { int count = s.settings.Int(c), chance = s.settings.Int(c + 1); string q = RoleSections[k] + (count > 0 && chance > 0 ? $"\n<size=14><color=#FFE45C>{count} · {chance}%</color></size>" : "\n<size=14><color=#B9C0CC>No sale</color></size>"); if (t.text != q) t.text = q; });
        }
        Role r = RoleOrder[roleShown]; Sheet(0, RoleSections[roleShown] + (Roles.IsImpostor(r) ? " · impostor" : " · tripulante"), Roles.Hint(r), RoleTints[roleShown], RoleLooks[roleShown], Of(RoleSections[roleShown]));
        if (!s.IsHost) return; Image card = Ui.Box(tabBody, Color.clear, false); card.raycastTarget = false; Ui.At(card, 1, 0, -16, 14, 824, 46);
        void All(string name, int count, Color tint, float x) { Button b = Ui.Button(card.transform, name, () => { foreach (Opt o in GameSettings.RoleCounts) { s.settings[o] = count; if (count > 0) s.settings[o + 1] = 100; } s.SendSettings(); }, tint, 17); Ui.At(b, 0, 0.5f, x, 0, 406, 46); }
        All("Activar todos los papeles", 1, Paint.C(0x2E9E48), 0); All("Quitar todos los papeles", 0, Paint.C(0xB0333C), 418);
    }

    // ------------------------------------------------------------ personalizar
    /// Lo guardado en este equipo, con el color que de verdad tiene en la sala.
    Look Mine { get { Look l = s.MyLook; if (s.Me != null) l.color = s.Me.color; return l; } }
    public void Put(int which, int value) { Look l = Mine; if (which == 0) l.color = (byte)value; else l[(Slot)(which - 1)] = (byte)value; s.MyLook = l; if (wardrobe != null) wardrobe.walking = which == 6; }

    void WardrobeTab()
    {
        wardrobe = Wardrobe.Make(tabBody, () => Mine); Text name = Out(tabBody, 22, TextAnchor.MiddleCenter); Image plate = Ui.Box(tabBody, Color.white, false, "Placa"); plate.raycastTarget = false; Ui.At(plate, 0, 0, 40, 52, 300, 64); Ui.At(name, 0, 0, 40, 52, 300, 64); name.transform.SetAsLastSibling();
        Ui.At(Ui.Button(tabBody, "Quitar todo", () => { s.MyLook = Mine.color; }, Ui.Grey, 16), 0, 0, 0, 0, 186, 42); Ui.At(Ui.Button(tabBody, "Al azar", () => { Look l = Mine; for (int i = 0; i < 6; i++) l[(Slot)i] = (byte)UnityEngine.Random.Range(0, Cosmetics.Names[i].Length); s.MyLook = l; }, Ui.Blue, 16), 0, 0, 194, 0, 186, 42);
        for (int i = 0; i < 7; i++) { int k = i; Ui.At(Ui.Button(tabBody, Parts[i], () => OpenLobby(1, k), i == part ? Ui.Green : Ui.Grey, 15), 0, 1, 400 + i * 109, 0, 104, 42); }
        RectTransform c = Ui.Scroll(tabBody, out ScrollRect sc); var v = (RectTransform)sc.transform; Ui.At(v, 0, 1, 400, -52, 760, 544); var frames = new List<Image>(); var pics = new List<(RawImage, int)>(); int n = part == 0 ? Palette.Colors.Length : Cosmetics.Names[part - 1].Length, cols = part == 5 ? 3 : 5; float cw = 740f / cols, ch = part == 5 ? 108 : part == 6 ? 74 : 158;
        for (int i = 0; i < n; i++)
        {
            int k = i; Image f = Ui.Box(c, Color.clear); f.raycastTarget = false; Ui.At(f, 0, 1, 8 + i % cols * cw, -8 - i / cols * ch, cw - 8, ch - 8); frames.Add(f); Button q = Ui.Button(f.transform, "", () => Put(part, k), Ui.Card); Ui.Fill((RectTransform)q.transform, 3); string label = part == 0 ? Palette.Colors[i].name : Cosmetics.Names[part - 1][i];
            Text t = Out(q.transform, part == 6 ? 18 : 14, part == 6 ? TextAnchor.MiddleCenter : TextAnchor.LowerCenter); t.text = label; Ui.Fill(t.rectTransform, 4);
            if (part == 5) { Image p = Ui.Box(q.transform, Color.white, false); p.raycastTarget = false; p.sprite = Cosmetics.Plate(i); Ui.At(p, 0.5f, 1, 0, -6, 222, 62); }
            else if (part != 6) { var p = Ui.Empty(q.transform, "Foto").gameObject.AddComponent<RawImage>(); p.raycastTarget = false; p.color = Color.clear; Ui.At(p, 0.5f, 1, 0, -3, 92, 118); pics.Add((p, i)); }
        }
        c.sizeDelta = new Vector2(0, Mathf.Ceil(n / (float)cols) * ch + 12); thumbs = StartCoroutine(Thumbs(pics, part));
        lobbyTick = () =>
        {
            Look l = Mine; int on = part == 0 ? l.color : l[(Slot)(part - 1)]; for (int i = 0; i < frames.Count; i++) { frames[i].color = i == on ? Ui.Yellow : Color.clear; if (part == 0) frames[i].GetComponentInChildren<Button>().interactable = i == on || !s.players.Values.Any(p => p.color == i && p.id != s.myId); }
            name.text = s.Me?.name ?? ""; Sprite sp = Cosmetics.Plate(l.plate); if (plate.sprite != sp) plate.sprite = sp; plate.color = l.plate == 0 ? new Color(0.32f, 0.38f, 0.48f) : Color.white;
        };
    }
    /// Las fotos se toman de a pocas por cuadro para que el menú abra al instante.
    IEnumerator Thumbs(List<(RawImage pic, int i)> l, int which)
    {
        int n = 0; Look me = Mine; foreach (var (pic, i) in l)
        {
            if (pic == null) yield break; Look k = me.color; if (which == 0) k = i; else k[(Slot)(which - 1)] = (byte)i; pic.texture = which == 4 ? i == 0 ? null : Portrait.Pet(k) : Portrait.Get(k, true); if (pic.texture != null) pic.color = Color.white; if (++n % 3 == 0) yield return null;
        }
        while (Mine.color == me.color) yield return new WaitForSecondsRealtime(0.1f); if (which > 0 && which < 5) { thumbs = null; OpenLobby(1, which); } // al cambiar de color, se vuelven a tomar
    }
}

/// Vista previa del personaje en el vestuario: gira despacio y muestra cómo camina.
public class Wardrobe : MonoBehaviour
{
    Stage stage; Func<Look> look; Look shown; Tripulante crew; Transform pet; float cycle; public bool walking;
    public static Wardrobe Make(Transform parent, Func<Look> look)
    {
        Image b = Ui.Box(parent, new Color(0.1f, 0.14f, 0.22f), true, "Espejo"); Ui.At(b, 0, 1, 0, 0, 380, 470); var w = b.gameObject.AddComponent<Wardrobe>(); w.look = look; if (!Stage.CanDraw) return w;
        w.stage = Stage.Create(570, 705, new Vector3(0, 1.45f, -6.2f), new Vector3(0.12f, 0.86f, 0), 23); Ui.Fill(w.stage.Show(b.transform).rectTransform, 4); w.stage.Part(PrimitiveType.Cylinder, null, new Vector3(0, -0.06f, 0), new Vector3(2.1f, 0.05f, 2.1f), Paint.C(0x55616F)); w.stage.Part(PrimitiveType.Cylinder, null, new Vector3(0, -0.005f, 0), new Vector3(1.9f, 0.01f, 1.9f), Paint.C(0x7B8999), default, false); return w;
    }
    void Update()
    {
        if (stage == null) return; Look l = look();
        if (crew == null || !l.Equals(shown))
        {
            if (crew != null) { if (crew.gameObject != null) Destroy(crew.gameObject); if (pet != null) Destroy(pet.gameObject); pet = null; } shown = l; crew = stage.Crew(l, Vector3.zero, 160); if (l.pet > 0) { pet = stage.Group(null, new Vector3(0.82f, 0, -0.35f), new Vector3(0, 165, 0)); Cosmetics.BuildPet(pet, l.pet, l, true); }
        }
        // Siempre camina en el sitio; en «Caminar» se ve de lado.
        cycle += Time.unscaledDeltaTime * 8.2f; float yaw = walking ? 118 : 160 + 32 * Mathf.Sin(Time.unscaledTime * 0.7f); crew.transform.localRotation = Quaternion.Euler(0, Mathf.LerpAngle(crew.transform.localEulerAngles.y, yaw, 1 - Mathf.Exp(-5 * Time.unscaledDeltaTime)), 0); crew.Pose(cycle, 1);
        if (pet != null) pet.localPosition = new Vector3(0.82f, l.pet == 6 ? 0.06f * Mathf.Sin(Time.unscaledTime * 2.4f) : 0.07f * Mathf.Abs(Mathf.Sin(cycle / 2)), -0.35f);
    }
}
