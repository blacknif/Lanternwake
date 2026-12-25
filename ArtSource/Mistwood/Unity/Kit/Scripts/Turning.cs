// Lanternwake - Turning
// Turns something slowly round its own forward axis: the sails of Turfell's windmill. Decoration only: every player's
// own game turns them, nothing is sent over the network, so two players may see the sails at a different angle. No collider: sails never push anyone.
using UnityEngine;

public class Turning : MonoBehaviour
{
    [Tooltip("Degrees per second")] public float speed = 14f;
    private Quaternion start;

    private void Awake() => start = transform.localRotation;

    // A slow swell in the speed, as if the wind comes and goes.
    private void Update() => transform.localRotation = start * Quaternion.Euler(0f, 0f, (Time.time * speed + Mathf.Sin(Time.time * 0.23f) * 14f) % 360f);
}
