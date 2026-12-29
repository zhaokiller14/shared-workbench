using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>Keeps every grab delay of this session, and adds each one to a CSV file for the README table.</summary>
[RequireComponent(typeof(NetworkConditions))]
public class GrabLog : MonoBehaviour
{
    const string Header = "network,round_trip_ms,grab_delay_ms";

    readonly Dictionary<NetworkQuality, List<double>> delays = new();
    NetworkConditions conditions;

    public string FilePath => Path.Combine(Application.persistentDataPath, "grab-delays.csv");

    void Awake()
    {
        conditions = GetComponent<NetworkConditions>();
    }

    void OnEnable()
    {
        Grabber.BlockInHand += Add;
    }

    void OnDisable()
    {
        Grabber.BlockInHand -= Add;
    }

    /// <summary>The delays measured under the current network conditions.</summary>
    public IReadOnlyList<double> CurrentDelays => GetDelays(conditions.Current);

    void Add(Grabber grabber, double delayMs)
    {
        GetDelays(conditions.Current).Add(delayMs);

        // Always a decimal point, so the file reads the same on every computer.
        var roundTrip = grabber.GetComponent<PingMeter>().RoundTripMs;
        Save(string.Format(CultureInfo.InvariantCulture, "{0},{1:F1},{2:F1}", conditions.Current, roundTrip, delayMs));
    }

    List<double> GetDelays(NetworkQuality quality)
    {
        if (!delays.TryGetValue(quality, out var list))
        {
            list = new List<double>();
            delays[quality] = list;
        }

        return list;
    }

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
