using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

/// Pasos del escáner médico: caminar al círculo, escanearse encima y bajar.
public enum ScanStep { None, Walk, On, Off }

/// Control en primera persona del jugador local.
[RequireComponent(typeof(CharacterController))]
public class FirstPerson : MonoBehaviour
{
    public static FirstPerson I { get; private set; }
    public static float ViewDistance { get; private set; } = 200;
    public static float Sensitivity { get => PlayerPrefs.GetFloat("sensibilidad", 1); set => PlayerPrefs.SetFloat("sensibilidad", value); }

    public Camera cam; public float eye = 1.12f; public float speed = 5f;
    public int TargetStation { get; private set; } = -1; public int TargetVent { get; private set; } = -1; public int TargetBody { get; private set; } = -1; public int TargetPlayer { get; private set; } = -1;
    [HideInInspector] public Vector2 autoMove; // autoMove: solo para pruebas

    public int TargetThing { get; private set; } = -1; // objeto de la nave de la sala
    public ScanStep Scan { get; private set; } public bool Outside { get; set; } // Outside: cámara por fuera, para verse
    readonly List<Vector3> route = new List<Vector3>(); Vector3 pad, exit, scanEye; float outside; bool scanView; SelfView self; Vector3 eyes; // ojos del personaje: desde ahí se apunta, aunque la cámara esté por fuera
    public const float PadHeight = 0.36f;

    CharacterController body; float yaw, pitch, fall, step; int ignoreMouse; CursorLockMode lastLock; float view = 20;

    void Awake() { I = this; body = GetComponent<CharacterController>(); }
    void Start() { Session.I.Teleported += Teleport; self = SelfView.Make(transform); }
    void OnDestroy() { if (Session.I != null) Session.I.Teleported -= Teleport; if (I == this) I = null; }

    public void Teleport(Vector3 p, float newYaw) { Scan = ScanStep.None; body.enabled = false; transform.position = p; yaw = newYaw; pitch = 0; fall = 0; body.enabled = !Ghost; }
    /// Mueve al jugador sin cambiar hacia dónde mira.
    public void Place(Vector3 p) { body.enabled = false; transform.position = p; body.enabled = !Ghost; }
    public void Look(Vector3 at) { Vector3 d = at - cam.transform.position; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg; }

    // ------------------------------------------------------------ escáner
    public void BeginScan(int station)
    {
        pad = GameWorld.I.stations[station].transform.position; pad.y = PadHeight; Vector3 me = transform.position, d = me - pad; d.y = 0; route.Clear();
        exit = pad + (d.magnitude < 0.1f ? Vector3.forward : d.normalized) * 1.95f; exit = NavMesh.SamplePosition(new Vector3(exit.x, 0.05f, exit.z), out NavMeshHit h, 1.2f, NavMesh.AllAreas) ? h.position : me; exit.y = 0.05f;
        if (!Ghost && d.magnitude > 2)
        {
            var path = new NavMeshPath(); if (NavMesh.SamplePosition(new Vector3(me.x, 0.05f, me.z), out h, 1, NavMesh.AllAreas) && NavMesh.CalculatePath(h.position, exit, NavMesh.AllAreas, path)) for (int i = 1; i < path.corners.Length; i++) route.Add(path.corners[i]);
        }
        route.Add(pad); Scan = ScanStep.Walk; scanEye = pad + new Vector3(0, 2.2f, 3.4f);
        // La cámara se pone donde no haya pared en medio.
        foreach (float a in new[] { -35f, -70f, 0f, 35f, -105f, 70f, 110f, 180f, -145f }) { Vector3 e = pad + Quaternion.Euler(0, a, 0) * new Vector3(0, 1.75f, 3.5f); if (!Physics.Linecast(pad + Vector3.up, pad + Vector3.up + (e - pad - Vector3.up) * 1.1f, 1, QueryTriggerInteraction.Ignore)) { scanEye = e; break; } }
    }
    public void EndScan() { if (Scan == ScanStep.Walk || Scan == ScanStep.On) { Scan = ScanStep.Off; route.Clear(); route.Add(exit); } }
    void ScanMove()
    {
        Vector3 p = transform.position; Vector3 to = route.Count > 0 ? route[0] - p : scanEye - p; to.y = 0;
        if (Scan != ScanStep.On && to.magnitude > 0.001f) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 420 * Time.deltaTime);
        if (route.Count > 0)
        {
            float go = (Scan == ScanStep.Off ? 3.4f : 2.5f) * Time.deltaTime; p += to.magnitude <= go ? to : to.normalized * go; if (to.magnitude <= go) route.RemoveAt(0);
            Vector3 d = p - pad; d.y = 0; p.y = Mathf.Lerp(PadHeight, 0.05f, Mathf.InverseLerp(0.95f, 1.6f, d.magnitude)); transform.position = p;
        }
        else if (Scan == ScanStep.Walk) { if (Mathf.Abs(Mathf.DeltaAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg)) < 2) Scan = ScanStep.On; }
        else if (Scan == ScanStep.Off) Scan = ScanStep.None;
    }

    static bool Ghost => Session.I.phase == Phase.Playing && !Session.I.Alive;

    void Update()
    {
        Session s = Session.I;
        if (!s.InRoom) { MenuCamera(); return; }
        bool free = GameUi.I == null || !GameUi.I.Blocking;
        Keyboard kb = Keyboard.current; Mouse mouse = Mouse.current;

        // Al capturar el mouse llega un salto falso: se ignoran unos cuadros.
        if (Cursor.lockState != lastLock) { lastLock = Cursor.lockState; ignoreMouse = 6; }
        if (ignoreMouse > 0) ignoreMouse--;
        else if (free && mouse != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 d = mouse.delta.ReadValue() * (0.09f * Sensitivity); yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -80, 80);
        }

        Vector2 input = autoMove;
        if (TouchPad.On) { Vector2 d = TouchPad.TakeLook() * (0.2f * Sensitivity); if (free && Scan == ScanStep.None) { yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -80, 80); input += TouchPad.Move; } }
        if (free && kb != null)
        {
            if (kb.wKey.isPressed) input.y += 1; if (kb.sKey.isPressed) input.y -= 1; if (kb.dKey.isPressed) input.x += 1; if (kb.aKey.isPressed) input.x -= 1;
        }
        bool canMove = s.vent < 0 && (s.phase == Phase.Lobby || s.phase == Phase.Playing) && Scan == ScanStep.None;
        if (Scan != ScanStep.None && (s.phase != Phase.Playing || s.vent >= 0)) Scan = ScanStep.None;
        body.stepOffset = s.phase == Phase.Lobby ? 0.3f : 0.05f;
        Vector3 move = canMove ? Vector3.ClampMagnitude(Quaternion.Euler(0, yaw, 0) * new Vector3(input.x, 0, input.y), 1) * speed * s.settings[Opt.PlayerSpeed] : Vector3.zero;

        if (s.vent >= 0)
        {
            var v = SkeldMap.Vents[s.vent]; body.enabled = false; transform.position = SkeldMap.Plan(v.x, v.y) + Vector3.up * 0.05f;
        }
        else if (Scan != ScanStep.None) { body.enabled = false; pitch = Mathf.MoveTowards(pitch, 0, Time.deltaTime * 90); ScanMove(); }
        else if (Ghost)
        {
            // Los fantasmas atraviesan paredes, sin salir del mapa.
            body.enabled = false; Vector3 p = transform.position + move * 1.2f * Time.deltaTime;
            transform.position = new Vector3(Mathf.Clamp(p.x, -66, 66), 0.3f, Mathf.Clamp(p.z, -39, 39));
        }
        else
        {
            if (!body.enabled) body.enabled = true;
            fall = body.isGrounded ? -2 : fall - 20 * Time.deltaTime; body.Move((move + Vector3.up * fall) * Time.deltaTime);
            if (transform.position.y < -5) Teleport(s.phase == Phase.Lobby ? SkeldMap.LobbySpawn(s.myId) : SkeldMap.MeetingSpawn(s.myId, 10), yaw);
        }

        transform.rotation = Quaternion.Euler(0, yaw, 0);
        step += move.magnitude * Time.deltaTime;
        float bob = s.Alive ? Mathf.Abs(Mathf.Cos(step * 0.31f * Mathf.PI * 2)) * 0.035f * Mathf.Clamp01(move.magnitude) : 0;
        Vector3 at = transform.position + Vector3.up * ((s.vent >= 0 ? 0.35f : eye) + bob); Quaternion turn = Quaternion.Euler(pitch, yaw, 0);
        // Por fuera: en el escáner siempre; caminando, si el jugador lo elige con la O.
        eyes = at; bool scan = Scan != ScanStep.None; if (scan) scanView = true; else if (Outside || outside <= 0) scanView = false;
        bool away = scan || Outside && s.vent < 0 && (s.phase == Phase.Lobby || s.phase == Phase.Playing); outside = Mathf.MoveTowards(outside, away ? 1 : 0, Time.deltaTime * 2.6f); float blend = Mathf.SmoothStep(0, 1, outside);
        if (blend > 0)
        {
            Vector3 from; Quaternion gaze;
            if (scanView) { from = scanEye; gaze = Quaternion.LookRotation(pad + Vector3.up * 0.75f - scanEye); }
            else { Vector3 head = transform.position + Vector3.up * 1.85f, back = turn * Vector3.back; float far = 3.4f; if (!Ghost && Physics.SphereCast(head, 0.2f, back, out RaycastHit hit, far, 1, QueryTriggerInteraction.Ignore)) far = Mathf.Max(0.6f, hit.distance); from = head + back * far; gaze = turn; }
            at = Vector3.Lerp(at, from, blend); turn = Quaternion.Slerp(turn, gaze, blend);
        }
        cam.transform.SetPositionAndRotation(at, turn); self.Show(blend > 0.4f && s.vent < 0, s, Scan == ScanStep.On);

        FindTargets(s);
        Vision(s);
        MoveFlags f = (Scan == ScanStep.On ? MoveFlags.Scanning : Scan == ScanStep.Walk ? MoveFlags.ToScan : 0) | (VoiceCapture.I != null && VoiceCapture.I.Talking ? MoveFlags.Talking : 0) | (SecurityCams.I != null && SecurityCams.I.Watching ? MoveFlags.Watching : 0);
        s.SendMove(transform.position, yaw, f);
    }

    void FindTargets(Session s)
    {
        TargetStation = TargetVent = TargetBody = TargetPlayer = TargetThing = -1;
        if (s.phase == Phase.Lobby && LobbyShip.I != null) TargetThing = LobbyShip.I.Near(transform.position, cam);
        if (Scan != ScanStep.None || s.phase != Phase.Playing || GameWorld.I == null) return;
        Vector3 me = transform.position; me.y = 0; float best = 2.8f;
        for (int i = 0; i < GameWorld.I.stations.Length; i++)
        {
            Station st = GameWorld.I.stations[i]; Mini m = st.Def.mini;
            bool useful = GameWorld.NeedsFix(i, s) && s.Alive || m == Mini.Emergency && s.Alive || m >= Mini.Cameras && s.sabotage != Sabotage.Comms || !s.Impostor && GameWorld.TaskAt(i, s) >= 0 && (s.sabotage != Sabotage.Comms);
            if (!useful) continue;
            Vector3 p = st.transform.position; p.y = 0; Vector3 q = st.stand; q.y = 0;
            float d = Mathf.Min(Vector3.Distance(me, p), Vector3.Distance(me, q) + 0.4f) - (m == Mini.Emergency ? 1.4f : 0) + (m >= Mini.Cameras ? 0.5f : 0); // si hay una tarea al lado, gana la tarea
            Vector3 dir = st.transform.position - eyes; if (d > 0.9f && Vector3.Dot(dir.normalized, cam.transform.forward) < 0.35f) continue;
            if (d < best) { best = d; TargetStation = i; }
        }
        if (s.Alive && (s.Impostor || s.role == Role.Engineer))
        {
            best = 2.2f;
            for (int i = 0; i < SkeldMap.Vents.Length; i++) { float d = Vector3.Distance(me, SkeldMap.Plan(SkeldMap.Vents[i].x, SkeldMap.Vents[i].y)); if (d < best) { best = d; TargetVent = i; } }
        }
        if (s.Alive) { best = 4.5f; foreach (var b in s.bodies) { Vector3 p = b.Value; p.y = 0; float d = Vector3.Distance(me, p); if (d < best && Sees(b.Value + Vector3.up * 0.4f)) { best = d; TargetBody = b.Key; } } }
        bool angel = s.role == Role.GuardianAngel && !s.Alive, watcher = s.Alive && (s.role == Role.Tracker || s.role == Role.Detective);
        if (s.Impostor && s.Alive || angel || watcher)
        {
            best = angel || watcher ? 5 : s.settings.KillRange;
            foreach (Session.Player p in s.players.Values)
            {
                if (p.id == s.myId || !p.alive || !p.connected || (s.Impostor && p.mate) || (p.flags & MoveFlags.InVent) != 0) continue;
                Vector3 q = p.pos; q.y = 0; float d = Vector3.Distance(me, q);
                if (d < best && (angel || Sees(p.pos + Vector3.up * 0.9f))) { best = d; TargetPlayer = p.id; }
            }
        }
    }

    bool Sees(Vector3 p) => !Physics.Linecast(eyes, p, 1, QueryTriggerInteraction.Ignore);

    void Vision(Session s)
    {
        // La visión limitada del juego original se convierte en oscuridad a cierta distancia.
        float target = 200;
        if (s.phase == Phase.Playing && s.Alive)
        {
            target = 15 * s.settings[s.Impostor ? Opt.ImpostorVision : Opt.CrewVision];
            if (!s.Impostor && s.sabotage == Sabotage.Lights) target = Mathf.Max(3.2f, target * 0.28f);
        }
        view = target >= 200 ? 200 : Mathf.MoveTowards(Mathf.Min(view, 80), target, Time.deltaTime * 25);
        bool dark = view < 200; float back = Vector3.Distance(cam.transform.position, eyes); ViewDistance = view + back; // la visión se mide desde el personaje, no desde la cámara de atrás
        RenderSettings.fog = dark; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.012f, 0.014f, 0.025f);
        RenderSettings.fogStartDistance = back + view * 0.45f; RenderSettings.fogEndDistance = back + view;
        cam.farClipPlane = dark ? view + back + 1 : 160; cam.backgroundColor = dark ? RenderSettings.fogColor : new Color(0.03f, 0.04f, 0.09f);
    }

    void MenuCamera()
    {
        RenderSettings.fog = false; cam.farClipPlane = 160; view = 20;
        float a = Time.time * 0.06f; Vector3 c = SkeldMap.Plan(703, 202);
        cam.transform.position = c + new Vector3(Mathf.Sin(a) * 15, 7.5f, Mathf.Cos(a) * 15); cam.transform.LookAt(c + Vector3.up * 0.5f);
        body.enabled = false; outside = 0; Outside = false; Scan = ScanStep.None; self.Show(false, Session.I, false);
    }
}

/// El propio jugador visto por fuera: en el escáner y, si quiere, en la sala.
public class SelfView : MonoBehaviour
{
    Tripulante crew; ScanFx fx; Material[] solidBody; Material solidLeg; Look shown; bool ghost, dressed;
    public bool Visible => crew.gameObject.activeSelf;
    public static SelfView Make(Transform parent)
    {
        var v = new GameObject("Mi personaje").AddComponent<SelfView>(); v.transform.SetParent(parent, false); v.crew = Instantiate(Session.I.crewPrefab, v.transform).GetComponent<Tripulante>(); v.crew.transform.localPosition = Vector3.zero;
        v.solidBody = v.crew.body.sharedMaterials; v.solidLeg = v.crew.leftLeg.GetComponent<Renderer>().sharedMaterial; v.fx = ScanFx.Make(v.transform); v.crew.gameObject.SetActive(false); return v;
    }
    public void Show(bool on, Session s, bool scanning)
    {
        if (crew.gameObject.activeSelf != on) crew.gameObject.SetActive(on); fx.gameObject.SetActive(on && scanning); if (!on || s.Me == null) return;
        Look look = s.players.TryGetValue(s.Me.disguise, out Session.Player d) ? d.look : s.Me.look; bool dead = s.phase != Phase.Lobby && (!s.Alive || (s.Me.flags & MoveFlags.Hidden) != 0); if (dressed && look.Equals(shown) && dead == ghost) return;
        dressed = true; shown = look; ghost = dead; CrewAvatar.Wear(crew, solidBody, solidLeg, look, dead);
    }
}
