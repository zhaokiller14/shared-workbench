using Unity.Netcode;
using UnityEngine;

/// <summary>
/// The task: each block belongs in one outline, and only the Expert knows which.
/// The server picks the layout, checks every drop and counts the placed blocks.
/// </summary>
public class Workbench : NetworkBehaviour
{
    const float SnapDistance = 0.15f;
    const float BlockWidth = 0.2f;

    [SerializeField] GrabbableBlock[] blocks;
    [SerializeField] Transform[] outlines;
    [SerializeField] Material hiddenOutlineMaterial;

    readonly NetworkVariable<int> placedCount = new();

    // The answer. blockForOutline[i] is the block that belongs in outlines[i].
    // It is plain server memory, never sent, so a Technician cannot find it in the network data.
    GrabbableBlock[] blockForOutline;

    public int PlacedCount => placedCount.Value;
    public bool IsComplete => placedCount.Value == blocks.Length;

    // Runs once every block in the scene has spawned, so they are ready to be reset.
    protected override void OnInSceneObjectsSpawned()
    {
        if (IsServer)
        {
            StartRound();
        }
    }

    public override void OnNetworkDespawn()
    {
        // If the Expert leaves and then joins as a Technician, the answer must be gone.
        blockForOutline = null;
        ShowOutlines();
    }

    // ----- Server only -----

    public void StartRound()
    {
        blockForOutline = Shuffled(blocks);
        placedCount.Value = 0;

        foreach (var block in blocks)
        {
            block.ResetToStart();
        }

        ShowOutlines();
    }

    /// <summary>True if the block was dropped on its own outline. Also gives the exact place to snap to.</summary>
    public bool TryPlace(GrabbableBlock block, Vector3 dropPosition, out Vector3 snapPosition)
    {
        snapPosition = dropPosition;

        var index = System.Array.IndexOf(blockForOutline, block);
        if (index < 0)
        {
            return false;
        }

        var outline = outlines[index].position;
        var isAbove = dropPosition.y >= outline.y;
        if (!isAbove || FlatDistance(dropPosition, outline) > SnapDistance || IsCovered(outline, block))
        {
            return false;
        }

        // Keep the height, so the block still falls into place.
        snapPosition = new Vector3(outline.x, dropPosition.y, outline.z);
        placedCount.Value++;
        return true;
    }

    /// <summary>Blocks resting on one that was just taken away must fall.</summary>
    public void DropUnsupportedBlocks()
    {
        foreach (var block in blocks)
        {
            block.FallIfUnsupported();
        }
    }

    /// <summary>True if a wrong block is lying on the outline.</summary>
    bool IsCovered(Vector3 outline, GrabbableBlock ignored)
    {
        foreach (var block in blocks)
        {
            if (block != ignored && !block.IsHeld && FlatDistance(block.transform.position, outline) < BlockWidth)
            {
                return true;
            }
        }

        return false;
    }

    // ----- Display -----

    /// <summary>The Expert sees the color of the right block. Everyone else sees grey.</summary>
    void ShowOutlines()
    {
        for (var i = 0; i < outlines.Length; i++)
        {
            var material = blockForOutline != null ? blockForOutline[i].Preview.Material : hiddenOutlineMaterial;
            foreach (var edge in outlines[i].GetComponentsInChildren<Renderer>())
            {
                edge.sharedMaterial = material;
            }
        }
    }

    void OnGUI()
    {
        if (!IsSpawned)
        {
            return;
        }

        // Below the connection buttons, so nothing overlaps in a narrow window.
        GUILayout.BeginArea(new Rect(10, 130, 230, 60), GUI.skin.box);
        GUILayout.Label(IsComplete ? "All blocks placed. Well done!" : $"Blocks placed: {PlacedCount} / {blocks.Length}");

        if (IsServer && GUILayout.Button("New round"))
        {
            StartRound();
        }

        GUILayout.EndArea();
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }

    static GrabbableBlock[] Shuffled(GrabbableBlock[] source)
    {
        var result = (GrabbableBlock[])source.Clone();
        for (var i = result.Length - 1; i > 0; i--)
        {
            var j = Random.Range(0, i + 1);
            (result[i], result[j]) = (result[j], result[i]);
        }

        return result;
    }
}
