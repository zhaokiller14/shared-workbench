using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lets a player grab and drop blocks with the left mouse button.
/// A click only sends a request. The block starts to follow the hand once the server agrees.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class Grabber : NetworkBehaviour
{
    public const float Reach = 2.5f;
    const float HoldDistance = 1.1f;

    /// <summary>Raised when a block reaches the hand, with the milliseconds since the click.</summary>
    public static event Action<Grabber, double> BlockInHand;

    [SerializeField] Transform head;

    [Tooltip("Off in the real task. Turn on to test both roles grabbing the same block.")]
    [SerializeField] bool expertCanGrab;

    PlayerController player;
    GrabbableBlock held;
    bool isWaitingForServer;
    bool isInHand;
    double clickTime;

    /// <summary>The server checks this on its own copy of the player.</summary>
    public bool CanGrab => !player.IsExpert || expertCanGrab;

    public Vector3 HeadPosition => head.position;
    public GrabbableBlock Held => held;

    void Awake()
    {
        player = GetComponent<PlayerController>();
    }

    void Update()
    {
        if (!IsSpawned || !IsOwner || !PlayerController.HasControl || !Mouse.current.leftButton.wasPressedThisFrame)
        {
            return;
        }

        if (held != null)
        {
            Drop();
            return;
        }

        var block = FindBlockInView();
        if (block != null)
        {
            RequestGrab(block);
        }
    }

    // After every Update, so the block follows this frame's movement.
    void LateUpdate()
    {
        // The server's answer and the change of owner are separate messages,
        // so on a bad network the answer can arrive first. Only the owner may move the block.
        if (held == null)
        {
            return;
        }

        if (!held.IsOwner)
        {
            // We had it and lost it, for example because the Expert started a new round.
            if (isInHand)
            {
                held = null;
            }

            return;
        }

        var position = head.position + head.forward * HoldDistance;
        var rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        if (isInHand)
        {
            held.transform.SetPositionAndRotation(position, rotation);
        }
        else
        {
            held.MoveAsNewOwner(position, rotation);
            isInHand = true;
            BlockInHand?.Invoke(this, (Time.realtimeSinceStartupAsDouble - clickTime) * 1000.0);
        }
    }

    public void RequestGrab(GrabbableBlock block)
    {
        if (!CanGrab || held != null || isWaitingForServer)
        {
            return;
        }

        clickTime = Time.realtimeSinceStartupAsDouble;
        isWaitingForServer = true;
        block.RequestGrabRpc();
    }

    /// <summary>Called when the server's answer arrives.</summary>
    public void OnGrabResult(GrabbableBlock block, bool granted)
    {
        isWaitingForServer = false;
        if (granted)
        {
            held = block;
            isInHand = false;
        }
    }

    public void Drop()
    {
        if (held == null)
        {
            return;
        }

        // Let go right away. The server then decides where the block lands.
        held.RequestDropRpc(held.transform.position);
        held = null;
    }

    GrabbableBlock FindBlockInView()
    {
        return Physics.Raycast(head.position, head.forward, out var hit, Reach,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
            ? hit.collider.GetComponent<GrabbableBlock>()
            : null;
    }

    // A small dot in the middle of the screen, to aim with.
    void OnGUI()
    {
        if (IsSpawned && IsOwner)
        {
            GUI.DrawTexture(new Rect(Screen.width / 2f - 2f, Screen.height / 2f - 2f, 4f, 4f), Texture2D.whiteTexture);
        }
    }
}
