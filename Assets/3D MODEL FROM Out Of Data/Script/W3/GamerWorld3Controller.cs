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

public class GamerWorld3Controller : MonoBehaviour
{
    public static GamerWorld3Controller Instance { get; private set; }

    [Header("1. Pengaturan Quest & Dialog AnyRPGCore")]
    public string questAlamBaka = "05_TambangEmas";
    public string questDunia3 = "06_Gamer";
    public string dialogStart = "08_GamerStart";
    public string dialogFinish = "09_GamerFinish";

    [Header("2. Pengaturan NPC Gamer & Syarat Emas")]
    public string namaObjekGamer = "Gamer";
    public float jarakBicaraGamer = 4.5f;
    public int jumlahEmasDibutuhkan = 3;

    [Header("3. Hadiah Token & Portal Kembali ke Alam Baka")]
    public string tokenResourceName = "TokenFigur";
    public string tokenDisplayName = "Token Figur";
    public Sprite tokenIconOverride;
    public GameObject portalKeAlamBaka;

    [Header("4. Status Alur Dunia 3 (Otomatis)")]
    public bool sudahDialog08Selesai = false;
    public bool sudahKumpul3Emas = false;
    public bool sudahDialog09Selesai = false;

    [Header("5. Event Tambahan (Opsional)")]
    public UnityEvent onQuestDunia3Selesai;

    private SystemGameManager gameManager;
    private Transform gamerTransform;
    private Transform playerTransform;
    private Collider hitboxTerpisahCollider;

    private Interactable proxyInteractable;
    private DialogInteractable proxyDialogInteractable;
    private bool sedangBukaDialog = false;

    private GameObject promptObj;
    private TextMeshProUGUI promptText;
    private string pesanLayar = "";
    private float timerPesan = 0f;

    // Fallback UI jika DialogPanel bawaan AnyRPG membutuhkan UnitController penuh
    private GameObject fallbackDialogObj;
    private TextMeshProUGUI fallbackSpeakerText;
    private TextMeshProUGUI fallbackBodyText;
    private TextMeshProUGUI fallbackBtnText;
    private bool klikFallbackLanjut = false;

    private struct NodeDialogData
    {
        public string teks;
        public string tombol;
    }

    private void Awake()
    {
        Instance = this;
        gameManager = FindFirstObjectByType<SystemGameManager>();

        if (portalKeAlamBaka == null)
            portalKeAlamBaka = GameObject.Find("AlamBakaStonePortal");

        SetPortalTampil(false);
        BuatPromptDanFallbackUI();
        SiapkanHitboxTerpisahGamer();
    }

    private void OnDisable()
    {
        if (MiningInventoryManager.Instance != null)
            MiningInventoryManager.Instance.TampilkanTasMineral(false);
    }

    private void Start()
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<SystemGameManager>();

        if (MiningInventoryManager.Instance != null)
            MiningInventoryManager.Instance.TampilkanTasMineral(false);

        SiapkanHitboxTerpisahGamer();
        StartCoroutine(InisialisasiDunia3());
    }

    private void SiapkanHitboxTerpisahGamer()
    {
        GameObject gamerObj = CariGameObjectGamer();
        if (gamerObj == null) return;

        gamerTransform = gamerObj.transform;

        foreach (Collider c in gamerObj.GetComponentsInChildren<Collider>(true))
            c.enabled = false;

        if (hitboxTerpisahCollider == null)
        {
            GameObject hitboxObj = new GameObject("Gamer_ClickHitbox_Standalone");
            hitboxObj.transform.position = gamerTransform.position;
            hitboxObj.transform.rotation = gamerTransform.rotation;

            CapsuleCollider col = hitboxObj.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 1f, 0f);
            col.radius = 0.9f;
            col.height = 2.1f;
            hitboxTerpisahCollider = col;
        }
    }

    private void SiapkanProxyDialogAnyRPG()
    {
        if (proxyInteractable != null && proxyDialogInteractable != null) return;
        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();

        GameObject proxyObj = new GameObject("Gamer_AnyRPG_DialogProxy");
        proxyObj.transform.SetParent(transform, false);
        if (gamerTransform != null)
            proxyObj.transform.position = gamerTransform.position;

        proxyDialogInteractable = proxyObj.AddComponent<DialogInteractable>();
        proxyInteractable = proxyObj.AddComponent<Interactable>();

        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        InisialisasiFieldPropsJikaNull(proxyInteractable);
        InisialisasiFieldPropsJikaNull(proxyDialogInteractable);

        SetMemberDinamis(proxyInteractable, "interactableName", namaObjekGamer);
        SetMemberDinamis(proxyInteractable, "displayName", namaObjekGamer);
        SetMemberDinamis(proxyInteractable, "DisplayName", namaObjekGamer);

        object baseProps = AmbilMember(proxyInteractable, "interactableProps") ?? AmbilMember(proxyInteractable, "baseInteractableProps");
        if (baseProps != null)
        {
            SetMemberDinamis(baseProps, "displayName", namaObjekGamer);
            SetMemberDinamis(baseProps, "interactableName", namaObjekGamer);
        }

        object dialogProps = AmbilMember(proxyDialogInteractable, "dialogProps") ?? AmbilMember(proxyDialogInteractable, "DialogProps");
        if (dialogProps != null)
        {
            SetMemberDinamis(dialogProps, "interactionPanelTitle", namaObjekGamer);
            SetMemberDinamis(dialogProps, "InteractionPanelTitle", namaObjekGamer);

            IList listNames = AmbilMember(dialogProps, "dialogNames") as IList;
            if (listNames == null)
            {
                listNames = new List<string>();
                SetMemberDinamis(dialogProps, "dialogNames", listNames);
            }
            listNames.Clear();
            listNames.Add(dialogStart);
            listNames.Add(dialogFinish);
        }

        Dialog dlg08 = AmbilResourceAnyRPG<Dialog>(dialogStart);
        Dialog dlg09 = AmbilResourceAnyRPG<Dialog>(dialogFinish);
        if ((AmbilMember(proxyDialogInteractable, "dialogList") ?? AmbilMember(proxyDialogInteractable, "DialogList")) is IList dlgList)
        {
            dlgList.Clear();
            if (dlg08 != null) dlgList.Add(dlg08);
            if (dlg09 != null) dlgList.Add(dlg09);
        }

        if (gameManager != null)
        {
            PanggilConfigure(proxyDialogInteractable, gameManager);
            PanggilConfigure(proxyInteractable, gameManager);
        }

        MethodInfo initDI = proxyDialogInteractable.GetType().GetMethod("Init", flags, null, Type.EmptyTypes, null);
        if (initDI != null) { try { initDI.Invoke(proxyDialogInteractable, null); } catch { } }

        MethodInfo initInteractable = proxyInteractable.GetType().GetMethod("Init", flags, null, Type.EmptyTypes, null);
        if (initInteractable != null) { try { initInteractable.Invoke(proxyInteractable, null); } catch { } }
    }

    private void InisialisasiFieldPropsJikaNull(object target)
    {
        if (target == null) return;
        Type t = target.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        while (t != null)
        {
            foreach (FieldInfo f in t.GetFields(flags))
            {
                if (f.Name.IndexOf("props", StringComparison.OrdinalIgnoreCase) >= 0 && f.GetValue(target) == null)
                {
                    try
                    {
                        object instance = typeof(ScriptableObject).IsAssignableFrom(f.FieldType)
                            ? (object)ScriptableObject.CreateInstance(f.FieldType)
                            : Activator.CreateInstance(f.FieldType);
                        f.SetValue(target, instance);
                    }
                    catch { }
                }
            }
            t = t.BaseType;
        }
    }

    private void PanggilConfigure(object target, SystemGameManager gm)
    {
        if (target == null || gm == null) return;
        Type t = target.GetType();
        while (t != null)
        {
            MethodInfo cfg = t.GetMethod("Configure", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (cfg != null)
            {
                ParameterInfo[] p = cfg.GetParameters();
                if (p.Length == 1 && p[0].ParameterType.IsInstanceOfType(gm))
                {
                    try { cfg.Invoke(target, new object[] { gm }); } catch { }
                    return;
                }
            }
            t = t.BaseType;
        }
    }

    private GameObject CariGameObjectGamer()
    {
        if (gamerTransform != null) return gamerTransform.gameObject;

        GameObject exact = GameObject.Find(namaObjekGamer);
        if (exact != null) return exact;

        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t != null && t.name.Equals(namaObjekGamer, StringComparison.OrdinalIgnoreCase))
                return t.gameObject;
        }
        return null;
    }

    private IEnumerator InisialisasiDunia3()
    {
        for (int i = 0; i < 30; i++)
        {
            yield return new WaitForSeconds(0.25f);

            UnitController player = AmbilPlayerUnitController();
            if (player == null) continue;

            playerTransform = player.transform;
            SiapkanProxyDialogAnyRPG();

            if (ApakahQuestPernahDiambil(questAlamBaka))
                SelesaikanDanTurnInQuest(questAlamBaka);

            if (!ApakahQuestPernahDiambil(questDunia3))
                AktifkanQuest(questDunia3);

            if (MiningInventoryManager.Instance != null)
                MiningInventoryManager.Instance.TampilkanTasMineral(false);

            TampilkanNotifikasi("Temui Gamer untuk memulai misi tambang!", 6f);
            yield break;
        }
    }

    private void Update()
    {
        if (timerPesan > 0f)
        {
            timerPesan -= Time.deltaTime;
            if (timerPesan <= 0f) pesanLayar = "";
        }

        if (hitboxTerpisahCollider != null && gamerTransform != null)
            hitboxTerpisahCollider.transform.position = gamerTransform.position;

        if (sudahDialog09Selesai || sedangBukaDialog)
        {
            SembunyikanPrompt();
            return;
        }

        CariReferensiPlayerDanGamer();
        if (playerTransform == null || gamerTransform == null) return;

        float jarak = Vector3.Distance(playerTransform.position, gamerTransform.position);
        if (jarak > jarakBicaraGamer)
        {
            SembunyikanPrompt();
            return;
        }

        int emasSekarang = MiningInventoryManager.GetJumlah(MineralType.Emas);

        if (!sudahDialog08Selesai)
        {
            TampilkanPrompt("Tekan <b>[F]</b> atau <b>[Klik]</b> untuk Bicara dengan <b>Gamer</b>");
            if (CekInputInteraksiGamer())
            {
                StartCoroutine(JalankanDialogAnyRPG(
                    dialogStart,
                    "Halo petualang! Aku butuh 3 buah Emas dari tambang di belakangku. Tolong tambangkan untukku ya!",
                    "Baik, aku akan mencari 3 Emas.",
                    () =>
                    {
                        sudahDialog08Selesai = true;
                        SetObjectiveQuestAnyRPG(questDunia3, 0, 1);

                        if (MiningInventoryManager.Instance != null)
                            MiningInventoryManager.Instance.TampilkanTasMineral(true);

                        TampilkanNotifikasi("Tas Mineral terbuka! Tambang 3 buah Emas di area pertambangan.", 7f);
                    }));
            }
        }
        else if (!sudahKumpul3Emas && emasSekarang < jumlahEmasDibutuhkan)
        {
            TampilkanPrompt($"Kumpulkan <b>{jumlahEmasDibutuhkan} Emas</b> di tambang (Emas: <b>{emasSekarang}/{jumlahEmasDibutuhkan}</b>)");
        }
        else
        {
            sudahKumpul3Emas = true;
            TampilkanPrompt($"Tekan <b>[F]</b> atau <b>[Klik]</b> untuk Menyerahkan <b>{jumlahEmasDibutuhkan} Emas</b> ke <b>Gamer</b>");
            if (CekInputInteraksiGamer())
            {
                StartCoroutine(JalankanDialogAnyRPG(
                    dialogFinish,
                    "Mantap! Ketiga Emas ini pas sekali. Ini Token Figur untukmu dan portal ke Alam Baka sudah kubuka!",
                    "Terima kasih, aku kembali sekarang.",
                    SelesaikanSemuaMisiDunia3));
            }
        }
    }

    private void CariReferensiPlayerDanGamer()
    {
        if (gamerTransform == null)
        {
            GameObject g = CariGameObjectGamer();
            if (g != null)
            {
                gamerTransform = g.transform;
                SiapkanHitboxTerpisahGamer();
            }
        }

        if (playerTransform == null)
        {
            UnitController uc = AmbilPlayerUnitController();
            if (uc != null) playerTransform = uc.transform;
        }
    }

    private bool CekInputInteraksiGamer()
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
            if (Physics.Raycast(ray, out RaycastHit hit, jarakBicaraGamer + 3f, ~0, QueryTriggerInteraction.Collide))
            {
                if ((hitboxTerpisahCollider != null && hit.collider == hitboxTerpisahCollider) ||
                    hit.transform == gamerTransform || hit.transform.IsChildOf(gamerTransform))
                {
                    return true;
                }
            }
        }
        return false;
    }

    // =========================================================================
    // MEMBUKA UI DIALOG BAWAAN ANYRPGCORE + FALLBACK ANTI-CRASH
    // =========================================================================
    private IEnumerator JalankanDialogAnyRPG(string dialogResourceName, string fallbackTeks, string fallbackTombol, Action onDialogSelesai)
    {
        sedangBukaDialog = true;
        SembunyikanPrompt();

        Dialog dlg = AmbilResourceAnyRPG<Dialog>(dialogResourceName);
        if (dlg == null)
        {
            yield return StartCoroutine(JalankanFallbackDialog(null, fallbackTeks, fallbackTombol));
            sedangBukaDialog = false;
            onDialogSelesai?.Invoke();
            yield break;
        }

        SiapkanProxyDialogAnyRPG();

        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();
        object uiManager = AmbilMember(gameManager, "UIManager");
        object dialogWindow = AmbilMember(uiManager, "dialogWindow");
        object dialogPanel = AmbilMember(dialogWindow, "CloseableWindowContents");
        object interactionManager = AmbilMember(gameManager, "InteractionManager");

        bool berhasilBukaAnyRPG = false;

        if (dialogWindow != null && dialogPanel != null && proxyInteractable != null)
        {
            try
            {
                if (interactionManager != null)
                {
                    SetMemberDinamis(interactionManager, "interactable", proxyInteractable);
                    SetMemberDinamis(interactionManager, "Interactable", proxyInteractable);
                    SetMemberDinamis(interactionManager, "currentInteractable", proxyInteractable);
                }

                // Isi seluruh field pada DialogPanel berdasarkan tipe datanya
                InjeksiFieldDialogPanelByType(dialogPanel, dlg, proxyInteractable, proxyDialogInteractable);

                // Panggil overload Setup(...) yang cocok (1, 2, atau 3 parameter)
                BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                foreach (MethodInfo m in dialogPanel.GetType().GetMethods(flags))
                {
                    if (m.Name != "Setup") continue;
                    ParameterInfo[] pars = m.GetParameters();
                    object[] args = new object[pars.Length];
                    bool cocok = true;

                    for (int i = 0; i < pars.Length; i++)
                    {
                        Type pType = pars[i].ParameterType;
                        if (pType == typeof(Dialog)) args[i] = dlg;
                        else if (pType == typeof(Interactable)) args[i] = proxyInteractable;
                        else if (proxyDialogInteractable != null && pType.IsInstanceOfType(proxyDialogInteractable)) args[i] = proxyDialogInteractable;
                        else if (pType == typeof(int)) args[i] = 0;
                        else if (pType == typeof(bool)) args[i] = false;
                        else { cocok = false; break; }
                    }

                    if (cocok)
                    {
                        m.Invoke(dialogPanel, args);
                        berhasilBukaAnyRPG = true;
                        break;
                    }
                }

                if (!ApakahWindowTerbuka(dialogWindow))
                {
                    InjeksiFieldDialogPanelByType(dialogPanel, dlg, proxyInteractable, proxyDialogInteractable);
                    MethodInfo openMethod = dialogWindow.GetType().GetMethod("OpenWindow", flags);
                    if (openMethod != null)
                    {
                        openMethod.Invoke(dialogWindow, null);
                        berhasilBukaAnyRPG = true;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Dunia 3] DialogPanel AnyRPG membutuhkan konteks NPC penuh ({ex.InnerException?.Message ?? ex.Message}), beralih ke dialog fallback.");
                berhasilBukaAnyRPG = false;
                TutupWindowAman(dialogWindow);
            }
        }

        if (berhasilBukaAnyRPG && ApakahWindowTerbuka(dialogWindow))
        {
            TMP_Text nameText = AmbilMember(dialogPanel, "characterNameText") as TMP_Text;
            if (nameText != null)
                nameText.text = namaObjekGamer;

            yield return null;

            while (ApakahWindowTerbuka(dialogWindow))
            {
                yield return null;
            }
        }
        else
        {
            yield return StartCoroutine(JalankanFallbackDialog(dlg, fallbackTeks, fallbackTombol));
        }

        TandaiDialogSelesaiDiAnyRPG(dlg);
        sedangBukaDialog = false;
        onDialogSelesai?.Invoke();
    }

    private void InjeksiFieldDialogPanelByType(object dialogPanel, Dialog dlg, Interactable inter, DialogInteractable dialogInter)
    {
        if (dialogPanel == null) return;
        Type t = dialogPanel.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        while (t != null)
        {
            foreach (FieldInfo f in t.GetFields(flags))
            {
                Type ft = f.FieldType;
                if (ft == typeof(Dialog))
                    f.SetValue(dialogPanel, dlg);
                else if (ft == typeof(Interactable))
                    f.SetValue(dialogPanel, inter);
                else if (dialogInter != null && ft != typeof(object) && ft.IsInstanceOfType(dialogInter))
                    f.SetValue(dialogPanel, dialogInter);
                else if (ft == typeof(int) && (f.Name.IndexOf("node", StringComparison.OrdinalIgnoreCase) >= 0 || f.Name.IndexOf("index", StringComparison.OrdinalIgnoreCase) >= 0))
                    f.SetValue(dialogPanel, 0);
            }
            t = t.BaseType;
        }
    }

    private void TutupWindowAman(object closeableWindow)
    {
        if (closeableWindow == null) return;
        try
        {
            MethodInfo closeM = closeableWindow.GetType().GetMethod("CloseWindow", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (closeM != null) closeM.Invoke(closeableWindow, null);
        }
        catch { }
    }

    private IEnumerator JalankanFallbackDialog(Dialog dlg, string fallbackTeks, string fallbackTombol)
    {
        CursorLockMode modeSebelum = Cursor.lockState;
        bool visibleSebelum = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        List<NodeDialogData> nodes = AmbilNodesDariAssetDialog(dlg, fallbackTeks, fallbackTombol);
        fallbackSpeakerText.text = namaObjekGamer;
        fallbackDialogObj.SetActive(true);

        for (int i = 0; i < nodes.Count; i++)
        {
            fallbackBodyText.text = nodes[i].teks;
            fallbackBtnText.text = nodes[i].tombol;
            klikFallbackLanjut = false;

            yield return null;

            while (!klikFallbackLanjut)
            {
                if (Keyboard.current != null &&
                    (Keyboard.current.spaceKey.wasPressedThisFrame ||
                     Keyboard.current.enterKey.wasPressedThisFrame ||
                     Keyboard.current.fKey.wasPressedThisFrame))
                {
                    klikFallbackLanjut = true;
                }
                yield return null;
            }
        }

        fallbackDialogObj.SetActive(false);
        Cursor.lockState = modeSebelum;
        Cursor.visible = visibleSebelum;
    }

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

                    if (string.IsNullOrWhiteSpace(desc)) desc = fallbackTeks;
                    if (string.IsNullOrWhiteSpace(nextOpt)) nextOpt = (i < rawList.Count - 1) ? "Lanjut" : fallbackTombol;

                    hasil.Add(new NodeDialogData { teks = desc, tombol = nextOpt });
                }
            }
        }

        if (hasil.Count == 0)
            hasil.Add(new NodeDialogData { teks = fallbackTeks, tombol = fallbackTombol });

        return hasil;
    }

    private bool ApakahWindowTerbuka(object closeableWindow)
    {
        if (closeableWindow == null) return false;
        if (AmbilMember(closeableWindow, "IsOpen") is bool isOpen)
            return isOpen;
        if (closeableWindow is Component comp)
            return comp.gameObject.activeInHierarchy;
        return false;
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

    public bool BolehMenambang()
    {
        return sudahDialog08Selesai;
    }

    public void OnPerubahanStokMineral()
    {
        if (!sudahDialog08Selesai || sudahDialog09Selesai) return;

        int emasSekarang = MiningInventoryManager.GetJumlah(MineralType.Emas);
        int progres = Mathf.Clamp(emasSekarang, 0, jumlahEmasDibutuhkan);
        SetObjectiveQuestAnyRPG(questDunia3, 1, progres);

        if (emasSekarang >= jumlahEmasDibutuhkan && !sudahKumpul3Emas)
        {
            sudahKumpul3Emas = true;
            TampilkanNotifikasi("3 Emas terkumpul! Kembali bicara dengan Gamer untuk menyerahkannya.", 7f);
        }
    }

    private void SelesaikanSemuaMisiDunia3()
    {
        if (sudahDialog09Selesai) return;
        sudahDialog09Selesai = true;

        MiningInventoryManager.AmbilMineral(MineralType.Emas, jumlahEmasDibutuhkan);
        if (MiningInventoryManager.Instance != null)
            MiningInventoryManager.Instance.TampilkanTasMineral(false);

        SetObjectiveQuestAnyRPG(questDunia3, 2, 1);
        SelesaikanDanTurnInQuest(questDunia3);

        string resToken = string.IsNullOrWhiteSpace(tokenResourceName) ? "TokenFigur" : tokenResourceName;
        string dispToken = string.IsNullOrWhiteSpace(tokenDisplayName) ? "Token Figur" : tokenDisplayName;
        TokenInventoryManager.TambahToken(resToken, dispToken, tokenIconOverride);

        SetPortalTampil(true);

        onQuestDunia3Selesai?.Invoke();
        TampilkanNotifikasi($"3 Emas diserahkan! {dispToken} diterima & Portal ke Alam Baka telah muncul!", 8f);
    }

    // =========================================================================
    // HELPER QUEST, PORTAL, REFLECTION & UI
    // =========================================================================
    private void SetPortalTampil(bool tampil)
    {
        if (portalKeAlamBaka == null) return;

        if (!portalKeAlamBaka.activeSelf)
            portalKeAlamBaka.SetActive(true);

        foreach (Collider c in portalKeAlamBaka.GetComponentsInChildren<Collider>(true))
            c.enabled = tampil;
        foreach (Renderer r in portalKeAlamBaka.GetComponentsInChildren<Renderer>(true))
            r.enabled = tampil;
        foreach (Light l in portalKeAlamBaka.GetComponentsInChildren<Light>(true))
            l.enabled = tampil;
        foreach (ParticleSystem ps in portalKeAlamBaka.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (tampil) ps.Play(true);
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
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

    private void AktifkanQuest(string questName)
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

    private void SetObjectiveQuestAnyRPG(string questName, int objectiveIndex, int nilaiBaru)
    {
        UnitController player = AmbilPlayerUnitController();
        object baseChar = player != null ? AmbilMember(player, "BaseCharacter") : null;
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        void UpdateQuestInstance(Quest q)
        {
            if (q == null) return;
            List<object> objs = AmbilDaftarObjective(q);
            if (objectiveIndex < 0 || objectiveIndex >= objs.Count) return;

            object obj = objs[objectiveIndex];
            PanggilMethodDinamis(obj, "SetCurrentAmount", baseChar, player, nilaiBaru, false);
            PropertyInfo cp = obj.GetType().GetProperty("CurrentAmount", flags);
            if (cp != null && cp.CanWrite) cp.SetValue(obj, nilaiBaru);
            PanggilMethodDinamis(q, "HandleObjectiveStatusUpdated", baseChar, player, nilaiBaru, false);
        }

        UpdateQuestInstance(AmbilResourceAnyRPG<Quest>(questName));
        foreach (object ql in AmbilSemuaQuestLogPemain())
        {
            UpdateQuestInstance(CariQuestDiQuestLog(ql, questName));
            PanggilMethodDinamis(ql, "HandleQuestLogUpdated", baseChar, player, nilaiBaru, false);
        }

        foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (mb == null) continue;
            string tName = mb.GetType().Name;
            if (tName.Contains("QuestTracker") || tName.Contains("QuestLog"))
            {
                foreach (string mName in new[] { "HandleQuestLogUpdated", "RefreshQuestTracker", "ShowQuests", "UpdateTracker" })
                {
                    MethodInfo m = mb.GetType().GetMethod(mName, flags, null, Type.EmptyTypes, null);
                    if (m != null) { try { m.Invoke(mb, null); } catch { } }
                }
            }
        }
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

    private void SetMemberDinamis(object target, string memberName, object value)
    {
        if (target == null) return;
        Type type = target.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        while (type != null)
        {
            PropertyInfo prop = type.GetProperty(memberName, flags);
            if (prop != null && prop.CanWrite)
            {
                try { prop.SetValue(target, value); } catch { }
                return;
            }
            FieldInfo field = type.GetField(memberName, flags);
            if (field != null)
            {
                try { field.SetValue(target, value); } catch { }
                return;
            }
            type = type.BaseType;
        }
    }

    private void BuatPromptDanFallbackUI()
    {
        GameObject canvasObj = new GameObject("World3_GamerPrompt_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 58;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        promptObj = new GameObject("Prompt_Gamer", typeof(RectTransform));
        promptObj.transform.SetParent(canvasObj.transform, false);
        promptObj.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.12f, 0.90f);

        Outline outl = promptObj.AddComponent<Outline>();
        outl.effectColor = new Color(0.95f, 0.78f, 0.25f, 0.9f);
        outl.effectDistance = new Vector2(1.2f, -1.2f);

        RectTransform rt = promptObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -72f);
        rt.sizeDelta = new Vector2(560f, 40f);

        GameObject txtObj = new GameObject("Text", typeof(RectTransform));
        txtObj.transform.SetParent(promptObj.transform, false);
        promptText = txtObj.AddComponent<TextMeshProUGUI>();
        promptText.fontSize = 15f;
        promptText.alignment = TextAlignmentOptions.Center;
        promptText.color = Color.white;
        RectTransform trt = txtObj.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        promptObj.SetActive(false);

        // Fallback Dialog Box (aktif otomatis hanya jika DialogPanel AnyRPG melempar exception)
        fallbackDialogObj = new GameObject("Fallback_DialogGamer", typeof(RectTransform));
        fallbackDialogObj.transform.SetParent(canvasObj.transform, false);
        fallbackDialogObj.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.12f, 0.96f);
        Outline dOut = fallbackDialogObj.AddComponent<Outline>();
        dOut.effectColor = new Color(0.92f, 0.75f, 0.25f, 0.95f);
        dOut.effectDistance = new Vector2(1.5f, -1.5f);

        RectTransform drt = fallbackDialogObj.GetComponent<RectTransform>();
        drt.anchorMin = new Vector2(0.5f, 0f);
        drt.anchorMax = new Vector2(0.5f, 0f);
        drt.pivot = new Vector2(0.5f, 0f);
        drt.anchoredPosition = new Vector2(0f, 28f);
        drt.sizeDelta = new Vector2(780f, 210f);

        GameObject spkHeader = new GameObject("Header", typeof(RectTransform));
        spkHeader.transform.SetParent(fallbackDialogObj.transform, false);
        spkHeader.AddComponent<Image>().color = new Color(0.14f, 0.18f, 0.25f, 1f);
        RectTransform shRect = spkHeader.GetComponent<RectTransform>();
        shRect.anchorMin = new Vector2(0f, 1f);
        shRect.anchorMax = new Vector2(1f, 1f);
        shRect.pivot = new Vector2(0.5f, 1f);
        shRect.anchoredPosition = Vector2.zero;
        shRect.sizeDelta = new Vector2(0f, 36f);

        GameObject spkTxtObj = new GameObject("SpeakerTMP", typeof(RectTransform));
        spkTxtObj.transform.SetParent(spkHeader.transform, false);
        fallbackSpeakerText = spkTxtObj.AddComponent<TextMeshProUGUI>();
        fallbackSpeakerText.text = namaObjekGamer;
        fallbackSpeakerText.fontSize = 16f;
        fallbackSpeakerText.fontStyle = FontStyles.Bold;
        fallbackSpeakerText.color = new Color(1f, 0.86f, 0.40f, 1f);
        fallbackSpeakerText.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform srt = spkTxtObj.GetComponent<RectTransform>();
        srt.anchorMin = Vector2.zero;
        srt.anchorMax = Vector2.one;
        srt.offsetMin = new Vector2(18f, 0f);
        srt.offsetMax = Vector2.zero;

        GameObject bodyObj = new GameObject("BodyTMP", typeof(RectTransform));
        bodyObj.transform.SetParent(fallbackDialogObj.transform, false);
        fallbackBodyText = bodyObj.AddComponent<TextMeshProUGUI>();
        fallbackBodyText.fontSize = 16f;
        fallbackBodyText.color = Color.white;
        fallbackBodyText.alignment = TextAlignmentOptions.TopLeft;
        fallbackBodyText.textWrappingMode = TextWrappingModes.Normal;
        RectTransform brt = bodyObj.GetComponent<RectTransform>();
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = Vector2.one;
        brt.offsetMin = new Vector2(20f, 58f);
        brt.offsetMax = new Vector2(-20f, -46f);

        GameObject btnObj = new GameObject("BtnNext", typeof(RectTransform));
        btnObj.transform.SetParent(fallbackDialogObj.transform, false);
        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = new Color(0.18f, 0.46f, 0.26f, 1f);
        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(1f, 0f);
        btnRect.anchorMax = new Vector2(1f, 0f);
        btnRect.pivot = new Vector2(1f, 0f);
        btnRect.anchoredPosition = new Vector2(-18f, 14f);
        btnRect.sizeDelta = new Vector2(360f, 36f);

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = btnImg;
        btn.onClick.AddListener(() => { klikFallbackLanjut = true; });

        GameObject btnTxtObj = new GameObject("BtnTMP", typeof(RectTransform));
        btnTxtObj.transform.SetParent(btnObj.transform, false);
        fallbackBtnText = btnTxtObj.AddComponent<TextMeshProUGUI>();
        fallbackBtnText.fontSize = 14f;
        fallbackBtnText.fontStyle = FontStyles.Bold;
        fallbackBtnText.color = Color.white;
        fallbackBtnText.alignment = TextAlignmentOptions.Center;
        RectTransform btrt = btnTxtObj.GetComponent<RectTransform>();
        btrt.anchorMin = Vector2.zero;
        btrt.anchorMax = Vector2.one;
        btrt.offsetMin = Vector2.zero;
        btrt.offsetMax = Vector2.zero;

        fallbackDialogObj.SetActive(false);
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