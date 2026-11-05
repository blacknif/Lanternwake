// Lanternwake - WaveBobber
// Debug helper: glues this object onto the wave surface every frame, to check the wave maths by eye. Real floating comes later (buoyancy).
using UnityEngine;

public class WaveBobber : MonoBehaviour
{
    [Tooltip("Lift above the water surface, in metres (e.g. half the ball's size so it sits on top).")]
    [SerializeField] private float heightOffset = 0f;
    [Tooltip("Tilt with the slope of the wave, like a float would.")]
    [SerializeField] private bool tiltWithWaves = true;

    private float yaw;

    private void Start()
    {
        yaw = transform.eulerAngles.y; // keep the way it faces; only add the wave tilt
    }

    private void Update()
    {
        Ocean ocean = Ocean.Instance;
        if (ocean == null) return;

        Vector3 p = transform.position;
        p.y = ocean.GetHeight(p) + heightOffset;
        transform.position = p;

        if (tiltWithWaves)
            transform.rotation = Quaternion.FromToRotation(Vector3.up, ocean.GetNormal(p)) * Quaternion.Euler(0f, yaw, 0f);
    }
}
