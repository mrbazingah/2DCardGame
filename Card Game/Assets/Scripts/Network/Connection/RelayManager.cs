using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

public class RelayManager : MonoBehaviour
{
    // Browsers can only use WebSockets. Relay lets players with different types play together.
#if UNITY_WEBGL
    const string ConnectionType = "wss";
    const bool UseWebSockets = true;
#else
    const string ConnectionType = "dtls";
    const bool UseWebSockets = false;
#endif

    public string JoinCode { get; private set; }

    bool isInitialized;

    public async Task InitializeAsync()
    {
        if (isInitialized) { return; }

        await UnityServices.InitializeAsync();

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        isInitialized = true;
    }

    public async Task<string> CreateRelayAsync(int maxConnections)
    {
        Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxConnections);
        SetTransport(AllocationUtils.ToRelayServerData(allocation, ConnectionType));

        string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
        JoinCode = code;

        return code;
    }

    public async Task JoinRelayAsync(string code)
    {
        JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(code);
        SetTransport(AllocationUtils.ToRelayServerData(joinAllocation, ConnectionType));

        JoinCode = code;
    }

    void SetTransport(RelayServerData serverData)
    {
        UnityTransport transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        transport.UseWebSockets = UseWebSockets;
        transport.SetRelayServerData(serverData);
    }
}
