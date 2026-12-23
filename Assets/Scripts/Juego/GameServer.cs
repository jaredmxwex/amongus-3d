using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// Reglas de la partida. Solo existe en el equipo del anfitrión, que decide todo.
public class GameServer
{
    public class P
    {
        public byte id; public int conn; public string name; public Look look; public byte color { get => look.color; set => look.color = value; } public bool connected = true, alive = true;
        public Role role; public Vector3 pos; public float yaw; public MoveFlags flags;
        public List<TaskInstance> tasks = new List<TaskInstance>();
        public float killReady, abilityReady, ventUntil, shieldUntil, disguiseUntil, hiddenUntil; public int caseOf = -1; public int meetings; public int disguise = -1;
        public int vote = NoVote; public int vent = -1;
        public bool Impostor => Roles.IsImpostor(role);
    }
    public const int NoVote = -1, Skip = 254;
    const float ReactorTime = 45, SabotageCooldown = 30;
    public const float MeetingIntro = 3.6f; // lo que dura la animación de «reunión urgente»
    class Case { public float time; public string room; public readonly Dictionary<int, string> where = new Dictionary<int, string>(); }
    readonly Dictionary<int, Case> cases = new Dictionary<int, Case>(); readonly Dictionary<byte, float> dissolves = new Dictionary<byte, float>(); public int Bodies => bodies.Count;

    public readonly GameSettings settings = new GameSettings();
    public readonly List<P> players = new List<P>();
    public Phase phase = Phase.Lobby;
    public bool practice;
    public Sabotage sabotage; public float sabotageEnds, sabotageReady; public byte lights = 31; public readonly int[] hands = { -1, -1 }; public readonly bool[] pads = new bool[2];

    public const float DoorTime = 10, DoorCooldown = 30;
    public readonly float[] doorUntil = new float[SkeldMap.DoorRooms.Length], doorReady = new float[SkeldMap.DoorRooms.Length];

    readonly Action<int, byte[], bool> send;
    readonly Action<int> kick;
    readonly Dictionary<byte, Vector3> bodies = new Dictionary<byte, Vector3>();
    readonly System.Random rng = new System.Random();
    float phaseEnds, emergencyReady, nextSnapshot; int ejected = -1; int angels;
    static float Now => Time.realtimeSinceStartup;

    public GameServer(Action<int, byte[], bool> send, Action<int> kick) { this.send = send; this.kick = kick; }

    // ------------------------------------------------------------ envío
    void To(P p, M t, Action<BinaryWriter> b = null, bool reliable = true) { if (p.connected) send(p.conn, Protocol.Pack(t, b), reliable); }
    void All(M t, Action<BinaryWriter> b = null, bool reliable = true) { byte[] d = Protocol.Pack(t, b); foreach (P p in players) if (p.connected) send(p.conn, d, reliable); }
    P ByConn(int c) => players.Find(p => p.conn == c && p.connected);
    P ById(int id) => players.Find(p => p.id == id);
    IEnumerable<P> Live => players.Where(p => p.connected && p.alive);

    void Roster() => All(M.Roster, w =>
    {
        w.Write((byte)players.Count);
        foreach (P p in players) { w.Write(p.id); w.Write(p.name); p.look.Write(w); w.Write(p.connected); w.Write(p.alive); w.Write((sbyte)p.disguise); w.Write(p.conn == 0); }
    });

    void SetPhase(Phase p, float seconds)
    {
        phase = p; phaseEnds = seconds > 0 ? Now + seconds : float.MaxValue;
        All(M.Phase, w => { w.Write((byte)p); w.Write(seconds); w.Write(practice); });
    }

    // ------------------------------------------------------------ conexiones
    public void Disconnected(int conn)
    {
        P p = ByConn(conn);
        if (p == null) return;
        p.connected = false; CancelStart();
        if (phase == Phase.Lobby) players.Remove(p); else p.alive = false;
        ReleaseHands(p.id);
        Roster();
        if (phase == Phase.Playing) { TaskBar(); CheckEnd(); }
        if (phase == Phase.Meeting) CheckVotes();
    }

    void Join(int conn, BinaryReader r)
    {
        if (r.ReadByte() != Protocol.Version) { Refuse(conn, "Tu versión del juego es distinta a la del anfitrión."); return; }
        string name = Protocol.CleanName(r.ReadString()); Look look = Look.Read(r);
        if (ByConn(conn) != null) return;
        if (phase != Phase.Lobby) { Refuse(conn, "La partida ya empezó."); return; }
        if (players.Count >= settings.Int(Opt.MaxPlayers)) { Refuse(conn, "La sala está llena."); return; }
        byte id = 0; while (players.Any(x => x.id == id)) id++;
        string baseName = name; int n = 2; while (players.Any(x => x.name == name)) name = baseName.Substring(0, Math.Min(10, baseName.Length)) + n++;
        var p = new P { id = id, conn = conn, name = name, look = look }; p.color = FreeColor(look.color, null);
        players.Add(p); CancelStart();
        To(p, M.Welcome, w => w.Write(id));
        To(p, M.Settings, settings.Write);
        Roster();
        To(p, M.Phase, w => { w.Write((byte)Phase.Lobby); w.Write(0f); w.Write(false); });
        Teleport(p, SkeldMap.LobbySpawn(id), 180);
    }

    void Refuse(int conn, string why) { send(conn, Protocol.Pack(M.Reject, w => w.Write(why)), true); kick(conn); }

    byte FreeColor(byte want, P self)
    {
        for (int i = 0; i < Palette.Colors.Length; i++)
        {
            byte c = (byte)((want + i) % Palette.Colors.Length);
            if (!players.Any(x => x != self && x.connected && x.color == c)) return c;
        }
        return want;
    }

    void Teleport(P p, Vector3 pos, float yaw) { p.pos = pos; p.yaw = yaw; To(p, M.Teleport, w => { w.Write(pos); w.Write(yaw); }); }

    // ------------------------------------------------------------ mensajes
    public void Receive(int conn, byte[] data)
    {
        if (data == null || data.Length == 0) return;
        try
        {
            using var r = new BinaryReader(new MemoryStream(data));
            M type = (M)r.ReadByte();
            if (type == M.Hello) { Join(conn, r); return; }
            P p = ByConn(conn);
            if (p != null) Handle(p, type, r, data);
        }
        catch (EndOfStreamException) { Debug.LogWarning("Mensaje incompleto de la conexión " + conn); }
    }

    void Handle(P p, M type, BinaryReader r, byte[] raw)
    {
        bool host = p.conn == 0;
        switch (type)
        {
            case M.Move:
            {
                Vector3 pos = r.ReadVector3(); float yaw = r.ReadSingle(); var f = (MoveFlags)r.ReadByte();
                if (!Protocol.IsFinite(pos) || float.IsNaN(yaw)) return;
                p.pos = pos; p.yaw = yaw;
                p.flags = f & (MoveFlags.Scanning | MoveFlags.ToScan | MoveFlags.Talking | MoveFlags.Watching) | (p.vent >= 0 ? MoveFlags.InVent : 0) | (p.alive ? 0 : MoveFlags.Dead) | (Now < p.hiddenUntil ? MoveFlags.Hidden : 0);
                break;
            }
            case M.SetColor:
                if (phase != Phase.Lobby) return;
                byte want = r.ReadByte();
                if (want < Palette.Colors.Length && !players.Any(x => x != p && x.color == want)) { p.color = want; Roster(); }
                break;
            case M.SetLook:
                if (phase != Phase.Lobby) return;
                Look worn = Look.Read(r); if (players.Any(x => x != p && x.color == worn.color)) worn.color = p.color;
                if (!worn.Equals(p.look)) { p.look = worn; Roster(); }
                break;
            case M.Settings:
                if (!host || phase != Phase.Lobby) return;
                CancelStart(); settings.Read(r); All(M.Settings, settings.Write);
                break;
            case M.Start: if (host && phase == Phase.Lobby) { if (startAt > 0) CancelStart(); else { asImpostor = r.ReadBoolean(); startAt = Now + StartDelay; All(M.Countdown, w => w.Write(StartDelay)); } } break;
            case M.ToLobby: if (host && phase == Phase.End) BackToLobby(); break;
            case M.TaskStep: DoTask(p, r.ReadByte()); break;
            case M.Kill: Kill(p, ById(r.ReadByte())); break;
            case M.Report: Report(p, r.ReadByte()); break;
            case M.Emergency: Emergency(p); break;
            case M.Vote: Vote(p, r.ReadByte()); break;
            case M.Vent: Vent(p, r.ReadSByte()); break;
            case M.Sabotage: StartSabotage(p, (Sabotage)r.ReadByte()); break;
            case M.CloseDoors: CloseDoors(p, r.ReadByte()); break;
            case M.Fix: Fix(p, r.ReadByte(), r.ReadByte()); break;
            case M.Ability: Ability(p, r.ReadByte()); break;
            case M.Voice: Voice(p, raw); break;
        }
    }

    // ------------------------------------------------------------ inicio de partida
    /// Como en el original: cinco segundos antes de despegar, y se cancela si alguien entra o sale.
    public const float StartDelay = 5; float startAt = -1; bool asImpostor;
    void CancelStart() { if (startAt < 0) return; startAt = -1; All(M.Countdown, w => w.Write(-1f)); }
    void Begin(bool practiceAsImpostor)
    {
        startAt = -1;
        var list = players.Where(p => p.connected).OrderBy(_ => rng.Next()).ToList();
        practice = list.Count < 4;
        bodies.Clear(); cases.Clear(); dissolves.Clear(); ClearSabotage(); angels = 0;
        foreach (P p in players)
        {
            p.alive = true; p.role = Role.Crewmate; p.tasks.Clear(); p.disguise = -1; p.vent = -1; p.shieldUntil = p.hiddenUntil = 0; p.caseOf = -1;
            p.vote = NoVote; p.meetings = settings.Int(Opt.EmergencyMeetings);
        }
        // Como en el juego original: hasta 6 jugadores 1 impostor, hasta 8 son 2, desde 9 son 3.
        int max = list.Count >= 9 ? 3 : list.Count >= 7 ? 2 : 1;
        int impostors = Mathf.Min(settings.Int(Opt.Impostors), max);
        if (practice)
        {
            P host = players.Find(p => p.conn == 0);
            if (practiceAsImpostor && host != null) host.role = Role.Impostor;
        }
        else for (int i = 0; i < impostors; i++) list[i].role = Role.Impostor;

        Assign(list.Where(p => p.role == Role.Impostor), Role.Shapeshifter, Opt.ShifterCount, Opt.ShifterChance);
        Assign(list.Where(p => p.role == Role.Impostor), Role.Phantom, Opt.PhantomCount, Opt.PhantomChance);
        Assign(list.Where(p => p.role == Role.Impostor), Role.Viper, Opt.ViperCount, Opt.ViperChance);
        Assign(list.Where(p => p.role == Role.Crewmate), Role.Tracker, Opt.TrackerCount, Opt.TrackerChance);
        Assign(list.Where(p => p.role == Role.Crewmate), Role.Noisemaker, Opt.NoiseCount, Opt.NoiseChance);
        Assign(list.Where(p => p.role == Role.Crewmate), Role.Detective, Opt.DetectiveCount, Opt.DetectiveChance);
        Assign(list.Where(p => p.role == Role.Crewmate), Role.Engineer, Opt.EngineerCount, Opt.EngineerChance);
        Assign(list.Where(p => p.role == Role.Crewmate), Role.Scientist, Opt.ScientistCount, Opt.ScientistChance);

        // Las tareas comunes son iguales para todos.
        var common = Choose(TaskKind.Common, settings.Int(Opt.CommonTasks)).Select(Make).ToList();
        foreach (P p in players)
        {
            p.tasks.AddRange(common.Select(t => new TaskInstance { def = t.def, route = t.route }));
            p.tasks.AddRange(Choose(TaskKind.Long, settings.Int(Opt.LongTasks)).Select(Make));
            p.tasks.AddRange(Choose(TaskKind.Short, settings.Int(Opt.ShortTasks)).Select(Make));
        }
        Roster();
        foreach (P p in players) SendRole(p);
        SetPhase(Phase.Reveal, 6);
        GatherAtTable();
        TaskBar();
    }

    void Assign(IEnumerable<P> pool, Role role, Opt count, Opt chance)
    {
        var l = pool.OrderBy(_ => rng.Next()).ToList();
        for (int i = 0; i < Mathf.Min(settings.Int(count), l.Count); i++) if (rng.Next(100) < settings.Int(chance)) l[i].role = role;
    }

    IEnumerable<int> Choose(TaskKind kind, int n) => Enumerable.Range(0, SkeldMap.Tasks.Length).Where(i => SkeldMap.Tasks[i].kind == kind).OrderBy(_ => rng.Next()).Take(n);
    TaskInstance Make(int def) => new TaskInstance { def = (byte)def, route = SkeldMap.Tasks[def].route(rng).Select(s => (byte)s).ToArray() };

    void SendRole(P p) => To(p, M.RoleInfo, w =>
    {
        w.Write((byte)p.role);
        var mates = p.Impostor ? players.Where(x => x.Impostor).ToList() : new List<P>();
        w.Write((byte)mates.Count); foreach (P m in mates) w.Write(m.id);
        w.Write((byte)players.Count(x => x.Impostor));
        w.Write((byte)p.tasks.Count); foreach (TaskInstance t in p.tasks) t.Write(w);
    });

    void GatherAtTable()
    {
        var live = players.Where(p => p.connected).ToList();
        for (int i = 0; i < live.Count; i++)
        {
            live[i].vent = -1;
            Vector3 s = SkeldMap.MeetingSpawn(i, live.Count), d = SkeldMap.Plan(703, 202) - s;
            Teleport(live[i], s, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        }
    }

    void StartRound(bool first)
    {
        float cd = first ? Mathf.Min(10, settings[Opt.KillCooldown]) : settings[Opt.KillCooldown];
        emergencyReady = Now + settings[Opt.EmergencyCooldown]; // antes de avisar a cada uno
        foreach (P p in players) { p.killReady = Now + cd; p.abilityReady = Now + 10; SendCooldown(p); }
        sabotageReady = Now + 10; OpenDoors(10);
        SetPhase(Phase.Playing, 0);
        SendSabotage();
        CheckEnd();
    }

    void SendCooldown(P p) => To(p, M.Cooldown, w => { w.Write(Mathf.Max(0, p.killReady - Now)); w.Write(Mathf.Max(0, p.abilityReady - Now)); w.Write((byte)p.meetings); w.Write(Mathf.Max(0, emergencyReady - Now)); });

    // ------------------------------------------------------------ tareas
    void DoTask(P p, int index)
    {
        if (phase != Phase.Playing || p.Impostor || index >= p.tasks.Count) return;
        TaskInstance t = p.tasks[index];
        if (t.Complete || !Near(p, t.Station, 4.5f)) return;
        t.done++;
        To(p, M.TaskOk, w => { w.Write((byte)index); w.Write(t.done); });
        TaskBar();
        CheckEnd();
    }

    public Func<int, Vector3> stationPosition = i => SkeldMap.Plan(SkeldMap.Stations[i].x, SkeldMap.Stations[i].y);
    bool Near(P p, int station, float range) { Vector3 d = p.pos - stationPosition(station); d.y = 0; return d.magnitude <= range; }

    IEnumerable<P> Workers => players.Where(p => p.connected && !p.Impostor);
    public float Progress { get { int total = 0, done = 0; foreach (P p in Workers) foreach (TaskInstance t in p.tasks) { total += t.route.Length; done += t.done; } return total == 0 ? 0 : (float)done / total; } }
    void TaskBar() => All(M.TaskBar, w => w.Write(Progress));

    // ------------------------------------------------------------ muertes y habilidades
    void Kill(P k, P v)
    {
        if (phase != Phase.Playing || v == null || v == k || !k.Impostor || !k.alive || k.vent >= 0 || !v.alive || !v.connected || v.Impostor || v.vent >= 0 || Now < k.killReady || Now < k.hiddenUntil) return;
        if (Vector3.Distance(k.pos, v.pos) > settings.KillRange + 1.2f) return;
        if (Now < v.shieldUntil)
        {
            v.shieldUntil = 0; k.killReady = Now + settings[Opt.KillCooldown] / 2; SendCooldown(k);
            All(M.Protected, w => w.Write(v.id));
            return;
        }
        v.alive = false; v.vent = -1; bodies[v.id] = v.pos; ReleaseHands(v.id); bool noisy = v.role == Role.Noisemaker; float dissolve = k.role == Role.Viper ? settings[Opt.ViperDissolve] : 0;
        if (dissolve > 0) dissolves[v.id] = Now + dissolve;
        var c = new Case { time = Now, room = SkeldMap.RoomAt(v.pos) }; foreach (P p in Live) c.where[p.id] = p == k ? c.room : SkeldMap.RoomAt(p.pos); cases[v.id] = c;
        k.killReady = Now + settings[Opt.KillCooldown]; SendCooldown(k);
        if (angels < settings.Int(Opt.AngelCount) && !v.Impostor)
        {
            angels++;
            if (rng.Next(100) < settings.Int(Opt.AngelChance)) { v.role = Role.GuardianAngel; v.abilityReady = Now + 10; SendRole(v); SendCooldown(v); }
        }
        All(M.Killed, w => { w.Write(v.id); w.Write(k.id); w.Write(v.pos); w.Write((byte)rng.Next(4)); w.Write(dissolve); });
        if (noisy) foreach (P p in players) if (!p.Impostor || settings.On(Opt.NoiseImpostors)) To(p, M.Alert, w => { w.Write(v.pos); w.Write(settings[Opt.NoiseDuration]); });
        Roster();
        CheckEnd();
    }

    void Vent(P p, int vent)
    {
        if (phase != Phase.Playing || !p.alive || vent >= SkeldMap.Vents.Length) return;
        bool engineer = p.role == Role.Engineer;
        if (!p.Impostor && !engineer) return;
        if (vent < 0)
        {
            if (p.vent < 0) return;
            p.vent = -1; if (engineer) { p.abilityReady = Now + settings[Opt.EngineerCooldown]; SendCooldown(p); }
        }
        else
        {
            if (p.vent >= 0) { if (Array.IndexOf(SkeldMap.Vents[p.vent].links, vent) < 0) return; }
            else
            {
                if (engineer && Now < p.abilityReady) return;
                Vector3 d = p.pos - SkeldMap.Plan(SkeldMap.Vents[vent].x, SkeldMap.Vents[vent].y); d.y = 0; if (d.magnitude > 3.5f) return;
                p.ventUntil = engineer ? Now + settings[Opt.EngineerVentTime] : float.MaxValue;
            }
            p.vent = vent;
        }
        To(p, M.Vent, w => w.Write((sbyte)p.vent));
    }

    void Ability(P p, int target)
    {
        if (phase != Phase.Playing) return;
        P t = ById(target);
        if (p.role == Role.Phantom && p.alive && Now < p.hiddenUntil) { p.hiddenUntil = 0; p.abilityReady = Now + settings[Opt.PhantomCooldown]; SendCooldown(p); return; }
        if (p.role == Role.Detective && p.alive && t != null && bodies.TryGetValue(t.id, out Vector3 body) && cases.TryGetValue(t.id, out Case found))
        {
            if (Vector3.Distance(p.pos, body) > 7 || p.caseOf == t.id) return;
            p.caseOf = t.id; Clue(p, $"{t.name} murió en {found.room} hace {Mathf.RoundToInt(Now - found.time)} s"); return;
        }
        if (Now < p.abilityReady) return;
        if (p.role == Role.GuardianAngel && !p.alive && t != null && t.alive && Vector3.Distance(p.pos, t.pos) < 6)
        {
            t.shieldUntil = Now + settings[Opt.AngelDuration]; p.abilityReady = Now + settings[Opt.AngelCooldown];
        }
        else if (p.role == Role.Shapeshifter && p.alive && p.vent < 0 && t != null && t != p)
        {
            p.disguise = t.id; p.disguiseUntil = settings[Opt.ShifterDuration] > 0 ? Now + settings[Opt.ShifterDuration] : float.MaxValue;
            p.abilityReady = Now + settings[Opt.ShifterDuration] + settings[Opt.ShifterCooldown]; Roster(); Evidence(p);
        }
        else if (p.role == Role.Phantom && p.alive && p.vent < 0)
        {
            p.hiddenUntil = Now + settings[Opt.PhantomDuration]; p.abilityReady = p.hiddenUntil + settings[Opt.PhantomCooldown];
        }
        else if (p.role == Role.Tracker && p.alive && t != null && t != p && t.alive && Vector3.Distance(p.pos, t.pos) < 7)
        {
            p.abilityReady = Now + settings[Opt.TrackerDuration] + settings[Opt.TrackerCooldown]; To(p, M.Track, w => { w.Write(t.id); w.Write(settings[Opt.TrackerDuration]); });
        }
        else if (p.role == Role.Detective && p.alive && t != null && t != p && t.alive && Vector3.Distance(p.pos, t.pos) < 7 && cases.TryGetValue(p.caseOf, out Case open))
        {
            p.abilityReady = Now + settings[Opt.DetectiveCooldown]; Clue(p, $"Cuando murió {ById(p.caseOf)?.name}, {t.name} estaba en {(open.where.TryGetValue(t.id, out string room) ? room : "un lugar desconocido")}");
        }
        else if (p.role == Role.Scientist && p.alive) p.abilityReady = Now + settings[Opt.ScientistBattery] + settings[Opt.ScientistCooldown];
        else return;
        SendCooldown(p);
    }

    void Evidence(P p) { if (settings.On(Opt.ShifterEvidence)) All(M.Evidence, w => w.Write(p.pos)); }
    void Clue(P p, string text) => To(p, M.Clue, w => w.Write(text));

    // ------------------------------------------------------------ sabotajes
    void StartSabotage(P p, Sabotage s)
    {
        if (phase != Phase.Playing || !p.Impostor || s == Sabotage.None || s > Sabotage.Comms || sabotage != Sabotage.None || Now < sabotageReady) return;
        sabotage = s; lights = 31; hands[0] = hands[1] = -1; pads[0] = pads[1] = false;
        if (s == Sabotage.Lights) { lights = (byte)rng.Next(0, 31); }
        sabotageEnds = s == Sabotage.Reactor || s == Sabotage.Oxygen ? Now + ReactorTime : float.MaxValue;
        SendSabotage();
    }

    void Fix(P p, int station, int value)
    {
        if (phase != Phase.Playing || !p.alive || sabotage == Sabotage.None || station >= SkeldMap.Stations.Length) return;
        if (value != 0 && !Near(p, station, 4.5f)) return;
        Mini mini = SkeldMap.Stations[station].mini;
        int slot = 0; for (int i = 0; i < station; i++) if (SkeldMap.Stations[i].mini == mini) slot++;
        switch (sabotage)
        {
            case Sabotage.Lights when mini == Mini.FixLights && value >= 1 && value <= 5:
                lights ^= (byte)(1 << value - 1); if (lights == 31) { EndSabotage(); return; } break;
            case Sabotage.Reactor when mini == Mini.FixReactor:
                ReleaseHands(p.id); if (value != 0) hands[slot] = p.id;
                // Hacen falta dos personas, salvo que solo quede una.
                int held = hands.Count(h => h >= 0);
                if (held == 2 || held == 1 && Live.Count() < 2) { EndSabotage(); return; }
                break;
            case Sabotage.Oxygen when mini == Mini.FixOxygen && value != 0:
                pads[slot] = true; if (pads[0] && pads[1]) { EndSabotage(); return; } break;
            case Sabotage.Comms when mini == Mini.FixComms && value != 0: EndSabotage(); return;
            default: return;
        }
        SendSabotage();
    }

    // ------------------------------------------------------------ puertas
    void CloseDoors(P p, int room)
    {
        if (phase != Phase.Playing || !p.Impostor || room >= doorUntil.Length || Now < doorReady[room] || sabotage == Sabotage.Reactor || sabotage == Sabotage.Oxygen) return;
        doorUntil[room] = Now + DoorTime; doorReady[room] = Now + DoorCooldown; SendDoors();
    }
    void OpenDoors(float wait) { for (int i = 0; i < doorUntil.Length; i++) { doorUntil[i] = 0; doorReady[i] = Now + wait; } SendDoors(); }
    void SendDoors() => All(M.DoorState, w => { for (int i = 0; i < doorUntil.Length; i++) { w.Write(Mathf.Max(0, doorUntil[i] - Now)); w.Write(Mathf.Max(0, doorReady[i] - Now)); } });

    void ReleaseHands(int id) { for (int i = 0; i < 2; i++) if (hands[i] == id) hands[i] = -1; }
    void ClearSabotage() { sabotage = Sabotage.None; lights = 31; hands[0] = hands[1] = -1; }
    void EndSabotage() { ClearSabotage(); sabotageReady = Now + SabotageCooldown; SendSabotage(); }
    void SendSabotage() => All(M.SabotageState, w =>
    {
        w.Write((byte)sabotage); w.Write(sabotageEnds > Now + 1000 ? -1f : Mathf.Max(0, sabotageEnds - Now)); w.Write(lights);
        w.Write((byte)((hands[0] >= 0 ? 1 : 0) | (hands[1] >= 0 ? 2 : 0))); w.Write((byte)((pads[0] ? 1 : 0) | (pads[1] ? 2 : 0))); w.Write(Mathf.Max(0, sabotageReady - Now));
    });

    // ------------------------------------------------------------ reuniones
    void Report(P p, byte body)
    {
        if (phase != Phase.Playing || !p.alive || p.vent >= 0 || !bodies.TryGetValue(body, out Vector3 at) || Vector3.Distance(p.pos, at) > 7) return;
        StartMeeting(p, body);
    }

    void Emergency(P p)
    {
        if (phase != Phase.Playing || !p.alive || p.meetings <= 0 || sabotage == Sabotage.Reactor || sabotage == Sabotage.Oxygen || Now < emergencyReady) return;
        int station = Array.FindIndex(SkeldMap.Stations, s => s.mini == Mini.Emergency);
        if (!Near(p, station, 5.5f)) return;
        p.meetings--;
        StartMeeting(p, 255);
    }

    void StartMeeting(P by, byte body)
    {
        if (sabotage == Sabotage.Reactor || sabotage == Sabotage.Oxygen) EndSabotage();
        OpenDoors(10); bodies.Clear(); dissolves.Clear(); hands[0] = hands[1] = -1;
        foreach (P p in players) { p.vote = NoVote; p.disguise = -1; p.hiddenUntil = 0; if (body != 255 && cases.ContainsKey(body)) p.caseOf = body; }
        Roster(); GatherAtTable();
        All(M.Meeting, w => { w.Write(by.id); w.Write(body); w.Write(settings[Opt.DiscussionTime] + MeetingIntro); w.Write(settings[Opt.VotingTime]); });
        float vote = settings[Opt.VotingTime];
        SetPhase(Phase.Meeting, vote > 0 ? settings[Opt.DiscussionTime] + vote + MeetingIntro : 0);
        voteOpens = Now + settings[Opt.DiscussionTime] + MeetingIntro;
        TaskBar();
    }
    public float voteOpens;

    void Vote(P p, int target)
    {
        if (phase != Phase.Meeting || !p.alive || p.vote != NoVote || Now < voteOpens) return;
        if (target != Skip) { P t = ById(target); if (t == null || !t.alive) return; }
        p.vote = target;
        All(M.Voted, w => w.Write(p.id));
        CheckVotes();
    }

    void CheckVotes() { if (phase == Phase.Meeting && Live.All(p => p.vote != NoVote)) CloseVotes(); }

    void CloseVotes()
    {
        var tally = new Dictionary<int, int>();
        foreach (P p in Live) { int v = p.vote == NoVote ? Skip : p.vote; tally[v] = tally.TryGetValue(v, out int n) ? n + 1 : 1; }
        int best = tally.Count == 0 ? 0 : tally.Values.Max();
        var top = tally.Where(t => t.Value == best).Select(t => t.Key).ToList();
        ejected = top.Count == 1 && top[0] != Skip ? top[0] : -1;
        bool tie = top.Count > 1, anonymous = settings.On(Opt.AnonymousVotes);
        P e = ejected >= 0 ? ById(ejected) : null;
        if (e != null && !e.connected) { e = null; ejected = -1; }
        if (e != null) e.alive = false;
        int left = Live.Count(p => p.Impostor);
        bool confirm = settings.On(Opt.ConfirmEjects);
        All(M.VoteResult, w =>
        {
            var v = players.Where(p => p.connected && p.vote != NoVote).ToList();
            w.Write((byte)v.Count); foreach (P p in v) { w.Write(anonymous ? (byte)255 : p.id); w.Write((byte)p.vote); }
            w.Write((sbyte)ejected); w.Write(tie); w.Write(confirm); w.Write(confirm && e != null && e.Impostor); w.Write((byte)(confirm ? left : 0));
        });
        Roster();
        SetPhase(Phase.Eject, 9);
    }

    // ------------------------------------------------------------ voz
    public bool CanHear(P from, P to)
    {
        if (from == to || !to.connected) return false;
        if (phase == Phase.Meeting || phase == Phase.Eject) return from.alive || !to.alive;
        if (phase == Phase.End || phase == Phase.Reveal) return true;
        if (phase == Phase.Playing && !from.alive) return !to.alive;
        if (from.vent >= 0 && to.alive) return false;
        return Vector3.Distance(from.pos, to.pos) <= settings[Opt.VoiceDistance] + 2;
    }

    void Voice(P p, byte[] raw)
    {
        if (raw.Length < 8 || raw.Length > 1200) return;
        byte[] d = null;
        foreach (P o in players)
        {
            if (!CanHear(p, o)) continue;
            if (d == null) { d = new byte[raw.Length + 1]; d[0] = (byte)M.Voice; d[1] = p.id; Buffer.BlockCopy(raw, 1, d, 2, raw.Length - 1); }
            send(o.conn, d, false);
        }
    }

    // ------------------------------------------------------------ final
    void CheckEnd()
    {
        if (phase != Phase.Playing) return;
        int imp = Live.Count(p => p.Impostor), crew = Live.Count(p => !p.Impostor);
        if (Workers.Any() && Workers.Any(p => p.tasks.Count > 0) && Progress >= 0.9999f) Finish(false, "Completaron todas las tareas");
        else if (practice) return;
        else if (imp == 0) Finish(false, "No quedan impostores");
        else if (imp >= crew) Finish(true, "Los impostores son mayoría");
    }

    void Finish(bool impostorsWin, string reason)
    {
        ClearSabotage(); SendSabotage();
        SetPhase(Phase.End, 0);
        All(M.End, w =>
        {
            w.Write(impostorsWin); w.Write(reason); w.Write((byte)players.Count);
            foreach (P p in players) { w.Write(p.id); w.Write((byte)p.role); }
        });
    }

    void BackToLobby()
    {
        players.RemoveAll(p => !p.connected);
        foreach (P p in players) { p.alive = true; p.role = Role.Crewmate; p.vent = -1; p.disguise = -1; p.hiddenUntil = 0; }
        Roster(); SetPhase(Phase.Lobby, 0);
        for (int i = 0; i < players.Count; i++) Teleport(players[i], SkeldMap.LobbySpawn(i), 180);
    }

    // ------------------------------------------------------------ reloj
    public void Tick()
    {
        if (Now >= phaseEnds)
        {
            phaseEnds = float.MaxValue;
            if (phase == Phase.Reveal) StartRound(true);
            else if (phase == Phase.Meeting) CloseVotes();
            else if (phase == Phase.Eject) StartRound(false);
        }
        if (phase == Phase.Lobby && startAt > 0 && Now >= startAt) Begin(asImpostor);
        if (phase == Phase.Playing)
        {
            if (sabotage != Sabotage.None && Now >= sabotageEnds) { bool o2 = sabotage == Sabotage.Oxygen; if (!practice) { Finish(true, o2 ? "Se acabó el oxígeno" : "El reactor explotó"); return; } EndSabotage(); }
            foreach (P p in players)
            {
                if (p.vent >= 0 && Now > p.ventUntil) Vent(p, -1);
                if (p.disguise >= 0 && Now > p.disguiseUntil) { p.disguise = -1; Roster(); if (p.alive) Evidence(p); }
            }
            foreach (byte b in dissolves.Where(d => Now >= d.Value).Select(d => d.Key).ToList()) { dissolves.Remove(b); bodies.Remove(b); All(M.Dissolve, w => w.Write(b)); }
        }
        if (Now < nextSnapshot) return;
        nextSnapshot = Now + 0.05f;
        All(M.Snapshot, w =>
        {
            var l = players.Where(p => p.connected).ToList();
            w.Write((byte)l.Count);
            foreach (P p in l) { w.Write(p.id); w.Write(p.pos); w.Write((short)Mathf.RoundToInt(Mathf.DeltaAngle(0, p.yaw) * 100)); w.Write((byte)(p.flags & ~MoveFlags.Hidden | (Now < p.hiddenUntil ? MoveFlags.Hidden : 0) | (phase == Phase.Playing && Now < p.shieldUntil ? MoveFlags.Shielded : 0))); }
        }, false);
    }
}
