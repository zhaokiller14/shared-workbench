using Unity.Netcode;
using UnityEngine;

/// <summary>Buttons to host, join and leave a session on this computer.</summary>
public class ConnectionUI : MonoBehaviour
{
    const int TargetFrameRate = 60;

    void Awake()
    {
        // Frame time is part of every delay we measure, so all players run at the same rate.
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = TargetFrameRate;
    }

    void OnGUI()
    {
        var network = NetworkManager.Singleton;
        if (network == null)
        {
            return;
        }

        GUILayout.BeginArea(new Rect(10, 10, 230, 110), GUI.skin.box);

        if (!network.IsListening)
        {
            if (GUILayout.Button("Host (Expert)"))
            {
                network.StartHost();
            }

            if (GUILayout.Button("Join (Technician)"))
            {
                network.StartClient();
            }
        }
        else
        {
            GUILayout.Label(GetStatus(network));
            GUILayout.Label("Tab: free or lock the mouse");
            if (GUILayout.Button("Leave"))
            {
                network.Shutdown();
            }
        }

        GUILayout.EndArea();
    }

    static string GetStatus(NetworkManager network)
    {
        if (!network.IsConnectedClient)
        {
            return "Connecting...";
        }

        return network.IsHost ? "You are the Expert" : "You are the Technician";
    }
}
