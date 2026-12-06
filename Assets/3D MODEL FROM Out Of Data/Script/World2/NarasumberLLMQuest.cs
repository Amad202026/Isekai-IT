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
using IsekaiIT.World2;

public class NarasumberLLMQuest : MonoBehaviour
{
    public static NarasumberLLMQuest Instance;

    [Header("1. Koneksi Server LLM (app.py)")]
    public string baseUrl = "http://127.0.0.1:5000";

    [Header("2. Pengaturan Quest AnyRPGCore (Wajib Sama dengan Resource Name)")]
    public string anyRpgQuestName = "04_Narasumber";
    public bool autoAcceptQuestJikaBelumAktif = true;

    [Header("3. Pengaturan Token Inventory")]
    public string tokenResourceName = "TokenSurat";
    public string tokenDisplayName = "Surat Ijin Tambang";
    [Tooltip("Opsional: isi jika ingin memaksa ikon tertentu di Tas Token")]
    public Sprite tokenIconOverride;

    [Header("4. Portal Kembali ke Alam Baka")]
    public GameObject portalKeAlamBaka;

    [Header("5. Pengaturan Interaksi")]
    public float jarakKlikKanan = 5f;

    [Header("6. Status 4 Tahap Misi (Otomatis)")]
    public bool tahap1_SudahTanyaNarasumber = false;
    public bool punyaBaterai = false;
    public bool tahap2_BateraiDiberikan = false;
    public bool punyaDinamo = false;
    public bool tahap3_DinamoDiberikan = false;
    public bool tahap4_TokenDiberikan = false;

    [Header("7. Event Tambahan (Opsional)")]
    public UnityEvent onQuestSelesai;

    private readonly List<ChatTurn> chatHistory = new List<ChatTurn>();
    private readonly List<string> unlockedFacts = new List<string>();
    private readonly List<string> chatLines = new List<string>();
    private bool playerDekatNPC = false;
    private bool sedangKirim = false;

    // UI Auto-Generated
    private GameObject promptInteractObj;
    private TextMeshProUGUI promptInteractText;
    private GameObject dialogPanel;
    private ScrollRect chatScrollRect;
    private TextMeshProUGUI chatLogText;
    private TMP_InputField chatInput;
    private Button btnKirim;
    private Button btnBeriBaterai;
    private Button btnBeriDinamo;

    // Pengunci kontrol AnyRPG
    private readonly List<Behaviour> komponenDikunci = new List<Behaviour>();
    private readonly List<PlayerInput> playerInputsDikunci = new List<PlayerInput>();
    private bool gameSedangDikunci = false;

    void Awake()
    {
        Instance = this;
        ApiClient.BaseUrl = baseUrl;
        SetPortalTampil(false);
    }

    void Start()
    {
        BuatChatUI();
        StartCoroutine(InisialisasiQuestAwal());
    }

    void OnDisable()
    {
        if (gameSedangDikunci)
            KunciKontrolGame(false);
    }

    IEnumerator InisialisasiQuestAwal()
    {
        for (int i = 0; i < 40; i++)
        {
            yield return new WaitForSeconds(0.2f);
            if (CobaResetDanAktifkanQuestAnyRPG())
            {
                // Sinkronkan ulang beberapa frame setelah AcceptQuest agar AnyRPG tidak menimpa jadi 1/1
                for (int j = 0; j < 4; j++)
                {
                    yield return new WaitForSeconds(0.2f);
                    SinkronkanSemuaObjectiveKeStatusAsli();
                }
                CekDiagnostikObjectiveAwal();
                yield break;
            }
        }
        Debug.LogWarning($"[AnyRPG Quest] Quest '{anyRpgQuestName}' belum berhasil diaktifkan. Pastikan Resource Name quest sesuai.");
    }

    void Update()
    {
        if (dialogPanel.activeSelf)
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != chatInput.gameObject)
            {
                chatInput.Select();
                chatInput.ActivateInputField();
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                TutupDialog();
            else if (Keyboard.current != null &&
                    (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame) &&
                    !sedangKirim)
                KirimPesanLLM();
            return;
        }

        if (playerDekatNPC && CekInputInteraksi(transform, jarakKlikKanan))
        {
            BukaDialog();
        }
    }

    // =========================================================================
    // KONTROL VISIBILITAS & INTERAKSI PORTAL ANYRPG SECARA AMAN
    // =========================================================================
    void SetPortalTampil(bool tampil)
    {
        if (portalKeAlamBaka == null) return;

        if (!portalKeAlamBaka.activeSelf)
            portalKeAlamBaka.SetActive(true);

        foreach (Renderer r in portalKeAlamBaka.GetComponentsInChildren<Renderer>(true))
            r.enabled = tampil;

        foreach (Collider c in portalKeAlamBaka.GetComponentsInChildren<Collider>(true))
            c.enabled = tampil;

        foreach (Light l in portalKeAlamBaka.GetComponentsInChildren<Light>(true))
            l.enabled = tampil;

        foreach (ParticleSystem ps in portalKeAlamBaka.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (tampil) ps.Play(true);
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    public static bool CekInputInteraksi(Transform targetObjek, float maxJarak)
    {
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            return true;

        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return false;

            Camera cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            if (cam == null) return false;

            Vector2 screenPos = (Cursor.lockState == CursorLockMode.Locked)
                ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
                : Mouse.current.position.ReadValue();

            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, maxJarak, ~0, QueryTriggerInteraction.Collide))
            {
                if (hit.transform == targetObjek || hit.transform.IsChildOf(targetObjek))
                    return true;
            }
        }
        return false;
    }

    // =========================================================================
    // PENGUNCI KONTROL PLAYER & HOTKEY ANYRPG SAAT MENGETIK
    // =========================================================================
    void KunciKontrolGame(bool kunci)
    {
        SetStatusTextInputAnyRPG(kunci);

        if (kunci && !gameSedangDikunci)
        {
            gameSedangDikunci = true;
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

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                Rigidbody rb = playerObj.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }

                foreach (Behaviour b in playerObj.GetComponentsInChildren<Behaviour>(true))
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
                if (b == null || !b.enabled || b == this) continue;
                string nama = b.GetType().Name;
                if (nama == "InputManager" || nama == "ControlsManager" || nama == "KeyBindManager" ||
                    nama == "PlayerController" || nama.Contains("CameraController"))
                {
                    b.enabled = false;
                    komponenDikunci.Add(b);
                }
            }

            if (TokenInventoryManager.Instance != null && TokenInventoryManager.Instance.enabled)
            {
                TokenInventoryManager.Instance.enabled = false;
                komponenDikunci.Add(TokenInventoryManager.Instance);
            }
        }
        else if (!kunci && gameSedangDikunci)
        {
            gameSedangDikunci = false;

            foreach (Behaviour b in komponenDikunci)
            {
                if (b != null) b.enabled = true;
            }
            komponenDikunci.Clear();

            foreach (PlayerInput pi in playerInputsDikunci)
            {
                if (pi != null) pi.ActivateInput();
            }
            playerInputsDikunci.Clear();
        }
    }

    void SetStatusTextInputAnyRPG(bool aktif)
    {
        SystemGameManager gm = FindFirstObjectByType<SystemGameManager>();
        if (gm == null) return;

        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        string[] managerNames = { "ControlsManager", "MyControlsManager", "InputManager", "MyInputManager" };

        foreach (string mName in managerNames)
        {
            object mgr = gm.GetType().GetProperty(mName, flags)?.GetValue(gm)
                      ?? gm.GetType().GetField(mName, flags)?.GetValue(gm);
            if (mgr == null) continue;

            Type t = mgr.GetType();
            PropertyInfo prop = t.GetProperty("TextInputActive", flags) ?? t.GetProperty("MyTextInputActive", flags);
            if (prop != null && prop.CanWrite)
                prop.SetValue(mgr, aktif);

            FieldInfo fld = t.GetField("textInputActive", flags);
            if (fld != null)
                fld.SetValue(mgr, aktif);
        }
    }

    public void TampilkanPrompt(string pesan)
    {
        if (promptInteractObj == null || dialogPanel.activeSelf) return;
        promptInteractText.text = pesan;
        promptInteractObj.SetActive(true);
    }

    public void SembunyikanPrompt()
    {
        if (promptInteractObj != null)
            promptInteractObj.SetActive(false);
    }

    public void AmbilSparepart(string itemId)
    {
        string id = itemId.Trim().ToLower();
        if (id == "baterai") punyaBaterai = true;
        if (id == "dinamo") punyaDinamo = true;

        SembunyikanPrompt();
        Debug.Log($"[Dunia 2] Sparepart diambil: {id}");
    }

    public void BukaDialog()
    {
        SembunyikanPrompt();
        dialogPanel.SetActive(true);
        KunciKontrolGame(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        RefreshTombolSerahkan();
        chatInput.Select();
        chatInput.ActivateInputField();
        StartCoroutine(ScrollKeBawah());
    }

    public void TutupDialog()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        dialogPanel.SetActive(false);
        KunciKontrolGame(false);

        if (playerDekatNPC)
            TampilkanPrompt("Tekan <b>[F]</b> untuk Bicara dengan Pak Wijoko");

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void KirimPesanLLM()
    {
        if (sedangKirim) return;
        string pesan = chatInput.text.Trim();
        if (string.IsNullOrEmpty(pesan)) return;

        chatInput.text = "";
        TambahLogChat($"<color=#8CE0FF><b>Kamu:</b></color> {pesan}");
        StartCoroutine(ProsesChatLLM(pesan));
    }

    IEnumerator ProsesChatLLM(string pesan)
    {
        sedangKirim = true;
        btnKirim.interactable = false;
        TambahLogChat("<color=#AAAAAA><i>Pak Wijoko sedang berpikir...</i></color>");

        ChatResponse res = null;
        string err = null;

        yield return ApiClient.PostChat(pesan, chatHistory, unlockedFacts,
            r => res = r,
            e => err = e);

        if (chatLines.Count > 0 && chatLines[chatLines.Count - 1].Contains("sedang berpikir"))
            chatLines.RemoveAt(chatLines.Count - 1);

        sedangKirim = false;
        btnKirim.interactable = true;

        if (res != null)
        {
            TambahLogChat($"<color=#FFD966><b>Pak Wijoko:</b></color> {res.reply}");
            chatHistory.Add(new ChatTurn { user = pesan, assistant = res.reply });
            if (chatHistory.Count > 6) chatHistory.RemoveAt(0);

            if (res.unlocked_facts != null)
            {
                foreach (string f in res.unlocked_facts)
                {
                    if (!unlockedFacts.Contains(f)) unlockedFacts.Add(f);
                }
            }

            if (!tahap1_SudahTanyaNarasumber && unlockedFacts.Contains("sparepart_benar"))
            {
                SelesaikanTahap1();
            }
        }
        else
        {
            TambahLogChat($"<color=#FF7777><i>[Server LLM Offline: {err}]</i></color>");
            TambahLogChat("<color=#FFD966><b>Pak Wijoko:</b></color> Mesin pembaca cuaca dan gempa kami dicuri. Saya butuh Dinamo dan Baterai dari gudang di dalam gedung ini!");
            if (!tahap1_SudahTanyaNarasumber)
                SelesaikanTahap1();
        }

        RefreshTombolSerahkan();
        chatInput.Select();
        chatInput.ActivateInputField();
    }

    void SelesaikanTahap1()
    {
        if (tahap1_SudahTanyaNarasumber) return;
        tahap1_SudahTanyaNarasumber = true;
        SetObjectiveAnyRPG(0, 1);
    }

    void RefreshTombolSerahkan()
    {
        if (btnBeriBaterai != null)
            btnBeriBaterai.gameObject.SetActive(punyaBaterai && !tahap2_BateraiDiberikan);

        if (btnBeriDinamo != null)
            btnBeriDinamo.gameObject.SetActive(punyaDinamo && !tahap3_DinamoDiberikan);
    }

    void SerahkanBaterai()
    {
        if (!punyaBaterai || tahap2_BateraiDiberikan) return;
        if (!tahap1_SudahTanyaNarasumber) SelesaikanTahap1();

        tahap2_BateraiDiberikan = true;
        SetObjectiveAnyRPG(1, 1);

        if (!tahap3_DinamoDiberikan)
            TambahLogChat("<color=#FFD966><b>Pak Wijoko:</b></color> Bagus! Baterai sudah saya pasang. Sekarang cari Dinamo di gudang dan berikan ke saya.");

        RefreshTombolSerahkan();
        CekSelesaiSemuaTahap();
    }

    void SerahkanDinamo()
    {
        if (!punyaDinamo || tahap3_DinamoDiberikan) return;
        if (!tahap1_SudahTanyaNarasumber) SelesaikanTahap1();

        tahap3_DinamoDiberikan = true;
        SetObjectiveAnyRPG(2, 1);

        if (!tahap2_BateraiDiberikan)
            TambahLogChat("<color=#FFD966><b>Pak Wijoko:</b></color> Mantap! Dinamo sudah terpasang. Sekarang cari Baterai di gudang dan berikan ke saya.");

        RefreshTombolSerahkan();
        CekSelesaiSemuaTahap();
    }

    void CekSelesaiSemuaTahap()
    {
        if (tahap2_BateraiDiberikan && tahap3_DinamoDiberikan && !tahap4_TokenDiberikan)
        {
            tahap4_TokenDiberikan = true;

            TambahLogChat("<color=#55FF55><b>Pak Wijoko:</b></color> Mesin cuaca dan gempa sudah menyala kembali! Ini <b>Surat Ijin Tambang</b> (TokenSurat) untukmu. Portal ke Alam Baka sudah muncul!");

            TokenInventoryManager.TambahToken(tokenResourceName, tokenDisplayName, tokenIconOverride);
            SetPortalTampil(true);
            SetObjectiveAnyRPG(3, 1);

            onQuestSelesai.Invoke();
        }
    }

    // =========================================================================
    // KONEKSI KE ANYRPGCORE QUEST & CHARACTER SAVE MANAGER (UNITY 6)
    // =========================================================================
    private Quest CariQuestAssetAnyRPG(string resourceName)
    {
        if (string.IsNullOrEmpty(resourceName)) return null;

        SystemGameManager gm = FindFirstObjectByType<SystemGameManager>();
        if (gm != null)
        {
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            object dataFactory = gm.GetType().GetProperty("SystemDataFactory", flags)?.GetValue(gm)
                              ?? gm.GetType().GetField("systemDataFactory", flags)?.GetValue(gm);
            if (dataFactory != null)
            {
                foreach (MethodInfo m in dataFactory.GetType().GetMethods(flags))
                {
                    if (m.Name == "GetResource" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
                    {
                        Quest q = m.MakeGenericMethod(typeof(Quest)).Invoke(dataFactory, new object[] { resourceName }) as Quest;
                        if (q != null) return q;
                    }
                }
            }
        }

        string bersih = resourceName.Replace(" ", "").Replace("_", "");
        foreach (Quest q in Resources.FindObjectsOfTypeAll<Quest>())
        {
            if (q == null) continue;
            string rName = (q.ResourceName ?? q.name).Replace(" ", "").Replace("_", "");
            if (rName.Equals(bersih, StringComparison.OrdinalIgnoreCase))
                return q;
        }
        return null;
    }

    private UnitController AmbilPlayerUnitController()
    {
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        SystemGameManager gm = FindFirstObjectByType<SystemGameManager>();
        if (gm != null)
        {
            foreach (string pmName in new[] { "PlayerManagerClient", "PlayerManager" })
            {
                object pm = gm.GetType().GetProperty(pmName, flags)?.GetValue(gm)
                         ?? gm.GetType().GetField(pmName, flags)?.GetValue(gm);
                if (pm == null) continue;

                UnitController uc = (pm.GetType().GetProperty("ActiveUnitController", flags)?.GetValue(pm)
                                  ?? pm.GetType().GetProperty("UnitController", flags)?.GetValue(pm)
                                  ?? pm.GetType().GetField("unitController", flags)?.GetValue(pm)) as UnitController;
                if (uc != null && uc.transform != transform && !uc.transform.IsChildOf(transform))
                    return uc;
            }
        }

        // Hanya ambil UnitController dengan mode Player atau tag Player (hindari IsOwner agar tidak tertukar NPC)
        foreach (UnitController uc in FindObjectsByType<UnitController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (uc == null || uc.transform == transform || uc.transform.IsChildOf(transform))
                continue;

            object mode = uc.GetType().GetProperty("UnitControllerMode", flags)?.GetValue(uc);
            if ((mode != null && mode.ToString() == "Player") || uc.CompareTag("Player"))
                return uc;
        }
        return null;
    }

    private object AmbilBaseCharacterPemain(UnitController playerUnit, BindingFlags flags)
    {
        if (playerUnit != null)
        {
            object bc = playerUnit.GetType().GetProperty("BaseCharacter", flags)?.GetValue(playerUnit);
            if (bc != null) return bc;
        }

        SystemGameManager gm = FindFirstObjectByType<SystemGameManager>();
        if (gm != null)
        {
            foreach (string pmName in new[] { "PlayerManagerClient", "PlayerManager" })
            {
                object pm = gm.GetType().GetProperty(pmName, flags)?.GetValue(gm)
                         ?? gm.GetType().GetField(pmName, flags)?.GetValue(gm);
                if (pm == null) continue;

                foreach (string charProp in new[] { "ActiveCharacter", "MyCharacter" })
                {
                    object bc = pm.GetType().GetProperty(charProp, flags)?.GetValue(pm);
                    if (bc != null) return bc;
                }
            }
        }
        return null;
    }

    private List<object> AmbilDaftarObjective(Quest quest)
    {
        List<object> hasil = new List<object>();
        if (quest == null) return hasil;

        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        Type qType = quest.GetType();

        IEnumerable steps = (qType.GetProperty("Steps", flags)?.GetValue(quest)
                          ?? qType.GetField("steps", flags)?.GetValue(quest)) as IEnumerable;

        if (steps != null)
        {
            foreach (object step in steps)
            {
                if (step == null) continue;
                IEnumerable objs = (step.GetType().GetProperty("QuestObjectives", flags)?.GetValue(step)
                                 ?? step.GetType().GetField("questObjectives", flags)?.GetValue(step)) as IEnumerable;
                if (objs != null)
                {
                    foreach (object obj in objs)
                        if (obj != null) hasil.Add(obj);
                }
            }
        }
        return hasil;
    }

    private bool CobaResetDanAktifkanQuestAnyRPG()
    {
        Quest questTemplate = CariQuestAssetAnyRPG(anyRpgQuestName);
        if (questTemplate == null) return false;

        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        UnitController playerUnit = AmbilPlayerUnitController();
        object baseChar = AmbilBaseCharacterPemain(playerUnit, flags);
        if (baseChar == null) return false;

        object questLog = baseChar.GetType().GetProperty("CharacterQuestLog", flags)?.GetValue(baseChar);
        if (questLog == null) return false;

        string namaResmiQuest = questTemplate.ResourceName ?? anyRpgQuestName;

        // 1. Bersihkan prerequisite pada ScriptableObject quest
        object prereqList = questTemplate.GetType().GetProperty("PrerequisiteConditions", flags)?.GetValue(questTemplate)
                         ?? questTemplate.GetType().GetField("prerequisiteConditions", flags)?.GetValue(questTemplate);
        if (prereqList is IList pList) pList.Clear();

        // Pastikan target Amount setiap objective bernilai 1 (jika 0, AnyRPG otomatis menampilkannya selesai)
        foreach (object obj in AmbilDaftarObjective(questTemplate))
        {
            Type oType = obj.GetType();
            FieldInfo amtField = oType.GetField("amount", flags);
            if (amtField != null && amtField.GetValue(obj) is int a && a <= 0)
                amtField.SetValue(obj, 1);
            PropertyInfo amtProp = oType.GetProperty("Amount", flags);
            if (amtProp != null && amtProp.CanWrite && amtProp.GetValue(obj) is int ap && ap <= 0)
                amtProp.SetValue(obj, 1);
        }

        // 2. Hapus cache lama 04_Narasumber dari CharacterQuestLog & CharacterSaveManager agar AcceptQuest membuat entri baru 0/1
        HapusEntriQuestDariObjek(questLog, namaResmiQuest, anyRpgQuestName, flags);
        object saveMgr = baseChar.GetType().GetProperty("CharacterSaveManager", flags)?.GetValue(baseChar);
        if (saveMgr != null)
        {
            HapusEntriQuestDariObjek(saveMgr, namaResmiQuest, anyRpgQuestName, flags);
            object saveData = saveMgr.GetType().GetProperty("SaveData", flags)?.GetValue(saveMgr)
                           ?? saveMgr.GetType().GetField("saveData", flags)?.GetValue(saveMgr);
            if (saveData != null)
                HapusEntriQuestDariObjek(saveData, namaResmiQuest, anyRpgQuestName, flags);
        }

        // 3. Panggil AcceptQuest resmi pada CharacterQuestLog pemain
        if (autoAcceptQuestJikaBelumAktif)
        {
            bool invoked = false;
            foreach (MethodInfo m in questLog.GetType().GetMethods(flags))
            {
                if (m.Name != "AcceptQuest") continue;
                ParameterInfo[] p = m.GetParameters();
                if (p.Length == 2 && p[0].ParameterType.IsAssignableFrom(typeof(Quest)) && p[1].ParameterType == typeof(bool))
                {
                    m.Invoke(questLog, new object[] { questTemplate, true });
                    invoked = true;
                    break;
                }
            }
            if (!invoked)
            {
                foreach (MethodInfo m in questLog.GetType().GetMethods(flags))
                {
                    if (m.Name != "AcceptQuest") continue;
                    ParameterInfo[] p = m.GetParameters();
                    if (p.Length == 1 && p[0].ParameterType.IsAssignableFrom(typeof(Quest)))
                    {
                        m.Invoke(questLog, new object[] { questTemplate });
                        break;
                    }
                }
            }
        }

        SinkronkanSemuaObjectiveKeStatusAsli();
        RefreshUIQuestLogDanTracker(questLog, flags);
        Debug.Log($"[AnyRPG Quest] Quest '{namaResmiQuest}' berhasil diaktifkan pada Player ({playerUnit?.name})!");
        return true;
    }

    private void HapusEntriQuestDariObjek(object targetObj, string nama1, string nama2, BindingFlags flags)
    {
        if (targetObj == null) return;

        bool CocokNama(string kandidat)
        {
            if (string.IsNullOrEmpty(kandidat)) return false;
            string k = kandidat.Replace(" ", "").Replace("_", "");
            string n1 = (nama1 ?? "").Replace(" ", "").Replace("_", "");
            string n2 = (nama2 ?? "").Replace(" ", "").Replace("_", "");
            return k.Equals(n1, StringComparison.OrdinalIgnoreCase) || k.Equals(n2, StringComparison.OrdinalIgnoreCase);
        }

        foreach (FieldInfo f in targetObj.GetType().GetFields(flags))
        {
            object val = null;
            try { val = f.GetValue(targetObj); } catch { }
            if (val == null) continue;

            if (val is IDictionary dict)
            {
                List<object> keysHapus = new List<object>();
                foreach (DictionaryEntry entry in dict)
                {
                    if (entry.Key is string ks && CocokNama(ks))
                        keysHapus.Add(entry.Key);
                }
                foreach (object k in keysHapus)
                    dict.Remove(k);
            }
            else if (val is IList list && !(val is Array))
            {
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    object item = list[i];
                    if (item == null) continue;
                    string qName = item.GetType().GetProperty("QuestName", flags)?.GetValue(item) as string
                                ?? item.GetType().GetField("QuestName", flags)?.GetValue(item) as string
                                ?? item.GetType().GetField("questName", flags)?.GetValue(item) as string;
                    if (CocokNama(qName))
                        list.RemoveAt(i);
                }
            }
        }
    }

    private void CekDiagnostikObjectiveAwal()
    {
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        UnitController playerUnit = AmbilPlayerUnitController();
        object baseChar = AmbilBaseCharacterPemain(playerUnit, flags);
        Quest q = CariQuestAssetAnyRPG(anyRpgQuestName);
        if (q == null || baseChar == null) return;

        List<object> objs = AmbilDaftarObjective(q);
        for (int i = 0; i < objs.Count; i++)
        {
            object obj = objs[i];
            int cur = 0;
            MethodInfo getCur = obj.GetType().GetMethod("GetCurrentAmount", flags);
            if (getCur != null)
            {
                ParameterInfo[] pars = getCur.GetParameters();
                if (pars.Length == 1 && pars[0].ParameterType.IsInstanceOfType(baseChar))
                    cur = (int)getCur.Invoke(obj, new object[] { baseChar });
                else if (pars.Length == 0)
                    cur = (int)getCur.Invoke(obj, null);
            }
            if (cur > 0)
            {
                Debug.LogWarning($"[AnyRPG Quest] Objective #{i + 1} bertipe '{obj.GetType().Name}' otomatis mengembalikan {cur}/1 dari konfigurasi Inspector Quest.");
            }
        }
    }

    public void SinkronkanSemuaObjectiveKeStatusAsli()
    {
        SetObjectiveAnyRPG(0, tahap1_SudahTanyaNarasumber ? 1 : 0);
        SetObjectiveAnyRPG(1, tahap2_BateraiDiberikan ? 1 : 0);
        SetObjectiveAnyRPG(2, tahap3_DinamoDiberikan ? 1 : 0);
        SetObjectiveAnyRPG(3, tahap4_TokenDiberikan ? 1 : 0);
    }

    public void SetObjectiveAnyRPG(int indexObjective, int nilaiBaru)
    {
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        UnitController playerUnit = AmbilPlayerUnitController();
        object baseChar = AmbilBaseCharacterPemain(playerUnit, flags);

        Quest targetQuest = CariQuestAssetAnyRPG(anyRpgQuestName);
        if (targetQuest == null) return;

        List<object> objectives = AmbilDaftarObjective(targetQuest);
        if (objectives.Count == 0) return;

        int targetIdx = Mathf.Clamp(indexObjective, 0, objectives.Count - 1);
        object obj = objectives[targetIdx];

        // 1. Update via SetCurrentAmount(BaseCharacter, int) resmi AnyRPG
        PanggilMethodDinamis(obj, "SetCurrentAmount", baseChar, playerUnit, nilaiBaru, false);

        // 2. Update langsung nilai Amount di seluruh QuestObjectiveSaveData pada CharacterSaveManager & SaveData
        if (baseChar != null)
        {
            string namaResmiQuest = targetQuest.ResourceName ?? anyRpgQuestName;
            object saveMgr = baseChar.GetType().GetProperty("CharacterSaveManager", flags)?.GetValue(baseChar);
            if (saveMgr != null)
            {
                SetNilaiObjectiveDiKontainer(saveMgr, namaResmiQuest, targetIdx, nilaiBaru, flags);
                object saveData = saveMgr.GetType().GetProperty("SaveData", flags)?.GetValue(saveMgr)
                               ?? saveMgr.GetType().GetField("saveData", flags)?.GetValue(saveMgr);
                if (saveData != null)
                    SetNilaiObjectiveDiKontainer(saveData, namaResmiQuest, targetIdx, nilaiBaru, flags);
            }
        }

        if (nilaiBaru >= 1)
        {
            PanggilMethodDinamis(targetQuest, "HandleObjectiveStatusUpdated", baseChar, playerUnit, nilaiBaru, false);
            PanggilMethodDinamis(targetQuest, "CheckCompletion", baseChar, playerUnit, nilaiBaru, false);
        }

        object questLog = baseChar?.GetType().GetProperty("CharacterQuestLog", flags)?.GetValue(baseChar);
        RefreshUIQuestLogDanTracker(questLog, flags);
    }

    private void SetNilaiObjectiveDiKontainer(object kontainer, string questName, int objectiveIndex, int nilaiBaru, BindingFlags flags)
    {
        if (kontainer == null) return;
        string targetBersih = questName.Replace(" ", "").Replace("_", "");

        foreach (FieldInfo f in kontainer.GetType().GetFields(flags))
        {
            object val = null;
            try { val = f.GetValue(kontainer); } catch { }
            if (val == null) continue;

            if (val is IDictionary dict)
            {
                foreach (DictionaryEntry entry in dict)
                {
                    if (entry.Key == null || entry.Value == null) continue;
                    string kBersih = entry.Key.ToString().Replace(" ", "").Replace("_", "");
                    if (!kBersih.Equals(targetBersih, StringComparison.OrdinalIgnoreCase)) continue;

                    UpdateObjSaveDataDalamQuestSave(entry.Value, objectiveIndex, nilaiBaru, flags);
                }
            }
            else if (val is IList list && !(val is Array))
            {
                foreach (object item in list)
                {
                    if (item == null) continue;
                    string qName = item.GetType().GetProperty("QuestName", flags)?.GetValue(item) as string
                                ?? item.GetType().GetField("QuestName", flags)?.GetValue(item) as string
                                ?? item.GetType().GetField("questName", flags)?.GetValue(item) as string;
                    if (qName != null && qName.Replace(" ", "").Replace("_", "").Equals(targetBersih, StringComparison.OrdinalIgnoreCase))
                    {
                        UpdateObjSaveDataDalamQuestSave(item, objectiveIndex, nilaiBaru, flags);
                    }
                }
            }
        }
    }

    private void UpdateObjSaveDataDalamQuestSave(object qSaveOrDict, int objectiveIndex, int nilaiBaru, BindingFlags flags)
    {
        if (qSaveOrDict == null) return;

        // Jika qSaveOrDict sudah berupa Dictionary objective
        if (qSaveOrDict is IDictionary directDict)
        {
            int idx = 0;
            foreach (object v in directDict.Values)
            {
                if (v is IDictionary subDict)
                {
                    foreach (object subVal in subDict.Values)
                    {
                        if (idx == objectiveIndex) SetAmountPadaObjSaveData(subVal, nilaiBaru, flags);
                        idx++;
                    }
                }
                else
                {
                    if (idx == objectiveIndex) SetAmountPadaObjSaveData(v, nilaiBaru, flags);
                    idx++;
                }
            }
            return;
        }

        // Jika qSaveOrDict adalah QuestSaveData
        foreach (FieldInfo qf in qSaveOrDict.GetType().GetFields(flags))
        {
            object objCol = qf.GetValue(qSaveOrDict);
            if (objCol is IList objList && objectiveIndex < objList.Count && objList[objectiveIndex] != null)
            {
                SetAmountPadaObjSaveData(objList[objectiveIndex], nilaiBaru, flags);
            }
            else if (objCol is IDictionary objDict)
            {
                int idx = 0;
                foreach (object val in objDict.Values)
                {
                    if (idx == objectiveIndex && val != null)
                    {
                        SetAmountPadaObjSaveData(val, nilaiBaru, flags);
                        break;
                    }
                    idx++;
                }
            }
        }
    }

    private void SetAmountPadaObjSaveData(object objSaveData, int nilaiBaru, BindingFlags flags)
    {
        if (objSaveData == null) return;
        PropertyInfo amtProp = objSaveData.GetType().GetProperty("Amount", flags);
        if (amtProp != null && amtProp.CanWrite) amtProp.SetValue(objSaveData, nilaiBaru);
        FieldInfo amtField = objSaveData.GetType().GetField("amount", flags);
        if (amtField != null) amtField.SetValue(objSaveData, nilaiBaru);
    }

    private void RefreshUIQuestLogDanTracker(object questLog, BindingFlags flags)
    {
        if (questLog != null)
        {
            foreach (string mName in new[] { "HandleQuestLogUpdated", "OnQuestLogUpdated", "UpdateQuestTracker" })
            {
                MethodInfo m = questLog.GetType().GetMethod(mName, flags, null, Type.EmptyTypes, null);
                if (m != null) { try { m.Invoke(questLog, null); } catch { } }
            }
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
                else if (parameters[i].HasDefaultValue) args[i] = parameters[i].DefaultValue;
                else { cocok = false; break; }
            }

            if (cocok)
            {
                try { m.Invoke(target, args); } catch { }
                return;
            }
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") || other.transform.root.CompareTag("Player"))
        {
            playerDekatNPC = true;
            TampilkanPrompt("Tekan <b>[F]</b> untuk Bicara dengan Pak Wijoko");
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player") || other.transform.root.CompareTag("Player"))
        {
            playerDekatNPC = false;
            SembunyikanPrompt();
        }
    }

    // =========================================================================
    // PEMBUAT UI CHAT & PROMPT INTERAKSI ATAS LAYAR
    // =========================================================================
    void TambahLogChat(string line)
    {
        chatLines.Add(line);
        while (chatLines.Count > 30) chatLines.RemoveAt(0);
        if (chatLogText != null)
            chatLogText.text = string.Join("\n\n", chatLines);

        if (dialogPanel != null && dialogPanel.activeInHierarchy)
            StartCoroutine(ScrollKeBawah());
    }

    IEnumerator ScrollKeBawah()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        if (chatScrollRect != null)
            chatScrollRect.verticalNormalizedPosition = 0f;
    }

    void BuatChatUI()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        GameObject canvasObj = new GameObject("World2_Chat_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        promptInteractObj = BuatPanel(canvasObj.transform, "Prompt_Bicara", new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(480f, 40f), new Color(0.06f, 0.08f, 0.12f, 0.88f));
        Outline promptOutline = promptInteractObj.AddComponent<Outline>();
        promptOutline.effectColor = new Color(0.85f, 0.70f, 0.30f, 0.85f);
        promptOutline.effectDistance = new Vector2(1.2f, -1.2f);

        promptInteractText = BuatTMPText(promptInteractObj.transform, "", 15, TextAlignmentOptions.Center, Color.white);
        promptInteractObj.SetActive(false);

        dialogPanel = BuatPanel(canvasObj.transform, "Panel_Wawancara", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740, 450), new Color(0.08f, 0.10f, 0.14f, 0.97f));

        GameObject header = BuatPanel(dialogPanel.transform, "Header", new Vector2(0.5f, 1f), new Vector2(0, -15), new Vector2(700, 36), new Color(0.18f, 0.34f, 0.54f, 1f));
        TextMeshProUGUI title = BuatTMPText(header.transform, "PAK WIJOKO - KANTOR DINAS", 16, TextAlignmentOptions.Center, Color.white);
        title.fontStyle = FontStyles.Bold;

        GameObject scrollObj = BuatPanel(dialogPanel.transform, "ChatScrollView", new Vector2(0.5f, 1f), new Vector2(0, -58), new Vector2(700, 260), new Color(0.04f, 0.05f, 0.07f, 0.96f));
        chatScrollRect = scrollObj.AddComponent<ScrollRect>();
        chatScrollRect.horizontal = false;
        chatScrollRect.vertical = true;
        chatScrollRect.movementType = ScrollRect.MovementType.Clamped;
        chatScrollRect.scrollSensitivity = 28f;

        GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform));
        viewportObj.transform.SetParent(scrollObj.transform, false);
        RectTransform vpRect = viewportObj.GetComponent<RectTransform>();
        vpRect.anchorMin = Vector2.zero;
        vpRect.anchorMax = Vector2.one;
        vpRect.offsetMin = Vector2.zero;
        vpRect.offsetMax = new Vector2(-14, 0);
        viewportObj.AddComponent<RectMask2D>();
        chatScrollRect.viewport = vpRect;

        GameObject contentObj = new GameObject("Content", typeof(RectTransform));
        contentObj.transform.SetParent(viewportObj.transform, false);
        RectTransform contentRect = contentObj.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = new Vector2(0f, 0f);

        VerticalLayoutGroup vlg = contentObj.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(14, 14, 12, 12);
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = contentObj.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        chatScrollRect.content = contentRect;

        GameObject textObj = new GameObject("ChatLogText", typeof(RectTransform));
        textObj.transform.SetParent(contentObj.transform, false);
        chatLogText = textObj.AddComponent<TextMeshProUGUI>();
        chatLogText.fontSize = 15.5f;
        chatLogText.alignment = TextAlignmentOptions.TopLeft;
        chatLogText.color = Color.white;
        chatLogText.textWrappingMode = TextWrappingModes.Normal;

        GameObject sbObj = BuatPanel(scrollObj.transform, "Scrollbar", new Vector2(1f, 0.5f), new Vector2(0, 0), new Vector2(12, 260), new Color(0.14f, 0.16f, 0.20f, 1f));
        Scrollbar sb = sbObj.AddComponent<Scrollbar>();
        sb.direction = Scrollbar.Direction.BottomToTop;

        GameObject handleObj = new GameObject("Handle", typeof(RectTransform));
        handleObj.transform.SetParent(sbObj.transform, false);
        Image handleImg = handleObj.AddComponent<Image>();
        handleImg.color = new Color(0.45f, 0.55f, 0.70f, 1f);
        RectTransform handleRect = handleObj.GetComponent<RectTransform>();
        handleRect.anchorMin = Vector2.zero;
        handleRect.anchorMax = Vector2.one;
        handleRect.offsetMin = new Vector2(2, 2);
        handleRect.offsetMax = new Vector2(-2, -2);
        sb.handleRect = handleRect;
        sb.targetGraphic = handleImg;

        chatScrollRect.verticalScrollbar = sb;
        chatScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        TambahLogChat("<color=#FFD966><b>Pak Wijoko:</b></color> Selamat datang di Kantor Dinas. Silakan tanya apa yang mau kami buat dan apa yang dibutuhkan.");

        chatInput = BuatTMPInput(dialogPanel.transform, new Vector2(0f, 0f), new Vector2(20, 72), new Vector2(545, 42), "Ketik pertanyaan (contoh: Kalian mau buat apa? Butuh sparepart apa?)...");

        btnKirim = BuatButton(dialogPanel.transform, "Kirim", new Vector2(1f, 0f), new Vector2(-20, 72), new Vector2(140, 42), new Color(0.18f, 0.58f, 0.30f, 1f));
        btnKirim.onClick.AddListener(KirimPesanLLM);

        btnBeriBaterai = BuatButton(dialogPanel.transform, "Berikan Baterai", new Vector2(0f, 0f), new Vector2(20, 18), new Vector2(190, 42), new Color(0.85f, 0.52f, 0.10f, 1f));
        btnBeriBaterai.onClick.AddListener(SerahkanBaterai);
        btnBeriBaterai.gameObject.SetActive(false);

        btnBeriDinamo = BuatButton(dialogPanel.transform, "Berikan Dinamo", new Vector2(0f, 0f), new Vector2(222, 18), new Vector2(190, 42), new Color(0.85f, 0.52f, 0.10f, 1f));
        btnBeriDinamo.onClick.AddListener(SerahkanDinamo);
        btnBeriDinamo.gameObject.SetActive(false);

        Button btnTutup = BuatButton(dialogPanel.transform, "Tutup [ESC]", new Vector2(1f, 0f), new Vector2(-20, 18), new Vector2(140, 42), new Color(0.68f, 0.20f, 0.20f, 1f));
        btnTutup.onClick.AddListener(TutupDialog);

        dialogPanel.SetActive(false);
    }

    GameObject BuatPanel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    TextMeshProUGUI BuatTMPText(Transform parent, string content, float size, TextAlignmentOptions align, Color color)
    {
        GameObject go = new GameObject("TextTMP", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = content;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return t;
    }

    Button BuatButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = BuatPanel(parent, "Btn_" + label, anchor, pos, size, color);
        Button btn = go.AddComponent<Button>();
        TextMeshProUGUI t = BuatTMPText(go.transform, label, 15, TextAlignmentOptions.Center, Color.white);
        t.fontStyle = FontStyles.Bold;
        return btn;
    }

    TMP_InputField BuatTMPInput(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string placeholder)
    {
        GameObject go = BuatPanel(parent, "TMP_InputChat", anchor, pos, size, Color.white);
        TMP_InputField input = go.AddComponent<TMP_InputField>();

        GameObject textArea = new GameObject("TextArea", typeof(RectTransform));
        textArea.transform.SetParent(go.transform, false);
        RectTransform taRect = textArea.GetComponent<RectTransform>();
        taRect.anchorMin = Vector2.zero;
        taRect.anchorMax = Vector2.one;
        taRect.offsetMin = new Vector2(10, 4);
        taRect.offsetMax = new Vector2(-10, -4);
        textArea.AddComponent<RectMask2D>();

        TextMeshProUGUI ph = BuatTMPText(textArea.transform, placeholder, 14, TextAlignmentOptions.MidlineLeft, new Color(0.45f, 0.45f, 0.45f, 1f));
        TextMeshProUGUI txt = BuatTMPText(textArea.transform, "", 15, TextAlignmentOptions.MidlineLeft, Color.black);
        txt.richText = false;

        input.textViewport = taRect;
        input.placeholder = ph;
        input.textComponent = txt;
        return input;
    }
}