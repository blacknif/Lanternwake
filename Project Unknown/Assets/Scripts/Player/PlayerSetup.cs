// Lanternwake - PlayerSetup
// Decides what is "yours" when a player spawns: your camera/view, your cursor, and hiding your own body from yourself.
using FishNet.Object;
using UnityEngine;
using UnityEngine.Rendering;

public class PlayerSetup : NetworkBehaviour
{
    [Tooltip("Player/OwnerObjects — inactive in the prefab, switched on only for your own player.")]
    [SerializeField] private GameObject ownerObjects;
    [Tooltip("Player/OwnerObjects/Camera")]
    [SerializeField] private Camera playerCamera;
    [Tooltip("Player/Body — the container for the model (capsule now, character later).")]
    [SerializeField] private Transform body;

    private Camera sceneCamera;

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!base.IsOwner)
        {
            ownerObjects.SetActive(false);        // other players' cameras stay off
            return;
        }

        // Switch from the scene camera to your own first-person camera.
        sceneCamera = Camera.main;
        if (sceneCamera != null && sceneCamera != playerCamera) sceneCamera.gameObject.SetActive(false);
        ownerObjects.SetActive(true);
        playerCamera.tag = "MainCamera";          // so Camera.main means "my view" from now on

        // You don't see the inside of your own body, but it still casts a shadow.
        foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Debug.Log($"Lanternwake v{GameInfo.VERSION} — local player ready");
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        if (!base.IsOwner) return;
        if (sceneCamera != null) sceneCamera.gameObject.SetActive(true);   // back to the scene view
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
