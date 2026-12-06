using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using AnyRPG;

public class AlamBakaKuratorController : MonoBehaviour
{
    [Header("1. Pengaturan Dunia 1 -> Dunia 2")]
    public string tokenWajibDunia1 = "TokenBibit";
    public string questDunia1 = "02_HutanKarhutla";
    public string questDunia2 = "03_WawancaraDinas";
    public string dialog1LaporD1 = "04_GoddessLaporD1";
    public string dialog2GotoD2 = "05_GoddessGotoD2";
    public GameObject portalDunia2;

    [Header("2. Pengaturan Dunia 2 -> Dunia 3")]
    public string tokenWajibDunia2 = "TokenSurat";
    public string questLlmDunia2 = "04_Narasumber";
    public string questDunia3 = "05_TambangEmas";
    public string dialog1LaporD2 = "06_GoddessLaporD2";
    public string dialog2GotoD3 = "07_GoddessGotoD3";
    [Tooltip("Nama objek Portal menuju Dunia 3 di scene AlamBaka")]
    public string namaObjekPortalDunia3 = "TambangD3StonePortal";
    public GameObject portalDunia3;

    [Header("3. Pengaturan Dunia 3 -> Ending (07_Ending)")]
    public string tokenWajibDunia3 = "TokenFigur";
    public string questGamerDunia3 = "06_Gamer";
    public string questEnding = "07_Ending";
    public string dialog1LaporD3 = "10_GoddessLaporD3";
    public string dialog2Menang = "11_GoddessMenang";
    [Tooltip("Masukkan gambar ending (Sprite) yang akan ditampilkan FULLSCREEN saat menang")]
    public Sprite gambarEndingFullscreen;
    [Tooltip("Opsional: Jika aset gambar masih bertipe Texture2D, tarik langsung ke sini")]
    public Texture2D textureEndingFullscreen;
    [Tooltip("Centang jika ingin menjaga rasio asli gambar; biarkan kosong untuk memenuhi seluruh layar")]
    public bool pertahankanAspekRasio = false;
    [Tooltip("Hapus centang jika di dalam gambar sudah terdapat tulisan THE END")]
    public bool tampilkanTeksTheEnd = true;

    [Header("4. Integrasi Kurator Website / API (Opsional)")]
    public bool gunakanVerifikasiWebsite = false;
    public string baseUrlBackend = "http://localhost:3000";
    public string endpointVerifikasiKurator = "/api/kurator/verifikasi-token";
    public string apiKeyKurator = "";

    [Header("5. Teks Notifikasi Layar")]
    [TextArea(2, 3)]
    public string pesanToken1Ditolak = "Kurator: Token Bibit belum ditemukan! Selesaikan misi Dunia 1 dulu.";
    [TextArea(2, 3)]
    public string pesanToken1Valid = "Kurator: Token Bibit valid! Bicara lagi dengan Goddess untuk membuka Portal Dunia 2.";
    [TextArea(2, 3)]
    public string pesanPortal2Terbuka = "Portal menuju Kantor Dinas (Dunia 2) telah terbuka!";
    [TextArea(2, 3)]
    public string pesanToken2Ditolak = "Kurator: Surat Ijin Tambang (TokenSurat) belum ditemukan! Selesaikan misi Dunia 2 dulu.";
    [TextArea(2, 3)]
    public string pesanToken2Valid = "Kurator: Surat Ijin Tambang valid! Bicara lagi dengan Goddess untuk membuka Portal Dunia 3.";
    [TextArea(2, 3)]
    public string pesanPortal3Terbuka = "Portal menuju Tambang Emas (Dunia 3) telah terbuka!";
    [TextArea(2, 3)]
    public string pesanToken3Ditolak = "Kurator: Token Figur belum ditemukan! Selesaikan misi Dunia 3 dulu.";
    [TextArea(2, 3)]
    public string pesanToken3Valid = "Kurator: Token Figur valid! Bicara lagi dengan Goddess untuk menyelesaikan perjalanan.";

    [Header("6. UI Opsional & Event")]
    public TMP_Text teksNotifikasiLayar;
    public UnityEvent onTokenDunia1Terverifikasi;
    public UnityEvent onTokenDunia2Terverifikasi;
    public UnityEvent onGameMenang;

    private SystemGameManager gameManager;
    private int faseAktif = 0; // 1 = D1->D2, 2 = D2->D3, 3 = D3->Ending
    private bool tahap1DialogSelesai = false;
    private bool tahap2TokenTerverifikasi = false;
    private bool tahap3Selesai = false;
    private bool sedangMemprosesAPI = false;
    private string pesanLayar = "";
    private float timerPesan = 0f;
    private float timerCek = 0f;

    // UI Layar Fullscreen THE END
    private GameObject endScreenObj;
    private Image fullscreenEndingImageComp;
    private CanvasGroup flashOverlayGroup;
    private CanvasGroup endContentGroup;

    [Serializable]
    private class KuratorVerifikasiRequest
    {
        public string walletAddress;
        public string tokenId;
        public string questId;
        public string timestamp;
    }

    [Serializable]
    private class KuratorVerifikasiResponse
    {
        public bool valid;
        public bool approved;
        public string message;
    }

    private void Awake()
    {
        if (portalDunia2 == null)
            portalDunia2 = CariObjekTermasukNonAktif("KantorD2StonePortal");
        if (portalDunia3 == null && !string.IsNullOrEmpty(namaObjekPortalDunia3))
            portalDunia3 = CariObjekTermasukNonAktif(namaObjekPortalDunia3);

        BangunUIEnding();
    }

    private void Start()
    {
        gameManager = FindFirstObjectByType<SystemGameManager>();

        if (portalDunia2 == null)
            portalDunia2 = CariObjekTermasukNonAktif("KantorD2StonePortal");
        if (portalDunia3 == null && !string.IsNullOrEmpty(namaObjekPortalDunia3))
            portalDunia3 = CariObjekTermasukNonAktif(namaObjekPortalDunia3);

        bool punyaToken1 = TokenInventoryManager.SudahPunyaToken(tokenWajibDunia1);
        bool punyaToken2 = TokenInventoryManager.SudahPunyaToken(tokenWajibDunia2);
        bool punyaToken3 = TokenInventoryManager.SudahPunyaToken(tokenWajibDunia3);

        bool d2SudahTerbuka = punyaToken2 || punyaToken3 || ApakahQuestSelesaiAtauDialog2Selesai(questDunia2, dialog2GotoD2);
        bool d3SudahTerbuka = punyaToken3 || ApakahQuestSelesaiAtauDialog2Selesai(questDunia3, dialog2GotoD3);

        SetStatusPortal(portalDunia2, d2SudahTerbuka);
        SetStatusPortal(portalDunia3, d3SudahTerbuka);

        StartCoroutine(InisialisasiAlamBaka(punyaToken1, punyaToken2, punyaToken3));
    }

    private GameObject CariObjekTermasukNonAktif(string namaObjek)
    {
        if (string.IsNullOrEmpty(namaObjek)) return null;
        Scene sceneAktif = SceneManager.GetActiveScene();
        foreach (GameObject root in sceneAktif.GetRootGameObjects())
        {
            if (root.name.Equals(namaObjek, StringComparison.OrdinalIgnoreCase))
                return root;

            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Equals(namaObjek, StringComparison.OrdinalIgnoreCase))
                    return t.gameObject;
            }
        }
        return null;
    }

    private IEnumerator InisialisasiAlamBaka(bool punyaToken1, bool punyaToken2, bool punyaToken3)
    {
        // =====================================================================
        // FASE 3: KEMBALI DARI DUNIA 3 MEMBAWA TOKENFIGUR -> QUEST 07_ENDING
        // =====================================================================
        if (punyaToken3 || ApakahQuestPernahDiambil(questEnding) || ApakahQuestSelesaiAtauDialog2Selesai(questGamerDunia3, ""))
        {
            faseAktif = 3;
            tahap1DialogSelesai = false;
            tahap2TokenTerverifikasi = false;
            tahap3Selesai = false;

            for (int percobaan = 0; percobaan < 8; percobaan++)
            {
                yield return new WaitForSeconds(0.45f);

                SetStatusPortal(portalDunia2, true);
                SetStatusPortal(portalDunia3, true);

                if (ApakahQuestPernahDiambil(questDunia1)) SelesaikanDanTurnInQuest(questDunia1);
                if (ApakahQuestPernahDiambil(questDunia2)) SelesaikanDanTurnInQuest(questDunia2);
                if (ApakahQuestPernahDiambil(questLlmDunia2)) SelesaikanDanTurnInQuest(questLlmDunia2);
                if (ApakahQuestPernahDiambil(questDunia3)) SelesaikanDanTurnInQuest(questDunia3);

                // Jangan turn-in 06_Gamer sebelum 10_GoddessLaporD3 dibaca agar prerequisite dialog tetap terpenuhi
                if (!ApakahQuestPernahDiambil(questEnding))
                    AktifkanQuestBerikutnya(questEnding);

                DaftarkanDialogKeGoddess(dialog1LaporD3);
                DaftarkanDialogKeGoddess(dialog2Menang);

                if (punyaToken3 && ApakahQuestSelesaiAtauDialog2Selesai(questEnding, dialog2Menang))
                {
                    tahap1DialogSelesai = true;
                    tahap2TokenTerverifikasi = true;
                    TampilkanEndingFullscreenSekarang();
                    yield break;
                }

                if (percobaan == 1)
                    TampilkanPesan("Klik Goddess untuk melaporkan misi Dunia 3!", 7f);
            }
            yield break;
        }

        // =====================================================================
        // FASE 2: KEMBALI DARI DUNIA 2 MEMBAWA TOKENSURAT -> VALIDASI MENUJU D3
        // =====================================================================
        if (punyaToken2 || ApakahQuestPernahDiambil(questDunia3))
        {
            faseAktif = 2;
            tahap1DialogSelesai = false;
            tahap2TokenTerverifikasi = false;
            tahap3Selesai = false;

            for (int percobaan = 0; percobaan < 8; percobaan++)
            {
                yield return new WaitForSeconds(0.45f);

                SetStatusPortal(portalDunia2, true);
                if (ApakahQuestPernahDiambil(questDunia1)) SelesaikanDanTurnInQuest(questDunia1);
                if (ApakahQuestPernahDiambil(questDunia2)) SelesaikanDanTurnInQuest(questDunia2);
                if (ApakahQuestPernahDiambil(questLlmDunia2)) SelesaikanDanTurnInQuest(questLlmDunia2);

                if (!ApakahQuestPernahDiambil(questDunia3))
                    AktifkanQuestBerikutnya(questDunia3);

                DaftarkanDialogKeGoddess(dialog1LaporD2);
                DaftarkanDialogKeGoddess(dialog2GotoD3);

                if (punyaToken2 && ApakahQuestSelesaiAtauDialog2Selesai(questDunia3, dialog2GotoD3))
                {
                    tahap1DialogSelesai = true;
                    tahap2TokenTerverifikasi = true;
                    BukaPortalDunia3Sekarang();
                    yield break;
                }

                if (percobaan == 1)
                    TampilkanPesan("Klik Goddess untuk melaporkan misi Dunia 2!", 7f);
            }
            yield break;
        }

        // =====================================================================
        // FASE 1: KEMBALI DARI DUNIA 1 MEMBAWA TOKENBIBIT -> VALIDASI MENUJU D2
        // =====================================================================
        faseAktif = 1;
        for (int percobaan = 0; percobaan < 8; percobaan++)
        {
            yield return new WaitForSeconds(0.5f);

            if (!punyaToken1 && !ApakahQuestPernahDiambil(questDunia2))
                continue;

            if (ApakahQuestPernahDiambil(questDunia1))
                SelesaikanDanTurnInQuest(questDunia1);

            if (!ApakahQuestPernahDiambil(questDunia2))
                AktifkanQuestBerikutnya(questDunia2);

            DaftarkanDialogKeGoddess(dialog1LaporD1);
            DaftarkanDialogKeGoddess(dialog2GotoD2);

            if (punyaToken1 && ApakahQuestSelesaiAtauDialog2Selesai(questDunia2, dialog2GotoD2))
            {
                tahap1DialogSelesai = true;
                tahap2TokenTerverifikasi = true;
                BukaPortalDunia2Sekarang();
                yield break;
            }

            if (percobaan == 1)
                TampilkanPesan("Klik Goddess untuk melaporkan misi Dunia 1!", 7f);
        }
    }

    private void Update()
    {
        if (timerPesan > 0f)
        {
            timerPesan -= Time.deltaTime;
            if (timerPesan <= 0f)
            {
                pesanLayar = "";
                if (teksNotifikasiLayar != null) teksNotifikasiLayar.text = "";
            }
        }

        if (sedangMemprosesAPI || tahap3Selesai || faseAktif == 0) return;

        timerCek -= Time.deltaTime;
        if (timerCek > 0f) return;
        timerCek = 0.25f;

        if (faseAktif == 1)
        {
            PantauFase(questDunia2, dialog1LaporD1, dialog2GotoD2, tokenWajibDunia1, questDunia1, pesanToken1Ditolak, pesanToken1Valid, 1);
        }
        else if (faseAktif == 2)
        {
            PantauFase(questDunia3, dialog1LaporD2, dialog2GotoD3, tokenWajibDunia2, questLlmDunia2, pesanToken2Ditolak, pesanToken2Valid, 2);
        }
        else if (faseAktif == 3)
        {
            PantauFase(questEnding, dialog1LaporD3, dialog2Menang, tokenWajibDunia3, questGamerDunia3, pesanToken3Ditolak, pesanToken3Valid, 3);
        }
    }

    private void PantauFase(string namaQuest, string dlg1, string dlg2, string wajibToken, string questAsal, string msgTolak, string msgValid, int nomorFase)
    {
        bool questCompleteUI = CekTeksCompleteDiUI(namaQuest);
        bool dialog1Ok = ApakahDialogSudahDibaca(dlg1) || CekObjectiveKeSelesai(namaQuest, 0);
        bool dialog2Ok = ApakahDialogSudahDibaca(dlg2) || CekObjectiveKeSelesai(namaQuest, 1) || ApakahQuestSelesaiAtauDialog2Selesai(namaQuest, dlg2) || questCompleteUI;

        if (!tahap1DialogSelesai && (dialog1Ok || dialog2Ok))
        {
            tahap1DialogSelesai = true;
            Debug.Log($"[Kurator Fase {nomorFase}] Dialog 1 ({dlg1}) selesai. Mengecek token '{wajibToken}'...");
            JalankanCekTokenKurator(wajibToken, questAsal, dlg2, msgTolak, msgValid, dialog2Ok, nomorFase);
            return;
        }

        if (tahap2TokenTerverifikasi && !tahap3Selesai && dialog2Ok)
        {
            JalankanAksiAkhirFase(nomorFase);
        }
    }

    private void JalankanAksiAkhirFase(int nomorFase)
    {
        if (nomorFase == 1)
            BukaPortalDunia2Sekarang();
        else if (nomorFase == 2)
            BukaPortalDunia3Sekarang();
        else if (nomorFase == 3)
            TampilkanEndingFullscreenSekarang();
    }

    private void JalankanCekTokenKurator(string wajibToken, string questAsal, string dlg2, string msgTolak, string msgValid, bool dialog2SudahSelesai, int nomorFase)
    {
        if (!TokenInventoryManager.SudahPunyaToken(wajibToken))
        {
            tahap1DialogSelesai = false;
            TampilkanPesan(msgTolak, 7f);
            Debug.LogWarning($"[Kurator] Cek Token GAGAL: '{wajibToken}' belum dimiliki pemain.");
            return;
        }

        if (gunakanVerifikasiWebsite && !string.IsNullOrEmpty(endpointVerifikasiKurator))
        {
            StartCoroutine(VerifikasiKeWebsiteKurator(wajibToken, questAsal, dlg2, msgTolak, msgValid, dialog2SudahSelesai, nomorFase));
        }
        else
        {
            LolosCekToken(dlg2, msgValid, dialog2SudahSelesai, nomorFase);
        }
    }

    private IEnumerator VerifikasiKeWebsiteKurator(string tokenId, string questAsal, string dlg2, string msgTolak, string msgValid, bool dialog2SudahSelesai, int nomorFase)
    {
        sedangMemprosesAPI = true;
        TampilkanPesan($"Kurator sedang memeriksa {tokenId} di server...", 10f);

        string url = endpointVerifikasiKurator.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? endpointVerifikasiKurator
            : baseUrlBackend.TrimEnd('/') + endpointVerifikasiKurator;

        KuratorVerifikasiRequest payload = new KuratorVerifikasiRequest
        {
            walletAddress = PlayerPrefs.GetString("WalletAddress", "LOCAL_PLAYER"),
            tokenId = tokenId,
            questId = questAsal,
            timestamp = DateTime.UtcNow.ToString("o")
        };

        byte[] bodyRaw = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));

        using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            if (!string.IsNullOrEmpty(apiKeyKurator))
                req.SetRequestHeader("Authorization", "Bearer " + apiKeyKurator);

            req.timeout = 10;
            yield return req.SendWebRequest();
            sedangMemprosesAPI = false;

            if (req.result == UnityWebRequest.Result.Success)
            {
                KuratorVerifikasiResponse res = null;
                try { res = JsonUtility.FromJson<KuratorVerifikasiResponse>(req.downloadHandler.text); } catch { }

                if (res != null && (res.valid || res.approved))
                    LolosCekToken(dlg2, !string.IsNullOrEmpty(res.message) ? res.message : msgValid, dialog2SudahSelesai, nomorFase);
                else
                {
                    tahap1DialogSelesai = false;
                    TampilkanPesan((res != null && !string.IsNullOrEmpty(res.message)) ? res.message : msgTolak, 6f);
                }
            }
            else
            {
                tahap1DialogSelesai = false;
                TampilkanPesan("Gagal terhubung ke server Kurator Website.", 6f);
            }
        }
    }

    private void LolosCekToken(string dlg2, string pesanSukses, bool dialog2SudahSelesai, int nomorFase)
    {
        tahap2TokenTerverifikasi = true;

        if (nomorFase == 3 && ApakahQuestPernahDiambil(questGamerDunia3))
            SelesaikanDanTurnInQuest(questGamerDunia3);

        DaftarkanDialogKeGoddess(dlg2);

        if (dialog2SudahSelesai)
        {
            JalankanAksiAkhirFase(nomorFase);
        }
        else
        {
            TampilkanPesan(pesanSukses, 7f);
            Debug.Log($"[Kurator] Cek Token LOLOS! Menunggu Dialog 2 ({dlg2}).");
        }
    }

    private void BukaPortalDunia2Sekarang()
    {
        if (tahap3Selesai) return;
        tahap3Selesai = true;

        if (portalDunia2 == null)
            portalDunia2 = CariObjekTermasukNonAktif("KantorD2StonePortal");

        SetStatusPortal(portalDunia2, true);
        TampilkanPesan(pesanPortal2Terbuka, 7f);
        onTokenDunia1Terverifikasi?.Invoke();
        Debug.Log("[Kurator] SUKSES! KantorD2StonePortal sekarang AKTIF dan MENYALA!");
    }

    private void BukaPortalDunia3Sekarang()
    {
        if (tahap3Selesai) return;
        tahap3Selesai = true;

        if (portalDunia3 == null && !string.IsNullOrEmpty(namaObjekPortalDunia3))
            portalDunia3 = CariObjekTermasukNonAktif(namaObjekPortalDunia3);

        SetStatusPortal(portalDunia3, true);
        TampilkanPesan(pesanPortal3Terbuka, 7f);
        onTokenDunia2Terverifikasi?.Invoke();
        Debug.Log("[Kurator] SUKSES! Portal Dunia 3 sekarang AKTIF dan MENYALA!");
    }

    private void TampilkanEndingFullscreenSekarang()
    {
        if (tahap3Selesai) return;
        tahap3Selesai = true;

        if (ApakahQuestPernahDiambil(questEnding))
            SelesaikanDanTurnInQuest(questEnding);

        TerapkanSpriteGambarFullscreen();
        StartCoroutine(TampilkanFlashscreenDanTheEnd());
        Debug.Log("[Kurator] SUKSES! Ending Gambar Fullscreen + THE END aktif!");
    }

    // =========================================================================
    // UI ENDING FULLSCREEN + FLASHSCREEN + QUIT
    // =========================================================================
    private void TerapkanSpriteGambarFullscreen()
    {
        if (fullscreenEndingImageComp == null) return;

        Sprite spriteFinal = gambarEndingFullscreen;
        if (spriteFinal == null && textureEndingFullscreen != null)
        {
            spriteFinal = Sprite.Create(
                textureEndingFullscreen,
                new Rect(0f, 0f, textureEndingFullscreen.width, textureEndingFullscreen.height),
                new Vector2(0.5f, 0.5f));
        }

        if (spriteFinal != null)
        {
            fullscreenEndingImageComp.sprite = spriteFinal;
            fullscreenEndingImageComp.color = Color.white;
            fullscreenEndingImageComp.preserveAspect = pertahankanAspekRasio;
            fullscreenEndingImageComp.gameObject.SetActive(true);
        }
        else
        {
            fullscreenEndingImageComp.gameObject.SetActive(false);
        }
    }

    private IEnumerator TampilkanFlashscreenDanTheEnd()
    {
        onGameMenang?.Invoke();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        endScreenObj.SetActive(true);
        flashOverlayGroup.alpha = 1f;
        endContentGroup.alpha = 0f;

        yield return new WaitForSeconds(0.18f);

        float durasi = 1.0f;
        float t = 0f;
        while (t < durasi)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / durasi);
            flashOverlayGroup.alpha = 1f - p;
            endContentGroup.alpha = p;
            yield return null;
        }

        flashOverlayGroup.alpha = 0f;
        flashOverlayGroup.blocksRaycasts = false;
        endContentGroup.alpha = 1f;
        endContentGroup.interactable = true;
        endContentGroup.blocksRaycasts = true;
    }

    public void KeluarDariGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void BangunUIEnding()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        GameObject canvasObj = new GameObject("AlamBaka_EndingFullscreen_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        endScreenObj = BuatRect("Panel_VictoryTheEnd", canvasObj.transform);
        RectTransform ert = endScreenObj.GetComponent<RectTransform>();
        ert.anchorMin = Vector2.zero;
        ert.anchorMax = Vector2.one;
        ert.offsetMin = Vector2.zero;
        ert.offsetMax = Vector2.zero;

        GameObject endContentObj = BuatRect("EndContent", endScreenObj.transform);
        RectTransform ecrt = endContentObj.GetComponent<RectTransform>();
        ecrt.anchorMin = Vector2.zero;
        ecrt.anchorMax = Vector2.one;
        ecrt.offsetMin = Vector2.zero;
        ecrt.offsetMax = Vector2.zero;
        endContentObj.AddComponent<Image>().color = Color.black;
        endContentGroup = endContentObj.AddComponent<CanvasGroup>();
        endContentGroup.alpha = 0f;

        GameObject fsImgObj = BuatRect("Fullscreen_EndingImage", endContentObj.transform);
        RectTransform fsRt = fsImgObj.GetComponent<RectTransform>();
        fsRt.anchorMin = Vector2.zero;
        fsRt.anchorMax = Vector2.one;
        fsRt.offsetMin = Vector2.zero;
        fsRt.offsetMax = Vector2.zero;
        fullscreenEndingImageComp = fsImgObj.AddComponent<Image>();
        fullscreenEndingImageComp.raycastTarget = false;
        TerapkanSpriteGambarFullscreen();

        if (tampilkanTeksTheEnd)
        {
            GameObject titleObj = BuatRect("Title_TheEnd", endContentObj.transform);
            RectTransform trt = titleObj.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 1f);
            trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -48f);
            trt.sizeDelta = new Vector2(960f, 120f);

            TextMeshProUGUI titleTmp = BuatTMP(titleObj.transform, "THE END", 88f, FontStyles.Bold, new Color(1f, 0.88f, 0.35f, 1f));
            titleTmp.alignment = TextAlignmentOptions.Center;
            titleTmp.outlineWidth = 0.25f;
            titleTmp.outlineColor = Color.black;
        }

        GameObject quitBtnObj = BuatRect("Btn_QuitGame", endContentObj.transform);
        Image qImg = quitBtnObj.AddComponent<Image>();
        qImg.color = new Color(0.75f, 0.16f, 0.16f, 0.95f);
        Outline qOut = quitBtnObj.AddComponent<Outline>();
        qOut.effectColor = Color.black;
        qOut.effectDistance = new Vector2(2f, -2f);

        RectTransform qrt = quitBtnObj.GetComponent<RectTransform>();
        qrt.anchorMin = new Vector2(0.5f, 0f);
        qrt.anchorMax = new Vector2(0.5f, 0f);
        qrt.pivot = new Vector2(0.5f, 0f);
        qrt.anchoredPosition = new Vector2(0f, 44f);
        qrt.sizeDelta = new Vector2(260f, 54f);

        Button qBtn = quitBtnObj.AddComponent<Button>();
        qBtn.targetGraphic = qImg;
        qBtn.onClick.AddListener(KeluarDariGame);

        TextMeshProUGUI qTxt = BuatTMP(quitBtnObj.transform, "QUIT", 22f, FontStyles.Bold, Color.white);
        qTxt.alignment = TextAlignmentOptions.Center;

        GameObject flashObj = BuatRect("Flashscreen_Overlay", endScreenObj.transform);
        RectTransform frt = flashObj.GetComponent<RectTransform>();
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = Vector2.zero;
        frt.offsetMax = Vector2.zero;
        flashObj.AddComponent<Image>().color = new Color(1f, 0.98f, 0.90f, 1f);
        flashOverlayGroup = flashObj.AddComponent<CanvasGroup>();
        flashOverlayGroup.alpha = 0f;

        endScreenObj.SetActive(false);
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

    // --- Helper Portal & Deteksi Chat UI ---

    private bool CekTeksCompleteDiUI(string namaQuest)
    {
        if (string.IsNullOrEmpty(namaQuest)) return false;
        foreach (TMP_Text tmp in FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (tmp == null || string.IsNullOrEmpty(tmp.text)) continue;
            if (tmp.text.IndexOf(namaQuest + " Complete", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }

    private void SetStatusPortal(GameObject portalObj, bool nyala)
    {
        if (portalObj == null) return;

        if (!portalObj.activeSelf)
            portalObj.SetActive(true);

        foreach (Collider col in portalObj.GetComponentsInChildren<Collider>(true))
            col.enabled = nyala;
        foreach (Renderer rend in portalObj.GetComponentsInChildren<Renderer>(true))
            rend.enabled = nyala;
        foreach (Light l in portalObj.GetComponentsInChildren<Light>(true))
            l.enabled = nyala;
        foreach (ParticleSystem ps in portalObj.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (nyala) ps.Play(true);
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void TampilkanPesan(string teks, float durasi)
    {
        pesanLayar = teks;
        timerPesan = durasi;
        if (teksNotifikasiLayar != null) teksNotifikasiLayar.text = teks;
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(pesanLayar)) return;
        GUIStyle boxStyle = new GUIStyle(GUI.skin.box) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        GUI.Box(new Rect((Screen.width - 740f) * 0.5f, 18f, 740f, 44f), pesanLayar, boxStyle);
    }

    // --- Pemeriksaan Langsung ke DataFactory & Dialog/Quest AnyRPG ---

    private T AmbilResourceAnyRPG<T>(string resourceName) where T : UnityEngine.Object
    {
        if (string.IsNullOrEmpty(resourceName)) return null;
        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();
        if (gameManager == null) return null;

        object dataFactory = AmbilMember(gameManager, "SystemDataFactory");
        if (dataFactory == null) return null;

        foreach (MethodInfo m in dataFactory.GetType().GetMethods())
        {
            if (m.Name == "GetResource" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
            {
                return m.MakeGenericMethod(typeof(T)).Invoke(dataFactory, new object[] { resourceName }) as T;
            }
        }
        return null;
    }

    private bool ApakahDialogSudahDibaca(string dialogName)
    {
        Dialog dlg = AmbilResourceAnyRPG<Dialog>(dialogName);
        if (dlg == null) return false;

        if (AmbilMember(dlg, "TurnedIn") is bool t && t) return true;
        if (AmbilMember(dlg, "IsComplete") is bool c && c) return true;

        foreach (object target in AmbilSemuaManagerPemain())
        {
            object dlgMgr = AmbilMember(target, "CharacterDialogManager");
            if (dlgMgr == null) continue;

            MethodInfo hasTurnedIn = dlgMgr.GetType().GetMethod("HasTurnedInDialog", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (hasTurnedIn != null && hasTurnedIn.GetParameters().Length == 1)
            {
                object res = hasTurnedIn.Invoke(dlgMgr, new object[] { dlg });
                if (res is bool b && b) return true;
            }
        }
        return false;
    }

    private bool ApakahQuestPernahDiambil(string questName)
    {
        Quest q = AmbilResourceAnyRPG<Quest>(questName);
        if (q != null)
        {
            if (AmbilMember(q, "TurnedIn") is bool t && t) return true;
            if (AmbilMember(q, "IsComplete") is bool c && c) return true;
        }

        foreach (object ql in AmbilSemuaQuestLogPemain())
        {
            if (CariQuestDiQuestLog(ql, questName) != null) return true;
        }
        return false;
    }

    private bool ApakahQuestSelesaiAtauDialog2Selesai(string targetQuest, string targetDlg2)
    {
        if (!string.IsNullOrEmpty(targetDlg2) && ApakahDialogSudahDibaca(targetDlg2)) return true;

        Quest q = AmbilResourceAnyRPG<Quest>(targetQuest);
        if (q != null)
        {
            if (AmbilMember(q, "IsComplete") is bool c && c) return true;
            if (AmbilMember(q, "TurnedIn") is bool t && t) return true;
        }

        foreach (object ql in AmbilSemuaQuestLogPemain())
        {
            foreach (string methodName in new[] { "HasQuestBeenCompleted", "HasQuestBeenTurnedIn" })
            {
                MethodInfo m = ql.GetType().GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (m != null && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string))
                {
                    if (m.Invoke(ql, new object[] { targetQuest }) is bool b && b) return true;
                }
            }

            Quest qLog = CariQuestDiQuestLog(ql, targetQuest);
            if (qLog != null)
            {
                if (AmbilMember(qLog, "IsComplete") is bool c2 && c2) return true;
                if (AmbilMember(qLog, "TurnedIn") is bool t2 && t2) return true;
            }
        }
        return false;
    }

    private bool CekObjectiveKeSelesai(string questName, int objectiveIndex)
    {
        Quest qAsset = AmbilResourceAnyRPG<Quest>(questName);
        if (CekObjectivePadaInstanceQuest(qAsset, objectiveIndex)) return true;

        foreach (object ql in AmbilSemuaQuestLogPemain())
        {
            Quest qLog = CariQuestDiQuestLog(ql, questName);
            if (CekObjectivePadaInstanceQuest(qLog, objectiveIndex)) return true;
        }
        return false;
    }

    private bool CekObjectivePadaInstanceQuest(Quest q, int objectiveIndex)
    {
        if (q == null) return false;
        List<object> objs = AmbilDaftarObjective(q);
        if (objectiveIndex < 0 || objectiveIndex >= objs.Count) return false;

        object obj = objs[objectiveIndex];
        if (AmbilMember(obj, "IsComplete") is bool b && b) return true;

        if (AmbilMember(obj, "CurrentAmount") is int cur && AmbilMember(obj, "Amount") is int amt && amt > 0 && cur >= amt)
            return true;

        return false;
    }

    private void DaftarkanDialogKeGoddess(string dialogName)
    {
        Dialog targetDialog = AmbilResourceAnyRPG<Dialog>(dialogName);
        if (targetDialog == null) return;

        foreach (DialogInteractable di in FindObjectsByType<DialogInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (di == null) continue;
            IList listDialog = (AmbilMember(di, "DialogList") ?? AmbilMember(di, "Dialogs")) as IList;
            if (listDialog != null && !listDialog.Contains(targetDialog))
                listDialog.Add(targetDialog);

            PanggilMethodDinamis(di, "HandlePrerequisiteUpdates", null, null, 0, true);

            Interactable parentInteractable = di.GetComponentInParent<Interactable>();
            if (parentInteractable != null)
                PanggilMethodDinamis(parentInteractable, "HandlePrerequisiteUpdates", null, null, 0, true);
        }
    }

    private UnitController AmbilPlayerUnitController()
    {
        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();
        if (gameManager != null)
        {
            foreach (string pmName in new[] { "PlayerManagerClient", "PlayerManager" })
            {
                object pm = AmbilMember(gameManager, pmName);
                if (pm == null) continue;
                UnitController uc = (AmbilMember(pm, "UnitController") ?? AmbilMember(pm, "ActiveUnitController")) as UnitController;
                if (uc != null) return uc;
            }
        }
        foreach (UnitController uc in FindObjectsByType<UnitController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (uc == null) continue;
            object mode = AmbilMember(uc, "UnitControllerMode");
            if ((mode != null && mode.ToString() == "Player") || uc.CompareTag("Player"))
                return uc;
        }
        return null;
    }

    private List<object> AmbilSemuaManagerPemain()
    {
        List<object> hasil = new List<object>();
        void Tambah(object k) { if (k != null && !hasil.Contains(k)) hasil.Add(k); }

        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();
        UnitController player = AmbilPlayerUnitController();
        if (player != null)
        {
            Tambah(player);
            Tambah(AmbilMember(player, "BaseCharacter"));
        }
        if (gameManager != null)
        {
            foreach (string pmName in new[] { "PlayerManagerClient", "PlayerManager" })
            {
                object pm = AmbilMember(gameManager, pmName);
                if (pm == null) continue;
                Tambah(pm);
                Tambah(AmbilMember(pm, "MyCharacter"));
                Tambah(AmbilMember(pm, "ActiveCharacter"));
            }
            Tambah(gameManager);
        }
        return hasil;
    }

    private List<object> AmbilSemuaQuestLogPemain()
    {
        List<object> hasil = new List<object>();
        void Tambah(object k) { if (k != null && !hasil.Contains(k)) hasil.Add(k); }

        foreach (object mgr in AmbilSemuaManagerPemain())
        {
            Tambah(AmbilMember(mgr, "CharacterQuestLog"));
            Tambah(AmbilMember(mgr, "MyCharacterQuestLog"));
            Tambah(AmbilMember(mgr, "QuestLog"));
        }
        return hasil;
    }

    private void SelesaikanDanTurnInQuest(string questName)
    {
        if (string.IsNullOrEmpty(questName)) return;
        UnitController player = AmbilPlayerUnitController();
        object baseChar = player != null ? AmbilMember(player, "BaseCharacter") : null;
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        foreach (object questLog in AmbilSemuaQuestLogPemain())
        {
            Quest quest = CariQuestDiQuestLog(questLog, questName);
            if (quest == null) continue;

            foreach (object obj in AmbilDaftarObjective(quest))
            {
                int amt = (AmbilMember(obj, "Amount") is int a && a > 0) ? a : 1;
                PanggilMethodDinamis(obj, "SetCurrentAmount", baseChar, player, amt, true);
                PanggilMethodDinamis(obj, "Complete", baseChar, player, amt, true);
                PropertyInfo cp = obj.GetType().GetProperty("CurrentAmount", flags);
                if (cp != null && cp.CanWrite) cp.SetValue(obj, amt);
            }
            PanggilMethodDinamis(questLog, "CheckQuestCompletion", baseChar, player, 1, true);

            foreach (MethodInfo m in questLog.GetType().GetMethods(flags))
            {
                if (m.Name != "TurnInQuest") continue;
                ParameterInfo[] p = m.GetParameters();
                if (p.Length == 1 && p[0].ParameterType.IsAssignableFrom(typeof(Quest))) { m.Invoke(questLog, new object[] { quest }); break; }
                if (p.Length == 2 && p[0].ParameterType.IsAssignableFrom(typeof(Quest)) && p[1].ParameterType == typeof(bool)) { m.Invoke(questLog, new object[] { quest, true }); break; }
            }
        }
    }

    private void AktifkanQuestBerikutnya(string questName)
    {
        Quest targetQuest = AmbilResourceAnyRPG<Quest>(questName);
        if (targetQuest == null) return;

        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (object questLog in AmbilSemuaQuestLogPemain())
        {
            if (CariQuestDiQuestLog(questLog, questName) != null) return;
            foreach (MethodInfo m in questLog.GetType().GetMethods(flags))
            {
                if (m.Name != "AcceptQuest") continue;
                ParameterInfo[] p = m.GetParameters();
                if (p.Length == 1 && p[0].ParameterType.IsAssignableFrom(typeof(Quest))) { m.Invoke(questLog, new object[] { targetQuest }); return; }
                if (p.Length == 2 && p[0].ParameterType.IsAssignableFrom(typeof(Quest)) && p[1].ParameterType == typeof(bool)) { m.Invoke(questLog, new object[] { targetQuest, true }); return; }
            }
        }
    }

    private Quest CariQuestDiQuestLog(object questLog, string questName)
    {
        if (questLog == null || string.IsNullOrEmpty(questName)) return null;
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        string targetBersih = questName.Replace(" ", "").Replace("_", "");

        MethodInfo getQuest = questLog.GetType().GetMethod("GetQuest", flags);
        if (getQuest != null && getQuest.GetParameters().Length == 1 && getQuest.GetParameters()[0].ParameterType == typeof(string))
        {
            Quest q = (getQuest.Invoke(questLog, new object[] { questName }) ?? getQuest.Invoke(questLog, new object[] { questName.ToLowerInvariant() })) as Quest;
            if (q != null) return q;
        }

        foreach (PropertyInfo prop in questLog.GetType().GetProperties(flags))
        {
            if (!prop.CanRead || prop.GetIndexParameters().Length > 0) continue;
            try { Quest q = EkstrakQuestDariKoleksi(prop.GetValue(questLog), targetBersih); if (q != null) return q; } catch { }
        }
        foreach (FieldInfo field in questLog.GetType().GetFields(flags))
        {
            try { Quest q = EkstrakQuestDariKoleksi(field.GetValue(questLog), targetBersih); if (q != null) return q; } catch { }
        }
        return null;
    }

    private Quest EkstrakQuestDariKoleksi(object koleksi, string targetBersih)
    {
        if (koleksi == null || koleksi is string) return null;
        if (koleksi is IDictionary dict)
        {
            foreach (DictionaryEntry entry in dict)
                if (entry.Value is Quest q && (AmbilMember(q, "ResourceName")?.ToString() ?? entry.Key?.ToString() ?? "").Replace(" ", "").Replace("_", "").Equals(targetBersih, StringComparison.OrdinalIgnoreCase))
                    return q;
        }
        else if (koleksi is IEnumerable list)
        {
            foreach (object item in list)
                if (item is Quest q && (AmbilMember(q, "ResourceName")?.ToString() ?? "").Replace(" ", "").Replace("_", "").Equals(targetBersih, StringComparison.OrdinalIgnoreCase))
                    return q;
        }
        return null;
    }

    private List<object> AmbilDaftarObjective(Quest quest)
    {
        List<object> objectives = new List<object>();
        IEnumerable steps = (AmbilMember(quest, "Steps") ?? AmbilMember(quest, "QuestSteps")) as IEnumerable;
        if (steps != null)
            foreach (object step in steps)
                if ((AmbilMember(step, "QuestObjectives") ?? AmbilMember(step, "Objectives")) is IEnumerable objs)
                    foreach (object obj in objs) objectives.Add(obj);
        if (objectives.Count == 0 && (AmbilMember(quest, "QuestObjectives") ?? AmbilMember(quest, "Objectives")) is IEnumerable directObjs)
            foreach (object obj in directObjs) objectives.Add(obj);
        return objectives;
    }

    private void PanggilMethodDinamis(object target, string methodName, object baseChar, object unitController, int amount, bool flag)
    {
        if (target == null) return;
        foreach (MethodInfo m in target.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
        {
            if (m.Name != methodName) continue;
            ParameterInfo[] parameters = m.GetParameters();
            object[] args = new object[parameters.Length];
            bool cocok = true;
            for (int i = 0; i < parameters.Length; i++)
            {
                Type pType = parameters[i].ParameterType;
                if (pType == typeof(int)) args[i] = amount;
                else if (pType == typeof(bool)) args[i] = flag;
                else if (baseChar != null && pType.IsInstanceOfType(baseChar)) args[i] = baseChar;
                else if (unitController != null && pType.IsInstanceOfType(unitController)) args[i] = unitController;
                else { cocok = false; break; }
            }
            if (cocok) { m.Invoke(target, args); return; }
        }
    }

    private object AmbilMember(object target, string memberName)
    {
        if (target == null) return null;
        Type type = target.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        PropertyInfo prop = type.GetProperty(memberName, flags);
        if (prop != null) return prop.GetValue(target);
        FieldInfo field = type.GetField(memberName, flags);
        if (field != null) return field.GetValue(target);
        return null;
    }
}