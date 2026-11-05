// Lanternwake - WaveSettings
// One asset holding the ocean's Gerstner waves, so the shader and the floating physics read exactly the same numbers.
using System;
using UnityEngine;

[CreateAssetMenu(fileName = "WaveSettings", menuName = "Lanternwake/Wave Settings")]
public class WaveSettings : ScriptableObject
{
    // The ocean shader has room for exactly this many waves, so the asset can't hold more.
    public const int MaxWaves = 4;

    [Serializable]
    public struct Wave
    {
        [Tooltip("Direction the wave travels, in degrees. 0 = +Z (forward/north), 90 = +X (right/east).")]
        [Range(0f, 360f)] public float direction;

        [Tooltip("Distance between two crests, in metres. Long waves feel calm, short waves feel choppy.")]
        [Min(1f)] public float wavelength;

        [Tooltip("How high a crest rises above calm sea level, in metres. 0 switches this wave off.")]
        [Min(0f)] public float height;

        [Tooltip("0 = round, rolling wave. 1 = pointy crests and flat troughs. Never folds over, even at 1.")]
        [Range(0f, 1f)] public float sharpness;

        [Tooltip("1 = real-ocean speed for this wavelength. Lower feels calmer and cosier.")]
        [Range(0f, 2f)] public float speed;
    }

    [Tooltip("World height (Y) of the calm sea, in metres.")]
    public float seaLevel = 0f;

    [Tooltip("Up to 4 waves. Mix one long swell with a few shorter ones in other directions so it never looks repetitive.")]
    public Wave[] waves =
    {
        // Gentle "Shallows" defaults: crests add up to about 0.5 m at most, so walking on deck stays easy.
        new Wave { direction = 0f,   wavelength = 32f,  height = 0.25f, sharpness = 0.6f, speed = 0.7f },
        new Wave { direction = 35f,  wavelength = 21f,  height = 0.15f, sharpness = 0.5f, speed = 0.7f },
        new Wave { direction = 310f, wavelength = 13f,  height = 0.08f, sharpness = 0.4f, speed = 0.8f },
        new Wave { direction = 75f,  wavelength = 7.5f, height = 0.04f, sharpness = 0.3f, speed = 0.9f },
    };

    private void OnValidate()
    {
        if (waves == null) waves = new Wave[0];
        if (waves.Length > MaxWaves) Array.Resize(ref waves, MaxWaves);
    }

    // Turns the friendly Inspector numbers into what the maths needs, for the given wave time.
    // Returns how many waves were written. Time is a double, and each wave's phase is wrapped to 0..2π here,
    // so the waves stay perfectly smooth even after hours of play (a float clock would get jittery).
    public int Pack(PackedWave[] into, double time)
    {
        int active = 0;
        foreach (Wave w in waves)
            if (w.height > 0f) active++;

        int count = 0;
        foreach (Wave w in waves)
        {
            if (w.height <= 0f || count >= into.Length) continue;

            float radians = w.direction * Mathf.Deg2Rad;
            float k = 2f * Mathf.PI / Mathf.Max(1f, w.wavelength);          // how many radians per metre
            double omega = Math.Sqrt(WaveMath.Gravity * k) * w.speed;       // real deep-water wave speed, scaled

            into[count] = new PackedWave
            {
                dirX = Mathf.Sin(radians),
                dirZ = Mathf.Cos(radians),
                k = k,
                height = w.height,
                // Sideways push that makes crests pointy. Dividing by k and the wave count keeps the total
                // below the point where the surface would fold over itself (the "loops" Uber's water showed).
                side = w.sharpness / (k * active),
                phase = (float)((omega * time) % (2.0 * Math.PI)),
            };
            count++;
        }
        return count;
    }
}
