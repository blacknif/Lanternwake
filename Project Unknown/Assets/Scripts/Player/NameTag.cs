// Lanternwake - NameTag
// A crewmate's name floating above their head on a sticker in their crew colour (the HUD's look, 24 Nov). It turns to
// face your camera, fades out with distance, hides behind walls like any object, and is never shown for your own player.
using FishNet.Object;
using UnityEngine;

public class NameTag : MonoBehaviour
{
    [Tooltip("This Player's NetworkObject — your own tag is hidden from you.")]
    [SerializeField] private NetworkObject player;
    [Tooltip("Player/Body/Keeper (its Animator): the tag follows the head, so it stays above you when swimming or climbing.")]
    [SerializeField] private Animator keeper;
    [Tooltip("Height of the tag above the head bone (m). The beret top is ~0.3 m above it.")]
    [SerializeField] private float aboveHead = 0.5f;
    [Tooltip("How tall the letters are (m).")]
    [SerializeField] private float letterHeight = 0.12f;
    [Tooltip("Fully visible up to this distance (m)...")]
    [SerializeField] private float fadeStart = 25f;
    [Tooltip("...and gone from this distance (m).")]
    [SerializeField] private float fadeEnd = 40f;

    private static readonly Color Navy = new Color32(0x0F, 0x1B, 0x26, 0xFF);
    private WorldSticker sticker;
    private Transform head;
    private string shownName = "";
    private bool speaking;
    private float speakingShown;

    private void Awake()
    {
        // Built in code, so the prefab only needs this component. Cream until the crew colour arrives.
        sticker = WorldSticker.Create(transform, "NameTagSticker", letterHeight, new Color32(0xF4, 0xEF, 0xE4, 0xFF), Navy,
                                      WorldSticker.Facing.Camera);
        sticker.gameObject.SetActive(false);
        if (keeper != null && keeper.isHuman) head = keeper.GetBoneTransform(HumanBodyBones.Head);
    }

    /// <summary>Called by PlayerIdentity while this crewmate is talking (voice chat): the tag swells and bobs gently,
    /// and a speaker with pulsing sound waves shows in front of the name.</summary>
    public void SetSpeaking(bool on) => speaking = on;

    /// <summary>Called by PlayerIdentity when the name or colour is known or changes.</summary>
    public void Set(string playerName, Color tagColour)
    {
        if (sticker == null) return;
        shownName = playerName ?? "";
        sticker.Set(shownName);
        sticker.SetColours(tagColour, Navy);   // the crew colour is the face; navy words read on all four
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        bool show = cam != null && shownName.Length > 0 && !(player != null && player.IsOwner);
        if (show)
        {
            Vector3 anchor = head != null ? head.position : transform.position + Vector3.up * 1.35f;
            Vector3 position = anchor + Vector3.up * aboveHead;
            speakingShown = Mathf.MoveTowards(speakingShown, speaking ? 1f : 0f, Time.deltaTime * 6f);
            position += Vector3.up * (0.04f * speakingShown * Mathf.Abs(Mathf.Sin(Time.time * 9f)));
            sticker.transform.position = position;
            sticker.SizeScale = 1f + 0.15f * speakingShown;
            sticker.Speaking = speakingShown;
            float alpha = 1f - Mathf.InverseLerp(fadeStart, fadeEnd, Vector3.Distance(cam.transform.position, position));
            show = alpha > 0.01f;
            sticker.Alpha = alpha;
        }
        if (sticker.gameObject.activeSelf != show) sticker.gameObject.SetActive(show);
    }
}
