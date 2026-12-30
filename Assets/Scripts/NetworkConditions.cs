using Unity.Multiplayer.Tools.NetworkSimulator.Runtime;
using Unity.Netcode;
using UnityEngine;

public enum NetworkQuality
{
    Good,
    Average,
    Bad
}

/// <summary>
/// Simulates a good, average or bad network on the Technician's side only.
/// The delay applies to packets sent and received, so it counts twice in a round trip.
/// Works in the editor and in development builds, not in release builds.
/// </summary>
[RequireComponent(typeof(NetworkSimulator))]
public class NetworkConditions : MonoBehaviour
{
    static readonly INetworkSimulatorPreset NoSimulation = NetworkSimulatorPreset.Create("None");

    // In the same order as NetworkQuality.
    static readonly INetworkSimulatorPreset[] Presets =
    {
        NetworkSimulatorPreset.Create("Good", packetDelayMs: 10, packetJitterMs: 1),
        NetworkSimulatorPreset.Create("Average", packetDelayMs: 50, packetJitterMs: 10, packetLossPercent: 1),
        NetworkSimulatorPreset.Create("Bad", packetDelayMs: 150, packetJitterMs: 40, packetLossPercent: 5)
    };

    /// <summary>False in a release build, where Unity leaves the simulator out and Set changes nothing.</summary>
    public static bool IsAvailable => Debug.isDebugBuild;

    NetworkSimulator simulator;

    public NetworkQuality Current { get; private set; } = NetworkQuality.Good;

    void Awake()
    {
        simulator = GetComponent<NetworkSimulator>();
    }

    void Start()
    {
        NetworkManager.Singleton.OnClientStarted += Apply;
    }

    void OnDestroy()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientStarted -= Apply;
        }
    }

    public void Set(NetworkQuality quality)
    {
        Current = quality;
        Apply();
    }

    void Apply()
    {
        // The host also counts as a client. Simulating on both sides would double the delay.
        simulator.ConnectionPreset = NetworkManager.Singleton.IsServer ? NoSimulation : Presets[(int)Current];
    }
}
