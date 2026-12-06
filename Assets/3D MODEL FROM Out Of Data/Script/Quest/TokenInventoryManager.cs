using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using AnyRPG;

public class TokenInventoryManager : MonoBehaviour
{
    public static TokenInventoryManager Instance { get; private set; }

    [Serializable]
    public class SlotTokenData
    {
        public string resourceName;
        public string namaTampilan;
        public Sprite ikon;
        public bool sudahDimiliki;
    }

    [Header("Konfigurasi 3 Slot Token")]
    public List<SlotTokenData> daftarSlot = new List<SlotTokenData>
    {
        new SlotTokenData { resourceName = "TokenBibit", namaTampilan = "Bibit Pohon" },
        new SlotTokenData { resourceName = "TokenSurat", namaTampilan = "Surat Ijin Tambang" },
        new SlotTokenData { resourceName = "TokenFigur", namaTampilan = "Figur Anime" }
    };

    [Header("Tombol Buka/Tutup Panel")]
    public Key tombolToggleUI = Key.T;

    [Header("Pengaturan SFX Token")]
    [Tooltip("Opsional: otomatis mencari file 'Assets/Resources/TokenSFX' jika kosong")]
    public AudioClip sfxDapatToken;
    [Range(0f, 1f)] public float volumeSFX = 0.85f;

    private AudioSource audioSource;
    private Canvas rootCanvas;
    private RectTransform panelUtamaRect;
    private RectTransform kontainerSlot;
    private TextMeshProUGUI teksJudulCounter;
    private TextMeshProUGUI teksTombolCollapse;
    private bool sedangMinimize = false;

    private readonly List<Image> uiBackgroundSlot = new List<Image>();
    private readonly List<Outline> uiBorderSlot = new List<Outline>();
    private readonly List<Image> uiIkonSlot = new List<Image>();
    private readonly List<TextMeshProUGUI> uiLabelSlot = new List<TextMeshProUGUI>();
    private readonly List<TextMeshProUGUI> uiPlaceholderSlot = new List<TextMeshProUGUI>();

    // Komponen UI Kartu Popup Animasi
    private RectTransform kartuPopupRect;
    private CanvasGroup kartuPopupGroup;
    private Image kartuPopupIkon;
    private TextMeshProUGUI kartuPopupFallbackStar;
    private TextMeshProUGUI kartuPopupNama;

    // Menyimpan slot yang sedang dalam proses animasi terbang agar belum menyala sebelum kartu mendarat
    private readonly HashSet<int> slotSedangAnimasi = new HashSet<int>();
    private Coroutine animasiAktifCoroutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInisialisasi()
    {
        if (Instance == null)
        {
            GameObject go = new GameObject("TokenInventorySystem");
            go.AddComponent<TokenInventoryManager>();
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

        SiapkanAudio();
        BangunUIDariScript();
        RefreshSemuaUI();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (rootCanvas == null) return;

        bool diMainMenu = scene.name.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0;
        rootCanvas.gameObject.SetActive(!diMainMenu);

        if (diMainMenu)
        {
            ResetSemuaToken();
        }
        else
        {
            slotSedangAnimasi.Clear();
            if (kartuPopupRect != null) kartuPopupRect.gameObject.SetActive(false);
            RefreshSemuaUI();
        }
    }

    private void Update()
    {
        if (rootCanvas == null || !rootCanvas.gameObject.activeInHierarchy) return;

        if (Keyboard.current != null && tombolToggleUI != Key.None)
        {
            if (Keyboard.current[tombolToggleUI].wasPressedThisFrame)
            {
                ToggleMinimize();
            }
        }
    }

    // =========================================================================
    // API PUBLIK (Dipanggil dari Dunia 1, Dunia 2, Dunia 3, & Alam Baka)
    // =========================================================================

    public static void TambahToken(string resourceName, string namaTampilan = null, Sprite customIcon = null)
    {
        AutoInisialisasi();
        Instance.ProsesTambahToken(resourceName, namaTampilan, customIcon);
    }

    public static bool SudahPunyaToken(string resourceName)
    {
        if (Instance == null || string.IsNullOrEmpty(resourceName)) return false;
        string target = resourceName.Replace(" ", "");

        foreach (SlotTokenData slot in Instance.daftarSlot)
        {
            if (slot.sudahDimiliki && slot.resourceName.Replace(" ", "").Equals(target, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static int JumlahTokenTerkumpul()
    {
        if (Instance == null) return 0;
        int total = 0;
        foreach (SlotTokenData slot in Instance.daftarSlot)
        {
            if (slot.sudahDimiliki) total++;
        }
        return total;
    }

    public static bool SemuaTokenLengkap()
    {
        return JumlahTokenTerkumpul() >= 3;
    }

    public static void ResetSemuaToken()
    {
        if (Instance == null) return;
        Instance.slotSedangAnimasi.Clear();
        if (Instance.kartuPopupRect != null)
            Instance.kartuPopupRect.gameObject.SetActive(false);

        for (int i = 0; i < Instance.daftarSlot.Count; i++)
        {
            Instance.daftarSlot[i].sudahDimiliki = false;
            Instance.daftarSlot[i].ikon = null;
        }
        Instance.RefreshSemuaUI();
    }

    // =========================================================================
    // LOGIKA INTERNAL, AUDIO & PENCARIAN IKON ANYRPG
    // =========================================================================

    private void SiapkanAudio()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // 2D UI Sound

        if (sfxDapatToken == null)
            sfxDapatToken = Resources.Load<AudioClip>("TokenSFX");

        if (sfxDapatToken == null)
            sfxDapatToken = BuatSynthChimeBawaan();
    }

    // Membuat suara lonceng/chime RPG otomatis jika belum ada file audio di Resources/TokenSFX
    private AudioClip BuatSynthChimeBawaan()
    {
        int sampleRate = 44100;
        float durasi = 0.65f;
        int totalSamples = Mathf.RoundToInt(sampleRate * durasi);
        float[] samples = new float[totalSamples];

        // Nada arpeggio mayor cerah (C5 - E5 - G5 - C6)
        float[] freqs = { 523.25f, 659.25f, 783.99f, 1046.50f };
        float stepTime = 0.09f;

        for (int i = 0; i < totalSamples; i++)
        {
            float t = (float)i / sampleRate;
            float wave = 0f;

            for (int n = 0; n < freqs.Length; n++)
            {
                float noteStart = n * stepTime;
                if (t >= noteStart)
                {
                    float localT = t - noteStart;
                    float env = Mathf.Exp(-localT * 6.5f) * Mathf.Min(1f, localT * 80f);
                    wave += Mathf.Sin(2f * Mathf.PI * freqs[n] * localT) * env * 0.35f;
                }
            }
            samples[i] = Mathf.Clamp(wave, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("DefaultTokenChime", totalSamples, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void ProsesTambahToken(string resourceName, string namaTampilan, Sprite customIcon)
    {
        if (string.IsNullOrEmpty(resourceName)) return;

        string targetBersih = resourceName.Replace(" ", "");
        int indexTarget = -1;

        for (int i = 0; i < daftarSlot.Count; i++)
        {
            if (daftarSlot[i].resourceName.Replace(" ", "").Equals(targetBersih, StringComparison.OrdinalIgnoreCase))
            {
                indexTarget = i;
                break;
            }
        }

        if (indexTarget == -1)
        {
            for (int i = 0; i < daftarSlot.Count; i++)
            {
                if (!daftarSlot[i].sudahDimiliki)
                {
                    indexTarget = i;
                    daftarSlot[i].resourceName = resourceName;
                    break;
                }
            }
        }

        if (indexTarget == -1) return;

        SlotTokenData slot = daftarSlot[indexTarget];
        slot.sudahDimiliki = true;
        if (!string.IsNullOrEmpty(namaTampilan))
            slot.namaTampilan = namaTampilan;

        if (customIcon != null)
            slot.ikon = customIcon;
        else
            slot.ikon = CariIconDariAnyRPG(resourceName);

        if (sedangMinimize)
            ToggleMinimize();

        // Tandai slot sedang animasi supaya ikon di panel kiri baru muncul setelah kartu mendarat
        slotSedangAnimasi.Add(indexTarget);
        RefreshSemuaUI();

        if (animasiAktifCoroutine != null)
            StopCoroutine(animasiAktifCoroutine);

        animasiAktifCoroutine = StartCoroutine(AnimasiKartuPopupKeSlot(indexTarget, slot));

        Debug.Log($"[TokenInventory] BERHASIL! '{slot.namaTampilan}' ({resourceName}) masuk ke Slot {indexTarget + 1}/3.");
    }

    private Sprite CariIconDariAnyRPG(string resourceName)
    {
        if (string.IsNullOrEmpty(resourceName)) return null;
        string targetBersih = resourceName.Replace(" ", "");

        SystemGameManager gm = FindFirstObjectByType<SystemGameManager>();
        if (gm != null)
        {
            Type gmType = gm.GetType();
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            object dataFactory = gmType.GetProperty("SystemDataFactory", flags)?.GetValue(gm)
                ?? gmType.GetProperty("MySystemDataFactory", flags)?.GetValue(gm)
                ?? gmType.GetField("SystemDataFactory", flags)?.GetValue(gm);

            if (dataFactory != null)
            {
                foreach (MethodInfo m in dataFactory.GetType().GetMethods())
                {
                    if (m.Name == "GetResource" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
                    {
                        Item itemAsset = m.MakeGenericMethod(typeof(Item)).Invoke(dataFactory, new object[] { resourceName }) as Item;
                        if (itemAsset != null && itemAsset.Icon != null)
                            return itemAsset.Icon;
                    }
                }
            }
        }

        foreach (Item item in Resources.FindObjectsOfTypeAll<Item>())
        {
            if (item == null || item.Icon == null) continue;
            string rName = (item.ResourceName ?? item.name).Replace(" ", "");
            if (rName.Equals(targetBersih, StringComparison.OrdinalIgnoreCase))
                return item.Icon;
        }

        return null;
    }

    // =========================================================================
    // ANIMASI POPUP KARTU TOKEN -> TERBANG KE INVENTORY KIRI
    // =========================================================================

    private IEnumerator AnimasiKartuPopupKeSlot(int indexSlot, SlotTokenData data)
    {
        // Putar SFX
        if (audioSource != null && sfxDapatToken != null)
            audioSource.PlayOneShot(sfxDapatToken, volumeSFX);

        // Isi data visual kartu popup
        kartuPopupNama.text = data.namaTampilan;
        if (data.ikon != null)
        {
            kartuPopupIkon.sprite = data.ikon;
            kartuPopupIkon.enabled = true;
            kartuPopupFallbackStar.enabled = false;
        }
        else
        {
            kartuPopupIkon.enabled = false;
            kartuPopupFallbackStar.enabled = true;
        }

        kartuPopupRect.gameObject.SetActive(true);
        kartuPopupRect.SetAsLastSibling();

        // Posisi awal: tengah layar
        Vector3 posTengah = new Vector3(Screen.width * 0.5f, Screen.height * 0.53f, 0f);
        kartuPopupRect.position = posTengah;
        kartuPopupRect.localScale = Vector3.one * 0.25f;
        kartuPopupGroup.alpha = 0f;

        // FASE 1: Popup membesar di tengah layar (0.35 detik)
        float durasiMuncul = 0.35f;
        float t = 0f;
        while (t < durasiMuncul)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / durasiMuncul);
            // Efek overshoot ringan (memantul halus)
            float scale = p < 0.75f
                ? Mathf.Lerp(0.25f, 1.08f, p / 0.75f)
                : Mathf.Lerp(1.08f, 1.0f, (p - 0.75f) / 0.25f);

            kartuPopupRect.localScale = Vector3.one * scale;
            kartuPopupGroup.alpha = Mathf.Clamp01(p * 1.6f);
            yield return null;
        }
        kartuPopupRect.localScale = Vector3.one;
        kartuPopupGroup.alpha = 1f;

        // FASE 2: Tahan sebentar di tengah agar pemain melihat kartu token (0.95 detik)
        yield return new WaitForSecondsRealtime(0.95f);

        // Pastikan panel kiri terbuka dan layout sudah terhitung akurat
        if (sedangMinimize)
            ToggleMinimize();
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(panelUtamaRect);

        Vector3 posAwalTerbang = kartuPopupRect.position;
        Vector3 posTargetSlot = uiBackgroundSlot[indexSlot].rectTransform.position;

        // FASE 3: Terbang & mengecil menuju slot inventory kiri (0.55 detik)
        float durasiTerbang = 0.55f;
        t = 0f;
        while (t < durasiTerbang)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / durasiTerbang);
            float ease = p * p * (3f - 2f * p); // SmoothStep

            // Update posisi target jika layar berubah ukuran
            posTargetSlot = uiBackgroundSlot[indexSlot].rectTransform.position;

            kartuPopupRect.position = Vector3.Lerp(posAwalTerbang, posTargetSlot, ease);
            kartuPopupRect.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 0.24f, ease);
            kartuPopupGroup.alpha = p > 0.75f ? Mathf.Lerp(1f, 0f, (p - 0.75f) / 0.25f) : 1f;
            yield return null;
        }

        // FASE 4: Kartu mendarat -> sembunyikan kartu, nyalakan slot & animasi pop slot
        kartuPopupRect.gameObject.SetActive(false);
        slotSedangAnimasi.Remove(indexSlot);
        RefreshSemuaUI();
        yield return StartCoroutine(AnimasiPopSlot(indexSlot));

        animasiAktifCoroutine = null;
    }

    // =========================================================================
    // PEMBANGUNAN UI OTOMATIS DARI SCRIPT
    // =========================================================================

    private void BangunUIDariScript()
    {
        GameObject canvasObj = new GameObject("Canvas_TokenInventory");
        canvasObj.transform.SetParent(transform, false);

        rootCanvas = canvasObj.AddComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 100; // Di atas semua UI dialog & chat

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        // 1. Panel Inventory 3 Slot di Tengah-Kiri
        GameObject panelObj = BuatRect("Panel_Token3Slot", canvasObj.transform);
        panelUtamaRect = panelObj.GetComponent<RectTransform>();
        panelUtamaRect.anchorMin = new Vector2(0f, 0.5f);
        panelUtamaRect.anchorMax = new Vector2(0f, 0.5f);
        panelUtamaRect.pivot = new Vector2(0f, 0.5f);
        panelUtamaRect.anchoredPosition = new Vector2(18f, 65f);
        panelUtamaRect.sizeDelta = new Vector2(316f, 146f);

        Image panelBg = panelObj.AddComponent<Image>();
        panelBg.color = new Color(0.08f, 0.10f, 0.14f, 0.88f);

        Outline panelOutline = panelObj.AddComponent<Outline>();
        panelOutline.effectColor = new Color(0.85f, 0.70f, 0.30f, 0.85f);
        panelOutline.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject headerObj = BuatRect("Header", panelObj.transform);
        RectTransform headerRect = headerObj.GetComponent<RectTransform>();
        headerRect.anchorMin = new Vector2(0f, 1f);
        headerRect.anchorMax = new Vector2(1f, 1f);
        headerRect.pivot = new Vector2(0.5f, 1f);
        headerRect.anchoredPosition = Vector2.zero;
        headerRect.sizeDelta = new Vector2(0f, 32f);

        Image headerBg = headerObj.AddComponent<Image>();
        headerBg.color = new Color(0.14f, 0.17f, 0.23f, 0.95f);

        GameObject judulObj = BuatRect("Judul", headerObj.transform);
        RectTransform judulRect = judulObj.GetComponent<RectTransform>();
        judulRect.anchorMin = new Vector2(0f, 0f);
        judulRect.anchorMax = new Vector2(1f, 1f);
        judulRect.offsetMin = new Vector2(12f, 0f);
        judulRect.offsetMax = new Vector2(-42f, 0f);

        teksJudulCounter = judulObj.AddComponent<TextMeshProUGUI>();
        teksJudulCounter.text = "TAS TOKEN (0/3)";
        teksJudulCounter.fontSize = 14f;
        teksJudulCounter.fontStyle = FontStyles.Bold;
        teksJudulCounter.color = new Color(1f, 0.88f, 0.45f, 1f);
        teksJudulCounter.alignment = TextAlignmentOptions.MidlineLeft;

        GameObject btnObj = BuatRect("BtnToggle", headerObj.transform);
        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(1f, 0.5f);
        btnRect.anchorMax = new Vector2(1f, 0.5f);
        btnRect.pivot = new Vector2(1f, 0.5f);
        btnRect.anchoredPosition = new Vector2(-6f, 0f);
        btnRect.sizeDelta = new Vector2(30f, 22f);

        Image btnBg = btnObj.AddComponent<Image>();
        btnBg.color = new Color(0.24f, 0.28f, 0.36f, 1f);

        Button btn = btnObj.AddComponent<Button>();
        btn.onClick.AddListener(ToggleMinimize);

        GameObject btnTxtObj = BuatRect("LabelBtn", btnObj.transform);
        StretchPenuh(btnTxtObj.GetComponent<RectTransform>());
        teksTombolCollapse = btnTxtObj.AddComponent<TextMeshProUGUI>();
        teksTombolCollapse.text = "-";
        teksTombolCollapse.fontSize = 16f;
        teksTombolCollapse.fontStyle = FontStyles.Bold;
        teksTombolCollapse.color = Color.white;
        teksTombolCollapse.alignment = TextAlignmentOptions.Center;

        GameObject kontainerObj = BuatRect("KontainerSlot", panelObj.transform);
        kontainerSlot = kontainerObj.GetComponent<RectTransform>();
        kontainerSlot.anchorMin = new Vector2(0f, 0f);
        kontainerSlot.anchorMax = new Vector2(1f, 1f);
        kontainerSlot.offsetMin = new Vector2(10f, 8f);
        kontainerSlot.offsetMax = new Vector2(-10f, -36f);

        HorizontalLayoutGroup layout = kontainerObj.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;

        uiBackgroundSlot.Clear();
        uiBorderSlot.Clear();
        uiIkonSlot.Clear();
        uiLabelSlot.Clear();
        uiPlaceholderSlot.Clear();

        for (int i = 0; i < 3; i++)
        {
            BuatSatuSlotUI(kontainerObj.transform, i);
        }

        // 2. Kartu Popup Token di Tengah Layar (Tersembunyi di awal)
        BangunKartuPopupUI(canvasObj.transform);
    }

    private void BangunKartuPopupUI(Transform canvasTransform)
    {
        GameObject cardObj = BuatRect("KartuPopupToken", canvasTransform);
        kartuPopupRect = cardObj.GetComponent<RectTransform>();
        kartuPopupRect.anchorMin = new Vector2(0.5f, 0.5f);
        kartuPopupRect.anchorMax = new Vector2(0.5f, 0.5f);
        kartuPopupRect.pivot = new Vector2(0.5f, 0.5f);
        kartuPopupRect.sizeDelta = new Vector2(260f, 320f);

        kartuPopupGroup = cardObj.AddComponent<CanvasGroup>();
        kartuPopupGroup.blocksRaycasts = false;

        Image cardBg = cardObj.AddComponent<Image>();
        cardBg.color = new Color(0.09f, 0.13f, 0.19f, 0.98f);

        Outline cardOutline = cardObj.AddComponent<Outline>();
        cardOutline.effectColor = new Color(1f, 0.82f, 0.28f, 1f);
        cardOutline.effectDistance = new Vector2(3f, -3f);

        // Banner Atas Kartu
        GameObject topBanner = BuatRect("BannerAtas", cardObj.transform);
        RectTransform bannerRect = topBanner.GetComponent<RectTransform>();
        bannerRect.anchorMin = new Vector2(0f, 1f);
        bannerRect.anchorMax = new Vector2(1f, 1f);
        bannerRect.pivot = new Vector2(0.5f, 1f);
        bannerRect.anchoredPosition = Vector2.zero;
        bannerRect.sizeDelta = new Vector2(0f, 44f);

        Image bannerBg = topBanner.AddComponent<Image>();
        bannerBg.color = new Color(0.85f, 0.62f, 0.14f, 1f);

        GameObject titleObj = BuatRect("TeksHeaderKartu", topBanner.transform);
        StretchPenuh(titleObj.GetComponent<RectTransform>());
        TextMeshProUGUI titleTxt = titleObj.AddComponent<TextMeshProUGUI>();
        titleTxt.text = "TOKEN DIDAPAT!";
        titleTxt.fontSize = 18f;
        titleTxt.fontStyle = FontStyles.Bold;
        titleTxt.color = new Color(0.08f, 0.08f, 0.10f, 1f);
        titleTxt.alignment = TextAlignmentOptions.Center;

        // Bingkai Tengah Ikon
        GameObject frameObj = BuatRect("BingkaiIkon", cardObj.transform);
        RectTransform frameRect = frameObj.GetComponent<RectTransform>();
        frameRect.anchorMin = new Vector2(0.5f, 0.5f);
        frameRect.anchorMax = new Vector2(0.5f, 0.5f);
        frameRect.pivot = new Vector2(0.5f, 0.5f);
        frameRect.anchoredPosition = new Vector2(0f, 8f);
        frameRect.sizeDelta = new Vector2(150f, 150f);

        Image frameBg = frameObj.AddComponent<Image>();
        frameBg.color = new Color(0.14f, 0.20f, 0.28f, 1f);

        Outline frameOutline = frameObj.AddComponent<Outline>();
        frameOutline.effectColor = new Color(0.35f, 0.90f, 0.58f, 0.9f);
        frameOutline.effectDistance = new Vector2(2f, -2f);

        // Gambar Ikon Token Besar
        GameObject ikonObj = BuatRect("IkonKartu", frameObj.transform);
        RectTransform ikonRect = ikonObj.GetComponent<RectTransform>();
        ikonRect.anchorMin = new Vector2(0.5f, 0.5f);
        ikonRect.anchorMax = new Vector2(0.5f, 0.5f);
        ikonRect.pivot = new Vector2(0.5f, 0.5f);
        ikonRect.anchoredPosition = Vector2.zero;
        ikonRect.sizeDelta = new Vector2(124f, 124f);

        kartuPopupIkon = ikonObj.AddComponent<Image>();
        kartuPopupIkon.preserveAspect = true;

        // Bintang Fallback jika Sprite null
        GameObject starObj = BuatRect("StarFallback", frameObj.transform);
        StretchPenuh(starObj.GetComponent<RectTransform>());
        kartuPopupFallbackStar = starObj.AddComponent<TextMeshProUGUI>();
        kartuPopupFallbackStar.text = "★";
        kartuPopupFallbackStar.fontSize = 72f;
        kartuPopupFallbackStar.color = new Color(1f, 0.85f, 0.25f, 1f);
        kartuPopupFallbackStar.alignment = TextAlignmentOptions.Center;
        kartuPopupFallbackStar.enabled = false;

        // Nama Token di Bawah Kartu
        GameObject namaObj = BuatRect("NamaTokenKartu", cardObj.transform);
        RectTransform namaRect = namaObj.GetComponent<RectTransform>();
        namaRect.anchorMin = new Vector2(0f, 0f);
        namaRect.anchorMax = new Vector2(1f, 0f);
        namaRect.pivot = new Vector2(0.5f, 0f);
        namaRect.anchoredPosition = new Vector2(0f, 16f);
        namaRect.sizeDelta = new Vector2(-24f, 54f);

        kartuPopupNama = namaObj.AddComponent<TextMeshProUGUI>();
        kartuPopupNama.text = "Nama Token";
        kartuPopupNama.fontSize = 18f;
        kartuPopupNama.fontStyle = FontStyles.Bold;
        kartuPopupNama.color = Color.white;
        kartuPopupNama.alignment = TextAlignmentOptions.Center;
        kartuPopupNama.textWrappingMode = TextWrappingModes.Normal;

        cardObj.SetActive(false);
    }

    private void BuatSatuSlotUI(Transform parent, int index)
    {
        GameObject slotObj = BuatRect($"SlotToken_{index + 1}", parent);

        Image slotBg = slotObj.AddComponent<Image>();
        slotBg.color = new Color(0.13f, 0.15f, 0.20f, 0.95f);
        uiBackgroundSlot.Add(slotBg);

        Outline slotBorder = slotObj.AddComponent<Outline>();
        slotBorder.effectColor = new Color(0.35f, 0.38f, 0.45f, 0.8f);
        slotBorder.effectDistance = new Vector2(1.5f, -1.5f);
        uiBorderSlot.Add(slotBorder);

        GameObject ikonObj = BuatRect("Ikon", slotObj.transform);
        RectTransform ikonRect = ikonObj.GetComponent<RectTransform>();
        ikonRect.anchorMin = new Vector2(0.5f, 0.5f);
        ikonRect.anchorMax = new Vector2(0.5f, 0.5f);
        ikonRect.pivot = new Vector2(0.5f, 0.5f);
        ikonRect.anchoredPosition = new Vector2(0f, 10f);
        ikonRect.sizeDelta = new Vector2(54f, 54f);

        Image ikonImg = ikonObj.AddComponent<Image>();
        ikonImg.preserveAspect = true;
        ikonImg.enabled = false;
        uiIkonSlot.Add(ikonImg);

        GameObject phObj = BuatRect("Placeholder", slotObj.transform);
        RectTransform phRect = phObj.GetComponent<RectTransform>();
        phRect.anchorMin = new Vector2(0.5f, 0.5f);
        phRect.anchorMax = new Vector2(0.5f, 0.5f);
        phRect.pivot = new Vector2(0.5f, 0.5f);
        phRect.anchoredPosition = new Vector2(0f, 10f);
        phRect.sizeDelta = new Vector2(54f, 54f);

        TextMeshProUGUI phText = phObj.AddComponent<TextMeshProUGUI>();
        phText.text = $"#{index + 1}";
        phText.fontSize = 18f;
        phText.fontStyle = FontStyles.Bold;
        phText.color = new Color(1f, 1f, 1f, 0.22f);
        phText.alignment = TextAlignmentOptions.Center;
        uiPlaceholderSlot.Add(phText);

        GameObject lblObj = BuatRect("LabelNama", slotObj.transform);
        RectTransform lblRect = lblObj.GetComponent<RectTransform>();
        lblRect.anchorMin = new Vector2(0f, 0f);
        lblRect.anchorMax = new Vector2(1f, 0f);
        lblRect.pivot = new Vector2(0.5f, 0f);
        lblRect.anchoredPosition = new Vector2(0f, 4f);
        lblRect.sizeDelta = new Vector2(-6f, 24f);

        TextMeshProUGUI lblText = lblObj.AddComponent<TextMeshProUGUI>();
        lblText.text = "Kosong";
        lblText.fontSize = 11f;
        lblText.fontStyle = FontStyles.Bold;
        lblText.color = new Color(0.65f, 0.68f, 0.74f, 1f);
        lblText.alignment = TextAlignmentOptions.Center;
        lblText.textWrappingMode = TextWrappingModes.Normal;
        uiLabelSlot.Add(lblText);
    }

    private void RefreshSemuaUI()
    {
        if (teksJudulCounter == null) return;

        int terkumpul = JumlahTokenTerkumpul();
        teksJudulCounter.text = $"TAS TOKEN ({terkumpul}/3) [T]";

        for (int i = 0; i < 3; i++)
        {
            SlotTokenData data = daftarSlot[i];
            bool tampilkanTerisi = data.sudahDimiliki && !slotSedangAnimasi.Contains(i);

            if (tampilkanTerisi)
            {
                uiBackgroundSlot[i].color = new Color(0.14f, 0.26f, 0.20f, 0.98f);
                uiBorderSlot[i].effectColor = new Color(0.30f, 0.92f, 0.55f, 1f);
                uiLabelSlot[i].text = data.namaTampilan;
                uiLabelSlot[i].color = new Color(0.85f, 1f, 0.90f, 1f);

                if (data.ikon != null)
                {
                    uiIkonSlot[i].sprite = data.ikon;
                    uiIkonSlot[i].enabled = true;
                    uiPlaceholderSlot[i].enabled = false;
                }
                else
                {
                    uiIkonSlot[i].enabled = false;
                    uiPlaceholderSlot[i].enabled = true;
                    uiPlaceholderSlot[i].text = "★";
                    uiPlaceholderSlot[i].fontSize = 28f;
                    uiPlaceholderSlot[i].color = new Color(1f, 0.85f, 0.25f, 1f);
                }
            }
            else
            {
                uiBackgroundSlot[i].color = new Color(0.13f, 0.15f, 0.20f, 0.92f);
                uiBorderSlot[i].effectColor = new Color(0.35f, 0.38f, 0.45f, 0.75f);
                uiIkonSlot[i].enabled = false;
                uiPlaceholderSlot[i].enabled = true;
                uiPlaceholderSlot[i].text = $"#{i + 1}";
                uiPlaceholderSlot[i].fontSize = 18f;
                uiPlaceholderSlot[i].color = new Color(1f, 1f, 1f, 0.22f);
                uiLabelSlot[i].text = "Kosong";
                uiLabelSlot[i].color = new Color(0.60f, 0.64f, 0.70f, 1f);
            }
        }
    }

    private void ToggleMinimize()
    {
        sedangMinimize = !sedangMinimize;
        if (kontainerSlot != null)
            kontainerSlot.gameObject.SetActive(!sedangMinimize);

        if (panelUtamaRect != null)
            panelUtamaRect.sizeDelta = new Vector2(316f, sedangMinimize ? 32f : 146f);

        if (teksTombolCollapse != null)
            teksTombolCollapse.text = sedangMinimize ? "+" : "-";
    }

    private IEnumerator AnimasiPopSlot(int index)
    {
        if (index < 0 || index >= uiBackgroundSlot.Count) yield break;
        Transform t = uiBackgroundSlot[index].transform;
        t.localScale = Vector3.one * 1.24f;
        float waktu = 0f;
        while (waktu < 0.25f)
        {
            waktu += Time.unscaledDeltaTime;
            t.localScale = Vector3.Lerp(Vector3.one * 1.24f, Vector3.one, waktu / 0.25f);
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    private GameObject BuatRect(string nama, Transform parent)
    {
        GameObject go = new GameObject(nama, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private void StretchPenuh(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}