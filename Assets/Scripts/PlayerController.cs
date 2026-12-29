using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// First-person movement for one player.
/// Each player moves their own copy (owner authority), and the NetworkTransforms
/// on this object and on the head send that movement to everyone else.
/// </summary>
[RequireComponent(typeof(CharacterController), typeof(NetworkTransform))]
public class PlayerController : NetworkBehaviour
{
    // Technicians stand side by side. Client IDs are never reused, so they wrap around.
    static readonly float[] TechnicianSlots = { 0f, 1f, -1f };

    const float DistanceFromTable = 1.6f;
    const float MaxPitch = 80f;

    [SerializeField] Transform head;
    [SerializeField] Camera playerCamera;
    [SerializeField] AudioListener audioListener;
    [SerializeField] Renderer body;
    [SerializeField] Renderer lookSphere;
    [SerializeField] Material expertMaterial;
    [SerializeField] Material technicianMaterial;
    [SerializeField] float moveSpeed = 2.5f;
    [SerializeField] float mouseSensitivity = 0.1f;

    CharacterController controller;
    GameObject sceneCamera;
    float pitch;

    /// <summary>The host is the Expert. Everyone who joins is a Technician.</summary>
    public bool IsExpert => IsOwnedByServer;

    /// <summary>True while this window has focus and the mouse controls the player, not the buttons.</summary>
    public static bool HasControl => Application.isFocused && Cursor.lockState == CursorLockMode.Locked;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        // Stays off for remote players: their position comes from the network.
        controller.enabled = false;
    }

    public override void OnNetworkSpawn()
    {
        var roleMaterial = IsExpert ? expertMaterial : technicianMaterial;
        body.sharedMaterial = roleMaterial;
        lookSphere.sharedMaterial = roleMaterial;

        if (!IsOwner)
        {
            return;
        }

        // Our own capsule would block the first-person view.
        body.enabled = false;
        lookSphere.enabled = false;

        if (Camera.main != null)
        {
            sceneCamera = Camera.main.gameObject;
            sceneCamera.SetActive(false);
        }

        playerCamera.enabled = true;
        audioListener.enabled = true;
        SetCursorLocked(true);
    }

    // Runs after every component has spawned, so the NetworkTransform is ready to teleport.
    protected override void OnNetworkPostSpawn()
    {
        if (!IsOwner)
        {
            return;
        }

        GetStartPose(out var position, out var rotation);
        GetComponent<NetworkTransform>().Teleport(position, rotation, transform.localScale);
        controller.enabled = true;
    }

    public override void OnNetworkDespawn()
    {
        if (!IsOwner)
        {
            return;
        }

        // Switch these off first, so the scene never has two cameras or listeners active.
        playerCamera.enabled = false;
        audioListener.enabled = false;
        SetCursorLocked(false);
        if (sceneCamera != null)
        {
            sceneCamera.SetActive(true);
        }
    }

    void Update()
    {
        if (!IsSpawned || !IsOwner || !Application.isFocused)
        {
            return;
        }

        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard == null || mouse == null)
        {
            return;
        }

        if (keyboard.tabKey.wasPressedThisFrame)
        {
            SetCursorLocked(Cursor.lockState != CursorLockMode.Locked);
        }

        // With the cursor free, the player is using the on-screen buttons.
        if (HasControl)
        {
            Look(mouse.delta.ReadValue());
            Move(keyboard);
        }
    }

    void Look(Vector2 mouseDelta)
    {
        // The body turns left and right. Only the head tilts up and down.
        transform.Rotate(0f, mouseDelta.x * mouseSensitivity, 0f);
        pitch = Mathf.Clamp(pitch - mouseDelta.y * mouseSensitivity, -MaxPitch, MaxPitch);
        head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void Move(Keyboard keyboard)
    {
        var input = Vector3.zero;
        if (keyboard.wKey.isPressed) input.z += 1f;
        if (keyboard.sKey.isPressed) input.z -= 1f;
        if (keyboard.dKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed) input.x -= 1f;

        // SimpleMove applies gravity and frame time itself.
        controller.SimpleMove(transform.TransformDirection(input.normalized) * moveSpeed);
    }

    /// <summary>The Expert and the Technicians face each other across the table.</summary>
    void GetStartPose(out Vector3 position, out Quaternion rotation)
    {
        if (IsExpert)
        {
            position = new Vector3(0f, 0f, DistanceFromTable);
            rotation = Quaternion.Euler(0f, 180f, 0f);
            return;
        }

        var slot = (int)((OwnerClientId - 1) % (ulong)TechnicianSlots.Length);
        position = new Vector3(TechnicianSlots[slot], 0f, -DistanceFromTable);
        rotation = Quaternion.identity;
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
