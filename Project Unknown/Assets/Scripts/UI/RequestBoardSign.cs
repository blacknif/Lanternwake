// Lanternwake - RequestBoardSign
// The shopkeeper's order board on the shop wall: one row per order, no words: the item's icon, how many ("x2", or
// "1/2" once started) and its bonus ("+ gem 10"). A finished order fades out until new ones come. Every PC builds
// and redraws it from ShopRequests (synced). The board faces this object's forward, like the upgrade cards.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class RequestBoardSign : MonoBehaviour
{
    [Tooltip("Height of the first row's middle above this object (m), and the space between rows.")]
    [SerializeField] private float topRow = 0.14f, rowGap = 0.17f;

    private static readonly Color Cream = new Color32(0xF4, 0xEF, 0xE4, 0xFF);
    private static readonly Color Amber = new Color32(0xF5, 0xA6, 0x23, 0xFF);
    private static readonly Color Navy = new Color32(0x0F, 0x1B, 0x26, 0xFF);
    private const float DoneAlpha = 0.3f;

    private class Row
    {
        public GameObject root;
        public RawImage icon;
        public WorldSticker count, bonus;
    }

    private readonly List<Row> rows = new List<Row>();
    private int seen = -1;
    private ShopRequests seenFrom;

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
        }
    }

    // Seen from the front (this object's forward side), left to right: icon, count, bonus.
    private Row MakeRow(int index)
    {
        var row = new Row { root = new GameObject($"Order {index + 1}") };
        row.root.transform.SetParent(transform, false);
        row.root.transform.localPosition = new Vector3(0f, topRow - index * rowGap, 0.006f);
        Quaternion facing = Quaternion.Euler(0f, 180f, 0f);   // uGUI is read looking along its +Z: turn it to face forward

        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Canvas), typeof(RawImage));
        iconGo.transform.SetParent(row.root.transform, false);
        iconGo.transform.localPosition = new Vector3(0.2f, 0f, 0f);
        iconGo.transform.localRotation = facing;
        ((RectTransform)iconGo.transform).sizeDelta = new Vector2(100f, 100f);
        iconGo.transform.localScale = Vector3.one * 0.0013f;   // 13 cm
        iconGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        row.icon = iconGo.GetComponent<RawImage>();

        row.count = WorldSticker.Create(row.root.transform, "Count", 0.06f, Cream, Navy, WorldSticker.Facing.Fixed);
        row.count.transform.localPosition = new Vector3(0.02f, 0f, 0f);
        row.count.transform.localRotation = facing;
        row.bonus = WorldSticker.Create(row.root.transform, "Bonus", 0.05f, Amber, Navy, WorldSticker.Facing.Fixed);
        row.bonus.transform.localPosition = new Vector3(-0.19f, 0f, 0f);
        row.bonus.transform.localRotation = facing;
        return row;
    }
}
