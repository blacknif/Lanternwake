// Lanternwake - ControlHints
// The control hints on the right of the HUD: no words, just your key (or a little mouse with the button lit) and a
// symbol, for what you can do with what's in your hands right now: fire / reload a gun, reel or let go of the harpoon,
// light / flare a lantern, ring a bell, drop / throw, or steer at the helm. Keys come from Keybinds, so a rebound key
// shows straight away. GameHud owns one and calls Update every frame; the column is only rebuilt when it changes.
// Looks: .hud-hint* and .hint-<symbol> in Lanternwake.uss (symbols: Assets/UI/Icons/Hints, ArtSource/Tools/make_hint_icons.py).
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

public class ControlHints
{
    private struct Hint
    {
        public Bind[] keys;
        public bool hold;      // hold the key (a small amber bar under the cap)
        public string symbol;  // hint_<symbol>.png
    }

    private readonly VisualElement column;
    private readonly List<Hint> hints = new List<Hint>();
    private readonly StringBuilder signature = new StringBuilder();
    private string shown = "";
    private VisualElement unstuckIcon;   // fills amber and grows while R is held at the helm
    private static readonly Color Cream = new Color32(0xF4, 0xEF, 0xE4, 0xFF), Amber = new Color32(0xF5, 0xA6, 0x23, 0xFF);

    public ControlHints(VisualElement column) { this.column = column; }

    public void Update(PlayerInteractor me)
    {
        hints.Clear();
        if (GameSettings.ShowHints && me != null) Collect(me);

        // Only rebuild when something changed (what's listed, or a key was rebound).
        signature.Clear();
        foreach (Hint h in hints)
        {
            foreach (Bind b in h.keys) signature.Append(Keybinds.Label(b)).Append(',');
            signature.Append(h.hold ? "h" : "").Append(h.symbol).Append(';');
        }
        string now = signature.ToString();
        if (now != shown && column != null)
        {
            shown = now;
            Build();
        }
        if (unstuckIcon != null)
        {
            float t = BoatHelm.UnstuckProgress;
            unstuckIcon.style.unityBackgroundImageTintColor = Color.Lerp(Cream, Amber, t > 0f ? 0.4f + 0.6f * t : 0f);
            unstuckIcon.style.scale = new Scale(Vector3.one * (1f + 0.35f * t));
        }
    }

    // What you can do right now, from what's in your hands.
    private void Collect(PlayerInteractor me)
    {
        PlayerMovement move = me.Movement;
        if (move == null || move.InUIMode || move.ViewFocused || move.IsDowned) return;

        if (BoatHelm.IsSteering(me.NetworkObject))
        {
            Add("speed", false, Bind.Forward, Bind.Back);
            Add("steer", false, Bind.Left, Bind.Right);
            Add("radar", false, Bind.Radar);
            Add("leave", false, Bind.Interact);
            if (BoatHelm.UnstuckReady) Add("unstuck", true, Bind.Reload);   // hold: lift the boat free
            return;
        }

        if (!me.TryGetComponent(out PlayerInventory inventory) || inventory.IsPutAway) return;
        ItemData item = inventory.HeldItem;
        if (item == null) return;
        if (inventory.CarryingHeavy) { Add("drop", false, Bind.Drop); return; }

        WeaponData weapon = item.weapon;
        if (weapon != null && me.TryGetComponent(out PlayerWeapons weapons))
        {
            if (weapon.tethered)
            {
                if (weapons.HarpoonHooked) { Add("pull", true, Bind.Use); Add("letgo", false, Bind.Aim); }
                else if (weapons.HarpoonStuck) Add("pull", false, Bind.Use);
                else if (weapons.HarpoonReady) Add("fire", false, Bind.Use);
            }
            else if (weapon.UsesAmmo) { Add("fire", false, Bind.Use); Add("reload", false, Bind.Reload); }
            else Add("swing", false, Bind.Use);
        }
        else if (item.use == ItemUse.Light)
        {
            Add("flame", false, Bind.Use);
            if (inventory.HeldOn) Add("flare", true, Bind.Aim);
        }
        else if (item.use == ItemUse.Ring) Add("ring", false, Bind.Use);

        Add("drop", false, Bind.Drop);
        Add("throw", true, Bind.Drop);
    }

    private void Add(string symbol, bool hold, params Bind[] keys) => hints.Add(new Hint { keys = keys, hold = hold, symbol = symbol });

    private void Build()
    {
        column.Clear();
        unstuckIcon = null;
        foreach (Hint h in hints)
        {
            var row = new VisualElement();
            row.AddToClassList("hud-hint-row");
            row.pickingMode = PickingMode.Ignore;

            var caps = new VisualElement();
            caps.AddToClassList("hud-hint-caps");
            caps.pickingMode = PickingMode.Ignore;
            foreach (Bind b in h.keys) caps.Add(Cap(Keybinds.Get(b)));
            if (h.hold)
            {
                var bar = new VisualElement();
                bar.AddToClassList("hud-hint-hold");
                bar.pickingMode = PickingMode.Ignore;
                caps.Add(bar);
            }
            row.Add(caps);

            var icon = new VisualElement();
            icon.AddToClassList("hud-hint-icon");
            icon.AddToClassList("hint-" + h.symbol);
            icon.pickingMode = PickingMode.Ignore;
            if (h.symbol == "unstuck") unstuckIcon = icon;
            row.Add(icon);
            column.Add(row);
        }
    }

    // A key cap, or for the left / right / middle mouse button a little mouse with that button lit.
    private static VisualElement Cap(Keybinds.Binding b)
    {
        if (b.IsMouse && b.mouse <= 2)
        {
            var mouse = new VisualElement();
            mouse.AddToClassList("hud-hint-mouse");
            mouse.pickingMode = PickingMode.Ignore;
            var lit = new VisualElement();
            lit.AddToClassList("hud-hint-mouse-lit");
            lit.AddToClassList(b.mouse == 0 ? "left" : b.mouse == 1 ? "right" : "middle");
            lit.pickingMode = PickingMode.Ignore;
            mouse.Add(lit);
            return mouse;
        }
        var key = new Label(Keybinds.Label(b));
        key.AddToClassList("hud-hint-key");
        key.pickingMode = PickingMode.Ignore;
        return key;
    }
}
