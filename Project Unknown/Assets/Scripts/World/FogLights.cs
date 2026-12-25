// Lanternwake - FogLights
// Lamps shining in the fog: the air round a lamp lights up in a soft ball, strongest where the fog is thick. Games call this
// volumetric light. Ours is worked out in one step per lamp inside the Sea Fog pass (LanternwakeSeaFog.shader) instead of
// marching through the air, so it costs very little and never flickers or shows bands.
// This picks the nearest lamps each frame and hands them to that pass. Looks only: every PC does its own.
using System.Collections.Generic;
using UnityEngine;

public static class FogLights
{
    private const int Most = 24;            // the same number as in the shader
    private const float Seen = 110f;        // metres: past this a lamp is lost in the fog anyway

    private static readonly int CountId = Shader.PropertyToID("_LW_FogLampCount");
    private static readonly int PlaceId = Shader.PropertyToID("_LW_FogLampPlace");
    private static readonly int ColourId = Shader.PropertyToID("_LW_FogLampColour");
    private static readonly Vector4[] places = new Vector4[Most], colours = new Vector4[Most];
    private static readonly float[] far = new float[Most];
    private static int count;
    private static Vector3 eye;

    /// <summary>Call once a frame. night: street lamps only burn after dusk.</summary>
    public static void Send(float night)
    {
        count = 0;
        Camera cam = Camera.main;
        if (cam != null)
        {
            eye = cam.transform.position;
            if (night > 0.08f)
                foreach (RoomLoader village in RoomLoader.All)
                    foreach (Light l in village.Street) if (l != null) Add(l.transform.position, l.color, night, 5f);
            foreach (Light l in ItemGlow.LitLamps) if (l != null) Add(l.transform.position, l.color, 0.6f, 4f);
            if (BoatLantern.Instance != null) Add(BoatLantern.Instance.FlamePosition, new Color(1f, 0.72f, 0.4f), 1f, 6f);
        }
        Shader.SetGlobalFloat(CountId, count);
        if (count == 0) return;
        Shader.SetGlobalVectorArray(PlaceId, places);
        Shader.SetGlobalVectorArray(ColourId, colours);
    }

    // reach = how big the ball of light is (m). Too many lamps: the farthest one makes room.
    private static void Add(Vector3 at, Color colour, float power, float reach)
    {
        float d = Vector3.Distance(at, eye);
        if (d > Seen) return;
        int slot = count;
        if (count == Most)
        {
            slot = 0;
            for (int i = 1; i < Most; i++) if (far[i] > far[slot]) slot = i;
            if (far[slot] <= d) return;
        }
        else count++;
        power *= Mathf.Clamp01((Seen - d) / 30f);      // fades in as you come closer, so none pops up
        Color c = colour.linear * power;
        far[slot] = d;
        places[slot] = new Vector4(at.x, at.y, at.z, reach);
        colours[slot] = new Vector4(c.r, c.g, c.b, 0f);
    }
}
