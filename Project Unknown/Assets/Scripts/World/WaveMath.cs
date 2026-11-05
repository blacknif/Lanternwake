// Lanternwake - WaveMath
// The Gerstner wave formulas on the CPU. The ocean shader uses the SAME maths, so anything floating sits on the water you see.
using UnityEngine;

// One wave, ready for the maths (built by WaveSettings.Pack). The shader receives the same values.
public struct PackedWave
{
    public float dirX, dirZ; // travel direction (unit length, on the XZ plane)
    public float k;          // 2π / wavelength
    public float height;     // crest height above sea level, metres
    public float side;       // sideways push that sharpens crests, metres
    public float phase;      // how far the wave has travelled at the current time, radians (0..2π)
}

public static class WaveMath
{
    public const float Gravity = 9.81f;
    private const int RestPointSteps = 4; // 4 steps is accurate to a few millimetres for our wave sizes

    // How far the waves move the water that would sit at (x, z) on a calm sea.
    // Gerstner waves move water up/down AND sideways (toward the crest), which is what makes crests pointy.
    public static Vector3 GetDisplacement(PackedWave[] waves, int count, float x, float z)
    {
        Vector3 d = Vector3.zero;
        for (int i = 0; i < count; i++)
        {
            PackedWave w = waves[i];
            float f = w.k * (w.dirX * x + w.dirZ * z) - w.phase;
            float sin = Mathf.Sin(f);
            float cos = Mathf.Cos(f);
            d.x += w.side * w.dirX * cos;
            d.y += w.height * sin;
            d.z += w.side * w.dirZ * cos;
        }
        return d;
    }

    // Surface normal for the water that started at calm-sea point (x, z).
    // Built from the exact slopes of the surface in X and Z, then crossed together.
    public static Vector3 GetNormalAtRest(PackedWave[] waves, int count, float x, float z)
    {
        Vector3 tangent = new Vector3(1f, 0f, 0f);   // surface direction when stepping along X
        Vector3 binormal = new Vector3(0f, 0f, 1f);  // surface direction when stepping along Z
        for (int i = 0; i < count; i++)
        {
            PackedWave w = waves[i];
            float f = w.k * (w.dirX * x + w.dirZ * z) - w.phase;
            float sin = Mathf.Sin(f);
            float cos = Mathf.Cos(f);
            float sideK = w.side * w.k * sin;
            float heightK = w.height * w.k * cos;

            tangent.x -= sideK * w.dirX * w.dirX;
            tangent.y += heightK * w.dirX;
            tangent.z -= sideK * w.dirX * w.dirZ;

            binormal.x -= sideK * w.dirX * w.dirZ;
            binormal.y += heightK * w.dirZ;
            binormal.z -= sideK * w.dirZ * w.dirZ;
        }
        return Vector3.Cross(binormal, tangent).normalized;
    }

    // Because the waves push water sideways, the water above world point (x, z) actually started somewhere else.
    // This walks back to that starting point in a few small steps.
    public static Vector2 FindRestPoint(PackedWave[] waves, int count, float x, float z)
    {
        float px = x, pz = z;
        for (int step = 0; step < RestPointSteps; step++)
        {
            Vector3 d = GetDisplacement(waves, count, px, pz);
            px = x - d.x;
            pz = z - d.z;
        }
        return new Vector2(px, pz);
    }

    // World height (Y) of the water surface exactly above world point (x, z).
    public static float GetHeight(PackedWave[] waves, int count, float seaLevel, float x, float z)
    {
        Vector2 rest = FindRestPoint(waves, count, x, z);
        return seaLevel + GetDisplacement(waves, count, rest.x, rest.y).y;
    }

    // Which way the water surface faces exactly above world point (x, z).
    public static Vector3 GetNormal(PackedWave[] waves, int count, float x, float z)
    {
        Vector2 rest = FindRestPoint(waves, count, x, z);
        return GetNormalAtRest(waves, count, rest.x, rest.y);
    }
}
