using System;
using System.IO;
using UnityEngine;

/// Mensajes entre los jugadores y el anfitrión.
public enum M : byte
{
    // jugador -> anfitrión
    Hello, SetColor, Settings, Start, Move, TaskStep, Kill, Report, Emergency, Vote, Vent, Sabotage, Fix, Voice, Ability, ToLobby, CloseDoors, SetLook,
    // anfitrión -> jugador
    Welcome, Reject, Roster, Phase, RoleInfo, Snapshot, TaskBar, TaskOk, Killed, Meeting, Voted, VoteResult, SabotageState, Teleport, End, Cooldown, Protected, DoorState, Track, Alert, Dissolve, Clue, Countdown, Evidence,
}

[Flags]
public enum MoveFlags : byte { None = 0, InVent = 1, Scanning = 2, Dead = 4, Talking = 8, Watching = 16, Hidden = 32, Shielded = 64, ToScan = 128 }

public static class Protocol
{
    public const byte Version = 4;
    public const int MaxPlayers = 15;
    public static ushort Port = 7777;

    public static byte[] Pack(M type, Action<BinaryWriter> body = null)
    {
        using var ms = new MemoryStream(64);
        using var w = new BinaryWriter(ms);
        w.Write((byte)type);
        body?.Invoke(w);
        w.Flush();
        return ms.ToArray();
    }

    public static void Write(this BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
    public static Vector3 ReadVector3(this BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    public static bool IsFinite(Vector3 v) => !(float.IsNaN(v.x + v.y + v.z) || float.IsInfinity(v.x + v.y + v.z));

    public static string CleanName(string s)
    {
        s = (s ?? "").Replace("<", "").Replace(">", "").Replace("\n", "").Replace("\r", "").Trim();
        if (s.Length > 12) s = s.Substring(0, 12);
        return s.Length == 0 ? "Jugador" : s;
    }
}
