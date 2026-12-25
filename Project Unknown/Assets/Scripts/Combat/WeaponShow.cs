// Lanternwake - WeaponShow
// Showing a weapon off: how it comes up when it's pulled out, and its inspect (F): tilted to the light, flicked open,
// snapped shut; a blade tossed and caught, or twirled. PlayerWeapons plays it on every PC and adds it to the hand's pose. The numbers are the same as SHOW in
// ArtSource/Tools/preview_inspect.py, which plays them from your own eyes in Blender: change one, change the other.
using UnityEngine;

public class WeaponShow
{
    public const float DrawSeconds = 0.5f;
    public const float ShutSeconds = 0.11f;

    private Vector3 drawFrom, drawTurn;     // pulled out: where the hand starts (view metres) and how it's turned (degrees)
    private float drawPast;                 // how far it swings past level before it settles (degrees of pitch)
    private (float at, Vector3 move, Vector3 turn)[] keys;   // seconds in, hand moved (view metres), turned (pitch, yaw, roll)
    private float breakOver, openAngle, spinAt;
    public float breakAt = -1f, shutAt = -1f;   // -1 = nothing on it opens (the blades)
    // The weapon moving in the hand by itself: when, for how long, turned by (degrees, its own axes), about which point
    // of it, thrown how high (metres), and how far the fingers stay closed round it (1 = tight). Turns add up.
    private (float at, float seconds, Vector3 turn, Vector3 about, float lift, float closed)[] flips = new (float, float, Vector3, Vector3, float, float)[0];
    /// <summary>When it's heard whooshing through the air.</summary>
    public float[] swishes = new float[0];
    /// <summary>How a blade sits in the hand at rest: turned a little so you see its flat, not just its back (degrees).
    /// The axe's is the axe itself turned in the hands.</summary>
    public Vector3 rest;
    /// <summary>Holding the key keeps it between these: turning from side to side until you let go.</summary>
    public float holdFrom, holdTo;
    public float Seconds => keys[keys.Length - 1].at;

    /// <summary>This weapon's moves, or null if it has none yet.</summary>
    public static WeaponShow For(WeaponData w)
    {
        if (w == null) return null;
        if (!w.IsGun) return w.IsCharged ? BoardingAxe : w.canParry ? Cutlass : w.IsCombo ? Knife : null;
        if (w.tethered) return Harpoon;
        if (!w.reloadPerShell) return null;
        return w.shellLoad == ShellLoad.TopBreak ? Revolver : w.shellLoad == ShellLoad.BreakOpen ? CoachShotgun : Lever;
    }

    // The Revolver: up from below muzzle first, both sides, flicked open, the cylinder spun, snapped shut.
    private static readonly WeaponShow Revolver = new WeaponShow
    {
        drawFrom = new Vector3(0.02f, -0.28f, -0.08f), drawTurn = new Vector3(55f, 0f, -25f), drawPast = -9f,
        breakAt = 2.55f, breakOver = 0.16f, shutAt = 3.5f, openAngle = 55f, spinAt = 2.75f,
        holdFrom = 0.4f, holdTo = 2.15f,
        keys = new[]
        {
            (0f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
            (0.4f, new Vector3(-0.165f, 0.1f, -0.13f), new Vector3(-8f, 72f, 6f)),   // its left side
            (1.05f, new Vector3(-0.165f, 0.105f, -0.13f), new Vector3(-14f, 58f, 2f)),
            (1.5f, new Vector3(-0.11f, 0.105f, -0.12f), new Vector3(-14f, -60f, -12f)),   // rolled over: its right side
            (2.15f, new Vector3(-0.11f, 0.11f, -0.12f), new Vector3(-8f, -76f, -8f)),
            (2.55f, new Vector3(-0.15f, 0.055f, -0.13f), new Vector3(-18f, -6f, 22f)),   // up, to look into the cylinder
            (2.7f, new Vector3(-0.15f, 0.04f, -0.13f), new Vector3(-4f, -6f, 22f)),   // a flick down: it breaks open
            (3.5f, new Vector3(-0.15f, 0.055f, -0.13f), new Vector3(-14f, -2f, 20f)),
            (3.62f, new Vector3(-0.15f, 0.075f, -0.13f), new Vector3(-30f, -2f, 14f)),   // a flick up: it snaps shut
            (4f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
        },
    };

    // The Coach Shotgun: lowered off the shoulder, tilted to show its side, the barrels dropped to show the shells, flicked shut.
    private static readonly WeaponShow CoachShotgun = new WeaponShow
    {
        drawFrom = new Vector3(0.05f, -0.3f, -0.06f), drawTurn = new Vector3(-40f, 0f, 25f), drawPast = 7f,
        breakAt = 1.77f, breakOver = 0.16f, shutAt = 2.71f, openAngle = 42f, spinAt = 0f,
        holdFrom = 0.4f, holdTo = 1.3f,
        keys = new[]
        {
            (0f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
            (0.4f, new Vector3(-0.03f, 0.07f, 0f), new Vector3(-12f, -32f, -8f)),   // brought in, tilted to show its right side: never muzzle-right, that drags the left arm through the right
            (1.3f, new Vector3(-0.03f, 0.08f, 0f), new Vector3(-8f, -40f, 6f)),   // leaned over slowly in the light
            (1.75f, new Vector3(-0.13f, 0.045f, -0.04f), new Vector3(-34f, -6f, 14f)),   // muzzle up
            (1.93f, new Vector3(-0.13f, 0.03f, -0.04f), new Vector3(-22f, -6f, 16f)),   // the barrels drop: a look at the shells
            (2.7f, new Vector3(-0.13f, 0.045f, -0.04f), new Vector3(-28f, -3f, 14f)),
            (2.83f, new Vector3(-0.13f, 0.06f, -0.04f), new Vector3(-38f, -3f, 8f)),   // flicked up: it snaps shut
            (3.25f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
        },
    };

    // The Lever Rifle: lowered off the shoulder, tilted to show its side, the lever thrown down (the bolt slides back) and snapped up.
    private static readonly WeaponShow Lever = new WeaponShow
    {
        drawFrom = new Vector3(0.05f, -0.3f, -0.06f), drawTurn = new Vector3(-40f, 0f, 25f), drawPast = 7f,
        breakAt = 1.65f, breakOver = 0.17f, shutAt = 2.1f, openAngle = LeverRifle.LeverOpen, spinAt = 0f,
        holdFrom = 0.4f, holdTo = 1.25f,
        keys = new[]
        {
            (0f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
            (0.4f, new Vector3(-0.03f, 0.08f, 0f), new Vector3(-12f, -32f, -8f)),   // brought in, tilted to show its loading gate: never muzzle-right (see the Coach Shotgun)
            (1.25f, new Vector3(-0.03f, 0.09f, 0f), new Vector3(-8f, -40f, 6f)),   // leaned over slowly in the light
            (1.65f, new Vector3(-0.06f, 0.09f, 0f), new Vector3(-20f, -34f, 12f)),   // leaning so you see down into the top
            (1.82f, new Vector3(-0.06f, 0.075f, 0f), new Vector3(-12f, -34f, 16f)),   // the lever thrown down: the bolt slides back
            (2.1f, new Vector3(-0.06f, 0.085f, 0f), new Vector3(-15f, -30f, 14f)),
            (2.22f, new Vector3(-0.06f, 0.1f, 0f), new Vector3(-24f, -26f, 8f)),   // and snapped up
            (2.65f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
        },
    };

    // The Harpoon Gun: like the rifle, then a look down at the reel: thumbed round against its spring, let go, it snaps back.
    private static readonly WeaponShow Harpoon = new WeaponShow
    {
        drawFrom = new Vector3(0.05f, -0.3f, -0.06f), drawTurn = new Vector3(-40f, 0f, 25f), drawPast = 7f,
        breakAt = 1.7f, breakOver = 0.3f, shutAt = 2.2f, openAngle = -70f, spinAt = 0f,
        holdFrom = 0.45f, holdTo = 1.35f,
        keys = new[]
        {
            (0f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
            (0.45f, new Vector3(-0.05f, 0.08f, 0f), new Vector3(-12f, -34f, -8f)),   // tilted to show its lock and the reel: never muzzle-right (see the Coach Shotgun)
            (1.35f, new Vector3(-0.05f, 0.09f, 0f), new Vector3(-8f, -42f, 6f)),   // leaned over slowly in the light
            (1.7f, new Vector3(-0.08f, 0.09f, -0.02f), new Vector3(-16f, -30f, 14f)),   // leaning to look down at the reel
            (2.2f, new Vector3(-0.08f, 0.085f, -0.02f), new Vector3(-14f, -28f, 15f)),
            (2.32f, new Vector3(-0.08f, 0.1f, -0.02f), new Vector3(-20f, -26f, 10f)),   // the reel springs back tight
            (2.75f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
        },
    };

    // The Knife: flicked up point first, its flat turned to the light, then tossed end over end and caught.
    private static readonly WeaponShow Knife = new WeaponShow
    {
        drawFrom = new Vector3(0.02f, -0.26f, -0.06f), drawTurn = new Vector3(95f, -35f, 0f), drawPast = -12f,
        rest = new Vector3(12f, -32f, 0f), holdFrom = 0.4f, holdTo = 1.3f, swishes = new[] { 1.68f },
        flips = new[] { (1.66f, 0.5f, new Vector3(-360f, 0f, 0f), new Vector3(0f, 0.06f, 0f), 0.17f, 0.25f) },
        keys = new[]
        {
            (0f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
            (0.4f, new Vector3(-0.1f, 0.05f, -0.1f), new Vector3(28f, -78f, 0f)),   // its flat to you: the etching
            (1.3f, new Vector3(-0.1f, 0.06f, -0.1f), new Vector3(44f, -102f, 0f)),   // rolled slowly through the light
            (1.6f, new Vector3(-0.1f, -0.01f, -0.08f), new Vector3(12f, -85f, 0f)),   // a dip...
            (1.74f, new Vector3(-0.1f, 0.03f, -0.08f), new Vector3(5f, -85f, 0f)),   // ...and up it goes
            (2.14f, new Vector3(-0.1f, 0.03f, -0.08f), new Vector3(5f, -85f, 0f)),
            (2.26f, new Vector3(-0.1f, -0.01f, -0.08f), new Vector3(14f, -80f, 0f)),   // caught: the hand gives a little
            (2.65f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
        },
    };

    // The Cutlass: twirled as it's drawn (PlayerWeapons). Laid across your view, then sighted down like a captain
    // checking it's true, then a flourish round the wrist.
    private static readonly WeaponShow Cutlass = new WeaponShow
    {
        drawFrom = new Vector3(0f, -0.26f, -0.05f), drawTurn = Vector3.zero, drawPast = -6f,
        rest = new Vector3(10f, -30f, 0f), holdFrom = 0.45f, holdTo = 1.35f, swishes = new[] { 2.65f },
        keys = new[]
        {
            (0f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
            (0.45f, new Vector3(0.04f, 0.02f, 0.12f), new Vector3(58f, -78f, 0f)),   // across your view, its flat to you
            (1.35f, new Vector3(0.04f, 0.03f, 0.12f), new Vector3(66f, -104f, 0f)),   // the light runs along the blade
            (1.85f, new Vector3(-0.13f, 0.05f, -0.08f), new Vector3(80f, -6f, 0f)),   // sighted down
            (2.35f, new Vector3(-0.13f, 0.055f, -0.08f), new Vector3(82f, 4f, 0f)),
            (2.6f, new Vector3(0f, 0.03f, 0f), new Vector3(20f, 0f, 0f)),
            (3.15f, new Vector3(0f, 0.03f, 0.02f), new Vector3(10f, 0f, 360f)),   // round the wrist
            (3.4f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 360f)),
        },
    };

    // The Boarding Axe (both hands stay on it; its turns are your view's axes): swung up, the haft rolled in the palms
    // to show one cheek, spun over to the other, then back edge first.
    private static readonly WeaponShow BoardingAxe = new WeaponShow
    {
        drawFrom = new Vector3(0.02f, -0.34f, -0.04f), drawTurn = new Vector3(-25f, 0f, -35f), drawPast = 6f,
        rest = new Vector3(0f, -32f, 0f), holdFrom = 0.5f, holdTo = 1.4f, swishes = new[] { 1.52f, 2.5f },
        flips = new[]
        {
            (0.1f, 0.4f, new Vector3(0f, -46f, 0f), Vector3.zero, 0f, 0.9f),
            (0.5f, 0.9f, new Vector3(0f, -24f, 0f), Vector3.zero, 0f, 1f),
            (1.5f, 0.4f, new Vector3(0f, -168f, 0f), Vector3.zero, 0f, 0.8f),
            (1.9f, 0.55f, new Vector3(0f, 20f, 0f), Vector3.zero, 0f, 1f),
            (2.48f, 0.35f, new Vector3(0f, -110f, 0f), Vector3.zero, 0f, 0.8f),
        },
        keys = new[]
        {
            (0f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
            (0.5f, new Vector3(-0.13f, -0.02f, 0.02f), new Vector3(-4f, 0f, 12f)),
            (1.4f, new Vector3(-0.13f, -0.01f, 0.02f), new Vector3(2f, 0f, 16f)),
            (1.55f, new Vector3(-0.14f, -0.03f, 0.02f), new Vector3(4f, 0f, 12f)),
            (1.9f, new Vector3(-0.15f, -0.01f, 0.02f), new Vector3(-2f, 0f, 14f)),
            (2.45f, new Vector3(-0.15f, 0f, 0.02f), new Vector3(0f, 0f, 10f)),
            (2.85f, new Vector3(-0.01f, -0.01f, 0.01f), new Vector3(6f, 0f, 0f)),   // a thump into the palm
            (3.1f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),
        },
    };

    /// <summary>How the weapon has moved in the hand by itself this long into the inspect: turned (its own axes, about a
    /// point of it), thrown up (metres), and how closed the fingers are.</summary>
    public void InHand(float t, out Quaternion turn, out Vector3 about, out float lift, out float closed)
    {
        turn = Quaternion.identity;
        about = Vector3.zero;
        lift = 0f;
        closed = 1f;
        foreach (var f in flips)
        {
            float u = Mathf.Clamp01((t - f.at) / f.seconds);
            if (u <= 0f) continue;
            turn *= Quaternion.Euler(f.turn * (f.lift > 0f ? u : Smooth(u)));   // in the air it turns evenly
            if (u >= 1f) continue;
            about = f.about;
            lift = f.lift * 4f * u * (1f - u);
            closed = Mathf.Lerp(1f, f.closed, Mathf.Clamp01(Mathf.Min(u, 1f - u) * 6f));
        }
    }

    /// <summary>How much of the inspect's pose is its own (0 = the blade's rest turn still shows).</summary>
    public float Taken(float t) => Smooth(t / 0.35f) * (1f - Smooth((t - Seconds + 0.35f) / 0.35f));

    /// <summary>The hand this long into being pulled out.</summary>
    public void Draw(float t, out Vector3 move, out Vector3 turn)
    {
        float left = 1f - Smooth(t / (DrawSeconds * 0.7f));
        float past = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t / DrawSeconds - 0.55f) / 0.45f));
        move = drawFrom * left;
        turn = drawTurn * left + new Vector3(drawPast * past, 0f, 0f);
    }

    /// <summary>The hand this long into the inspect.</summary>
    public void Inspect(float t, out Vector3 move, out Vector3 turn)
    {
        move = turn = Vector3.zero;
        for (int i = 1; i < keys.Length; i++)
        {
            if (t > keys[i].at) continue;
            var a = keys[i - 1]; var b = keys[i];
            float k = Smooth((t - a.at) / (b.at - a.at));
            move = Vector3.Lerp(a.move, b.move, k);
            turn = Vector3.Lerp(a.turn, b.turn, k);   // plain angles: every turn here is under half a circle
            return;
        }
    }

    /// <summary>How far it's flicked open (degrees), and a cylinder spun once round, this long into the inspect.</summary>
    public float Open(float t) => openAngle * Smooth((t - breakAt) / breakOver) * (1f - Smooth((t - shutAt) / ShutSeconds));
    public float Spin(float t)
    {
        if (spinAt <= 0f) return 0f;
        float k = 1f - Mathf.Clamp01((t - spinAt) / 0.65f);
        return 360f * (1f - k * k);
    }

    private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
}
