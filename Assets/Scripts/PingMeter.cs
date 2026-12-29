using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Measures the round trip to the server with its own small messages.
/// The transport also reports a round trip, but only updates it while reliable data is being sent,
/// so that number freezes when the player stands still.
/// </summary>
public class PingMeter : NetworkBehaviour
{
    const float SecondsBetweenPings = 0.25f;
    const int SamplesToAverage = 8;

    readonly Queue<double> samples = new();
    double nextPingTime;
    double ignoreBefore;

    public bool HasResult => samples.Count > 0;

    /// <summary>Average of the last two seconds.</summary>
    public double RoundTripMs
    {
        get
        {
            var sum = 0.0;
            foreach (var sample in samples)
            {
                sum += sample;
            }

            return HasResult ? sum / samples.Count : 0.0;
        }
    }

    /// <summary>Forget old results, for example after the network conditions change.</summary>
    public void Restart()
    {
        samples.Clear();
        ignoreBefore = Time.realtimeSinceStartupAsDouble;
    }

    void Update()
    {
        var now = Time.realtimeSinceStartupAsDouble;
        if (IsSpawned && IsOwner && !IsServer && now >= nextPingTime)
        {
            nextPingTime = now + SecondsBetweenPings;
            PingRpc(now);
        }
    }

    // Unreliable: a lost ping must not be sent again, or it would look like a very slow one.
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Unreliable)]
    void PingRpc(double sentTime)
    {
        PongRpc(sentTime);
    }

    [Rpc(SendTo.Owner, Delivery = RpcDelivery.Unreliable)]
    void PongRpc(double sentTime)
    {
        if (sentTime < ignoreBefore)
        {
            return;
        }

        samples.Enqueue((Time.realtimeSinceStartupAsDouble - sentTime) * 1000.0);
        if (samples.Count > SamplesToAverage)
        {
            samples.Dequeue();
        }
    }
}
