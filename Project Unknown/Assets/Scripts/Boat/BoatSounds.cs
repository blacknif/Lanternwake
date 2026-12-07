// Lanternwake - BoatSounds
// The boat's own sounds on every PC: the engine (louder and higher the faster it goes, silent when stopped), water
// rushing along the hull, and a wooden creak now and then while moving. Speed is measured from how the boat moves on
// this PC, so it works for crewmates too without network messages. BoatEngine adds it to the boat.
// Sounds by name through Sfx: boat_engine, hull_water (loops), boat_creak.
using UnityEngine;

public class BoatSounds : MonoBehaviour
{
    private const float FullSpeed = 7f;   // m/s where the engine is at its loudest (top speed is 6.5 before upgrades)

    private AudioSource engine, hull;
    private Vector3 lastPos;
    private float speed, nextCreak;

    private void Start()
    {
        engine = Sfx.Loop("boat_engine", transform, 40f);
        hull = Sfx.Loop("hull_water", transform, 25f);
        lastPos = transform.position;
        nextCreak = Time.time + Random.Range(6f, 14f);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 d = transform.position - lastPos;
        lastPos = transform.position;
        d.y = 0f;
        float now = d.magnitude / dt;
        if (now > 30f) now = speed;   // a teleport (wash-up), not speed
        speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-dt * 2f));
        float t = Mathf.Clamp01(speed / FullSpeed);

        if (engine != null)
        {
            engine.volume = t < 0.04f ? 0f : 0.15f + 0.35f * t;
            engine.pitch = 0.8f + 0.5f * t;
        }
        if (hull != null) hull.volume = 0.6f * t;

        if (Time.time >= nextCreak)
        {
            nextCreak = Time.time + Random.Range(6f, 14f);
            if (t > 0.15f) Sfx.Play("boat_creak", transform.position + Vector3.up, 0.35f, 15f, 0.1f);
        }
    }
}
