// Lanternwake - SpawnPointRegistry: hands this scene's spawn points to FishNet's PlayerSpawner
// (the spawner lives on the NetworkManager in MainMenu, so it can't reference Game-scene objects directly).
using FishNet;
using FishNet.Component.Spawning;
using UnityEngine;

public class SpawnPointRegistry : MonoBehaviour
{
    [SerializeField] private Transform[] spawnPoints;

    private void Awake()
    {
        PlayerSpawner spawner = InstanceFinder.NetworkManager != null ? InstanceFinder.NetworkManager.GetComponent<PlayerSpawner>() : null;
        if (spawner == null) { Debug.LogError("SpawnPointRegistry: no PlayerSpawner found. Is the NetworkManager in MainMenu?"); return; }
        spawner.Spawns = spawnPoints;
    }
}
