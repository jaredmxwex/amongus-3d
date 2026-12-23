using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

/// Código de sala para red local o VPN (Radmin, Hamachi...): son 7 letras que esconden la IP del anfitrión.
/// Los códigos de Unity Relay tienen 6 caracteres, así que nunca se confunden.
public static class JoinCode
{
    public const int LanLength = 7;

    public static string Encode(IPAddress ip)
    {
        byte[] b = ip.GetAddressBytes();
        // Se mezclan los bits para que el código no empiece siempre igual.
        ulong v = Scramble((uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]));
        var c = new char[LanLength];
        for (int i = LanLength - 1; i >= 0; i--) { c[i] = (char)('A' + v % 26); v /= 26; }
        return new string(c);
    }

    public static bool TryDecode(string code, out IPAddress ip)
    {
        ip = null;
        code = Clean(code);
        if (code.Length != LanLength) return false;
        ulong v = 0;
        foreach (char c in code) { if (c < 'A' || c > 'Z') return false; v = v * 26 + (ulong)(c - 'A'); }
        if (v > uint.MaxValue) return false;
        uint u = Unscramble((uint)v);
        ip = new IPAddress(new[] { (byte)(u >> 24), (byte)(u >> 16), (byte)(u >> 8), (byte)u });
        return true;
    }

    public static string Clean(string code) => (code ?? "").Trim().Replace(" ", "").Replace("-", "").ToUpperInvariant();

    // Multiplicar por un impar es reversible módulo 2^32.
    const uint Mul = 0x9E3779B1, Xor = 0x5A17C0DE;
    static uint Scramble(uint x) => unchecked(x * Mul) ^ Xor;
    static uint Unscramble(uint x)
    {
        uint inv = Mul;
        unchecked { for (int i = 0; i < 5; i++) inv *= 2 - Mul * inv; return (x ^ Xor) * inv; }
    }

    /// Redes de este equipo, con la principal primero.
    public static List<(string name, IPAddress ip)> LocalNetworks()
    {
        var list = new List<(string, IPAddress)>();
        try
        {
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                IPInterfaceProperties p = n.GetIPProperties();
                bool gateway = false;
                foreach (var g in p.GatewayAddresses) if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) gateway = true;
                foreach (var a in p.UnicastAddresses)
                {
                    if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    if (a.Address.ToString().StartsWith("169.254.")) continue;
                    var item = (n.Name, a.Address);
                    if (gateway) list.Insert(0, item); else list.Add(item);
                }
            }
        }
        catch (Exception e) { UnityEngine.Debug.LogWarning("No se pudieron leer las redes: " + e.Message); }
        // Android a veces no deja leer la lista: la dirección de salida se averigua sin enviar nada.
        if (UnityEngine.Application.isMobilePlatform || list.Count == 0)
            try
            {
                using var k = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); k.Connect("192.0.2.1", 9); IPAddress me = ((IPEndPoint)k.LocalEndPoint).Address;
                if (!IPAddress.IsLoopback(me) && !me.Equals(IPAddress.Any)) { int at = list.FindIndex(n => n.Item2.Equals(me)); var item = at >= 0 ? list[at] : ("Wi-Fi", me); if (at >= 0) list.RemoveAt(at); list.Insert(0, item); }
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("No se pudo saber la red de salida: " + e.Message); }
        if (list.Count == 0) list.Add(("Este equipo", IPAddress.Loopback));
        return list;
    }
}
