using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using UnityEngine;

/// Conexión por UDP (directa o por Unity Relay). El anfitrión acepta jugadores; el resto tiene una sola conexión, la 1.
public class NetLink : IDisposable
{
    class Peer { public int id; public NetworkConnection c; public readonly Queue<byte[]> pending = new Queue<byte[]>(); public float closeAt = -1; }

    public event Action<int> Connected, Disconnected;
    public event Action<int, byte[]> Received;

    NetworkDriver driver; NetworkPipeline reliable, unreliable;
    readonly List<Peer> peers = new List<Peer>();
    readonly bool server; int nextId = 1;

    NetLink(bool server, RelayServerData? relay)
    {
        this.server = server;
        var s = new NetworkSettings(Allocator.Temp);
        s.WithNetworkConfigParameters(connectTimeoutMS: 1000, maxConnectAttempts: 8, disconnectTimeoutMS: 15000, heartbeatTimeoutMS: 500);
        s.WithReliableStageParameters(windowSize: 64);
        s.WithFragmentationStageParameters(payloadCapacity: 16 * 1024);
        if (relay.HasValue) { RelayServerData d = relay.Value; s.WithRelayParameters(ref d); }
        driver = NetworkDriver.Create(s);
        reliable = driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
        unreliable = NetworkPipeline.Null;
    }

    public static NetLink Host(RelayServerData? relay, bool loopbackOnly, out string error)
    {
        var l = new NetLink(true, relay); error = null;
        NetworkEndpoint e = relay.HasValue ? NetworkEndpoint.AnyIpv4 : (loopbackOnly ? NetworkEndpoint.LoopbackIpv4 : NetworkEndpoint.AnyIpv4).WithPort(Protocol.Port);
        if (l.driver.Bind(e) != 0 || l.driver.Listen() != 0) { l.Dispose(); error = $"No se pudo abrir la sala. ¿Ya hay otra abierta en este equipo? (puerto {Protocol.Port})"; return null; }
        return l;
    }

    public static NetLink Join(string ip, RelayServerData? relay)
    {
        var l = new NetLink(false, relay);
        NetworkConnection c;
        if (relay.HasValue) { l.driver.Bind(NetworkEndpoint.AnyIpv4); c = l.driver.Connect(relay.Value.Endpoint); }
        else c = l.driver.Connect(NetworkEndpoint.Parse(ip, Protocol.Port));
        l.peers.Add(new Peer { id = 1, c = c });
        return l;
    }

    public void Tick()
    {
        if (!driver.IsCreated) return;
        driver.ScheduleUpdate().Complete();
        if (server)
        {
            NetworkConnection c;
            while ((c = driver.Accept()) != default) { var p = new Peer { id = nextId++, c = c }; peers.Add(p); Connected?.Invoke(p.id); }
        }
        for (int i = peers.Count - 1; i >= 0 && driver.IsCreated; i--)
        {
            Peer p = peers[i]; NetworkEvent.Type e; bool gone = false;
            while (!gone && driver.IsCreated && (e = driver.PopEventForConnection(p.c, out DataStreamReader r)) != NetworkEvent.Type.Empty)
            {
                if (e == NetworkEvent.Type.Connect) Connected?.Invoke(p.id);
                else if (e == NetworkEvent.Type.Data)
                {
                    var n = new NativeArray<byte>(r.Length, Allocator.Temp); r.ReadBytes(n);
                    Received?.Invoke(p.id, n.ToArray());
                }
                else if (e == NetworkEvent.Type.Disconnect) gone = true;
            }
            if (!driver.IsCreated) return;
            Flush(p);
            if (!gone && p.closeAt >= 0 && Time.realtimeSinceStartup > p.closeAt) { driver.Disconnect(p.c); gone = true; }
            if (gone) { peers.Remove(p); Disconnected?.Invoke(p.id); }
        }
        if (driver.IsCreated) driver.ScheduleFlushSend().Complete();
    }

    public void Send(int id, byte[] data, bool isReliable)
    {
        Peer p = peers.Find(x => x.id == id);
        if (p == null || !driver.IsCreated) return;
        if (!isReliable) { Raw(p, unreliable, data); return; }
        p.pending.Enqueue(data);
        Flush(p);
    }

    // Si la ventana fiable está llena, el mensaje espera su turno sin perder el orden.
    void Flush(Peer p) { while (p.pending.Count > 0 && Raw(p, reliable, p.pending.Peek())) p.pending.Dequeue(); }

    bool Raw(Peer p, NetworkPipeline pipe, byte[] data)
    {
        if (driver.GetConnectionState(p.c) != NetworkConnection.State.Connected) return false;
        if (driver.BeginSend(pipe, p.c, out DataStreamWriter w, data.Length) != 0) return false;
        var n = new NativeArray<byte>(data, Allocator.Temp);
        if (!w.WriteBytes(n)) { driver.AbortSend(w); Debug.LogError("Mensaje demasiado grande: " + data.Length); return true; }
        return driver.EndSend(w) >= 0;
    }

    /// Cierra tras un momento, para que alcance a llegar el último mensaje.
    public void Kick(int id) { Peer p = peers.Find(x => x.id == id); if (p != null) p.closeAt = Time.realtimeSinceStartup + 0.7f; }

    public void Dispose()
    {
        if (!driver.IsCreated) return;
        foreach (Peer p in peers) driver.Disconnect(p.c);
        driver.ScheduleUpdate().Complete();
        peers.Clear(); driver.Dispose();
    }
}
