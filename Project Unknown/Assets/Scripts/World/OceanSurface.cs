// Lanternwake - OceanSurface
// Builds the sea mesh in code and keeps it centred under the local camera, so the ocean looks endless without a giant mesh.
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class OceanSurface : MonoBehaviour
{
    [Tooltip("Squares per side. 256 = about 66k vertices: detailed near you, cheap far away.")]
    [SerializeField, Range(64, 384)] private int resolution = 256;
    [Tooltip("Vertex spacing right under the camera, in metres. Smaller = smoother waves up close.")]
    [SerializeField, Min(0.1f)] private float innerSpacing = 0.5f;
    [Tooltip("How far the ocean reaches from the camera, in metres. COZY's fog hides the edge.")]
    [SerializeField, Min(50f)] private float radius = 1000f;

    private Mesh mesh;
    private bool dirty = true;

    private void OnEnable() => dirty = true;

    private void OnValidate() => dirty = true; // can't build meshes inside OnValidate, so build on the next frame

    private void OnDisable()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        mesh = null;
    }

    private void LateUpdate()
    {
        if (dirty || mesh == null) Build();
        if (Application.isPlaying) FollowCamera();
    }

    // Moves with the camera in steps of one vertex spacing. The waves are worked out in world space,
    // so the water itself doesn't move - only which part of it the mesh is drawing.
    private void FollowCamera()
    {
        Camera cam = Camera.main; // PlayerSetup tags the local player's camera as MainCamera
        if (cam == null) return;

        Vector3 c = cam.transform.position;
        float seaLevel = Ocean.Instance != null ? Ocean.Instance.SeaLevel : transform.position.y;
        transform.position = new Vector3(
            Mathf.Round(c.x / innerSpacing) * innerSpacing,
            seaLevel,
            Mathf.Round(c.z / innerSpacing) * innerSpacing);
    }

    private void Build()
    {
        dirty = false;
        if (mesh == null)
        {
            mesh = new Mesh { name = "Ocean Surface (generated)", hideFlags = HideFlags.DontSave };
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        int res = resolution - resolution % 2; // even, so there's a vertex exactly at the centre
        int half = res / 2;
        int side = res + 1;

        // Vertex spacing grows with distance: innerSpacing at the centre, stretching out to reach `radius`.
        // (curve: distance = innerSpacing * i + growth * i², where i = steps from the centre)
        float growth = Mathf.Max(0f, (radius - innerSpacing * half) / (half * half));
        float[] coord = new float[side];
        for (int i = 0; i < side; i++)
        {
            int t = i - half;
            int a = Mathf.Abs(t);
            coord[i] = Mathf.Sign(t) * (innerSpacing * a + growth * a * a);
        }

        var vertices = new Vector3[side * side];
        var uvs = new Vector2[side * side];
        for (int z = 0; z < side; z++)
        for (int x = 0; x < side; x++)
        {
            int v = z * side + x;
            vertices[v] = new Vector3(coord[x], 0f, coord[z]);
            uvs[v] = new Vector2(coord[x], coord[z]); // metres; Uber's shader uses world-space UVs anyway
        }

        var triangles = new int[res * res * 6];
        int t6 = 0;
        for (int z = 0; z < res; z++)
        for (int x = 0; x < res; x++)
        {
            int v = z * side + x;
            triangles[t6++] = v;
            triangles[t6++] = v + side;
            triangles[t6++] = v + 1;
            triangles[t6++] = v + 1;
            triangles[t6++] = v + side;
            triangles[t6++] = v + side + 1;
        }

        mesh.Clear();
        mesh.indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        // The shader lifts vertices up and down, so make the bounds tall enough that Unity never culls the sea by mistake.
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(radius * 2f, 40f, radius * 2f));
    }
}
