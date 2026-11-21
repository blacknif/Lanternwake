// Lanternwake - NameTag
// A crewmate's name floating above their head in their crew colour. It turns to face your camera, fades out with
// distance, hides behind walls like any object (normal depth test), and is never shown for your own player.
using FishNet.Object;
using TMPro;
using UnityEngine;

public class NameTag : MonoBehaviour
{
    [Tooltip("This Player's NetworkObject — your own tag is hidden from you.")]
    [SerializeField] private NetworkObject player;
    [Tooltip("Player/Body/Keeper (its Animator): the tag follows the head, so it stays above you when swimming or climbing.")]
    [SerializeField] private Animator keeper;
    [Tooltip("Height of the tag above the head bone (m). The beret top is ~0.3 m above it.")]
    [SerializeField] private float aboveHead = 0.45f;
    [Tooltip("Text size: 1 ≈ 0.1 m tall letters.")]
    [SerializeField] private float textSize = 2f;
    [Tooltip("Fully visible up to this distance (m)...")]
    [SerializeField] private float fadeStart = 25f;
    [Tooltip("...and gone from this distance (m).")]
    [SerializeField] private float fadeEnd = 40f;

    private TextMeshPro text;
    private Transform head;
    private Color colour = Color.white;

    private void Awake()
    {
        // Built in code, so the prefab only needs this component.
        var go = new GameObject("NameTagText");
        go.transform.SetParent(transform, false);
        text = go.AddComponent<TextMeshPro>();
        WorldFonts.Use(text);   // TT Trailers, like the menus
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.fontSize = textSize;
        text.rectTransform.sizeDelta = new Vector2(6f, 1f);
        text.outlineWidth = 0.25f;                                   // dark edge so it reads against sky and sea
        text.outlineColor = new Color32(0x0F, 0x1B, 0x26, 0xFF);     // the UI's navy
        text.enabled = false;
        if (keeper != null && keeper.isHuman) head = keeper.GetBoneTransform(HumanBodyBones.Head);
    }

    /// <summary>Called by PlayerIdentity when the name or colour is known or changes.</summary>
    public void Set(string playerName, Color tagColour)
    {
        if (text == null) return;
        text.text = playerName;
        colour = tagColour;
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        bool show = cam != null && !string.IsNullOrEmpty(text.text) && !(player != null && player.IsOwner);
        if (show)
        {
            Vector3 anchor = head != null ? head.position : transform.position + Vector3.up * 1.35f;
            Vector3 position = anchor + Vector3.up * aboveHead;
            text.transform.position = position;
            // TextMeshPro reads correctly when its forward points away from the viewer.
            text.transform.rotation = Quaternion.LookRotation(position - cam.transform.position);
            float alpha = 1f - Mathf.InverseLerp(fadeStart, fadeEnd, Vector3.Distance(cam.transform.position, position));
            show = alpha > 0.01f;
            Color c = colour;
            c.a = alpha;
            text.color = c;
        }
        if (text.enabled != show) text.enabled = show;
    }
}
