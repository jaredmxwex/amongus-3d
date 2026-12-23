using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Muestra a los demás jugadores, los cuerpos y las luces de las tareas.
public class GameWorld : MonoBehaviour
{
    public static GameWorld I { get; private set; }
    public Station[] stations; public Transform mapRoot;
    public readonly Dictionary<int, CrewAvatar> avatars = new Dictionary<int, CrewAvatar>();
    readonly Dictionary<int, GameObject> corpses = new Dictionary<int, GameObject>(); public readonly Dictionary<int, Pet> pets = new Dictionary<int, Pet>(); readonly List<GameObject> goo = new List<GameObject>();

    void Awake()
    {
        I = this; foreach (GameObject g in gameObject.scene.GetRootGameObjects()) foreach (var t in g.GetComponentsInChildren<UnityEngine.UI.Text>(true)) t.font = Ui.Font; // los letreros del mapa
    }
    void Start() { Session.I.VoiceReceived += OnVoice; if (Session.I.server != null) Session.I.server.stationPosition = StationPosition; }
    void OnDestroy() { if (Session.I != null) Session.I.VoiceReceived -= OnVoice; if (I == this) I = null; }

    public Vector3 StationPosition(int i) => stations[i].stand;

    void OnVoice(int from, byte[] raw)
    {
        if (!avatars.TryGetValue(from, out CrewAvatar a)) return;
        float[] s = VoiceCodec.Decode(raw, 2, out ushort seq); a.voice.Push(s, seq);
    }

    void Update()
    {
        Session s = Session.I;
        foreach (int id in new List<int>(avatars.Keys)) if (!s.players.ContainsKey(id) || id == s.myId) { Destroy(avatars[id].gameObject); avatars.Remove(id); }
        foreach (Session.Player p in s.players.Values)
        {
            if (p.id == s.myId) continue;
            if (!avatars.TryGetValue(p.id, out CrewAvatar a)) avatars[p.id] = a = CrewAvatar.Create(p, transform);
            a.Refresh(p, s);
        }
        Pets(s); Evidence(s);
        foreach (int id in new List<int>(corpses.Keys)) if (!s.bodies.ContainsKey(id)) { Destroy(corpses[id]); corpses.Remove(id); }
        foreach (var b in s.bodies)
        {
            if (corpses.ContainsKey(b.Key) || !s.players.TryGetValue(b.Key, out Session.Player p)) continue;
            Vector3 at = b.Value; at.y = at.y > 0.25f && at.y < 0.6f ? FirstPerson.PadHeight : 0.02f; // sobre el escáner, el cuerpo queda encima
            GameObject c = Instantiate(s.corpsePrefab, at, Quaternion.Euler(0, b.Key * 67, 0), transform); corpses[b.Key] = c;
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>())
                if (r.sharedMaterial.name.StartsWith("Jugador")) { var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", Palette.Get(p.color)); r.SetPropertyBlock(mpb); }
        }
        // Las víctimas de la víbora se derriten poco a poco.
        foreach (var c in corpses) if (s.dissolving.TryGetValue(c.Key, out var d)) { float k = Mathf.Clamp01((Session.Now - d.start) / d.seconds); c.Value.transform.localScale = new Vector3(1 + k * 0.5f, Mathf.Max(0.04f, 1 - k), 1 + k * 0.5f); }
        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 5);
        for (int i = 0; i < stations.Length; i++) stations[i].Light(LampColor(i, s, pulse));
    }

    void Pets(Session s)
    {
        foreach (int id in new List<int>(pets.Keys)) if (!s.players.ContainsKey(id)) { Destroy(pets[id].gameObject); pets.Remove(id); }
        foreach (Session.Player p in s.players.Values)
        {
            bool mine = p.id == s.myId; Look look = s.players.TryGetValue(p.disguise, out Session.Player d) ? d.look : p.look; bool stays = !p.alive && s.phase == Phase.Playing && s.bodies.ContainsKey(p.id);
            bool seen = look.pet > 0 && p.connected && (stays || p.alive && (s.phase == Phase.Lobby || s.phase == Phase.Playing) && (mine ? s.vent < 0 && (p.flags & MoveFlags.Hidden) == 0 : avatars.TryGetValue(p.id, out CrewAvatar a) && a.Visible));
            pets.TryGetValue(p.id, out Pet pet); if (pet != null && (!seen || !pet.Same(look))) { Destroy(pet.gameObject); pets.Remove(p.id); pet = null; } if (!seen) continue;
            Vector3 at = mine && FirstPerson.I != null ? FirstPerson.I.transform.position : avatars.TryGetValue(p.id, out CrewAvatar b) ? b.transform.position : p.pos; float yaw = mine && FirstPerson.I != null ? FirstPerson.I.transform.eulerAngles.y : p.yaw;
            if (pet == null) pets[p.id] = pet = Pet.Make(transform, look, (stays ? s.bodies[p.id] : at) + Quaternion.Euler(0, yaw, 0) * new Vector3(0.75f, 0, -0.45f)); pet.Follow(at, yaw, !stays);
        }
    }
    /// Charco que deja un cambiaformas al transformarse, si la sala lo permite.
    void Evidence(Session s)
    {
        while (goo.Count > s.evidence.Count) { Destroy(goo[goo.Count - 1]); goo.RemoveAt(goo.Count - 1); }
        while (goo.Count < s.evidence.Count)
        {
            var g = new GameObject("Rastro"); g.transform.SetParent(transform, false); Vector3 p = s.evidence[goo.Count]; p.y = 0.02f; g.transform.position = p; var r = new System.Random(goo.Count); Mesh m = Stage.MeshOf(PrimitiveType.Sphere);
            for (int i = 0; i < 7; i++) { float a = i * 0.9f, q = i == 0 ? 0 : 0.28f + (float)r.NextDouble() * 0.3f, w = i == 0 ? 0.8f : 0.22f + (float)r.NextDouble() * 0.25f; Stage.Piece(m, g.transform, new Vector3(Mathf.Cos(a) * q, 0, Mathf.Sin(a) * q), new Vector3(w, 0.06f, w), Paint.C(i % 2 == 0 ? 0x8BD93A : 0x6FBF2B), default, false); }
            goo.Add(g);
        }
    }

    static Color LampColor(int i, Session s, float pulse)
    {
        Color off = new Color(0.12f, 0.14f, 0.17f);
        if (s.phase != Phase.Playing) return off;
        if (NeedsFix(i, s)) return new Color(1, 0.1f, 0.1f) * pulse;
        if (SkeldMap.Stations[i].mini == Mini.Emergency) return new Color(0.8f, 0.1f, 0.1f);
        if (SkeldMap.Stations[i].mini >= Mini.Cameras) return s.sabotage == Sabotage.Comms ? off : new Color(0.15f, 0.6f, 0.9f);
        if (!s.Impostor && s.sabotage != Sabotage.Comms && TaskAt(i, s) >= 0) return new Color(1, 0.85f, 0.1f) * pulse;
        return off;
    }

    /// Tarea pendiente del jugador en ese punto, o -1.
    public static int TaskAt(int station, Session s) { for (int t = 0; t < s.tasks.Count; t++) if (s.tasks[t].Station == station) return t; return -1; }

    public static bool NeedsFix(int station, Session s)
    {
        Mini m = SkeldMap.Stations[station].mini;
        if (s.sabotage == Sabotage.Oxygen && m == Mini.FixOxygen) return (s.pads & 1 << Slot(station)) == 0;
        return s.sabotage == Sabotage.Lights && m == Mini.FixLights || s.sabotage == Sabotage.Reactor && m == Mini.FixReactor || s.sabotage == Sabotage.Comms && m == Mini.FixComms;
    }
    public static int Slot(int station) { int n = 0; for (int i = 0; i < station; i++) if (SkeldMap.Stations[i].mini == SkeldMap.Stations[station].mini) n++; return n; }
}

/// Otro jugador visto desde fuera.
public class CrewAvatar : MonoBehaviour
{
    public VoicePlayer voice; public Tripulante crew; Text label; Transform tag; ScanFx scan; GameObject shield; bool ghost, dressed; Material[] solidBody; Material solidLeg; public Look Shown { get; private set; } string shownName; Color shownTint;
    public bool Visible { get; private set; } public bool Scanning { get; private set; } bool placed; float nextWall; bool blocked;

    public static CrewAvatar Create(Session.Player p, Transform parent)
    {
        var go = new GameObject("Jugador " + p.id); go.transform.SetParent(parent); go.transform.position = p.pos;
        var a = go.AddComponent<CrewAvatar>();
        a.crew = Instantiate(Session.I.crewPrefab, go.transform).GetComponent<Tripulante>(); a.crew.transform.localPosition = Vector3.zero;
        a.solidBody = a.crew.body.sharedMaterials; a.solidLeg = a.crew.leftLeg.GetComponent<Renderer>().sharedMaterial;
        var v = new GameObject("Voz"); v.transform.SetParent(go.transform, false); v.transform.localPosition = Vector3.up; a.voice = v.AddComponent<VoicePlayer>();

        var c = new GameObject("Nombre", typeof(Canvas)); a.tag = c.transform; a.tag.SetParent(go.transform, false); a.tag.localPosition = new Vector3(0, 1.75f, 0); a.tag.localScale = Vector3.one * 0.01f;
        c.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace; ((RectTransform)a.tag).sizeDelta = new Vector2(300, 50);
        a.label = Ui.Label(a.tag, "", 30, TextAnchor.MiddleCenter, Color.white); Ui.Fill(a.label.rectTransform);
        a.label.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);

        a.scan = ScanFx.Make(go.transform);
        a.shield = Stage.Piece(Stage.MeshOf(PrimitiveType.Sphere), go.transform, new Vector3(0, 0.78f, 0), new Vector3(1.6f, 1.9f, 1.6f), new Color(0.45f, 0.85f, 1, 0.28f), default, false).gameObject; a.shield.SetActive(false);
        return a;
    }

    /// Color, ropa y forma de caminar. Los fantasmas quedan transparentes.
    public static void Wear(Tripulante crew, Material[] solidBody, Material solidLeg, Look look, bool dead)
    {
        crew.floating = dead; crew.color = Palette.Get(look.color); crew.color.a = dead ? 0.35f : 1; Material g = Session.I.ghostMaterial; var m = new Material[solidBody.Length]; for (int i = 0; i < m.Length; i++) m[i] = dead ? g : solidBody[i];
        crew.body.sharedMaterials = m; crew.leftLeg.GetComponent<Renderer>().sharedMaterial = crew.rightLeg.GetComponent<Renderer>().sharedMaterial = dead ? g : solidLeg; crew.transform.localPosition = Vector3.zero; crew.ApplyColor(); Cosmetics.Dress(crew, look, false, dead ? 0.35f : 1);
    }

    public void Refresh(Session.Player p, Session s)
    {
        // Movimiento suave entre los datos que llegan 20 veces por segundo.
        float jump = Vector3.Distance(transform.position, p.pos);
        if (!placed || jump > 5) { transform.position = p.pos; placed = true; } else transform.position = Vector3.Lerp(transform.position, p.pos, 1 - Mathf.Exp(-14 * Time.deltaTime));
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, p.yaw, 0), 1 - Mathf.Exp(-14 * Time.deltaTime));

        bool dead = !p.alive && s.phase != Phase.Lobby;
        Visible = p.connected && (p.flags & MoveFlags.InVent) == 0 && (!dead || !s.Alive) && s.phase != Phase.Reveal && ((p.flags & MoveFlags.Hidden) == 0 || !s.Alive || s.Impostor);
        crew.gameObject.SetActive(Visible);

        Session.Player look = p.disguise >= 0 && s.players.TryGetValue(p.disguise, out Session.Player d) ? d : p;
        if (!dressed || !look.look.Equals(Shown) || ghost != dead) { dressed = true; Shown = look.look; ghost = dead; Wear(crew, solidBody, solidLeg, Shown, dead); tag.localPosition = new Vector3(0, Shown.hat == 0 ? 1.75f : 2.3f, 0); }
        shield.SetActive(Visible && (p.flags & MoveFlags.Shielded) != 0 && (s.role == Role.GuardianAngel && !s.Alive || s.Impostor && s.settings.On(Opt.AngelVisible)));
        Scanning = Visible && p.alive && (p.flags & MoveFlags.Scanning) != 0 && s.settings.On(Opt.VisualTasks); scan.gameObject.SetActive(Scanning);

        Camera cam = Camera.main; float dist = cam == null ? 0 : Vector3.Distance(cam.transform.position, transform.position);
        tag.gameObject.SetActive(Visible && dist < FirstPerson.ViewDistance);
        if (tag.gameObject.activeSelf)
        {
            Color tint = p.mate && s.Impostor ? new Color(1, 0.3f, 0.3f) : Color.white;
            if (shownName != look.name || shownTint != tint) { label.text = shownName = look.name; label.color = shownTint = tint; }
            tag.rotation = cam.transform.rotation; tag.localScale = Vector3.one * 0.01f * Mathf.Clamp(Vector3.Distance(tag.position, cam.transform.position) / 6, 0.3f, 1); // de cerca, el nombre no tapa la pantalla
        }

        // Voz: con posición mientras se camina; igual de fuerte para todos en las reuniones.
        bool spatial = s.phase == Phase.Lobby || s.phase == Phase.Playing;
        if (Time.time > nextWall && cam != null)
        {
            nextWall = Time.time + 0.2f;
            blocked = spatial && s.settings.On(Opt.VoiceWalls) && s.Alive && Physics.Linecast(FirstPerson.I.transform.position + Vector3.up, transform.position + Vector3.up, 1, QueryTriggerInteraction.Ignore);
        }
        voice.Configure(spatial, s.settings[Opt.VoiceDistance], blocked, VoiceCapture.Volume);
    }
}
