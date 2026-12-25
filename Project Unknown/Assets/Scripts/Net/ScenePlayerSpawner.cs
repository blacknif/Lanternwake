// Lanternwake - ScenePlayerSpawner
// FishNet's "Spawning Players on Scene Load" pattern: spawns each player only once they are actually in THIS scene
// (whichever of OnSpawnServer / OnClientLoadedStartScenes happens later does the spawning).
// Lanternwake additions: cycles through spawn points, and can auto-detect the ground under each spawn point.
// Put this on a GameObject WITH a NetworkObject in the Game scene (never on the NetworkManager).
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

public class ScenePlayerSpawner : NetworkBehaviour
{
    [SerializeField] private NetworkObject playerPrefab;
    [SerializeField] private Transform[] spawnPoints;

    [Header("Ground detection")]
    [Tooltip("Raycast down from each spawn point and place the player's feet on the first collider found.")]
    [SerializeField] private bool snapToGround = true;
    [SerializeField] private float rayStartHeight = 2f;
    [SerializeField] private float rayLength = 50f;
    [SerializeField] private LayerMask groundLayers = ~0;

    private int nextSpawn;

    // Who already has a player. For the HOST, both FishNet callbacks below can pass, which spawned a second body;
    // remembering who we've spawned makes sure each connection only ever gets one.
    private readonly HashSet<int> spawnedClients = new HashSet<int>();

    // Every PC: until your player arrives, the scene camera is what you see, and COZY shows the weather wherever that
    // camera is. It sat at the world origin (a stormy area), so you saw thunder first, then the dock. Start it at the
    // first spawn point at eye height instead, so the first frames already look at (and have the weather of) the dock.
    private void Awake()
    {
        Camera sceneCamera = Camera.main;
        if (sceneCamera == null || spawnPoints == null || spawnPoints.Length == 0 || spawnPoints[0] == null) return;
        Transform first = spawnPoints[0];
        sceneCamera.transform.SetPositionAndRotation(first.position + Vector3.up * 1.6f, first.rotation);
        sceneCamera.cullingMask = 0;   // and it never draws the world: you only ever see the game through your own player
        sceneCamera.clearFlags = CameraClearFlags.SolidColor;
        sceneCamera.backgroundColor = Color.black;
    }

    public override void OnStartServer()
    {
        SceneManager.OnClientLoadedStartScenes += OnClientLoadedStartScenes;
        ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
    }

    public override void OnStopServer()
    {
        if (SceneManager != null) SceneManager.OnClientLoadedStartScenes -= OnClientLoadedStartScenes;
        if (ServerManager != null) ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
        spawnedClients.Clear();
    }

    // A player left: forget them, so they get a new body if they (or someone reusing their id) join again.
    private void OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == RemoteConnectionState.Stopped)
            spawnedClients.Remove(connection.ClientId);
    }

    // Client finished loading all start scenes: spawn if they're in this scene (observing this object).
    private void OnClientLoadedStartScenes(NetworkConnection connection, bool asServer)
    {
        if (asServer && Observers.Contains(connection))
            SpawnPlayer(connection);
    }

    // This object is being spawned for a client, so they're in this scene; spawn if they've loaded the start scenes.
    public override void OnSpawnServer(NetworkConnection connection)
    {
        if (connection.LoadedStartScenes(true))
            SpawnPlayer(connection);
    }

    private void SpawnPlayer(NetworkConnection connection)
    {
        if (!spawnedClients.Add(connection.ClientId))
        {
            Debug.Log($"ScenePlayerSpawner: client {connection.ClientId} already has a player, skipping duplicate spawn.");
            return;
        }
        GetSpawnPose(out Vector3 position, out Quaternion rotation);
        NetworkObject player = NetworkManager.GetPooledInstantiated(playerPrefab, asServer: true);
        player.transform.SetPositionAndRotation(position, rotation);
        Spawn(player, connection, gameObject.scene);
    }

    private void GetSpawnPose(out Vector3 position, out Quaternion rotation)
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            position = transform.position; rotation = transform.rotation;
        }
        else
        {
            Transform point = spawnPoints[nextSpawn % spawnPoints.Length];
            nextSpawn++;
            position = point.position; rotation = point.rotation;
        }

        if (snapToGround && Physics.Raycast(position + Vector3.up * rayStartHeight, Vector3.down, out RaycastHit hit,
                                            rayLength, groundLayers, QueryTriggerInteraction.Ignore))
            position = hit.point + Vector3.up * 0.05f;
        else if (snapToGround)
            Debug.LogWarning($"ScenePlayerSpawner: no ground found under {position}. Is there a collider below the spawn point?");
    }

    private void OnDrawGizmos()
    {
        if (spawnPoints == null) return;
        Gizmos.color = new Color(0.96f, 0.65f, 0.14f);   // lantern amber
        foreach (Transform p in spawnPoints)
            if (p != null) { Gizmos.DrawWireSphere(p.position + Vector3.up * 0.8f, 0.3f); Gizmos.DrawRay(p.position + Vector3.up * 0.8f, p.forward * 0.8f); }
    }
}