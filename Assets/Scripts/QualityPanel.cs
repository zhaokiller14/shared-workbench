using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

/// <summary>Shows how the network feels to the Technician, and lets them change the conditions.</summary>
[RequireComponent(typeof(NetworkConditions), typeof(GrabLog))]
public class QualityPanel : MonoBehaviour
{
    const float Width = 330f;
    static readonly string[] QualityNames = Enum.GetNames(typeof(NetworkQuality));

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

        GUILayout.BeginArea(new Rect(Screen.width - Width - 10, 10, Width, 160), GUI.skin.box);
        GUILayout.Label("Network quality");

        if (network.IsServer)
        {
            GUILayout.Label("You are the server, so you have no delay.\nIt is measured on the Technician's side.");
        }
        else
        {
            var player = network.LocalClient.PlayerObject;
            DrawTechnicianPanel(player.GetComponent<PingMeter>(), player.GetComponent<Grabber>());
        }

        GUILayout.EndArea();
    }

    void DrawTechnicianPanel(PingMeter ping, Grabber grabber)
    {
        GUILayout.Label(ping.HasResult ? $"Round trip to server: {ping.RoundTripMs:F0} ms" : "Round trip to server: measuring...");

        var grabs = log.GetCurrent(grabber.InstantFeedback).Where(grab => grab.Granted).ToList();
        GUILayout.Label("Block reacts: " + Describe(grabs, grab => grab.VisibleMs));
        GUILayout.Label("Server confirms: " + Describe(grabs, grab => grab.ConfirmedMs));

        DrawConditionButtons(ping);
        grabber.InstantFeedback = GUILayout.Toggle(grabber.InstantFeedback, " Instant feedback");
    }

    void DrawConditionButtons(PingMeter ping)
    {
        if (!NetworkConditions.IsAvailable)
        {
            GUILayout.Label("No network simulation: needs a Development Build");
            return;
        }

        var selected = GUILayout.Toolbar((int)conditions.Current, QualityNames);
        if (selected != (int)conditions.Current)
        {
            conditions.Set((NetworkQuality)selected);
            ping.Restart();
        }
    }

    static string Describe(List<GrabResult> grabs, Func<GrabResult, double> delay)
    {
        return grabs.Count > 0
            ? $"{delay(grabs[^1]):F0} ms (average {grabs.Average(delay):F0}, {grabs.Count} grabs)"
            : "no grabs yet";
    }
}
