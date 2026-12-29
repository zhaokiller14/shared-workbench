using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Lets the Expert point at something with the right mouse button. Everyone sees the marker.</summary>
[RequireComponent(typeof(PlayerController))]
public class MarkerPointer : NetworkBehaviour
{
    const float MaxDistance = 6f;
    const float VisibleSeconds = 3f;

    [SerializeField] Transform head;
    [SerializeField] GameObject markerPrefab;

    PlayerController player;
    GameObject marker;
    float hideTime;

    public bool IsMarkerVisible => marker != null && marker.activeSelf;

    void Awake()
    {
        player = GetComponent<PlayerController>();
    }

    public override void OnNetworkDespawn()
    {
        if (marker != null)
        {
            Destroy(marker);
        }
    }

    void Update()
    {
        if (IsMarkerVisible && Time.time >= hideTime)
        {
            marker.SetActive(false);
        }

        if (IsSpawned && IsOwner && player.IsExpert && PlayerController.HasControl
            && Mouse.current.rightButton.wasPressedThisFrame)
        {
            PointAhead();
        }
    }

    public void PointAhead()
    {
        if (Physics.Raycast(head.position, head.forward, out var hit, MaxDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
        {
            ShowMarkerRpc(hit.point);
        }
    }

    // An event, not state: someone who joins later does not need to see an old marker.
    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
    void ShowMarkerRpc(Vector3 position)
    {
        // Every player has this component, so ignore a marker that did not come from the Expert.
        if (!player.IsExpert)
        {
            return;
        }

        if (marker == null)
        {
            marker = Instantiate(markerPrefab);
        }

        marker.transform.position = position;
        marker.SetActive(true);
        hideTime = Time.time + VisibleSeconds;
    }
}
