using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>How one grab went, in milliseconds since the click.</summary>
public struct GrabResult
{
    public bool InstantFeedback;
    public bool Granted;

    /// <summary>When the block first reacted on screen. This is the delay the player feels.</summary>
    public double VisibleMs;

    /// <summary>When the server's answer arrived. This is the delay of the network.</summary>
    public double ConfirmedMs;
}

/// <summary>
/// Lets a player grab and drop blocks with the left mouse button.
/// A click only sends a request, and the server decides. With instant feedback on,
/// the player sees the block in their hand while they wait for the answer.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class Grabber : NetworkBehaviour
{
    enum State
    {
        Empty,
        WaitingForAnswer,
        // The server said yes, but the change of owner has not arrived yet.
        WaitingForOwnership,
        Holding
    }

    public const float Reach = 2.5f;
    const float HoldDistance = 1.5f;
    const float HalfBlock = 0.1f;

    /// <summary>Raised once per grab, when it has either succeeded or been refused.</summary>
    public static event Action<Grabber, GrabResult> GrabFinished;

    [SerializeField] Transform head;

    [Tooltip("Off in the real task. Turn on to test both roles grabbing the same block.")]
    [SerializeField] bool expertCanGrab;

    PlayerController player;
    State state;
    GrabbableBlock block;
    GrabResult result;
    double clickTime;

    public bool InstantFeedback { get; set; }

    /// <summary>The server checks this on its own copy of the player.</summary>
    public bool CanGrab => !player.IsExpert || expertCanGrab;

    public Vector3 HeadPosition => head.position;
    public GrabbableBlock Held => state == State.Holding ? block : null;

    double MsSinceClick => (Time.realtimeSinceStartupAsDouble - clickTime) * 1000.0;

    void Awake()
    {
        player = GetComponent<PlayerController>();
    }

    public override void OnNetworkDespawn()
    {
        // We left while waiting, so put the block back where it really is.
        if (state is State.WaitingForAnswer or State.WaitingForOwnership)
        {
            LetGo();
        }
    }

    void Update()
    {
        if (!IsSpawned || !IsOwner || !PlayerController.HasControl || !Mouse.current.leftButton.wasPressedThisFrame)
        {
            return;
        }

        if (state == State.Empty)
        {
            var target = FindBlockInView();
            if (target != null)
            {
                RequestGrab(target);
            }
        }
        else
        {
            Drop();
        }
    }

    public void RequestGrab(GrabbableBlock target)
    {
        if (!CanGrab || state != State.Empty)
        {
            return;
        }

        block = target;
        state = State.WaitingForAnswer;
        clickTime = Time.realtimeSinceStartupAsDouble;
        result = new GrabResult { InstantFeedback = InstantFeedback };

        if (InstantFeedback)
        {
            block.Preview.Begin();
        }

        block.RequestGrabRpc();
    }

    /// <summary>Called when the server's answer arrives.</summary>
    public void OnGrabResult(bool granted)
    {
        if (state != State.WaitingForAnswer)
        {
            return;
        }

        result.Granted = granted;
        result.ConfirmedMs = MsSinceClick;

        if (granted)
        {
            state = State.WaitingForOwnership;
            return;
        }

        LetGo();
        GrabFinished?.Invoke(this, result);
    }

    public void Drop()
    {
        // While waiting for the answer there is nothing to drop yet.
        if (state is State.Empty or State.WaitingForAnswer)
        {
            return;
        }

        // Let go right away. The server then decides where the block lands.
        block.RequestDropRpc(GetHandPosition());
        LetGo();
    }

    // After every Update, so the block follows this frame's movement.
    void LateUpdate()
    {
        switch (state)
        {
            case State.WaitingForAnswer:
                ShowPreview();
                break;

            // The answer and the change of owner are separate messages, so on a bad network
            // the answer can arrive first. Only the owner may move the real block.
            case State.WaitingForOwnership when !block.IsOwner:
                ShowPreview();
                break;

            case State.WaitingForOwnership:
                TakeInHand();
                break;

            case State.Holding when !block.IsOwner:
                // We lost it, for example because the Expert started a new round.
                LetGo();
                break;

            case State.Holding:
                block.transform.SetPositionAndRotation(GetHandPosition(), HandRotation);
                break;
        }
    }

    void ShowPreview()
    {
        if (!result.InstantFeedback)
        {
            return;
        }

        block.Preview.Follow(GetHandPosition(), HandRotation);
        MarkVisible();
    }

    void TakeInHand()
    {
        state = State.Holding;
        block.MoveAsNewOwner(GetHandPosition(), HandRotation);
        block.Preview.Accept();

        MarkVisible();
        GrabFinished?.Invoke(this, result);
    }

    void LetGo()
    {
        // With no preview there is nothing to move back, and this does nothing.
        block.Preview.Reject();
        block = null;
        state = State.Empty;
    }

    /// <summary>Keeps only the first time the player saw the block react.</summary>
    void MarkVisible()
    {
        if (result.VisibleMs == 0.0)
        {
            result.VisibleMs = MsSinceClick;
        }
    }

    Quaternion HandRotation => Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

    /// <summary>
    /// Where the player is looking, but no further than the table or a wall, so that aiming at an
    /// outline and dropping puts the block on that outline.
    /// </summary>
    Vector3 GetHandPosition()
    {
        // Blocks are triggers, so ignoring triggers looks past them.
        var distance = Physics.Raycast(head.position, head.forward, out var ahead, HoldDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? ahead.distance : HoldDistance;
        var position = head.position + head.forward * distance;

        // Lift the block if it would sink into the surface below.
        if (Physics.Raycast(position + Vector3.up * HalfBlock, Vector3.down, out var below, HalfBlock * 2f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            position.y = below.point.y + HalfBlock;
        }

        return position;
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
