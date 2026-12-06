using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum MineralType
{
    Emas,
    Besi,
    Berlian
}

public class MiningInventoryManager : MonoBehaviour
{
    public static MiningInventoryManager Instance { get; private set; }

    private static readonly Dictionary<MineralType, int> stokMineral = new Dictionary<MineralType, int>
    {
        { MineralType.Emas, 0 },
        { MineralType.Besi, 0 },
        { MineralType.Berlian, 0 }
    };

    private GameObject panelTasMineral;
    private TextMeshProUGUI teksEmas;
    private TextMeshProUGUI teksBesi;
    private TextMeshProUGUI teksBerlian;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInisialisasi()
    {
        if (Instance == null)
        {
            GameObject go = new GameObject("MiningInventorySystem");
            go.AddComponent<MiningInventoryManager>();
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        BangunUITasMineral();
        PerbaruiVisibilitasPanel();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0)
            ResetSemua();

        PerbaruiVisibilitasPanel();
    }

    public static void ResetSemua()
    {
        stokMineral[MineralType.Emas] = 0;
        stokMineral[MineralType.Besi] = 0;
        stokMineral[MineralType.Berlian] = 0;

        if (Instance != null)
        {
            Instance.RefreshUI();
            Instance.PerbaruiVisibilitasPanel();
        }
    }

    public static int GetJumlah(MineralType jenis)
    {
        return stokMineral.TryGetValue(jenis, out int val) ? val : 0;
    }

    public static void TambahMineral(MineralType jenis, int jumlah = 1)
    {
        if (jumlah <= 0) return;
        stokMineral[jenis] = GetJumlah(jenis) + jumlah;

        if (Instance != null)
        {
            Instance.RefreshUI();
            Instance.PerbaruiVisibilitasPanel();
        }

        if (GamerWorld3Controller.Instance != null)
            GamerWorld3Controller.Instance.OnPerubahanStokMineral();
    }

    public static bool AmbilMineral(MineralType jenis, int jumlah)
    {
        if (jumlah <= 0) return true;
        int saatIni = GetJumlah(jenis);
        if (saatIni < jumlah) return false;

        stokMineral[jenis] = saatIni - jumlah;
        if (Instance != null)
        {
            Instance.RefreshUI();
            Instance.PerbaruiVisibilitasPanel();
        }

        if (GamerWorld3Controller.Instance != null)
            GamerWorld3Controller.Instance.OnPerubahanStokMineral();

        return true;
    }

    public void TampilkanTasMineral(bool tampil)
    {
        if (panelTasMineral != null)
        {
            RefreshUI();
            panelTasMineral.SetActive(tampil);
        }
    }

    private void PerbaruiVisibilitasPanel()
    {
        if (panelTasMineral == null) return;

        Scene sceneAktif = SceneManager.GetActiveScene();
        bool bolehTampil = GamerWorld3Controller.Instance != null &&
                           GamerWorld3Controller.Instance.isActiveAndEnabled &&
                           GamerWorld3Controller.Instance.gameObject.scene == sceneAktif &&
                           GamerWorld3Controller.Instance.sudahDialog08Selesai &&
                           !GamerWorld3Controller.Instance.sudahDialog09Selesai;

        panelTasMineral.SetActive(bolehTampil);
    }

    public void RefreshUI()
    {
        int targetEmas = GamerWorld3Controller.Instance != null ? GamerWorld3Controller.Instance.jumlahEmasDibutuhkan : 3;

        if (teksEmas != null)
            teksEmas.text = $"<color=#FFD54F><b>Emas:</b></color> <b>{GetJumlah(MineralType.Emas)} / {targetEmas}</b>";

        if (teksBesi != null)
            teksBesi.text = $"Besi <color=#AAAAAA>(Tidak butuh)</color>: <b>{GetJumlah(MineralType.Besi)}</b>";

        if (teksBerlian != null)
            teksBerlian.text = $"Berlian <color=#AAAAAA>(Tidak butuh)</color>: <b>{GetJumlah(MineralType.Berlian)}</b>";
    }

    private void BangunUITasMineral()
    {
        GameObject canvasObj = new GameObject("Canvas_MiningInventory");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        // Posisi Y: -370f agar bersih di bawah TAS TOKEN dan tetap di atas kotak Chat
        panelTasMineral = BuatRect("Panel_TasMineral", canvasObj.transform);
        RectTransform pRect = panelTasMineral.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0f, 1f);
        pRect.anchorMax = new Vector2(0f, 1f);
        pRect.pivot = new Vector2(0f, 1f);
        pRect.anchoredPosition = new Vector2(18f, -370f);
        pRect.sizeDelta = new Vector2(265f, 110f);

        panelTasMineral.AddComponent<Image>().color = new Color(0.07f, 0.09f, 0.13f, 0.92f);

        Outline outline = panelTasMineral.AddComponent<Outline>();
        outline.effectColor = new Color(0.90f, 0.74f, 0.25f, 0.85f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);

        GameObject headerObj = BuatRect("Header_TasMineral", panelTasMineral.transform);
        RectTransform hRect = headerObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0f, 1f);
        hRect.anchorMax = new Vector2(1f, 1f);
        hRect.pivot = new Vector2(0.5f, 1f);
        hRect.anchoredPosition = Vector2.zero;
        hRect.sizeDelta = new Vector2(0f, 24f);
        headerObj.AddComponent<Image>().color = new Color(0.14f, 0.18f, 0.24f, 1f);

        TextMeshProUGUI judul = BuatTMP(headerObj.transform, "TAS MINERAL", 11.5f, FontStyles.Bold, new Color(1f, 0.86f, 0.40f, 1f));
        judul.alignment = TextAlignmentOptions.Center;

        GameObject listObj = BuatRect("ListContainer", panelTasMineral.transform);
        RectTransform lRect = listObj.GetComponent<RectTransform>();
        lRect.anchorMin = Vector2.zero;
        lRect.anchorMax = Vector2.one;
        lRect.offsetMin = new Vector2(12f, 6f);
        lRect.offsetMax = new Vector2(-10f, -26f);

        VerticalLayoutGroup vlg = listObj.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 3f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = true;

        teksEmas = BuatBarisMineral(listObj.transform);
        teksBesi = BuatBarisMineral(listObj.transform);
        teksBerlian = BuatBarisMineral(listObj.transform);

        RefreshUI();
        panelTasMineral.SetActive(false);
    }

    private TextMeshProUGUI BuatBarisMineral(Transform parent)
    {
        GameObject row = BuatRect("RowMineral", parent);
        TextMeshProUGUI tmp = BuatTMP(row.transform, "", 13f, FontStyles.Normal, Color.white);
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        return tmp;
    }

    private GameObject BuatRect(string nama, Transform parent)
    {
        GameObject go = new GameObject(nama, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private TextMeshProUGUI BuatTMP(Transform parent, string isi, float size, FontStyles style, Color warna)
    {
        GameObject go = BuatRect("TMP", parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = isi;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = warna;
        return t;
    }
}