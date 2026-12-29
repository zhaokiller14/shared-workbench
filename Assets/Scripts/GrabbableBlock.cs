using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

/// <summary>
/// A block that one player at a time can hold.
/// Players ask to grab and drop it. Only the server decides, so two players
/// clicking at the same moment can never both get it.
/// </summary>
[RequireComponent(typeof(BoxCollider), typeof(NetworkTransform), typeof(BlockPreview))]
public class GrabbableBlock : NetworkBehaviour
{
    const ulong NoHolder = ulong.MaxValue;
    const float FallSpeed = 4f;

    // Longer than the player's own reach, because the server sees slightly old positions.
    const float ServerReach = Grabber.Reach + 1f;

    [SerializeField] Workbench workbench;

    // Everyone can read these and only the server can write them. Late joiners get the current values.
    readonly NetworkVariable<ulong> holderId = new(NoHolder);
    readonly NetworkVariable<bool> isPlaced = new();

    BoxCollider box;
    NetworkTransform networkTransform;
    Vector3 startPosition;
    Vector3 restPosition;
    bool isFalling;

    public ulong HolderId => holderId.Value;
    public bool IsHeld => holderId.Value != NoHolder;
    public bool IsPlaced => isPlaced.Value;
    public BlockPreview Preview { get; private set; }

    void Awake()
    {
        box = GetComponent<BoxCollider>();
        networkTransform = GetComponent<NetworkTransform>();
        Preview = GetComponent<BlockPreview>();
        startPosition = transform.position;
    }

    /// <summary>
    /// The first move by a new owner. NetworkTransform skips a position equal to the last one this
    /// computer sent, even if someone else moved the block since then. Teleport always sends it.
    /// </summary>
    public void MoveAsNewOwner(Vector3 position, Quaternion rotation)
    {
        networkTransform.Teleport(position, rotation, transform.localScale);
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer)
        {
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    void Update()
    {
        if (!IsSpawned || !IsServer || !isFalling)
        {
            return;
        }

        transform.position = Vector3.MoveTowards(transform.position, restPosition, FallSpeed * Time.deltaTime);
        isFalling = transform.position != restPosition;
    }

    // ----- Requests from players. This code runs on the server. -----

    [Rpc(SendTo.Server)]
    public void RequestGrabRpc(RpcParams rpcParams = default)
    {
        // Netcode fills in the sender, so a player cannot pretend to be someone else.
        var clientId = rpcParams.Receive.SenderClientId;
        var granted = CanGrab(clientId);

        if (granted)
        {
            isFalling = false;
            holderId.Value = clientId;
            NetworkObject.ChangeOwnership(clientId);
            workbench.DropUnsupportedBlocks();
        }

        GrabResultRpc(granted, RpcTarget.Single(clientId, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.Server)]
    public void RequestDropRpc(Vector3 position, RpcParams rpcParams = default)
    {
        var clientId = rpcParams.Receive.SenderClientId;
        if (HolderId != clientId)
        {
            return;
        }

        // Ignore a drop position the player could not have reached.
        if (!IsWithinReach(clientId, position))
        {
            position = transform.position;
        }

        if (workbench.TryPlace(this, position, out var snapPosition))
        {
            isPlaced.Value = true;
            Release(snapPosition, Quaternion.identity);
        }
        else
        {
            Release(position, transform.rotation);
        }
    }

    // ----- The server's answer. This code runs only on the player who asked. -----

    [Rpc(SendTo.SpecifiedInParams)]
    void GrabResultRpc(bool granted, RpcParams rpcParams = default)
    {
        var player = NetworkManager.LocalClient.PlayerObject;
        if (player != null)
        {
            player.GetComponent<Grabber>().OnGrabResult(granted);
        }
    }

    // ----- Server only -----

    bool CanGrab(ulong clientId)
    {
        var grabber = GetGrabber(clientId);
        return !IsHeld
            && !IsPlaced
            && grabber != null
            && grabber.CanGrab
            && IsWithinReach(clientId, transform.position);
    }

    bool IsWithinReach(ulong clientId, Vector3 position)
    {
        var grabber = GetGrabber(clientId);
        return grabber != null && Vector3.Distance(grabber.HeadPosition, position) <= ServerReach;
    }

    Grabber GetGrabber(ulong clientId)
    {
        return NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) && client.PlayerObject != null
            ? client.PlayerObject.GetComponent<Grabber>()
            : null;
    }

    void OnClientDisconnected(ulong clientId)
    {
        // Without this, the block would stay reserved for a player who has left.
        if (HolderId == clientId)
        {
            Release(transform.position, transform.rotation);
        }
    }

    public void ResetToStart()
    {
        isPlaced.Value = false;
        holderId.Value = NoHolder;
        NetworkObject.RemoveOwnership();

        // Straight back, without falling: another block may still be lying in the way.
        isFalling = false;
        MoveAsNewOwner(startPosition, Quaternion.identity);
    }

    public void FallIfUnsupported()
    {
        if (!IsHeld && !isFalling)
        {
            // Start just above the current height, to look only at what is underneath.
            FallFrom(transform.position, 0.02f);
        }
    }

    void Release(Vector3 position, Quaternion rotation)
    {
        holderId.Value = NoHolder;
        NetworkObject.RemoveOwnership();

        MoveAsNewOwner(position, rotation);
        // Start well above, so a block pushed into the table still lands on top of it.
        FallFrom(position, 0.5f);
    }

    void FallFrom(Vector3 position, float startHeight)
    {
        restPosition = FindRestPosition(position, startHeight);
        isFalling = true;
    }

    /// <summary>Finds where the block lands: on the table, the floor or another block.</summary>
    Vector3 FindRestPosition(Vector3 position, float startHeight)
    {
        Physics.SyncTransforms();

        // Players are on the Ignore Raycast layer, so nothing lands on their heads.
        var halfSize = Vector3.Scale(box.size, transform.lossyScale) * 0.5f;
        var hits = Physics.BoxCastAll(position + Vector3.up * startHeight, halfSize, Vector3.down,
            transform.rotation, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);

        var nearest = float.PositiveInfinity;
        foreach (var hit in hits)
        {
            // Distance 0 means it already overlapped at the start, so it is not underneath.
            if (hit.distance > 0f && hit.distance < nearest && CanLandOn(hit.collider))
            {
                nearest = hit.distance;
            }
        }

        return float.IsInfinity(nearest) ? position : position + Vector3.up * (startHeight - nearest);
    }

    bool CanLandOn(Collider other)
    {
        // A block being carried is about to move away.
        return !other.TryGetComponent<GrabbableBlock>(out var block) || (block != this && !block.IsHeld);
    }
}
