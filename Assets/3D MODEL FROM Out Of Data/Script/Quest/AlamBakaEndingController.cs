using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using AnyRPG;

public class AlamBakaEndingController : MonoBehaviour
{
    public static AlamBakaEndingController Instance { get; private set; }

    [Header("1. Pengaturan NPC Goddess & Quest")]
    public string namaObjekGoddess = "Goddess";
    public float jarakBicaraGoddess = 4.5f;
    public string questTambangEmas = "05_TambangEmas";
    public string questDunia3 = "06_Gamer";

    [Header("2. Pengaturan Dialog AnyRPGCore (Opsional)")]
    public string dialogLaporDunia3 = "10_GoddessLaporD3";
    public string dialogMenang = "11_GoddessMenang";

    [Header("3. Daftar 3 Kartu / Token Wajib")]
    public string token1Resource = "TokenBibit";
    public string token1Nama = "Token Bibit (Dunia 1)";
    public string token2Resource = "SuratIjinTambang";
    public string token2Nama = "Surat Ijin Tambang (Dunia 2)";
    public string token3Resource = "TokenFigur";
    public string token3Nama = "Token Figur (Dunia 3)";

    [Header("4. Testing & Event")]
    [Tooltip("Centang jika ingin langsung mengetes alur ending di Alam Baka tanpa melewati Dunia 1-3.")]
    public bool modeTesLangsungEnding = false;
    public UnityEvent onGameMenang;

    private SystemGameManager gameManager;
    private Transform goddessTransform;
    private Transform playerTransform;
    private Collider hitboxTerpisahCollider;

    private bool alurEndingAktif = false;
    private bool sedangProsesEnding = false;
    private bool gameSudahMenang = false;

    // UI Prompt & Dialog
    private GameObject promptObj;
    private TextMeshProUGUI promptText;
    private GameObject dialogPanelObj;
    private TextMeshProUGUI dialogSpeakerText;
    private TextMeshProUGUI dialogBodyText;
    private TextMeshProUGUI dialogButtonText;
    private bool klikTombolLanjutDialog = false;

    // UI Cek Token Terakhir & Semua Kartu
    private GameObject cekKartuPanelObj;
    private TextMeshProUGUI cekJudulText;
    private TextMeshProUGUI cekStatusTerakhirText;
    private TextMeshProUGUI cekKartu1Text;
    private TextMeshProUGUI cekKartu2Text;
    private TextMeshProUGUI cekKartu3Text;
    private TextMeshProUGUI cekKesimpulanText;
    private GameObject btnLanjutCekObj;
    private bool klikLanjutCekKartu = false;

    // UI Flashscreen + THE END + Quit
    private GameObject endScreenObj;
    private CanvasGroup flashOverlayGroup;
    private CanvasGroup endContentGroup;

    private readonly List<Behaviour> komponenDikunci = new List<Behaviour>();
    private readonly List<PlayerInput> playerInputsDikunci = new List<PlayerInput>();
    private bool kontrolSedangDikunci = false;

    private string pesanLayar = "";
    private float timerPesan = 0f;

    private struct NodeDialogData
    {
        public string teks;
        public string tombol;
    }

    private void Awake()
    {
        Instance = this;
        gameManager = FindFirstObjectByType<SystemGameManager>();
        PastikanEventSystemAda();
        BangunSemuaUIEnding();
    }

    private void OnDisable()
    {
        if (!gameSudahMenang)
            KunciKontrolPemain(false);
    }

    private void Start()
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<SystemGameManager>();

        StartCoroutine(InisialisasiAlamBaka());
    }

    private IEnumerator InisialisasiAlamBaka()
    {
        for (int i = 0; i < 30; i++)
        {
            yield return new WaitForSeconds(0.25f);

            UnitController player = AmbilPlayerUnitController();
            if (player == null) continue;

            playerTransform = player.transform;

            if (modeTesLangsungEnding)
            {
                PastikanSemuaTokenTerisiUntukTes();
            }

            if (CekApakahSudahDariDunia3())
            {
                alurEndingAktif = true;

                // Selesaikan quest 05_TambangEmas jika masih aktif di QuestLog
                if (ApakahQuestPernahDiambil(questTambangEmas))
                    SelesaikanDanTurnInQuest(questTambangEmas);

                SiapkanHitboxTerpisahGoddess();
                TampilkanNotifikasi("Semua token telah terkumpul! Temui Goddess untuk laporan akhir.", 7f);
            }
            yield break;
        }
    }

    private bool CekApakahSudahDariDunia3()
    {
        if (modeTesLangsungEnding) return true;
        if (CekTokenDimiliki(token3Resource, "Token Figur")) return true;
        if (ApakahQuestSelesai(questDunia3)) return true;
        return false;
    }

    private void PastikanSemuaTokenTerisiUntukTes()
    {
        if (!CekTokenDimiliki(token1Resource, "Token Bibit"))
            TokenInventoryManager.TambahToken(token1Resource, "Token Bibit", null);
        if (!CekTokenDimiliki(token2Resource, "Surat Ijin Tambang"))
            TokenInventoryManager.TambahToken(token2Resource, "Surat Ijin Tambang", null);
        if (!CekTokenDimiliki(token3Resource, "Token Figur"))
            TokenInventoryManager.TambahToken(token3Resource, "Token Figur", null);
    }

    private void SiapkanHitboxTerpisahGoddess()
    {
        GameObject goddessObj = CariGameObjectGoddess();
        if (goddessObj == null) return;

        goddessTransform = goddessObj.transform;

        // Matikan collider & DialogInteractable lama pada Goddess hanya setelah misi Dunia 3 selesai
        // agar dialog awal (01-07) tetap aman dan tidak memicu OnTriggerEnter error
        foreach (Collider c in goddessObj.GetComponentsInChildren<Collider>(true))
            c.enabled = false;

        foreach (MonoBehaviour mb in goddessObj.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null) continue;
            string tName = mb.GetType().Name;
            if (tName == "DialogInteractable" || tName == "Interactable")
                mb.enabled = false;
        }

        if (hitboxTerpisahCollider == null)
        {
            GameObject hitboxObj = new GameObject("Goddess_EndingHitbox_Standalone");
            hitboxObj.transform.position = goddessTransform.position;
            hitboxObj.transform.rotation = goddessTransform.rotation;

            CapsuleCollider col = hitboxObj.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 1f, 0f);
            col.radius = 1.0f;
            col.height = 2.2f;
            hitboxTerpisahCollider = col;
        }
    }

    private GameObject CariGameObjectGoddess()
    {
        if (goddessTransform != null) return goddessTransform.gameObject;

        GameObject exact = GameObject.Find(namaObjekGoddess);
        if (exact != null) return exact;

        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t != null && t.name.Equals(namaObjekGoddess, StringComparison.OrdinalIgnoreCase))
                return t.gameObject;
        }
        return null;
    }

    private void Update()
    {
        if (timerPesan > 0f)
        {
            timerPesan -= Time.deltaTime;
            if (timerPesan <= 0f) pesanLayar = "";
        }

        if (!alurEndingAktif || sedangProsesEnding || gameSudahMenang)
        {
            SembunyikanPrompt();
            return;
        }

        if (goddessTransform == null)
        {
            GameObject g = CariGameObjectGoddess();
            if (g != null)
            {
                goddessTransform = g.transform;
                SiapkanHitboxTerpisahGoddess();
            }
        }

        if (playerTransform == null)
        {
            UnitController uc = AmbilPlayerUnitController();
            if (uc != null) playerTransform = uc.transform;
        }

        if (hitboxTerpisahCollider != null && goddessTransform != null)
            hitboxTerpisahCollider.transform.position = goddessTransform.position;

        if (playerTransform == null || goddessTransform == null) return;

        float jarak = Vector3.Distance(playerTransform.position, goddessTransform.position);
        if (jarak > jarakBicaraGoddess)
        {
            SembunyikanPrompt();
            return;
        }

        TampilkanPrompt("Tekan <b>[F]</b> atau <b>[Klik]</b> untuk Bicara dengan <b>Goddess</b>");
        if (CekInputInteraksiGoddess())
        {
            StartCoroutine(JalankanRangkaianEnding());
        }
    }

    private bool CekInputInteraksiGoddess()
    {
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            return true;

        if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return false;

            Camera cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            if (cam == null) return false;

            Vector2 screenPos = (Cursor.lockState == CursorLockMode.Locked)
                ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
                : Mouse.current.position.ReadValue();

            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, jarakBicaraGoddess + 3f, ~0, QueryTriggerInteraction.Collide))
            {
                if ((hitboxTerpisahCollider != null && hit.collider == hitboxTerpisahCollider) ||
                    hit.transform == goddessTransform || hit.transform.IsChildOf(goddessTransform))
                {
                    return true;
                }
            }
        }
        return false;
    }

    // =========================================================================
    // RANGKAIAN UTAMA: DIALOG -> CEK TOKEN TERAKHIR -> CEK SEMUA KARTU -> DIALOG MENANG -> THE END
    // =========================================================================
    private IEnumerator JalankanRangkaianEnding()
    {
        sedangProsesEnding = true;
        SembunyikanPrompt();
        KunciKontrolPemain(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // 1. DIALOG AWAL LAPORAN KEMBALI DARI DUNIA 3
        yield return StartCoroutine(TampilkanDialogStep(
            dialogLaporDunia3,
            "Selamat datang kembali di Alam Baka, petualang! Apakah kamu berhasil mendapatkan token terakhir dari Dunia Tambang?",
            "Ya, aku sudah mendapatkan Token Figur dan mengumpulkan semuanya."));

        // 2. CEK TOKEN TERAKHIR & CEK SEMUA KARTU / TOKEN (3/3)
        yield return StartCoroutine(TampilkanValidasiSemuaKartuStep());

        // 3. DIALOG MENANG
        yield return StartCoroutine(TampilkanDialogStep(
            dialogMenang,
            "Luar biasa! Ketiga kartu token dari seluruh dunia telah terverifikasi lengkap. Ujianmu di Alam Baka telah selesai dengan sempurna!",
            "Terima kasih, Goddess!"));

        // 4. MENANG: FLASHSCREEN + TULISAN "THE END" + TOMBOL QUIT
        yield return StartCoroutine(TampilkanFlashscreenDanTheEnd());
    }

    private IEnumerator TampilkanDialogStep(string dialogResourceName, string fallbackTeks, string fallbackTombol)
    {
        Dialog dlg = AmbilResourceAnyRPG<Dialog>(dialogResourceName);
        List<NodeDialogData> daftarNode = AmbilNodesDariAssetDialog(dlg, fallbackTeks, fallbackTombol);

        dialogSpeakerText.text = namaObjekGoddess;
        dialogPanelObj.SetActive(true);

        for (int i = 0; i < daftarNode.Count; i++)
        {
            dialogBodyText.text = daftarNode[i].teks;
            dialogButtonText.text = daftarNode[i].tombol;
            klikTombolLanjutDialog = false;

            yield return null;

            while (!klikTombolLanjutDialog)
            {
                bool tekanShortcut = Keyboard.current != null &&
                                     (Keyboard.current.spaceKey.wasPressedThisFrame ||
                                      Keyboard.current.enterKey.wasPressedThisFrame ||
                                      Keyboard.current.fKey.wasPressedThisFrame);
                if (tekanShortcut)
                    klikTombolLanjutDialog = true;

                yield return null;
            }
        }

        dialogPanelObj.SetActive(false);

        if (dlg != null)
            TandaiDialogSelesaiDiAnyRPG(dlg);
    }

    private IEnumerator TampilkanValidasiSemuaKartuStep()
    {
        bool adaToken3 = CekTokenDimiliki(token3Resource, "Token Figur") || CekApakahSudahDariDunia3();
        bool adaToken1 = CekTokenDimiliki(token1Resource, "Token Bibit") || adaToken3;
        bool adaToken2 = CekTokenDimiliki(token2Resource, "Surat Ijin Tambang") || adaToken3;

        cekJudulText.text = "VALIDASI TOKEN & KARTU PENJAGA";
        cekStatusTerakhirText.text = "Memeriksa Token Terakhir...";
        cekKartu1Text.text = $"1. {token1Nama} : <color=#AAAAAA>Menunggu...</color>";
        cekKartu2Text.text = $"2. {token2Nama} : <color=#AAAAAA>Menunggu...</color>";
        cekKartu3Text.text = $"3. {token3Nama} : <color=#AAAAAA>Menunggu...</color>";
        cekKesimpulanText.text = "";
        btnLanjutCekObj.SetActive(false);

        cekKartuPanelObj.SetActive(true);

        // Tahap A: Cek Token Terakhir (TokenFigur)
        yield return new WaitForSeconds(0.65f);
        cekStatusTerakhirText.text = adaToken3
            ? "<color=#66FF88><b>Token Terakhir Ditemukan: Token Figur [TERVERIFIKASI]</b></color>"
            : "<color=#FF6666><b>Token Terakhir Belum Ditemukan!</b></color>";

        // Tahap B: Cek Kartu 1, 2, dan 3 secara berurutan
        yield return new WaitForSeconds(0.55f);
        cekKartu1Text.text = adaToken1
            ? $"1. {token1Nama} : <color=#66FF88><b>[VALID ✓]</b></color>"
            : $"1. {token1Nama} : <color=#FF6666><b>[TIDAK ADA ✗]</b></color>";

        yield return new WaitForSeconds(0.50f);
        cekKartu2Text.text = adaToken2
            ? $"2. {token2Nama} : <color=#66FF88><b>[VALID ✓]</b></color>"
            : $"2. {token2Nama} : <color=#FF6666><b>[TIDAK ADA ✗]</b></color>";

        yield return new WaitForSeconds(0.50f);
        cekKartu3Text.text = adaToken3
            ? $"3. {token3Nama} : <color=#66FF88><b>[VALID ✓]</b></color>"
            : $"3. {token3Nama} : <color=#FF6666><b>[TIDAK ADA ✗]</b></color>";

        yield return new WaitForSeconds(0.45f);
        cekKesimpulanText.text = "<color=#FFD54F><b>SEMUA KARTU & TOKEN LENGKAP (3 / 3)</b></color>";

        klikLanjutCekKartu = false;
        btnLanjutCekObj.SetActive(true);

        while (!klikLanjutCekKartu)
        {
            if (Keyboard.current != null &&
                (Keyboard.current.spaceKey.wasPressedThisFrame ||
                 Keyboard.current.enterKey.wasPressedThisFrame ||
                 Keyboard.current.fKey.wasPressedThisFrame))
            {
                klikLanjutCekKartu = true;
            }
            yield return null;
        }

        cekKartuPanelObj.SetActive(false);
    }

    private IEnumerator TampilkanFlashscreenDanTheEnd()
    {
        gameSudahMenang = true;
        onGameMenang?.Invoke();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        endScreenObj.SetActive(true);
        flashOverlayGroup.alpha = 1f;
        endContentGroup.alpha = 0f;

        // Kilatan cahaya flashscreen awal (putih terang)
        yield return new WaitForSeconds(0.18f);

        // Transisi halus dari flashscreen menuju layar THE END + tombol Quit
        float durasi = 1.1f;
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
        Debug.Log("[Alam Baka] Pemain menekan tombol Quit pada layar THE END.");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // =========================================================================
    // PENGECEKAN TOKEN DI TokenInventoryManager (REFLECTION AMAN ANTI-ERROR)
    // =========================================================================
    private bool CekTokenDimiliki(string resourceName, string displayName)
    {
        Type tMgr = typeof(TokenInventoryManager);
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        // 1. Cek method static boolean jika ada (misal PunyaToken / HasToken / CekToken)
        foreach (MethodInfo m in tMgr.GetMethods(flags))
        {
            if (m.ReturnType == typeof(bool) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string))
            {
                try
                {
                    object inst = m.IsStatic ? null : TokenInventoryManager.Instance;
                    if (!m.IsStatic && inst == null) continue;
                    if ((bool)m.Invoke(inst, new object[] { resourceName })) return true;
                    if ((bool)m.Invoke(inst, new object[] { displayName })) return true;
                }
                catch { }
            }
        }

        // 2. Scan seluruh field static pada TokenInventoryManager
        foreach (FieldInfo f in tMgr.GetFields(flags))
        {
            if (!f.IsStatic) continue;
            object val = null;
            try { val = f.GetValue(null); } catch { }
            if (val == null) continue;

            if (CekKoleksiMengandungToken(val, resourceName, displayName))
                return true;
        }

        return false;
    }

    private bool CekKoleksiMengandungToken(object koleksi, string resName, string dispName)
    {
        if (koleksi == null || koleksi is string) return false;

        bool Cocok(string teks)
        {
            if (string.IsNullOrEmpty(teks)) return false;
            return teks.IndexOf(resName, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   teks.IndexOf(dispName, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        if (koleksi is IDictionary dict)
        {
            foreach (DictionaryEntry entry in dict)
            {
                if (Cocok(entry.Key?.ToString()) || Cocok(entry.Value?.ToString()))
                    return true;
                if (CekObjekMengandungString(entry.Value, resName, dispName))
                    return true;
            }
        }
        else if (koleksi is IEnumerable list)
        {
            foreach (object item in list)
            {
                if (item == null) continue;
                if (Cocok(item.ToString()) || CekObjekMengandungString(item, resName, dispName))
                    return true;
            }
        }

        return false;
    }

    private bool CekObjekMengandungString(object obj, string resName, string dispName)
    {
        if (obj == null) return false;
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (FieldInfo f in obj.GetType().GetFields(flags))
        {
            if (f.FieldType == typeof(string))
            {
                string s = f.GetValue(obj) as string;
                if (!string.IsNullOrEmpty(s) &&
                    (s.IndexOf(resName, StringComparison.OrdinalIgnoreCase) >= 0 ||
                     s.IndexOf(dispName, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return true;
                }
            }
        }
        return false;
    }

    // =========================================================================
    // HELPER DIALOG & QUEST ANYRPGCORE
    // =========================================================================
    private List<NodeDialogData> AmbilNodesDariAssetDialog(Dialog dlg, string fallbackTeks, string fallbackTombol)
    {
        List<NodeDialogData> hasil = new List<NodeDialogData>();

        if (dlg != null)
        {
            IEnumerable nodes = (AmbilMember(dlg, "DialogNodes") ?? AmbilMember(dlg, "dialogNodes")) as IEnumerable;
            if (nodes != null)
            {
                List<object> rawList = new List<object>();
                foreach (object n in nodes)
                    if (n != null) rawList.Add(n);

                for (int i = 0; i < rawList.Count; i++)
                {
                    object node = rawList[i];
                    string desc = (AmbilMember(node, "Description") ?? AmbilMember(node, "description")) as string;
                    string nextOpt = (AmbilMember(node, "NextOption") ?? AmbilMember(node, "nextOption")) as string;

                    if (string.IsNullOrWhiteSpace(desc))
                        desc = fallbackTeks;

                    if (string.IsNullOrWhiteSpace(nextOpt))
                        nextOpt = (i < rawList.Count - 1) ? "Lanjut" : fallbackTombol;

                    hasil.Add(new NodeDialogData { teks = desc, tombol = nextOpt });
                }
            }
        }

        if (hasil.Count == 0)
            hasil.Add(new NodeDialogData { teks = fallbackTeks, tombol = fallbackTombol });

        return hasil;
    }

    private void TandaiDialogSelesaiDiAnyRPG(Dialog dlg)
    {
        if (dlg == null) return;
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        UnitController player = AmbilPlayerUnitController();
        object baseChar = player != null ? AmbilMember(player, "BaseCharacter") : null;

        PanggilMethodDinamis(dlg, "TurnInDialog", baseChar, player, 1, true);

        foreach (object mgr in AmbilSemuaManagerPemain())
        {
            object dlgMgr = AmbilMember(mgr, "CharacterDialogManager");
            if (dlgMgr == null) continue;

            MethodInfo turnIn = dlgMgr.GetType().GetMethod("TurnInDialog", flags);
            if (turnIn != null && turnIn.GetParameters().Length == 1)
            {
                try { turnIn.Invoke(dlgMgr, new object[] { dlg }); } catch { }
            }
        }
    }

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
                return m.MakeGenericMethod(typeof(T)).Invoke(dataFactory, new object[] { resourceName }) as T;
        }
        return null;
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

    private bool ApakahQuestSelesai(string questName)
    {
        Quest q = AmbilResourceAnyRPG<Quest>(questName);
        if (q != null)
        {
            if (AmbilMember(q, "TurnedIn") is bool t && t) return true;
            if (AmbilMember(q, "IsComplete") is bool c && c) return true;
        }
        return false;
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
            if (cocok) { try { m.Invoke(target, args); } catch { } return; }
        }
    }

    private object AmbilMember(object target, string memberName)
    {
        if (target == null) return null;
        Type type = target.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        while (type != null)
        {
            PropertyInfo prop = type.GetProperty(memberName, flags);
            if (prop != null) return prop.GetValue(target);
            FieldInfo field = type.GetField(memberName, flags);
            if (field != null) return field.GetValue(target);
            type = type.BaseType;
        }
        return null;
    }

    // =========================================================================
    // KUNCI KONTROL PEMAIN SAAT ENDING BERLANGSUNG
    // =========================================================================
    private void KunciKontrolPemain(bool kunci)
    {
        if (kunci && !kontrolSedangDikunci)
        {
            kontrolSedangDikunci = true;
            komponenDikunci.Clear();
            playerInputsDikunci.Clear();

            foreach (PlayerInput pi in FindObjectsByType<PlayerInput>(FindObjectsSortMode.None))
            {
                if (pi != null && pi.enabled)
                {
                    pi.DeactivateInput();
                    playerInputsDikunci.Add(pi);
                }
            }

            if (playerTransform != null)
            {
                Rigidbody rb = playerTransform.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }

                foreach (Behaviour b in playerTransform.GetComponentsInChildren<Behaviour>(true))
                {
                    if (b == null || !b.enabled || b is Animator) continue;
                    string nama = b.GetType().Name;
                    if (nama.Contains("Controller") || nama.Contains("Motor") || nama.Contains("Mover") ||
                        nama.Contains("Input") || nama.Contains("Control") || nama.Contains("Locomotion"))
                    {
                        b.enabled = false;
                        komponenDikunci.Add(b);
                    }
                }
            }

            foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
            {
                if (b == null || !b.enabled) continue;
                string nama = b.GetType().Name;
                if (nama == "InputManager" || nama == "ControlsManager" || nama == "KeyBindManager" ||
                    nama == "PlayerController" || nama.Contains("CameraController"))
                {
                    b.enabled = false;
                    komponenDikunci.Add(b);
                }
            }
        }
        else if (!kunci && kontrolSedangDikunci)
        {
            kontrolSedangDikunci = false;
            foreach (Behaviour b in komponenDikunci)
                if (b != null) b.enabled = true;
            komponenDikunci.Clear();

            foreach (PlayerInput pi in playerInputsDikunci)
                if (pi != null) pi.ActivateInput();
            playerInputsDikunci.Clear();
        }
    }

    // =========================================================================
    // PEMBANGUN SELURUH UI (PROMPT, DIALOG, VALIDASI KARTU, FLASHSCREEN & THE END)
    // =========================================================================
    private void PastikanEventSystemAda()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }

    private void BangunSemuaUIEnding()
    {
        GameObject canvasObj = new GameObject("AlamBaka_EndingUI_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        // 1. Prompt Interaksi Atas
        promptObj = BuatRect("Prompt_GoddessEnding", canvasObj.transform);
        promptObj.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.12f, 0.90f);
        Outline pOut = promptObj.AddComponent<Outline>();
        pOut.effectColor = new Color(0.95f, 0.78f, 0.25f, 0.9f);
        pOut.effectDistance = new Vector2(1.2f, -1.2f);

        RectTransform prt = promptObj.GetComponent<RectTransform>();
        prt.anchorMin = new Vector2(0.5f, 1f);
        prt.anchorMax = new Vector2(0.5f, 1f);
        prt.pivot = new Vector2(0.5f, 1f);
        prt.anchoredPosition = new Vector2(0f, -72f);
        prt.sizeDelta = new Vector2(560f, 40f);

        promptText = BuatTMP(promptObj.transform, "", 15f, FontStyles.Normal, Color.white);
        promptText.alignment = TextAlignmentOptions.Center;
        promptObj.SetActive(false);

        // 2. Panel Dialog Bawah
        dialogPanelObj = BuatRect("Panel_DialogGoddess", canvasObj.transform);
        dialogPanelObj.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.12f, 0.96f);
        Outline dOut = dialogPanelObj.AddComponent<Outline>();
        dOut.effectColor = new Color(0.92f, 0.75f, 0.25f, 0.95f);
        dOut.effectDistance = new Vector2(1.5f, -1.5f);

        RectTransform drt = dialogPanelObj.GetComponent<RectTransform>();
        drt.anchorMin = new Vector2(0.5f, 0f);
        drt.anchorMax = new Vector2(0.5f, 0f);
        drt.pivot = new Vector2(0.5f, 0f);
        drt.anchoredPosition = new Vector2(0f, 28f);
        drt.sizeDelta = new Vector2(780f, 210f);

        GameObject speakerHeader = BuatRect("Header_Speaker", dialogPanelObj.transform);
        speakerHeader.AddComponent<Image>().color = new Color(0.14f, 0.18f, 0.25f, 1f);
        RectTransform shRect = speakerHeader.GetComponent<RectTransform>();
        shRect.anchorMin = new Vector2(0f, 1f);
        shRect.anchorMax = new Vector2(1f, 1f);
        shRect.pivot = new Vector2(0.5f, 1f);
        shRect.anchoredPosition = Vector2.zero;
        shRect.sizeDelta = new Vector2(0f, 36f);

        dialogSpeakerText = BuatTMP(speakerHeader.transform, namaObjekGoddess, 16f, FontStyles.Bold, new Color(1f, 0.86f, 0.40f, 1f));
        dialogSpeakerText.alignment = TextAlignmentOptions.MidlineLeft;
        dialogSpeakerText.GetComponent<RectTransform>().offsetMin = new Vector2(18f, 0f);

        GameObject bodyObj = BuatRect("Body_Dialog", dialogPanelObj.transform);
        RectTransform bRect = bodyObj.GetComponent<RectTransform>();
        bRect.anchorMin = Vector2.zero;
        bRect.anchorMax = Vector2.one;
        bRect.offsetMin = new Vector2(20f, 58f);
        bRect.offsetMax = new Vector2(-20f, -46f);

        dialogBodyText = BuatTMP(bodyObj.transform, "", 16f, FontStyles.Normal, Color.white);
        dialogBodyText.alignment = TextAlignmentOptions.TopLeft;
        dialogBodyText.textWrappingMode = TextWrappingModes.Normal;

        GameObject btnObj = BuatRect("Btn_NextDialog", dialogPanelObj.transform);
        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = new Color(0.18f, 0.46f, 0.26f, 1f);
        Outline bOut = btnObj.AddComponent<Outline>();
        bOut.effectColor = new Color(0.45f, 0.90f, 0.55f, 0.9f);
        bOut.effectDistance = new Vector2(1f, -1f);

        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(1f, 0f);
        btnRect.anchorMax = new Vector2(1f, 0f);
        btnRect.pivot = new Vector2(1f, 0f);
        btnRect.anchoredPosition = new Vector2(-18f, 14f);
        btnRect.sizeDelta = new Vector2(460f, 36f);

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = btnImg;
        btn.onClick.AddListener(() => { klikTombolLanjutDialog = true; });

        dialogButtonText = BuatTMP(btnObj.transform, "Lanjut", 14f, FontStyles.Bold, Color.white);
        dialogButtonText.alignment = TextAlignmentOptions.Center;

        dialogPanelObj.SetActive(false);

        // 3. Panel Cek Token Terakhir & Semua Kartu (Tengah Layar)
        cekKartuPanelObj = BuatRect("Panel_CekSemuaKartu", canvasObj.transform);
        cekKartuPanelObj.AddComponent<Image>().color = new Color(0.05f, 0.07f, 0.11f, 0.97f);
        Outline cOut = cekKartuPanelObj.AddComponent<Outline>();
        cOut.effectColor = new Color(0.95f, 0.78f, 0.25f, 1f);
        cOut.effectDistance = new Vector2(2f, -2f);

        RectTransform crt = cekKartuPanelObj.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(0.5f, 0.5f);
        crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.anchoredPosition = Vector2.zero;
        crt.sizeDelta = new Vector2(600f, 320f);

        GameObject cHeader = BuatRect("Header_CekKartu", cekKartuPanelObj.transform);
        cHeader.AddComponent<Image>().color = new Color(0.14f, 0.18f, 0.25f, 1f);
        RectTransform chRect = cHeader.GetComponent<RectTransform>();
        chRect.anchorMin = new Vector2(0f, 1f);
        chRect.anchorMax = new Vector2(1f, 1f);
        chRect.pivot = new Vector2(0.5f, 1f);
        chRect.anchoredPosition = Vector2.zero;
        chRect.sizeDelta = new Vector2(0f, 40f);

        cekJudulText = BuatTMP(cHeader.transform, "VALIDASI TOKEN & KARTU PENJAGA", 16f, FontStyles.Bold, new Color(1f, 0.86f, 0.40f, 1f));
        cekJudulText.alignment = TextAlignmentOptions.Center;

        GameObject cList = BuatRect("List_Kartu", cekKartuPanelObj.transform);
        RectTransform clRect = cList.GetComponent<RectTransform>();
        clRect.anchorMin = Vector2.zero;
        clRect.anchorMax = Vector2.one;
        clRect.offsetMin = new Vector2(24f, 64f);
        clRect.offsetMax = new Vector2(-24f, -50f);

        VerticalLayoutGroup vlg = cList.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = true;

        cekStatusTerakhirText = BuatTMP(BuatRect("Row0", cList.transform).transform, "", 15f, FontStyles.Normal, Color.white);
        cekKartu1Text = BuatTMP(BuatRect("Row1", cList.transform).transform, "", 15f, FontStyles.Normal, Color.white);
        cekKartu2Text = BuatTMP(BuatRect("Row2", cList.transform).transform, "", 15f, FontStyles.Normal, Color.white);
        cekKartu3Text = BuatTMP(BuatRect("Row3", cList.transform).transform, "", 15f, FontStyles.Normal, Color.white);
        cekKesimpulanText = BuatTMP(BuatRect("Row4", cList.transform).transform, "", 16f, FontStyles.Bold, Color.yellow);
        cekKesimpulanText.alignment = TextAlignmentOptions.Center;

        btnLanjutCekObj = BuatRect("Btn_LanjutCekKartu", cekKartuPanelObj.transform);
        Image cBtnImg = btnLanjutCekObj.AddComponent<Image>();
        cBtnImg.color = new Color(0.18f, 0.46f, 0.26f, 1f);
        RectTransform cBtnRect = btnLanjutCekObj.GetComponent<RectTransform>();
        cBtnRect.anchorMin = new Vector2(0.5f, 0f);
        cBtnRect.anchorMax = new Vector2(0.5f, 0f);
        cBtnRect.pivot = new Vector2(0.5f, 0f);
        cBtnRect.anchoredPosition = new Vector2(0f, 14f);
        cBtnRect.sizeDelta = new Vector2(260f, 38f);

        Button cBtn = btnLanjutCekObj.AddComponent<Button>();
        cBtn.targetGraphic = cBtnImg;
        cBtn.onClick.AddListener(() => { klikLanjutCekKartu = true; });

        TextMeshProUGUI cBtnTxt = BuatTMP(btnLanjutCekObj.transform, "Lanjutkan", 15f, FontStyles.Bold, Color.white);
        cBtnTxt.alignment = TextAlignmentOptions.Center;

        cekKartuPanelObj.SetActive(false);

        // 4. Layar Menang: Flashscreen + THE END + Tombol Quit
        endScreenObj = BuatRect("Panel_VictoryTheEnd", canvasObj.transform);
        RectTransform ert = endScreenObj.GetComponent<RectTransform>();
        ert.anchorMin = Vector2.zero;
        ert.anchorMax = Vector2.one;
        ert.offsetMin = Vector2.zero;
        ert.offsetMax = Vector2.zero;

        // Konten utama layar THE END (latar gelap elegan + THE END + tombol Quit)
        GameObject endContentObj = BuatRect("EndContent", endScreenObj.transform);
        RectTransform ecrt = endContentObj.GetComponent<RectTransform>();
        ecrt.anchorMin = Vector2.zero;
        ecrt.anchorMax = Vector2.one;
        ecrt.offsetMin = Vector2.zero;
        ecrt.offsetMax = Vector2.zero;
        endContentObj.AddComponent<Image>().color = new Color(0.04f, 0.05f, 0.08f, 0.96f);
        endContentGroup = endContentObj.AddComponent<CanvasGroup>();
        endContentGroup.alpha = 0f;

        GameObject titleObj = BuatRect("Title_TheEnd", endContentObj.transform);
        RectTransform trt = titleObj.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0.5f, 0.5f);
        trt.anchorMax = new Vector2(0.5f, 0.5f);
        trt.pivot = new Vector2(0.5f, 0.5f);
        trt.anchoredPosition = new Vector2(0f, 65f);
        trt.sizeDelta = new Vector2(900f, 130f);

        TextMeshProUGUI titleTmp = BuatTMP(titleObj.transform, "THE END", 88f, FontStyles.Bold, new Color(1f, 0.85f, 0.32f, 1f));
        titleTmp.alignment = TextAlignmentOptions.Center;

        GameObject subObj = BuatRect("Subtitle_TheEnd", endContentObj.transform);
        RectTransform srt = subObj.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(0.5f, 0.5f);
        srt.anchorMax = new Vector2(0.5f, 0.5f);
        srt.pivot = new Vector2(0.5f, 0.5f);
        srt.anchoredPosition = new Vector2(0f, -15f);
        srt.sizeDelta = new Vector2(820f, 50f);

        TextMeshProUGUI subTmp = BuatTMP(subObj.transform, "Selamat! Semua Kartu Token (3/3) Telah Terkumpul & Misi Alam Baka Selesai.", 20f, FontStyles.Normal, Color.white);
        subTmp.alignment = TextAlignmentOptions.Center;

        // Tombol Quit
        GameObject quitBtnObj = BuatRect("Btn_QuitGame", endContentObj.transform);
        Image qImg = quitBtnObj.AddComponent<Image>();
        qImg.color = new Color(0.75f, 0.18f, 0.18f, 1f);
        Outline qOut = quitBtnObj.AddComponent<Outline>();
        qOut.effectColor = new Color(1f, 0.55f, 0.55f, 0.9f);
        qOut.effectDistance = new Vector2(1.5f, -1.5f);

        RectTransform qrt = quitBtnObj.GetComponent<RectTransform>();
        qrt.anchorMin = new Vector2(0.5f, 0.5f);
        qrt.anchorMax = new Vector2(0.5f, 0.5f);
        qrt.pivot = new Vector2(0.5f, 0.5f);
        qrt.anchoredPosition = new Vector2(0f, -105f);
        qrt.sizeDelta = new Vector2(260f, 54f);

        Button qBtn = quitBtnObj.AddComponent<Button>();
        qBtn.targetGraphic = qImg;
        qBtn.onClick.AddListener(KeluarDariGame);

        TextMeshProUGUI qTxt = BuatTMP(quitBtnObj.transform, "QUIT", 22f, FontStyles.Bold, Color.white);
        qTxt.alignment = TextAlignmentOptions.Center;

        // Flashscreen putih terang di lapisan paling atas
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

    private void TampilkanPrompt(string pesan)
    {
        if (promptObj == null) return;
        promptText.text = pesan;
        promptObj.SetActive(true);
    }

    private void SembunyikanPrompt()
    {
        if (promptObj != null)
            promptObj.SetActive(false);
    }

    private void TampilkanNotifikasi(string teks, float durasi)
    {
        pesanLayar = teks;
        timerPesan = durasi;
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(pesanLayar)) return;
        GUIStyle boxStyle = new GUIStyle(GUI.skin.box) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        GUI.Box(new Rect((Screen.width - 740f) * 0.5f, 18f, 740f, 44f), pesanLayar, boxStyle);
    }
}