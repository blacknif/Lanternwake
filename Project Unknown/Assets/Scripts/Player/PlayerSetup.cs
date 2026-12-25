// Lanternwake - PlayerSetup
// Decides what is "yours" when a player spawns: your camera/view, your cursor, and hiding your own body from yourself.
using DistantLands.Cozy;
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

    /// <summary>Your own player is in and looking through its camera (the loading screen waits for this).</summary>
    public static bool LocalReady { get; private set; }

    // The Editor keeps statics between two Plays (domain reload is off). Stopping Play while in the game left this true, and
    // the next loading screen closed at once, showing the scene camera.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget() => LocalReady = false;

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
        ApplyFieldOfView();
        GameSettings.Changed += ApplyFieldOfView;   // Settings → VIDEO → Field of view
        SetCozyCamera(playerCamera);

        // You don't see the inside of your own body, but it still casts a shadow.
        foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        LocalReady = true;
        LoadingScreen.PlayerReady();
        Debug.Log($"Lanternwake v{GameInfo.VERSION} — local player ready");
    }

    private void ApplyFieldOfView() { if (playerCamera != null) playerCamera.fieldOfView = GameSettings.FieldOfView; }

    public override void OnStopClient()
    {
        base.OnStopClient();
        if (!base.IsOwner) return;
        LocalReady = false;
        GameSettings.Changed -= ApplyFieldOfView;
        if (sceneCamera != null) sceneCamera.gameObject.SetActive(true);   // back to the scene view
        SetCozyCamera(sceneCamera);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // COZY keeps the camera it found when the scene started (the scene camera) and never looks again.
    // Point it at the camera we actually look through, or its sky/fog sphere stays behind at the scene camera
    // and gets cut off by our view distance: a round "hole" in the weather in the middle of the screen.
    private static void SetCozyCamera(Camera cam)
    {
        CozyWeather cozy = CozyWeather.instance;
        if (cozy != null && cam != null) cozy.cozyCamera = cam;
    }
}
