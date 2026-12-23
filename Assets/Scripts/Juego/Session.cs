using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using UnityEngine;

/// Lo que este jugador sabe de la partida, y los mensajes con el anfitrión.
public class Session : MonoBehaviour
{
    public static Session I { get; private set; }

    public class Player
    {
        public byte id; public string name; public Look look; public byte color => look.color; public bool connected, alive, host; public int disguise; public Role revealed; public bool mate, voted;
        public Vector3 pos; public float yaw; public MoveFlags flags; public float lastSeen;
    }
    public class VoteInfo { public List<(int voter, int target)> votes = new List<(int, int)>(); public int ejected = -1; public bool tie, confirm, wasImpostor; public int left; }

    public GameObject crewPrefab, corpsePrefab; public Material ghostMaterial;

    public readonly Dictionary<int, Player> players = new Dictionary<int, Player>();
    public readonly GameSettings settings = new GameSettings();
    public readonly List<TaskInstance> tasks = new List<TaskInstance>();
    public readonly Dictionary<int, Vector3> bodies = new Dictionary<int, Vector3>();
    public readonly List<string> notes = new List<string>(); // pistas del detective
    public readonly Dictionary<int, (float start, float seconds)> dissolving = new Dictionary<int, (float, float)>();
    public readonly List<Vector3> evidence = new List<Vector3>(); public float startsAt = -1; // cuenta atrás de la sala
    public int trackId = -1; public float trackUntil, alertUntil; public Vector3 alertPos;
    public Phase phase; public float phaseEnds; public bool practice;
    public int myId = -1; public Role role; public int impostorCount;
    public float taskBar, taskBarShown, killReady, abilityReady, emergencyReady, sabotageReady, votingOpens; public int meetings; public int vent = -1;
    public Sabotage sabotage; public float sabotageEnds; public int lights, hands, pads;
    public int meetingBy, meetingBody; public VoteInfo result; public bool impostorsWon; public string endReason;
    public string code = "", error = "", networkName = ""; public bool busy; public bool online;
    public readonly float[] doorUntil = new float[SkeldMap.DoorRooms.Length], doorReady = new float[SkeldMap.DoorRooms.Length];
    public int rosterVersion, voteVersion;

    public event Action<Vector3, float> Teleported;
    public event Action<int, byte[]> VoiceReceived;
    public event Action<int, int, int> KilledEvent; // víctima, asesino, animación
    public event Action<int> ProtectedEvent;

    public GameServer server { get; private set; }
    NetLink link; readonly Queue<byte[]> local = new Queue<byte[]>();
    List<(string name, IPAddress ip)> networks; int network; float nextMove;

    public bool InRoom => myId >= 0;
    public Player Me => players.TryGetValue(myId, out Player p) ? p : null;
    public bool Alive => Me == null || Me.alive;
    public bool Impostor => Roles.IsImpostor(role);
    public bool IsHost => server != null;
    public static float Now => Time.realtimeSinceStartup;
    public string MyName { get => PlayerPrefs.GetString("nombre", "Jugador"); set => PlayerPrefs.SetString("nombre", Protocol.CleanName(value)); }
    public int MyColor { get => PlayerPrefs.GetInt("color", 0); set => PlayerPrefs.SetInt("color", value); }
    /// Lo que lleva puesto este jugador; se guarda en el equipo.
    public Look MyLook
    {
        get { Look l = Mathf.Clamp(MyColor, 0, Palette.Colors.Length - 1); for (int i = 0; i < 6; i++) l[(Slot)i] = (byte)Mathf.Clamp(PlayerPrefs.GetInt("aspecto_" + (Slot)i, 0), 0, Cosmetics.Names[i].Length - 1); return l; }
        set { MyColor = value.color; for (int i = 0; i < 6; i++) PlayerPrefs.SetInt("aspecto_" + (Slot)i, value[(Slot)i]); if (InRoom) Send(M.SetLook, value.Write); }
    }

    void Awake() { I = this; Application.runInBackground = true; Application.targetFrameRate = 60; QualitySettings.vSyncCount = 0; }
    void OnDestroy() { link?.Dispose(); link = null; if (I == this) I = null; }

    // ------------------------------------------------------------ crear, entrar y salir
    public async void Host(bool internet, bool loopback = false)
    {
        if (busy || InRoom) return;
        busy = true; error = "";
        try
        {
            if (internet)
            {
                if (!RelayLink.Available) { error = "Para jugar por internet falta conectar el proyecto a Unity Cloud."; return; }
                var r = await RelayLink.Host();
                link = NetLink.Host(r.data, false, out error); code = r.code; networkName = "Internet";
            }
            else
            {
                networks = loopback ? new List<(string, IPAddress)> { ("Este equipo", IPAddress.Loopback) } : JoinCode.LocalNetworks();
                network = 0; link = NetLink.Host(null, loopback, out error); UseNetwork();
            }
            error ??= ""; if (link == null) return;
            online = internet;
            NetLink l = link;
            server = new GameServer(ServerSend, l.Kick);
            server.settings.Load();
            if (GameWorld.I != null) server.stationPosition = GameWorld.I.StationPosition;
            l.Received += (c, d) => server?.Receive(c, d);
            l.Disconnected += c => server?.Disconnected(c);
            SendHello();
        }
        catch (Exception e) { Debug.LogException(e); Leave("No se pudo crear la sala: " + e.Message); }
        finally { busy = false; }
    }

    void UseNetwork() { code = JoinCode.Encode(networks[network].ip); networkName = networks[network].name; }
    public bool CanSwitchNetwork => IsHost && !online && networks != null && networks.Count > 1;
    /// Cambia qué red esconde el código (por ejemplo, de Wi-Fi a Radmin VPN).
    public void NextNetwork() { if (!CanSwitchNetwork) return; network = (network + 1) % networks.Count; UseNetwork(); }

    public async void Join(string text)
    {
        if (busy || InRoom) return;
        busy = true; error = "";
        try
        {
            string c = JoinCode.Clean(text);
            if (JoinCode.TryDecode(c, out IPAddress ip)) link = NetLink.Join(ip.ToString(), null);
            else if (c.Length == 6 && RelayLink.Available) link = NetLink.Join(null, await RelayLink.Join(c));
            else if (c.Length == 6) { error = "Ese código es de internet y este juego aún no está conectado a Unity Cloud."; busy = false; return; }
            else { error = "Ese código no es válido. Tiene 7 letras (red local o VPN) o 6 caracteres (internet)."; busy = false; return; }
            code = c; online = c.Length == 6;
            link.Connected += _ => SendHello();
            link.Received += (_, d) => Receive(d);
            link.Disconnected += _ => Leave(InRoom ? "Se perdió la conexión con el anfitrión." : error != "" ? error : "No se encontró la sala. Revisa el código y que estén en la misma red.");
        }
        catch (Exception e) { Debug.LogException(e); Leave("No se pudo entrar: " + e.Message); }
    }

    public void Leave(string why = "")
    {
        NetLink l = link; link = null; server = null; local.Clear();
        l?.Dispose();
        busy = false; error = why; myId = -1; players.Clear(); tasks.Clear(); bodies.Clear(); notes.Clear(); trackUntil = alertUntil = 0;
        phase = Phase.Lobby; role = Role.Crewmate; vent = -1; sabotage = Sabotage.None; result = null; practice = false; startsAt = -1; evidence.Clear(); rosterVersion++;
    }

    void ServerSend(int conn, byte[] d, bool reliable) { if (conn == 0) local.Enqueue(d); else link?.Send(conn, d, reliable); }

    public void Send(M type, Action<BinaryWriter> body = null, bool reliable = true) => SendRaw(Protocol.Pack(type, body), reliable);
    public void SendRaw(byte[] d, bool reliable) { if (server != null) server.Receive(0, d); else link?.Send(1, d, reliable); }
    void SendHello() => Send(M.Hello, w => { w.Write(Protocol.Version); w.Write(MyName); MyLook.Write(w); });

    public void SendMove(Vector3 pos, float yaw, MoveFlags f)
    {
        if (!InRoom || Now < nextMove) return;
        nextMove = Now + 0.05f;
        Send(M.Move, w => { w.Write(pos); w.Write(yaw); w.Write((byte)f); }, false);
    }
    public void SendSettings() { settings.Save(); Send(M.Settings, settings.Write); }

    void Update()
    {
        link?.Tick();
        server?.Tick();
        while (local.Count > 0) Receive(local.Dequeue());
    }

    // ------------------------------------------------------------ mensajes del anfitrión
    void Receive(byte[] data)
    {
        try { using var r = new BinaryReader(new MemoryStream(data)); Handle((M)r.ReadByte(), r, data); }
        catch (EndOfStreamException) { Debug.LogWarning("Mensaje incompleto del anfitrión"); }
    }

    void Handle(M type, BinaryReader r, byte[] raw)
    {
        switch (type)
        {
            case M.Welcome: myId = r.ReadByte(); busy = false; error = ""; break;
            case M.Reject: error = r.ReadString(); break;
            case M.Settings: settings.Read(r); break;
            case M.Roster:
            {
                int n = r.ReadByte(); var seen = new HashSet<int>();
                for (int i = 0; i < n; i++)
                {
                    byte id = r.ReadByte(); seen.Add(id);
                    if (!players.TryGetValue(id, out Player p)) players[id] = p = new Player { id = id, pos = new Vector3(0, -50, 0) };
                    p.name = r.ReadString(); p.look = Look.Read(r); p.connected = r.ReadBoolean(); p.alive = r.ReadBoolean(); p.disguise = r.ReadSByte(); p.host = r.ReadBoolean();
                }
                foreach (int id in new List<int>(players.Keys)) if (!seen.Contains(id)) players.Remove(id);
                rosterVersion++; break;
            }
            case M.Phase:
            {
                phase = (Phase)r.ReadByte(); float s = r.ReadSingle(); practice = r.ReadBoolean();
                phaseEnds = s > 0 ? Now + s : float.MaxValue; vent = -1; startsAt = -1; if (phase != Phase.Playing) { evidence.Clear(); taskBarShown = taskBar; }
                if (phase == Phase.Reveal) { bodies.Clear(); notes.Clear(); trackUntil = alertUntil = 0; }
                if (phase == Phase.Playing) { bodies.Clear(); }
                if (phase == Phase.Lobby) { bodies.Clear(); tasks.Clear(); role = Role.Crewmate; foreach (Player p in players.Values) p.mate = false; }
                break;
            }
            case M.RoleInfo:
            {
                role = (Role)r.ReadByte(); foreach (Player p in players.Values) p.mate = false;
                int m = r.ReadByte(); for (int i = 0; i < m; i++) { int id = r.ReadByte(); if (players.TryGetValue(id, out Player p)) p.mate = true; }
                impostorCount = r.ReadByte(); tasks.Clear(); int t = r.ReadByte(); for (int i = 0; i < t; i++) tasks.Add(TaskInstance.Read(r));
                break;
            }
            case M.Snapshot:
            {
                int n = r.ReadByte();
                for (int i = 0; i < n; i++)
                {
                    byte id = r.ReadByte(); Vector3 pos = r.ReadVector3(); float yaw = r.ReadInt16() / 100f; var f = (MoveFlags)r.ReadByte();
                    if (players.TryGetValue(id, out Player p)) { p.pos = pos; p.yaw = yaw; p.flags = f; p.lastSeen = Now; }
                }
                break;
            }
            case M.TaskBar: taskBar = r.ReadSingle(); if (phase != Phase.Playing) taskBarShown = taskBar; break;
            case M.TaskOk: { int i = r.ReadByte(); byte done = r.ReadByte(); if (i < tasks.Count) tasks[i].done = done; break; }
            case M.Cooldown: killReady = Now + r.ReadSingle(); abilityReady = Now + r.ReadSingle(); meetings = r.ReadByte(); emergencyReady = Now + r.ReadSingle(); break;
            case M.Killed: { int v = r.ReadByte(), k = r.ReadByte(); bodies[v] = r.ReadVector3(); int how = r.ReadByte(); float gone = r.ReadSingle(); dissolving.Remove(v); if (gone > 0) dissolving[v] = (Now, gone); if (players.TryGetValue(v, out Player p)) p.alive = false; if (v == myId) vent = -1; KilledEvent?.Invoke(v, k, how); break; }
            case M.Dissolve: bodies.Remove(r.ReadByte()); break;
            case M.Track: trackId = r.ReadByte(); trackUntil = Now + r.ReadSingle(); break;
            case M.Alert: alertPos = r.ReadVector3(); alertUntil = Now + r.ReadSingle(); break;
            case M.Clue: notes.Add(r.ReadString()); if (notes.Count > 12) notes.RemoveAt(0); break;
            case M.Countdown: { float left = r.ReadSingle(); startsAt = left > 0 ? Now + left : -1; break; }
            case M.Evidence: evidence.Add(r.ReadVector3()); break;
            case M.Protected: ProtectedEvent?.Invoke(r.ReadByte()); break;
            case M.DoorState: for (int i = 0; i < doorUntil.Length; i++) { float left = r.ReadSingle(); doorUntil[i] = left > 0 ? Now + left : 0; doorReady[i] = Now + r.ReadSingle(); } break;
            case M.Vent: vent = r.ReadSByte(); break;
            case M.SabotageState:
                sabotage = (Sabotage)r.ReadByte(); float time = r.ReadSingle(); sabotageEnds = time < 0 ? float.MaxValue : Now + time;
                lights = r.ReadByte(); hands = r.ReadByte(); pads = r.ReadByte(); sabotageReady = Now + r.ReadSingle(); break;
            case M.Meeting:
                meetingBy = r.ReadByte(); meetingBody = r.ReadByte(); votingOpens = Now + r.ReadSingle(); r.ReadSingle(); result = null; bodies.Clear(); trackUntil = alertUntil = 0;
                foreach (Player p in players.Values) p.voted = false; voteVersion++; break;
            case M.Voted: if (players.TryGetValue(r.ReadByte(), out Player vp)) vp.voted = true; voteVersion++; break;
            case M.VoteResult:
            {
                var v = new VoteInfo(); int n = r.ReadByte(); for (int i = 0; i < n; i++) v.votes.Add((r.ReadByte(), r.ReadByte()));
                v.ejected = r.ReadSByte(); v.tie = r.ReadBoolean(); v.confirm = r.ReadBoolean(); v.wasImpostor = r.ReadBoolean(); v.left = r.ReadByte(); result = v; voteVersion++; break;
            }
            case M.Teleport: { Vector3 pos = r.ReadVector3(); float yaw = r.ReadSingle(); vent = -1; Teleported?.Invoke(pos, yaw); break; }
            case M.End:
            {
                impostorsWon = r.ReadBoolean(); endReason = r.ReadString(); int n = r.ReadByte();
                for (int i = 0; i < n; i++) { int id = r.ReadByte(); var ro = (Role)r.ReadByte(); if (players.TryGetValue(id, out Player p)) p.revealed = ro; }
                break;
            }
            case M.Voice: VoiceReceived?.Invoke(raw[1], raw); break;
        }
    }
}
