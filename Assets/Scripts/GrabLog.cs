using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>Keeps every grab of this session, and adds each one to a CSV file for the README table.</summary>
[RequireComponent(typeof(NetworkConditions))]
public class GrabLog : MonoBehaviour
{
    const string Header = "network,instant_feedback,granted,round_trip_ms,visible_ms,confirmed_ms";

    // Results only make sense next to others from the same network and the same feedback setting.
    readonly Dictionary<(NetworkQuality, bool), List<GrabResult>> results = new();
    NetworkConditions conditions;

    public string FilePath => Path.Combine(Application.persistentDataPath, "grab-delays.csv");

    void Awake()
    {
        conditions = GetComponent<NetworkConditions>();
    }

    void OnEnable()
    {
        Grabber.GrabFinished += Add;
    }

    void OnDisable()
    {
        Grabber.GrabFinished -= Add;
    }

    /// <summary>The grabs made under the current network conditions.</summary>
    public IReadOnlyList<GrabResult> GetCurrent(bool instantFeedback)
    {
        return GetResults(instantFeedback);
    }

    void Add(Grabber grabber, GrabResult result)
    {
        // The host has no network delay, so its grabs would only distort the averages.
        if (grabber.IsServer)
        {
            return;
        }

        GetResults(result.InstantFeedback).Add(result);

        // Always a decimal point, so the file reads the same on every computer.
        Save(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3:F1},{4:F1},{5:F1}",
            conditions.Current, OnOff(result.InstantFeedback), result.Granted ? "yes" : "no",
            grabber.GetComponent<PingMeter>().RoundTripMs, result.VisibleMs, result.ConfirmedMs));
    }

    List<GrabResult> GetResults(bool instantFeedback)
    {
        var key = (conditions.Current, instantFeedback);
        if (!results.TryGetValue(key, out var list))
        {
            list = new List<GrabResult>();
            results[key] = list;
        }

        return list;
    }

    static string OnOff(bool value) => value ? "on" : "off";

    void Save(string row)
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                File.WriteAllText(FilePath, Header + "\n");
                Debug.Log($"Saving grab delays to {FilePath}");
            }

            File.AppendAllText(FilePath, row + "\n");
        }
        catch (IOException exception)
        {
            // Usually because the file is open in Excel.
            Debug.LogWarning($"This grab was not saved: {exception.Message}");
        }
    }
}
