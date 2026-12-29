using System.Linq;
using Unity.Netcode;
using UnityEngine;

/// <summary>Shows how the network feels to the Technician, and lets them change the conditions.</summary>
[RequireComponent(typeof(NetworkConditions), typeof(GrabLog))]
public class QualityPanel : MonoBehaviour
{
    const float Width = 290f;
    static readonly string[] QualityNames = System.Enum.GetNames(typeof(NetworkQuality));

    NetworkConditions conditions;
    GrabLog log;

    void Awake()
    {
        conditions = GetComponent<NetworkConditions>();
        log = GetComponent<GrabLog>();
    }

    void OnGUI()
    {
        var network = NetworkManager.Singleton;
        if (network == null || !network.IsConnectedClient || network.LocalClient.PlayerObject == null)
        {
            return;
        }

        GUILayout.BeginArea(new Rect(Screen.width - Width - 10, 10, Width, 110), GUI.skin.box);
        GUILayout.Label("Network quality");

        if (network.IsServer)
        {
            GUILayout.Label("You are the server, so you have no delay.\nIt is measured on the Technician's side.");
        }
        else
        {
            DrawMeasurements(network.LocalClient.PlayerObject.GetComponent<PingMeter>());
        }

        GUILayout.EndArea();
    }

    void DrawMeasurements(PingMeter ping)
    {
        GUILayout.Label(ping.HasResult ? $"Round trip to server: {ping.RoundTripMs:F0} ms" : "Round trip to server: measuring...");

        var delays = log.CurrentDelays;
        GUILayout.Label(delays.Count > 0
            ? $"Grab delay: {delays[^1]:F0} ms (average {delays.Average():F0} ms, {delays.Count} grabs)"
            : "Grab delay: no grabs yet");

        var selected = GUILayout.Toolbar((int)conditions.Current, QualityNames);
        if (selected != (int)conditions.Current)
        {
            conditions.Set((NetworkQuality)selected);
            ping.Restart();
        }
    }
}
