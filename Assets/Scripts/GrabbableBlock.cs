using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

/// <summary>
/// A block that one player at a time can hold.
/// Players ask to grab and drop it. Only the server decides, so two players
/// clicking at the same moment can never both get it.
/// </summary>
[RequireComponent(typeof(BoxCollider), typeof(NetworkTransform))]
public class GrabbableBlock : NetworkBehaviour
{
    const ulong NoHolder = ulong.MaxValue;
    const float FallSpeed = 4f;

    // Longer than the player's own reach, because the server sees slightly old positions.
    const float ServerReach = Grabber.Reach + 1f;

    // Everyone can read it and only the server can write it. Late joiners get the current value.
    readonly NetworkVariable<ulong> holderId = new(NoHolder);

    BoxCollider box;
    NetworkTransform networkTransform;
    Vector3 restPosition;
    bool isFalling;

    public ulong HolderId => holderId.Value;
    public bool IsHeld => holderId.Value != NoHolder;

    void Awake()
    {
        box = GetComponent<BoxCollider>();
        networkTransform = GetComponent<NetworkTransform>();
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
        Release(IsWithinReach(clientId, position) ? position : transform.position);
    }

    // ----- The server's answer. This code runs only on the player who asked. -----

    [Rpc(SendTo.SpecifiedInParams)]
    void GrabResultRpc(bool granted, RpcParams rpcParams = default)
    {
        var player = NetworkManager.LocalClient.PlayerObject;
        if (player != null)
        {
            player.GetComponent<Grabber>().OnGrabResult(this, granted);
        }
    }

    // ----- Server only -----

    bool CanGrab(ulong clientId)
    {
        var grabber = GetGrabber(clientId);
        return !IsHeld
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
            Release(transform.position);
        }
    }

    void Release(Vector3 position)
    {
        holderId.Value = NoHolder;
        NetworkObject.RemoveOwnership();

        MoveAsNewOwner(position, transform.rotation);
        restPosition = FindRestPosition(position);
        isFalling = true;
    }

    /// <summary>Finds where the block lands: on the table, the floor or another block.</summary>
    Vector3 FindRestPosition(Vector3 position)
    {
        const float startHeight = 0.5f;

        // The block must not land on itself. Players are on the Ignore Raycast layer.
        box.enabled = false;
        Physics.SyncTransforms();

        var halfSize = Vector3.Scale(box.size, transform.lossyScale) * 0.5f;
        var landed = Physics.BoxCast(position + Vector3.up * startHeight, halfSize, Vector3.down, out var hit,
            transform.rotation, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);

        box.enabled = true;
        return landed ? position + Vector3.up * (startHeight - hit.distance) : position;
    }
}
