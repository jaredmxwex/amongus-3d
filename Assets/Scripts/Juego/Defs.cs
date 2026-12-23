using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public enum Phase : byte { Lobby, Reveal, Playing, Meeting, Eject, End }
public enum Role : byte { Crewmate, Engineer, Scientist, GuardianAngel, Impostor, Shapeshifter, Tracker, Noisemaker, Detective, Phantom, Viper }
public enum Sabotage : byte { None, Lights, Reactor, Oxygen, Comms }
public enum TaskKind : byte { Common, Short, Long }

public enum Mini : byte
{
    Wiring, SwipeCard, Download, Upload, Garbage, DivertPower, AcceptPower, Calibrate, Align, FuelFill, FuelEngine,
    Sample, Scan, Chart, Steering, Filter, StartReactor, Manifolds, Shields, Asteroids,
    Emergency, FixLights, FixReactor, FixOxygen, FixComms,
    Cameras, Admin,
}

public static class Roles
{
    public static bool IsImpostor(Role r) => r == Role.Impostor || r == Role.Shapeshifter || r == Role.Phantom || r == Role.Viper;
    public static string Name(Role r) => r switch
    {
        Role.Engineer => "Ingeniero", Role.Scientist => "Científico", Role.GuardianAngel => "Ángel guardián",
        Role.Impostor => "Impostor", Role.Shapeshifter => "Cambiaformas",
        Role.Tracker => "Rastreador", Role.Noisemaker => "Alborotador", Role.Detective => "Detective", Role.Phantom => "Fantasma", Role.Viper => "Víbora", _ => "Tripulante",
    };
    public static string Hint(Role r) => r switch
    {
        Role.Engineer => "Haz tus tareas. Puedes usar las ventilaciones.",
        Role.Scientist => "Haz tus tareas. Puedes ver los signos vitales de todos.",
        Role.GuardianAngel => "Protege a los tripulantes vivos con tu escudo.",
        Role.Impostor => "Elimina a la tripulación sin que te descubran.",
        Role.Shapeshifter => "Disfrázate de otro jugador y elimina a la tripulación.",
        Role.Tracker => "Haz tus tareas. Puedes rastrear a un jugador en el mapa.",
        Role.Noisemaker => "Haz tus tareas. Si te matan, sonará una alarma donde caigas.",
        Role.Detective => "Examina cuerpos e interroga a los demás para resolver los crímenes.",
        Role.Phantom => "Vuélvete invisible y elimina a la tripulación.",
        Role.Viper => "Elimina a la tripulación. Tus víctimas se disuelven.",
        _ => "Haz tus tareas y descubre a los impostores.",
    };
    public static Color Tint(Role r) => IsImpostor(r) ? new Color(1f, 0.2f, 0.2f) : new Color(0.55f, 0.9f, 1f);
}

public static class Palette
{
    public static readonly (string name, Color32 color)[] Colors = {
        ("Rojo", new Color32(0xE3, 0x24, 0x2B, 255)), ("Azul", new Color32(0x13, 0x2E, 0xD1, 255)), ("Verde", new Color32(0x11, 0x7F, 0x2D, 255)),
        ("Rosa", new Color32(0xED, 0x54, 0xBA, 255)), ("Naranja", new Color32(0xEF, 0x7D, 0x0E, 255)), ("Amarillo", new Color32(0xF5, 0xF5, 0x57, 255)),
        ("Negro", new Color32(0x3F, 0x47, 0x4E, 255)), ("Blanco", new Color32(0xD6, 0xE0, 0xF0, 255)), ("Morado", new Color32(0x6B, 0x2F, 0xBC, 255)),
        ("Marrón", new Color32(0x71, 0x49, 0x1E, 255)), ("Cian", new Color32(0x38, 0xFE, 0xDC, 255)), ("Lima", new Color32(0x50, 0xEF, 0x39, 255)),
        ("Granate", new Color32(0x5F, 0x1D, 0x2E, 255)), ("Rosado", new Color32(0xEC, 0xC0, 0xD3, 255)), ("Gris", new Color32(0x75, 0x85, 0x93, 255)),
    };
    public static Color Get(int i) => Colors[Mathf.Clamp(i, 0, Colors.Length - 1)].color;
}

// ---------------------------------------------------------------- Ajustes de partida

public enum Opt
{
    Impostors, ConfirmEjects, EmergencyMeetings, EmergencyCooldown, DiscussionTime, VotingTime, AnonymousVotes,
    PlayerSpeed, CrewVision, ImpostorVision, KillCooldown, KillDistance,
    VisualTasks, TaskBar, CommonTasks, LongTasks, ShortTasks,
    VoiceDistance, VoiceWalls,
    EngineerCount, EngineerChance, EngineerCooldown, EngineerVentTime,
    ScientistCount, ScientistChance, ScientistCooldown, ScientistBattery,
    AngelCount, AngelChance, AngelCooldown, AngelDuration,
    ShifterCount, ShifterChance, ShifterCooldown, ShifterDuration,
    TrackerCount, TrackerChance, TrackerCooldown, TrackerDuration,
    NoiseCount, NoiseChance, NoiseDuration,
    DetectiveCount, DetectiveChance, DetectiveCooldown,
    PhantomCount, PhantomChance, PhantomCooldown, PhantomDuration,
    ViperCount, ViperChance, ViperDissolve,
    MaxPlayers, AngelVisible, ShifterEvidence, NoiseImpostors, TrackerDelay,
}

public class GameSettings
{
    public class Info
    {
        public string section, name, unit; public float def, min, max, step; public string[] choices;
        public string Show(float v)
        {
            if (choices != null) return choices[Mathf.Clamp(Mathf.RoundToInt(v), 0, choices.Length - 1)];
            return v.ToString(step < 1 ? "0.##" : "0", System.Globalization.CultureInfo.InvariantCulture) + unit;
        }
    }

    static readonly string[] OffOn = { "No", "Sí" };
    static Info N(string s, string n, float d, float min, float max, float step, string unit = "") => new Info { section = s, name = n, def = d, min = min, max = max, step = step, unit = unit };
    static Info C(string s, string n, int d, params string[] c) => new Info { section = s, name = n, def = d, min = 0, max = c.Length - 1, step = 1, choices = c };

    // Mismo orden que Opt.
    public static readonly Info[] Table = {
        N("Impostores", "Impostores", 1, 1, 3, 1),
        C("Reuniones", "Confirmar expulsiones", 1, OffOn),
        N("Reuniones", "Reuniones de emergencia", 1, 0, 9, 1),
        N("Reuniones", "Espera de emergencia", 15, 0, 60, 5, " s"),
        N("Reuniones", "Tiempo de discusión", 15, 0, 120, 15, " s"),
        N("Reuniones", "Tiempo de votación (0 = sin límite)", 120, 0, 300, 15, " s"),
        C("Reuniones", "Votos anónimos", 0, OffOn),
        N("Jugadores", "Velocidad", 1, 0.5f, 3, 0.25f, "x"),
        N("Jugadores", "Visión de tripulantes", 1, 0.25f, 5, 0.25f, "x"),
        N("Impostores", "Visión de impostores", 1.5f, 0.25f, 5, 0.25f, "x"),
        N("Impostores", "Espera para matar", 45, 10, 60, 2.5f, " s"),
        C("Impostores", "Distancia para matar", 1, "Corta", "Normal", "Larga"),
        C("Tareas", "Tarea visual (escáner)", 1, OffOn),
        C("Tareas", "Barra de tareas", 0, "Siempre", "En reuniones", "Nunca"),
        N("Tareas", "Tareas comunes", 1, 0, 2, 1),
        N("Tareas", "Tareas largas", 1, 0, 3, 1),
        N("Tareas", "Tareas cortas", 2, 0, 5, 1),
        N("Voz", "Distancia de la voz", 12, 4, 40, 2, " m"),
        C("Voz", "Las paredes tapan la voz", 1, OffOn),
        N("Ingeniero", "Cantidad", 0, 0, 5, 1), N("Ingeniero", "Probabilidad", 50, 0, 100, 10, "%"),
        N("Ingeniero", "Espera de ventilación", 30, 5, 60, 5, " s"), N("Ingeniero", "Tiempo dentro", 15, 5, 60, 5, " s"),
        N("Científico", "Cantidad", 0, 0, 5, 1), N("Científico", "Probabilidad", 50, 0, 100, 10, "%"),
        N("Científico", "Espera de signos vitales", 15, 5, 60, 5, " s"), N("Científico", "Batería", 5, 5, 30, 5, " s"),
        N("Ángel guardián", "Cantidad", 0, 0, 5, 1), N("Ángel guardián", "Probabilidad", 50, 0, 100, 10, "%"),
        N("Ángel guardián", "Espera de protección", 60, 35, 120, 5, " s"), N("Ángel guardián", "Duración", 10, 5, 30, 5, " s"),
        N("Cambiaformas", "Cantidad", 0, 0, 3, 1), N("Cambiaformas", "Probabilidad", 50, 0, 100, 10, "%"),
        N("Cambiaformas", "Espera para cambiar", 10, 5, 60, 5, " s"), N("Cambiaformas", "Duración", 30, 0, 60, 5, " s"),
        N("Rastreador", "Cantidad", 0, 0, 5, 1), N("Rastreador", "Probabilidad", 50, 0, 100, 10, "%"),
        N("Rastreador", "Espera para rastrear", 15, 5, 60, 5, " s"), N("Rastreador", "Duración", 30, 10, 120, 5, " s"),
        N("Alborotador", "Cantidad", 0, 0, 5, 1), N("Alborotador", "Probabilidad", 50, 0, 100, 10, "%"), N("Alborotador", "Duración de la alarma", 10, 5, 30, 5, " s"),
        N("Detective", "Cantidad", 0, 0, 5, 1), N("Detective", "Probabilidad", 50, 0, 100, 10, "%"), N("Detective", "Espera para interrogar", 15, 5, 60, 5, " s"),
        N("Fantasma", "Cantidad", 0, 0, 3, 1), N("Fantasma", "Probabilidad", 50, 0, 100, 10, "%"),
        N("Fantasma", "Espera para desaparecer", 15, 5, 60, 5, " s"), N("Fantasma", "Tiempo invisible", 15, 5, 60, 5, " s"),
        N("Víbora", "Cantidad", 0, 0, 3, 1), N("Víbora", "Probabilidad", 50, 0, 100, 10, "%"), N("Víbora", "Tiempo en disolverse", 15, 5, 60, 5, " s"),
        N("Sala", "Máximo de jugadores", 15, 4, 15, 1),
        C("Ángel guardián", "Los impostores ven el escudo", 0, OffOn), C("Cambiaformas", "Deja rastro al transformarse", 0, OffOn), C("Alborotador", "También avisa a los impostores", 1, OffOn), N("Rastreador", "Retraso del rastro", 1, 0.5f, 5, 0.5f, " s"),
    };

    readonly float[] values = new float[Table.Length];

    public GameSettings() { for (int i = 0; i < Table.Length; i++) values[i] = Table[i].def; }

    public float this[Opt o]
    {
        get => values[(int)o];
        set { Info t = Table[(int)o]; values[(int)o] = float.IsNaN(value) ? t.def : Mathf.Clamp(value, t.min, t.max); }
    }
    public int Int(Opt o) => Mathf.RoundToInt(this[o]);
    public bool On(Opt o) => this[o] > 0.5f;
    public float KillRange => new[] { 1.8f, 2.6f, 3.6f }[Int(Opt.KillDistance)];

    // Grupos de ajustes ya armados, como los del menú del original.
    public static readonly (string name, string hint)[] Presets = { ("Recomendado", "Según cuántos jugadores hay"), ("Clásico", "Las reglas de siempre, sin papeles"), ("Muchos papeles", "Todos los papeles pueden salir"), ("Partida rápida", "Menos espera y menos tareas") };
    public static readonly Opt[] RoleCounts = { Opt.EngineerCount, Opt.ScientistCount, Opt.AngelCount, Opt.TrackerCount, Opt.NoiseCount, Opt.DetectiveCount, Opt.ShifterCount, Opt.PhantomCount, Opt.ViperCount };
    public void Preset(int kind, int players)
    {
        float room = this[Opt.MaxPlayers], voice = this[Opt.VoiceDistance], walls = this[Opt.VoiceWalls]; for (int i = 0; i < values.Length; i++) values[i] = Table[i].def; this[Opt.MaxPlayers] = room; this[Opt.VoiceDistance] = voice; this[Opt.VoiceWalls] = walls;
        int impostors = players >= 9 ? 3 : players >= 7 ? 2 : 1; void Role(Opt count, int n, int chance) { this[count] = n; this[count + 1] = chance; }
        if (kind == 0) { this[Opt.Impostors] = impostors; this[Opt.KillCooldown] = players <= 5 ? 30 : players <= 8 ? 25 : 22.5f; this[Opt.CommonTasks] = 1; this[Opt.LongTasks] = 1; this[Opt.ShortTasks] = players <= 6 ? 3 : 2; this[Opt.PlayerSpeed] = 1.25f; this[Opt.VotingTime] = 90; }
        if (kind == 2) { this[Opt.Impostors] = impostors; this[Opt.KillCooldown] = 25; this[Opt.ShortTasks] = 3; this[Opt.VotingTime] = 90; foreach (Opt o in RoleCounts) Role(o, 1, 100); }
        if (kind == 3) { this[Opt.Impostors] = impostors; this[Opt.KillCooldown] = 15; this[Opt.EmergencyCooldown] = 10; this[Opt.DiscussionTime] = 0; this[Opt.VotingTime] = 45; this[Opt.LongTasks] = 0; this[Opt.ShortTasks] = 3; this[Opt.PlayerSpeed] = 1.5f; }
    }

    public void Write(BinaryWriter w) { foreach (float v in values) w.Write(v); }
    public void Read(BinaryReader r) { for (int i = 0; i < values.Length; i++) this[(Opt)i] = r.ReadSingle(); }

    public void Save() { for (int i = 0; i < values.Length; i++) PlayerPrefs.SetFloat("ajuste_" + (Opt)i, values[i]); PlayerPrefs.Save(); }
    public void Load() { for (int i = 0; i < values.Length; i++) this[(Opt)i] = PlayerPrefs.GetFloat("ajuste_" + (Opt)i, Table[i].def); }
}

// ---------------------------------------------------------------- Mapa: puntos de tarea y ventilaciones

public class StationDef
{
    public string room; public Mini mini; public float x, y; public bool floor;
    public StationDef(string room, Mini mini, float x, float y, bool floor = false) { this.room = room; this.mini = mini; this.x = x; this.y = y; this.floor = floor; }
}

public static class SkeldMap
{
    /// Coordenadas sobre el plano del Skeld (1300 x 770, vista desde arriba) a metros en la escena.
    public static Vector3 Plan(float x, float y) => new Vector3((x * 4 - 2665) * 0.0254f, 0, ((765 - y) * 4 - 1492) * 0.0254f);
    public static Vector2 ToPlan(Vector3 p) => new Vector2((p.x / 0.0254f + 2665) / 4, 765 - (p.z / 0.0254f + 1492) / 4);

    // Las tareas están en las mismas salas que en el Skeld original.
    public static readonly StationDef[] Stations = {
        new StationDef("Cafetería", Mini.Wiring, 562, 130), new StationDef("Cafetería", Mini.Garbage, 845, 130), new StationDef("Cafetería", Mini.Download, 790, 68),
        new StationDef("Cafetería", Mini.Emergency, 703, 202, true),
        new StationDef("Armas", Mini.Asteroids, 985, 238, true), new StationDef("Armas", Mini.Download, 975, 135), new StationDef("Armas", Mini.AcceptPower, 1040, 170),
        new StationDef("Oxígeno", Mini.Filter, 845, 335), new StationDef("Oxígeno", Mini.Garbage, 905, 312), new StationDef("Oxígeno", Mini.AcceptPower, 936, 350), new StationDef("Oxígeno", Mini.FixOxygen, 938, 315),
        new StationDef("Navegación", Mini.Chart, 1232, 330), new StationDef("Navegación", Mini.Steering, 1245, 365), new StationDef("Navegación", Mini.Wiring, 1172, 306),
        new StationDef("Navegación", Mini.Download, 1195, 425), new StationDef("Navegación", Mini.AcceptPower, 1165, 420),
        new StationDef("Escudos", Mini.Shields, 935, 645), new StationDef("Escudos", Mini.AcceptPower, 1040, 520),
        new StationDef("Comunicaciones", Mini.Download, 900, 660), new StationDef("Comunicaciones", Mini.AcceptPower, 775, 650), new StationDef("Comunicaciones", Mini.FixComms, 835, 715),
        new StationDef("Almacén", Mini.Garbage, 738, 712), new StationDef("Almacén", Mini.Wiring, 660, 476), new StationDef("Almacén", Mini.FuelFill, 590, 570),
        new StationDef("Administración", Mini.SwipeCard, 910, 480), new StationDef("Administración", Mini.Wiring, 800, 410), new StationDef("Administración", Mini.Upload, 790, 440), new StationDef("Administración", Mini.FixOxygen, 785, 500),
        new StationDef("Electricidad", Mini.Calibrate, 570, 450), new StationDef("Electricidad", Mini.DivertPower, 530, 440), new StationDef("Electricidad", Mini.Wiring, 480, 440),
        new StationDef("Electricidad", Mini.Download, 442, 470), new StationDef("Electricidad", Mini.FixLights, 540, 560),
        new StationDef("Motor inferior", Mini.Align, 300, 500), new StationDef("Motor inferior", Mini.FuelEngine, 250, 622), new StationDef("Motor inferior", Mini.AcceptPower, 190, 495),
        new StationDef("Motor superior", Mini.Align, 305, 270), new StationDef("Motor superior", Mini.FuelEngine, 250, 278), new StationDef("Motor superior", Mini.AcceptPower, 280, 150),
        new StationDef("Seguridad", Mini.Wiring, 325, 340), new StationDef("Seguridad", Mini.AcceptPower, 330, 430),
        new StationDef("Reactor", Mini.StartReactor, 135, 380, true), new StationDef("Reactor", Mini.Manifolds, 135, 300),
        new StationDef("Reactor", Mini.FixReactor, 180, 325), new StationDef("Reactor", Mini.FixReactor, 180, 440),
        new StationDef("Enfermería", Mini.Scan, 519, 372, true), new StationDef("Enfermería", Mini.Sample, 575, 385),
        new StationDef("Seguridad", Mini.Cameras, 388, 335), new StationDef("Administración", Mini.Admin, 849, 479, true),
    };

    // Rejillas del propio mapa, con las mismas conexiones que el juego original.
    public static readonly (string room, float x, float y, int[] links)[] Vents = {
        ("Motor superior", 302, 149, new[] { 2 }), ("Motor inferior", 300, 621, new[] { 3 }),
        ("Reactor", 114, 341, new[] { 0 }), ("Reactor", 150, 432, new[] { 1 }),
        ("Seguridad", 378, 418, new[] { 5, 6 }), ("Enfermería", 429, 357, new[] { 4, 6 }), ("Electricidad", 455, 451, new[] { 4, 5 }),
        ("Cafetería", 838, 240, new[] { 8, 9 }), ("Administración", 794, 515, new[] { 7, 9 }), ("Pasillo", 988, 398, new[] { 7, 8 }),
        ("Armas", 968, 130, new[] { 11 }), ("Navegación", 1177, 312, new[] { 10 }),
        ("Navegación", 1177, 415, new[] { 13 }), ("Escudos", 988, 638, new[] { 12 }),
    };

    public static readonly (string name, float x, float y)[] Rooms = {
        ("Cafetería", 703, 130), ("Armas", 985, 160), ("Oxígeno", 890, 335), ("Navegación", 1215, 365), ("Escudos", 985, 585), ("Comunicaciones", 835, 665),
        ("Almacén", 665, 640), ("Administración", 850, 450), ("Electricidad", 510, 560), ("Motor inferior", 245, 590), ("Motor superior", 245, 180),
        ("Seguridad", 356, 375), ("Reactor", 110, 385), ("Enfermería", 480, 330),
    };

    /// Puertas que puede cerrar el impostor: sala, centro del marco en el plano y si cruza un pasillo horizontal.
    public static readonly (string room, float x, float y, bool horizontal)[] Doors = {
        ("Cafetería", 546, 205, true), ("Cafetería", 866, 203, true), ("Cafetería", 704, 368, false), ("Enfermería", 470, 244, false), ("Electricidad", 460, 598, false),
        ("Almacén", 704, 467, false), ("Almacén", 577, 636, true), ("Almacén", 756, 575, true), ("Seguridad", 316, 383, true),
        ("Motor superior", 316, 205, true), ("Motor superior", 253, 288, false), ("Motor inferior", 253, 483, false), ("Motor inferior", 314, 558, true),
    };
    public static readonly string[] DoorRooms = { "Cafetería", "Enfermería", "Electricidad", "Almacén", "Seguridad", "Motor superior", "Motor inferior" };

    /// Cámaras: nombre, posición y punto al que miran, en el plano.
    public static readonly (string name, float x, float y, float toX, float toY)[] Cameras = {
        ("Pasillo de Enfermería", 535, 183, 400, 212), ("Pasillo de Administración", 684, 376, 722, 452), ("Pasillo de Navegación", 956, 306, 1060, 352), ("Pasillo de Seguridad", 271, 298, 248, 420),
    };

    // Límites de cada sala en el plano: izquierda, arriba, derecha, abajo.
    static readonly (string name, float l, float t, float r, float b)[] Bounds = {
        ("Cafetería", 545, 50, 866, 368), ("Armas", 918, 115, 1053, 270), ("Oxígeno", 833, 276, 946, 390), ("Navegación", 1145, 297, 1272, 433), ("Escudos", 915, 505, 1055, 662),
        ("Comunicaciones", 762, 618, 911, 733), ("Administración", 776, 400, 922, 534), ("Electricidad", 432, 428, 588, 597), ("Almacén", 575, 465, 756, 735), ("Motor inferior", 176, 482, 315, 636),
        ("Motor superior", 176, 136, 317, 290), ("Seguridad", 315, 292, 398, 450), ("Reactor", 62, 265, 188, 497), ("Enfermería", 408, 244, 586, 410),
    };
    public static string RoomAt(Vector3 p) { Vector2 q = ToPlan(p); foreach (var b in Bounds) if (q.x >= b.l && q.x <= b.r && q.y >= b.t && q.y <= b.b) return b.name; return "Pasillo"; }

    public static readonly Vector3 LobbyOrigin = new Vector3(0, 0, 120);
    // Dos filas en la cubierta de abajo y el resto arriba, lejos de las cajas.
    static readonly (float x, float z)[] Spots = { (0, 4.3f), (-1.4f, 4.3f), (1.4f, 4.3f), (-0.7f, 3.1f), (0.7f, 3.1f), (-2.8f, 4.3f), (2.4f, 4.6f), (-2.1f, 3.1f), (-3.5f, 3.2f), (0, -1.5f), (-1.6f, -1.5f), (1.5f, -1.5f), (-3.1f, -1.5f), (-0.8f, -2.9f), (0.8f, -2.9f) };
    public static Vector3 LobbySpawn(int i) { var s = Spots[i % Spots.Length]; return LobbyOrigin + new Vector3(s.x, s.z < 0 ? 0.55f : 0.1f, s.z); }
    public static Vector3 MeetingSpawn(int i, int count)
    {
        float a = Mathf.PI * 2 * i / Mathf.Max(1, count);
        return Plan(703, 202) + new Vector3(Mathf.Sin(a) * 4.6f, 0.1f, Mathf.Cos(a) * 4.6f);
    }

    static List<int> Find(Mini mini) { var l = new List<int>(); for (int i = 0; i < Stations.Length; i++) if (Stations[i].mini == mini) l.Add(i); return l; }
    static int At(Mini mini, string room) { for (int i = 0; i < Stations.Length; i++) if (Stations[i].mini == mini && Stations[i].room == room) return i; throw new Exception("Falta " + mini + " en " + room); }

    public class TaskDef
    {
        public string name; public TaskKind kind; public Func<System.Random, int[]> route;
    }
    static TaskDef T(string n, TaskKind k, Func<System.Random, int[]> r) => new TaskDef { name = n, kind = k, route = r };
    static T1 Pick<T1>(System.Random r, List<T1> l) => l[r.Next(l.Count)];

    public static readonly TaskDef[] Tasks = {
        T("Arreglar cables", TaskKind.Common, r =>
        {
            // Siempre 3 paneles, en el orden del juego original.
            var order = new List<int> { At(Mini.Wiring, "Electricidad"), At(Mini.Wiring, "Almacén"), At(Mini.Wiring, "Administración"), At(Mini.Wiring, "Navegación"), At(Mini.Wiring, "Cafetería"), At(Mini.Wiring, "Seguridad") };
            while (order.Count > 3) order.RemoveAt(r.Next(order.Count));
            return order.ToArray();
        }),
        T("Pasar la tarjeta", TaskKind.Common, r => new[] { At(Mini.SwipeCard, "Administración") }),
        T("Calibrar el distribuidor", TaskKind.Short, r => new[] { At(Mini.Calibrate, "Electricidad") }),
        T("Trazar el rumbo", TaskKind.Short, r => new[] { At(Mini.Chart, "Navegación") }),
        T("Limpiar el filtro de O2", TaskKind.Short, r => new[] { At(Mini.Filter, "Oxígeno") }),
        T("Desviar energía", TaskKind.Short, r => new[] { At(Mini.DivertPower, "Electricidad"), Pick(r, Find(Mini.AcceptPower)) }),
        T("Preparar los escudos", TaskKind.Short, r => new[] { At(Mini.Shields, "Escudos") }),
        T("Estabilizar la dirección", TaskKind.Short, r => new[] { At(Mini.Steering, "Navegación") }),
        T("Desbloquear los colectores", TaskKind.Short, r => new[] { At(Mini.Manifolds, "Reactor") }),
        T("Subir datos", TaskKind.Short, r => new[] { Pick(r, Find(Mini.Download)), At(Mini.Upload, "Administración") }),
        T("Alinear los motores", TaskKind.Long, r => new[] { At(Mini.Align, "Motor superior"), At(Mini.Align, "Motor inferior") }),
        T("Destruir asteroides", TaskKind.Long, r => new[] { At(Mini.Asteroids, "Armas") }),
        T("Vaciar el conducto", TaskKind.Long, r => new[] { At(Mini.Garbage, "Oxígeno"), At(Mini.Garbage, "Almacén") }),
        T("Vaciar la basura", TaskKind.Long, r => new[] { At(Mini.Garbage, "Cafetería"), At(Mini.Garbage, "Almacén") }),
        T("Cargar combustible", TaskKind.Long, r => new[] { At(Mini.FuelFill, "Almacén"), At(Mini.FuelEngine, "Motor superior"), At(Mini.FuelFill, "Almacén"), At(Mini.FuelEngine, "Motor inferior") }),
        T("Analizar la muestra", TaskKind.Long, r => new[] { At(Mini.Sample, "Enfermería") }),
        T("Iniciar el reactor", TaskKind.Long, r => new[] { At(Mini.StartReactor, "Reactor") }),
        T("Escanearse", TaskKind.Long, r => new[] { At(Mini.Scan, "Enfermería") }),
    };
}

public class TaskInstance
{
    public byte def; public byte[] route; public byte done;
    public bool Complete => done >= route.Length;
    public int Station => Complete ? -1 : route[done];
    public string Name => SkeldMap.Tasks[def].name;

    public void Write(BinaryWriter w) { w.Write(def); w.Write(done); w.Write((byte)route.Length); w.Write(route); }
    public static TaskInstance Read(BinaryReader r) { var t = new TaskInstance { def = r.ReadByte(), done = r.ReadByte() }; t.route = r.ReadBytes(r.ReadByte()); return t; }
}
