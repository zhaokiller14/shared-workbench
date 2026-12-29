using UnityEngine;

/// <summary>
/// Instant feedback: shows a block in the hand before the server has agreed.
/// Only the visual child moves, and only on this computer. The real block stays under the
/// server's control, so a refused grab leaves nothing to undo on the network.
/// </summary>
public class BlockPreview : MonoBehaviour
{
    const float SnapBackSeconds = 0.15f;
    const float MinSnapBackSpeed = 2f;
    const float Brightness = 0.5f;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    [SerializeField] Renderer visual;

    bool isActive;
    float snapBackSpeed;

    public Material Material => visual.sharedMaterial;
    public Vector3 VisiblePosition => visual.transform.position;

    /// <summary>Light up, to show that the click was noticed.</summary>
    public void Begin()
    {
        isActive = true;
        SetHighlight(true);
    }

    public void Follow(Vector3 position, Quaternion rotation)
    {
        visual.transform.SetPositionAndRotation(position, rotation);
    }

    /// <summary>The server agreed and the real block is now in the hand, so show that one.</summary>
    public void Accept()
    {
        isActive = false;
        SetHighlight(false);
        visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    /// <summary>The server refused. Move quickly back to where the real block is.</summary>
    public void Reject()
    {
        isActive = false;
        SetHighlight(false);
        visual.transform.localRotation = Quaternion.identity;

        var distance = Vector3.Distance(visual.transform.position, transform.position);
        snapBackSpeed = Mathf.Max(distance / SnapBackSeconds, MinSnapBackSpeed);
    }

    void LateUpdate()
    {
        if (!isActive && visual.transform.localPosition != Vector3.zero)
        {
            visual.transform.position = Vector3.MoveTowards(
                visual.transform.position, transform.position, snapBackSpeed * Time.deltaTime);
        }
    }

    void SetHighlight(bool isOn)
    {
        if (!isOn)
        {
            visual.SetPropertyBlock(null);
            return;
        }

        var properties = new MaterialPropertyBlock();
        properties.SetColor(BaseColor, Color.Lerp(Material.color, Color.white, Brightness));
        visual.SetPropertyBlock(properties);
    }
}
