using UnityEngine;
using UnityEngine.UI;

public class SparepartInventoryUI : MonoBehaviour
{
    private Text teksSlotBaterai;
    private Text teksSlotDinamo;
    private Image bgSlotBaterai;
    private Image bgSlotDinamo;
    private Font uiFont;

    private bool prevBaterai = false;
    private bool prevDinamo = false;

    void Start()
    {
        BangunPanelSparepart();
    }

    void Update()
    {
        var quest = NarasumberLLMQuest.Instance;
        if (quest == null || teksSlotBaterai == null) return;

        // Update tampilan Slot 1: Baterai
        if (quest.tahap2_BateraiDiberikan)
        {
            bgSlotBaterai.color = new Color(0.15f, 0.22f, 0.28f, 0.95f);
            teksSlotBaterai.text = "<color=#88CCFF><b>Baterai</b>\n[Diserahkan ✓]</color>";
        }
        else if (quest.punyaBaterai)
        {
            bgSlotBaterai.color = new Color(0.14f, 0.28f, 0.18f, 0.98f);
            teksSlotBaterai.text = "<color=#55FF55><b>Baterai</b>\n[Dibawa]</color>";
        }
        else
        {
            bgSlotBaterai.color = new Color(0.13f, 0.15f, 0.20f, 0.92f);
            teksSlotBaterai.text = "<color=#888888>Slot 1\n(Kosong)</color>";
        }

        // Update tampilan Slot 2: Dinamo
        if (quest.tahap3_DinamoDiberikan)
        {
            bgSlotDinamo.color = new Color(0.15f, 0.22f, 0.28f, 0.95f);
            teksSlotDinamo.text = "<color=#88CCFF><b>Dinamo</b>\n[Diserahkan ✓]</color>";
        }
        else if (quest.punyaDinamo)
        {
            bgSlotDinamo.color = new Color(0.14f, 0.28f, 0.18f, 0.98f);
            teksSlotDinamo.text = "<color=#55FF55><b>Dinamo</b>\n[Dibawa]</color>";
        }
        else
        {
            bgSlotDinamo.color = new Color(0.13f, 0.15f, 0.20f, 0.92f);
            teksSlotDinamo.text = "<color=#888888>Slot 2\n(Kosong)</color>";
        }

        if (!prevBaterai && quest.punyaBaterai)
            Debug.Log("[Tas Barang] Baterai masuk ke slot!");
        if (!prevDinamo && quest.punyaDinamo)
            Debug.Log("[Tas Barang] Dinamo masuk ke slot!");

        prevBaterai = quest.punyaBaterai;
        prevDinamo = quest.punyaDinamo;
    }

    void BangunPanelSparepart()
    {
        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        GameObject canvasObj = new GameObject("Canvas_SparepartInventory");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 51;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Posisi tepat di bawah panel TAS TOKEN (tengah-kiri layar)
        GameObject panel = BuatKotak(canvasObj.transform, "Panel_TasBarang", new Vector2(0f, 0.5f), new Vector2(18f, -68f), new Vector2(316f, 92f), new Color(0.08f, 0.10f, 0.14f, 0.88f));
        Outline outline = panel.AddComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.70f, 0.95f, 0.85f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject header = BuatKotak(panel.transform, "Header", new Vector2(0.5f, 1f), new Vector2(0f, -13f), new Vector2(316f, 26f), new Color(0.14f, 0.17f, 0.23f, 0.95f));
        Text judul = BuatTeks(header.transform, "TAS BARANG MISI", 13, new Color(0.65f, 0.88f, 1f, 1f));
        judul.fontStyle = FontStyle.Bold;

        // Slot 1 (Kiri): Baterai
        GameObject slot1 = BuatKotak(panel.transform, "Slot_Baterai", new Vector2(0f, 0f), new Vector2(82f, 34f), new Vector2(142f, 52f), new Color(0.13f, 0.15f, 0.20f, 0.92f));
        bgSlotBaterai = slot1.GetComponent<Image>();
        teksSlotBaterai = BuatTeks(slot1.transform, "", 13, Color.white);

        // Slot 2 (Kanan): Dinamo
        GameObject slot2 = BuatKotak(panel.transform, "Slot_Dinamo", new Vector2(1f, 0f), new Vector2(-82f, 34f), new Vector2(142f, 52f), new Color(0.13f, 0.15f, 0.20f, 0.92f));
        bgSlotDinamo = slot2.GetComponent<Image>();
        teksSlotDinamo = BuatTeks(slot2.transform, "", 13, Color.white);
    }

    GameObject BuatKotak(Transform parent, string nama, Vector2 anchor, Vector2 pos, Vector2 size, Color warna)
    {
        GameObject go = new GameObject(nama);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = warna;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(anchor.x == 0f ? 0f : (anchor.x == 1f ? 1f : 0.5f), 0.5f);
        if (nama.StartsWith("Slot_")) rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    Text BuatTeks(Transform parent, string isi, int ukuran, Color warna)
    {
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = uiFont;
        t.text = isi;
        t.fontSize = ukuran;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = warna;
        t.supportRichText = true;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(4, 2);
        rt.offsetMax = new Vector2(-4, -2);
        return t;
    }
}