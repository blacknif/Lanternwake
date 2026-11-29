// Lanternwake - FogWisps
// A puff of pale fog wisps rising and fading (a creature dissolving back into the Fog). Looks only, on each PC.
// Placeholder look: soft pale balls; a proper fog effect comes with the week 16 polish.
using UnityEngine;

public class FogWisps : MonoBehaviour
{
    private static Mesh ball;
    private static Material pale;

    private Vector3 drift;
    private float age, life, size;

    public static void Puff(Vector3 at, int count)
    {
        if (ball == null)
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
            pale = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            pale.SetColor("_BaseColor", new Color(0.86f, 0.9f, 0.93f));
            pale.EnableKeyword("_EMISSION");
            pale.SetColor("_EmissionColor", new Color(0.35f, 0.4f, 0.45f));
        }
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("FogWisp");
            go.transform.position = at + Random.insideUnitSphere * 0.4f;
            go.AddComponent<MeshFilter>().sharedMesh = ball;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = pale;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var w = go.AddComponent<FogWisps>();
            w.drift = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.8f, 1.6f), Random.Range(-0.4f, 0.4f));
            w.life = Random.Range(1f, 1.8f);
            w.size = Random.Range(0.15f, 0.35f);
        }
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = age / life;
        if (t >= 1f) { Destroy(gameObject); return; }
        transform.position += drift * Time.deltaTime;
        transform.localScale = Vector3.one * (size * Mathf.Sin(t * Mathf.PI));   // swells, then fades away
    }
}
