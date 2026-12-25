// Lanternwake - Keybinds
// Every rebindable key in one place. Scripts ask "was Interact pressed?" instead of reading a fixed key, so changing a
// key (Settings → KEYS) changes it everywhere, prompts included (Label gives the key cap's text). Mouse buttons can be
// bound too. Kept on this PC in PlayerPrefs. Not rebindable: Esc (pause), the scroll wheel, F3/F6/F7 test keys.
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public enum Bind
{
    Forward, Back, Left, Right, Jump, Sprint, SwimDown,
    Interact, Drop, Use, Aim, Reload,
    Slot1, Slot2, Slot3, Mute, Radar, Inspect,
}

public static class Keybinds
{
    /// <summary>One key on the keyboard, or one mouse button.</summary>
    [Serializable]
    public struct Binding
    {
        public Key key;       // Key.None when it's a mouse button
        public int mouse;     // -1 = not a mouse button; 0 left, 1 right, 2 middle, 3 back, 4 forward

        public static Binding Of(Key k) => new Binding { key = k, mouse = -1 };
        public static Binding Mouse(int button) => new Binding { key = Key.None, mouse = button };
        public bool IsMouse => mouse >= 0;
        public bool Same(Binding other) => key == other.key && mouse == other.mouse;
    }

    public static readonly int Count = Enum.GetValues(typeof(Bind)).Length;

    private static readonly Binding[] Defaults =
    {
        Binding.Of(Key.W), Binding.Of(Key.S), Binding.Of(Key.A), Binding.Of(Key.D),
        Binding.Of(Key.Space), Binding.Of(Key.LeftShift), Binding.Of(Key.LeftCtrl),
        Binding.Of(Key.E), Binding.Of(Key.G), Binding.Mouse(0), Binding.Mouse(1), Binding.Of(Key.R),
        Binding.Of(Key.Digit1), Binding.Of(Key.Digit2), Binding.Of(Key.Digit3), Binding.Of(Key.M), Binding.Of(Key.Tab),
        Binding.Of(Key.F),
    };

    private static readonly Binding[] current = new Binding[Count];
    private const string Prefix = "lw.key.";

    /// <summary>A key was changed (prompts and hints redraw their key caps).</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Load()
    {
        for (int i = 0; i < Count; i++) current[i] = Parse(PlayerPrefs.GetString(Prefix + (Bind)i, ""), Defaults[i]);
    }

    // ============ Reading (owner scripts, every frame) ============
    public static bool Pressed(Bind b) { ButtonControl c = Control(b); return c != null && c.wasPressedThisFrame; }
    public static bool Held(Bind b) { ButtonControl c = Control(b); return c != null && c.isPressed; }
    public static bool Released(Bind b) { ButtonControl c = Control(b); return c != null && c.wasReleasedThisFrame; }

    public static Binding Get(Bind b) => current[(int)b];
    public static Binding Default(Bind b) => Defaults[(int)b];

    private static ButtonControl Control(Bind b)
    {
        Binding x = current[(int)b];
        if (x.IsMouse)
        {
            Mouse m = Mouse.current;
            if (m == null) return null;
            switch (x.mouse)
            {
                case 0: return m.leftButton;
                case 1: return m.rightButton;
                case 2: return m.middleButton;
                case 3: return m.backButton;
                case 4: return m.forwardButton;
                default: return null;
            }
        }
        Keyboard kb = Keyboard.current;
        return kb != null && x.key != Key.None ? kb[x.key] : null;
    }

    // ============ Showing (key caps) ============
    /// <summary>Short text for a key cap: "E", "Shift", "Space", "LMB"…</summary>
    public static string Label(Bind b) => Label(current[(int)b]);

    public static string Label(Binding x)
    {
        if (x.IsMouse) return x.mouse switch { 0 => "LMB", 1 => "RMB", 2 => "MMB", 3 => "M4", _ => "M5" };
        switch (x.key)
        {
            case Key.LeftShift: case Key.RightShift: return "Shift";
            case Key.LeftCtrl: case Key.RightCtrl: return "Ctrl";
            case Key.LeftAlt: case Key.RightAlt: return "Alt";
            case Key.Space: return "Space";
            case Key.Tab: return "Tab";
            case Key.Enter: return "Enter";
            case Key.Backspace: return "Back";
            case Key.CapsLock: return "Caps";
            case Key.None: return "-";
        }
        Keyboard kb = Keyboard.current;
        string shown = kb != null ? kb[x.key].displayName : null;   // the letter on THIS keyboard's layout
        return string.IsNullOrEmpty(shown) ? x.key.ToString() : shown.ToUpperInvariant();
    }

    // ============ Changing (Settings → KEYS) ============
    /// <summary>Bind this action to a key or mouse button. If another action had it, the two swap.</summary>
    public static void Set(Bind b, Binding to)
    {
        Binding old = current[(int)b];
        for (int i = 0; i < Count; i++)
            if (i != (int)b && current[i].Same(to)) { current[i] = old; Save((Bind)i); }
        current[(int)b] = to;
        Save(b);
        Changed?.Invoke();
    }

    public static void ResetAll()
    {
        for (int i = 0; i < Count; i++) { current[i] = Defaults[i]; PlayerPrefs.DeleteKey(Prefix + (Bind)i); }
        Changed?.Invoke();
    }

    /// <summary>Keys that can't be taken (pause and the test keys).</summary>
    public static bool Reserved(Key k) => k == Key.Escape || k == Key.F3 || k == Key.F6 || k == Key.F7;

    private static void Save(Bind b)
    {
        Binding x = current[(int)b];
        PlayerPrefs.SetString(Prefix + b, x.IsMouse ? "m:" + x.mouse : "k:" + x.key);
    }

    private static Binding Parse(string s, Binding fallback)
    {
        if (string.IsNullOrEmpty(s) || s.Length < 3) return fallback;
        string v = s.Substring(2);
        if (s.StartsWith("m:") && int.TryParse(v, out int button) && button >= 0 && button <= 4) return Binding.Mouse(button);
        if (s.StartsWith("k:") && Enum.TryParse(v, out Key k) && k != Key.None) return Binding.Of(k);
        return fallback;
    }
}
