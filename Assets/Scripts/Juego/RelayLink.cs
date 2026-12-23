using System;
using System.Threading.Tasks;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using Unity.Services.Multiplayer;
using UnityEngine;

/// Salas por internet con Unity Relay. Solo funciona si el proyecto está conectado a Unity Cloud.
public static class RelayLink
{
    public static bool Available => !string.IsNullOrEmpty(Application.cloudProjectId);

    static async Task SignIn()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
        if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    public static async Task<(RelayServerData data, string code)> Host()
    {
        await SignIn();
        Allocation a = await RelayService.Instance.CreateAllocationAsync(Protocol.MaxPlayers - 1);
        string code = await RelayService.Instance.GetJoinCodeAsync(a.AllocationId);
        return (a.ToRelayServerData(RelayProtocol.DTLS), code);
    }

    public static async Task<RelayServerData> Join(string code)
    {
        await SignIn();
        JoinAllocation a = await RelayService.Instance.JoinAllocationAsync(code);
        return a.ToRelayServerData(RelayProtocol.DTLS);
    }
}
