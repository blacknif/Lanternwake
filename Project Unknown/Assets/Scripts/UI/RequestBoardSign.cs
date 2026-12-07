// Lanternwake - RequestBoardSign
// The shopkeeper's order board on the shop wall: one row per order, no words: the item's icon, how many ("x2", or
// "1/2" once started) and its bonus ("+ gem 50"). A taken order gets a teal strip behind it; a finished one fades
// until it leaves. Each row is a RequestBoardRow you look at and press E on (take it, or hold E to give it back).
// The board's back grows to fit the rows. Every PC builds and redraws it from ShopRequests (synced). The board faces
// this object's forward, like the upgrade cards.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class RequestBoardSign : MonoBehaviour
{
    [Tooltip("Space between rows (m).")]
    [SerializeField] private float rowGap = 0.17f;

    private static readonly Color Cream = new Color32(0xF4, 0xEF, 0xE4, 0xFF);
    private static readonly Color Amber = new Color32(0xF5, 0xA6, 0x23, 0xFF);
    private static readonly Color Navy = new Color32(0x0F, 0x1B, 0x26, 0xFF);
    private static readonly Color Teal = new Color32(0x4F, 0xC1, 0xB6, 0xFF);
    private const float DoneAlpha = 0.3f, RowWidth = 0.58f;

    private class Row
    {
        public GameObject root;
        public RawImage icon, taken;
        public WorldSticker count, bonus;
    }

    /// <summary>The board in the scene (the host checks hand-ins are made standing near it).</summary>
    public static RequestBoardSign Main { get; private set; }

    private readonly List<Row> rows = new List<Row>();
    private int seen = -1, laidOut = -1;
    private ShopRequests seenFrom;

    private void OnEnable() => Main = this;
    private void OnDisable() { if (Main == this) Main = null; }

    private void Update()
    {
        ShopRequests requests = ShopRequests.Instance;
        if (requests == seenFrom && (requests == null || requests.Version == seen)) return;
        seenFrom = requests;
        seen = requests != null ? requests.Version : -1;
        Redraw(requests);
    }

    private void Redraw(ShopRequests requests)
    {
        int n = requests != null ? requests.Open.Count : 0;
        while (rows.Count < n) rows.Add(MakeRow(rows.Count));
        if (n != laidOut) LayOut(n);
        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            row.root.SetActive(i < n);
            if (i >= n) continue;
            RequestEntry e = requests.Open[i];
            ItemData item = ItemData.Find(e.ItemId);
            row.icon.texture = item != null ? item.icon : null;
            row.count.Set(e.Done || e.Progress > 0 ? $"{e.Progress}/{e.Count}" : $"x{e.Count}");
            row.bonus.Set(e.Bonus.ToString(), withGem: true, beforeGem: "+");
            float a = e.Done ? DoneAlpha : 1f;
            row.icon.color = new Color(1f, 1f, 1f, a);
            row.count.Alpha = a;
            row.bonus.Alpha = a;
            row.taken.enabled = e.Accepted;
            row.taken.color = new Color(Teal.r, Teal.g, Teal.b, e.Done ? 0.25f : 0.85f);
        }
    }

    // Rows centred on this object, top to bottom; the wooden back (child "Back", made by RequestBoardSetup) stretches
    // to hold them all, so 4 orders fit where 2 used to.
    private void LayOut(int n)
    {
        laidOut = n;
        float top = (n - 1) * rowGap * 0.5f;
        for (int i = 0; i < rows.Count; i++)
            rows[i].root.transform.localPosition = new Vector3(0f, top - i * rowGap, 0.006f);
        Transform back = transform.Find("Back");
        if (back != null)
        {
            Vector3 s = back.localScale;
            back.localScale = new Vector3(s.x, Mathf.Max(0.5f, n * rowGap + 0.08f), s.z);
            back.localPosition = new Vector3(back.localPosition.x, 0f, back.localPosition.z);
        }
    }

    // Seen from the front (this object's forward side), left to right: icon, count, bonus.
    private Row MakeRow(int index)
    {
        var row = new Row { root = new GameObject($"Order {index + 1}") };
        row.root.transform.SetParent(transform, false);
        Quaternion facing = Quaternion.Euler(0f, 180f, 0f);   // uGUI is read looking along its +Z: turn it to face forward

        // What you look at to take it: a thin trigger box over the row (triggers don't block walking; the E ray sees them).
        var box = row.root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(RowWidth, rowGap * 0.95f, 0.04f);
        row.root.AddComponent<RequestBoardRow>().Index = index;

        row.taken = MakeImage(row.root.transform, "Taken", Vector3.zero, new Vector2(RowWidth, rowGap * 0.86f), facing);
        row.taken.transform.localPosition = new Vector3(0f, 0f, 0.002f);   // just behind the row's pictures and stickers
        row.taken.enabled = false;

        row.icon = MakeImage(row.root.transform, "Icon", new Vector3(0.2f, 0f, -0.002f), new Vector2(0.13f, 0.13f), facing);

        row.count = WorldSticker.Create(row.root.transform, "Count", 0.06f, Cream, Navy, WorldSticker.Facing.Fixed);
        row.count.transform.localPosition = new Vector3(0.02f, 0f, -0.004f);
        row.count.transform.localRotation = facing;
        row.bonus = WorldSticker.Create(row.root.transform, "Bonus", 0.05f, Amber, Navy, WorldSticker.Facing.Fixed);
        row.bonus.transform.localPosition = new Vector3(-0.19f, 0f, -0.004f);
        row.bonus.transform.localRotation = facing;
        return row;
    }

    // A flat world-space picture, size in metres (a 100-unit canvas scaled down).
    private static RawImage MakeImage(Transform parent, string name, Vector3 pos, Vector2 metres, Quaternion facing)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(RawImage));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = facing;
        ((RectTransform)go.transform).sizeDelta = metres * 1000f;
        go.transform.localScale = Vector3.one * 0.001f;
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var img = go.GetComponent<RawImage>();
        img.raycastTarget = false;
        return img;
    }
}
