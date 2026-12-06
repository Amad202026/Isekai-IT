using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using AnyRPG;

public class Dunia1HutanController : MonoBehaviour
{
    [Header("Pengaturan Quest & Token")]
    public string namaQuest = "02_HutanKarhutla";
    public string namaQuestSebelumnya = "01_BerkatGoddess";
    public string namaItemTokenBibit = "TokenBibit";
    public string namaTampilanToken = "Token Bibit";

    [Header("Serangan Pemain (Tanpa Senjata)")]
    public int damagePukulanPemain = 50;
    public float jarakPukulan = 4.0f;
    public float cooldownPukul = 0.5f;
    public Key tombolPukul = Key.F;

    [Header("Objek 3D Dunia 1")]
    public GameObject efekApiKebakaran;
    public GameObject grupHutanTerbakar;
    public GameObject grupHutanHijau;
    public GameObject portalKeAlamBaka;

    [Header("UI Opsional & Shortcut Demo")]
    public TMP_Text teksPetunjukLayar;
    public GameObject panelKartuRewardBibit;
    public Key tombolShortcutDemo = Key.F9;

    [Header("Event Tambahan")]
    public UnityEvent onMenangDapatTokenDanPortalMuncul;

    private bool musuhSudahKalah = false;
    private float timerPukul = 0f;
    private string pesanLayar = "Dekati Pembakar Hutan lalu tekan [Klik Kiri] atau [F] untuk menyerang!";
    private MusuhStandalone musuhAktif;
    private SystemGameManager gameManager;

    private void OnValidate()
    {
        if ((int)tombolShortcutDemo < 0 || (int)tombolShortcutDemo > 110) tombolShortcutDemo = Key.F9;
        if ((int)tombolPukul < 0 || (int)tombolPukul > 110) tombolPukul = Key.F;
    }

    private void Start()
    {
        if ((int)tombolShortcutDemo < 0 || (int)tombolShortcutDemo > 110) tombolShortcutDemo = Key.F9;
        if ((int)tombolPukul < 0 || (int)tombolPukul > 110) tombolPukul = Key.F;

        gameManager = FindFirstObjectByType<SystemGameManager>();
        musuhAktif = FindFirstObjectByType<MusuhStandalone>();

        if (efekApiKebakaran != null) efekApiKebakaran.SetActive(true);
        if (grupHutanTerbakar != null) grupHutanTerbakar.SetActive(true);
        if (grupHutanHijau != null) grupHutanHijau.SetActive(false);
        if (panelKartuRewardBibit != null) panelKartuRewardBibit.SetActive(false);

        SetStatusPortal(false);
        SetPesan(pesanLayar);

        StartCoroutine(SinkronkanStatusSaatMasuk());
    }

    private IEnumerator SinkronkanStatusSaatMasuk()
    {
        yield return new WaitForSeconds(0.6f);

        if (TokenInventoryManager.SudahPunyaToken(namaItemTokenBibit) || CekStepQuestSudahSelesai(namaQuest, 0))
        {
            musuhSudahKalah = true;
            if (musuhAktif != null) Destroy(musuhAktif.gameObject);
            if (efekApiKebakaran != null) efekApiKebakaran.SetActive(false);
            if (grupHutanTerbakar != null) grupHutanTerbakar.SetActive(false);
            if (grupHutanHijau != null) grupHutanHijau.SetActive(true);

            SelesaikanStepQuestByIndex(0);
            SetStatusPortal(true);
            SetPesan("Misi Hutan selesai! Masuk portal untuk melapor ke Goddess di Alam Baka.");
        }
    }

    private void Update()
    {
        if (timerPukul > 0f) timerPukul -= Time.deltaTime;

        if (Keyboard.current != null && tombolShortcutDemo != Key.None)
        {
            bool f9 = ((int)tombolShortcutDemo > 0 && (int)tombolShortcutDemo <= 110)
                ? Keyboard.current[tombolShortcutDemo].wasPressedThisFrame
                : Keyboard.current.f9Key.wasPressedThisFrame;

            if (f9)
            {
                AktifkanModeDemoReward();
                return;
            }
        }

        if (musuhAktif == null && !musuhSudahKalah)
            musuhAktif = FindFirstObjectByType<MusuhStandalone>();

        bool klikMouse = Mouse.current != null
            && Mouse.current.leftButton.wasPressedThisFrame
            && !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());

        bool tekanF = Keyboard.current != null
            && tombolPukul != Key.None
            && (int)tombolPukul <= 110
            && Keyboard.current[tombolPukul].wasPressedThisFrame;

        if ((klikMouse || tekanF) && timerPukul <= 0f)
        {
            LakukanSeranganPemain();
        }
    }

    private void LakukanSeranganPemain()
    {
        UnitController player = AmbilPlayerUnitController();
        if (player == null) return;

        timerPukul = cooldownPukul;

        Animator anim = player.GetComponentInChildren<Animator>();
        if (anim != null)
        {
            string[] kandidatTrigger = { "Attack", "Attack1", "Ability", "Punch", "Cast" };
            foreach (string namaTrigger in kandidatTrigger)
            {
                if (PunyaTrigger(anim, namaTrigger))
                {
                    anim.SetTrigger(namaTrigger);
                    break;
                }
            }
        }

        StartCoroutine(AnimasiAyunPukulan(player.transform));

        if (musuhSudahKalah || musuhAktif == null)
        {
            SetPesan("Pukul! (Tidak ada musuh di dekatmu)");
            return;
        }

        Vector3 arah = musuhAktif.transform.position - player.transform.position;
        arah.y = 0f;
        if (arah.magnitude <= jarakPukulan)
        {
            if (arah.sqrMagnitude > 0.001f)
                player.transform.rotation = Quaternion.LookRotation(arah.normalized);

            musuhAktif.TerimaDamage(damagePukulanPemain);
            if (!musuhSudahKalah)
                SetPesan($"Kena {musuhAktif.namaTampilan}! -{damagePukulanPemain} HP (Sisa HP: {musuhAktif.currentHP}/{musuhAktif.maxHP})");
        }
        else
        {
            SetPesan($"Pukul meleset! Dekati {musuhAktif.namaTampilan} lebih dekat lalu tekan [F].");
        }
    }

    private IEnumerator AnimasiAyunPukulan(Transform targetTransform)
    {
        if (targetTransform == null) yield break;
        Vector3 dorong = targetTransform.forward * 0.25f;
        targetTransform.position += dorong;
        yield return new WaitForSeconds(0.1f);
        if (targetTransform != null)
            targetTransform.position -= dorong;
    }

    private bool PunyaTrigger(Animator animator, string triggerName)
    {
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Trigger && p.name == triggerName)
                return true;
        }
        return false;
    }

    public void ProsesMenangKalahkanMusuh()
    {
        if (musuhSudahKalah) return;
        musuhSudahKalah = true;

        if (musuhAktif != null)
            Destroy(musuhAktif.gameObject);

        // 1. Api padam & hutan hijau aktif
        if (efekApiKebakaran != null) efekApiKebakaran.SetActive(false);
        if (grupHutanTerbakar != null) grupHutanTerbakar.SetActive(false);
        if (grupHutanHijau != null) grupHutanHijau.SetActive(true);

        // 2. Masukkan TokenBibit ke Tas Token 3-Slot
        TokenInventoryManager.TambahToken(namaItemTokenBibit, namaTampilanToken);

        // 3. Centang Step 1 Quest (1/1)
        SelesaikanStepQuestByIndex(0);

        // 4. Nyalakan Portal kembali ke Alam Baka
        SetStatusPortal(true);

        if (panelKartuRewardBibit != null)
            panelKartuRewardBibit.SetActive(true);

        onMenangDapatTokenDanPortalMuncul?.Invoke();
        SetPesan("Pembakar Hutan kalah! Api padam, Token Bibit masuk ke Tas Token, & Portal terbuka!");
    }

    [ContextMenu("Mode Demo - Langsung Menang & Summon Portal")]
    public void AktifkanModeDemoReward()
    {
        ProsesMenangKalahkanMusuh();
    }

    private void SetStatusPortal(bool nyala)
    {
        if (portalKeAlamBaka == null) return;

        if (!portalKeAlamBaka.activeSelf)
            portalKeAlamBaka.SetActive(true);

        foreach (Collider col in portalKeAlamBaka.GetComponentsInChildren<Collider>(true))
            col.enabled = nyala;
        foreach (Renderer rend in portalKeAlamBaka.GetComponentsInChildren<Renderer>(true))
            rend.enabled = nyala;
        for (int i = 0; i < portalKeAlamBaka.transform.childCount; i++)
            portalKeAlamBaka.transform.GetChild(i).gameObject.SetActive(nyala);

        if (nyala)
        {
            foreach (ParticleSystem ps in portalKeAlamBaka.GetComponentsInChildren<ParticleSystem>(true))
                ps.Play(true);
        }
    }

    private void SetPesan(string teks)
    {
        pesanLayar = teks;
        if (teksPetunjukLayar != null) teksPetunjukLayar.text = teks;
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(pesanLayar)) return;
        GUIStyle boxStyle = new GUIStyle(GUI.skin.box) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect((Screen.width - 680f) * 0.5f, 18f, 680f, 34f), pesanLayar, boxStyle);
    }

    // --- Operasi Quest AnyRPG ---

    private UnitController AmbilPlayerUnitController()
    {
        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();
        if (gameManager != null)
        {
            string[] namaPlayerMgr = { "PlayerManagerClient", "PlayerManager" };
            foreach (string pmName in namaPlayerMgr)
            {
                object pm = AmbilMember(gameManager, pmName);
                if (pm == null) continue;
                UnitController uc = (AmbilMember(pm, "UnitController") ?? AmbilMember(pm, "ActiveUnitController")) as UnitController;
                if (uc != null) return uc;
            }
        }

        UnitController kandidatPertama = null;
        foreach (UnitController uc in FindObjectsByType<UnitController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (uc == null) continue;
            if (kandidatPertama == null) kandidatPertama = uc;

            object mode = AmbilMember(uc, "UnitControllerMode");
            object isOwner = AmbilMember(uc, "IsOwner");
            if ((mode != null && mode.ToString() == "Player") || (isOwner is bool b && b) || uc.CompareTag("Player"))
                return uc;
        }
        return kandidatPertama;
    }

    private List<object> AmbilSemuaQuestLogPemain()
    {
        List<object> hasil = new List<object>();

        void Tambah(object kandidat)
        {
            if (kandidat != null && !hasil.Contains(kandidat))
                hasil.Add(kandidat);
        }

        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();

        UnitController player = AmbilPlayerUnitController();
        if (player != null)
        {
            Tambah(AmbilMember(player, "CharacterQuestLog"));
            object baseChar = AmbilMember(player, "BaseCharacter");
            Tambah(AmbilMember(baseChar, "CharacterQuestLog"));
            Tambah(AmbilMember(baseChar, "MyCharacterQuestLog"));
        }

        if (gameManager != null)
        {
            string[] namaPlayerMgr = { "PlayerManagerClient", "PlayerManager" };
            foreach (string pmName in namaPlayerMgr)
            {
                object pm = AmbilMember(gameManager, pmName);
                if (pm == null) continue;
                object myChar = AmbilMember(pm, "MyCharacter") ?? AmbilMember(pm, "ActiveCharacter");
                Tambah(AmbilMember(myChar, "CharacterQuestLog"));
            }
            Tambah(AmbilMember(gameManager, "QuestLog"));
            Tambah(AmbilMember(gameManager, "CharacterQuestLog"));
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
            Quest q = (getQuest.Invoke(questLog, new object[] { questName })
                ?? getQuest.Invoke(questLog, new object[] { questName.ToLowerInvariant() })) as Quest;
            if (q != null) return q;
        }

        foreach (PropertyInfo prop in questLog.GetType().GetProperties(flags))
        {
            if (!prop.CanRead || prop.GetIndexParameters().Length > 0) continue;
            try
            {
                Quest q = EkstrakQuestDariKoleksi(prop.GetValue(questLog), targetBersih);
                if (q != null) return q;
            }
            catch { }
        }

        foreach (FieldInfo field in questLog.GetType().GetFields(flags))
        {
            try
            {
                Quest q = EkstrakQuestDariKoleksi(field.GetValue(questLog), targetBersih);
                if (q != null) return q;
            }
            catch { }
        }

        return null;
    }

    private Quest EkstrakQuestDariKoleksi(object koleksi, string targetBersih)
    {
        if (koleksi == null || koleksi is string) return null;

        if (koleksi is IDictionary dict)
        {
            foreach (DictionaryEntry entry in dict)
            {
                if (entry.Value is Quest q)
                {
                    string rName = (AmbilMember(q, "ResourceName")?.ToString() ?? entry.Key?.ToString() ?? "").Replace(" ", "").Replace("_", "");
                    if (rName.Equals(targetBersih, StringComparison.OrdinalIgnoreCase))
                        return q;
                }
            }
        }
        else if (koleksi is IEnumerable list)
        {
            foreach (object item in list)
            {
                if (item is Quest q)
                {
                    string rName = (AmbilMember(q, "ResourceName")?.ToString() ?? "").Replace(" ", "").Replace("_", "");
                    if (rName.Equals(targetBersih, StringComparison.OrdinalIgnoreCase))
                        return q;
                }
            }
        }

        return null;
    }

    private bool CekStepQuestSudahSelesai(string questName, int stepIndex)
    {
        foreach (object questLog in AmbilSemuaQuestLogPemain())
        {
            Quest quest = CariQuestDiQuestLog(questLog, questName);
            if (quest == null) continue;

            List<object> objectives = AmbilDaftarObjective(quest);
            if (stepIndex < 0 || stepIndex >= objectives.Count) continue;

            object curObj = AmbilMember(objectives[stepIndex], "CurrentAmount");
            object amtObj = AmbilMember(objectives[stepIndex], "Amount");
            if (curObj is int cur && amtObj is int amt && cur >= amt)
                return true;
        }
        return false;
    }

    private void SelesaikanStepQuestByIndex(int stepIndex)
    {
        UnitController player = AmbilPlayerUnitController();
        object baseChar = player != null ? AmbilMember(player, "BaseCharacter") : null;
        bool ketemu = false;

        foreach (object questLog in AmbilSemuaQuestLogPemain())
        {
            Quest quest = CariQuestDiQuestLog(questLog, namaQuest);
            if (quest == null) continue;

            List<object> objectives = AmbilDaftarObjective(quest);
            if (stepIndex < 0 || stepIndex >= objectives.Count) continue;

            object targetObj = objectives[stepIndex];
            int amount = 1;
            object amountVal = AmbilMember(targetObj, "Amount");
            if (amountVal is int intAmount && intAmount > 0) amount = intAmount;

            PanggilMethodDinamis(targetObj, "SetCurrentAmount", baseChar, player, amount, true);
            PanggilMethodDinamis(targetObj, "UpdateCompletionCount", baseChar, player, amount, true);
            PanggilMethodDinamis(targetObj, "CompleteQuestObjective", baseChar, player, amount, true);
            PanggilMethodDinamis(targetObj, "Complete", baseChar, player, amount, true);

            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            PropertyInfo curProp = targetObj.GetType().GetProperty("CurrentAmount", flags);
            if (curProp != null && curProp.CanWrite && curProp.PropertyType == typeof(int))
                curProp.SetValue(targetObj, amount);
            FieldInfo curField = targetObj.GetType().GetField("currentAmount", flags) ?? targetObj.GetType().GetField("CurrentAmount", flags);
            if (curField != null && curField.FieldType == typeof(int))
                curField.SetValue(targetObj, amount);

            PanggilMethodDinamis(quest, "CheckCompletion", baseChar, player, amount, true);
            PanggilMethodDinamis(questLog, "CheckQuestCompletion", baseChar, player, amount, true);
            PanggilMethodDinamis(questLog, "HandleObjectiveComplete", baseChar, player, amount, true);
            PanggilMethodDinamis(questLog, "HandleQuestObjectiveStatusUpdated", baseChar, player, amount, true);

            ketemu = true;
            Debug.Log($"[Dunia 1] BERHASIL: Step {stepIndex + 1} Quest '{namaQuest}' selesai (1/1)!");
        }

        if (!ketemu)
            Debug.LogWarning($"[Dunia 1] Quest '{namaQuest}' belum ditemukan di QuestLog pemain.");
    }

    private List<object> AmbilDaftarObjective(Quest quest)
    {
        List<object> objectives = new List<object>();

        IEnumerable steps = (AmbilMember(quest, "Steps") ?? AmbilMember(quest, "QuestSteps")) as IEnumerable;
        if (steps != null)
        {
            foreach (object step in steps)
            {
                IEnumerable objs = (AmbilMember(step, "QuestObjectives") ?? AmbilMember(step, "Objectives")) as IEnumerable;
                if (objs != null)
                {
                    foreach (object obj in objs) objectives.Add(obj);
                }
            }
        }

        if (objectives.Count == 0)
        {
            IEnumerable directObjs = (AmbilMember(quest, "QuestObjectives") ?? AmbilMember(quest, "Objectives")) as IEnumerable;
            if (directObjs != null)
            {
                foreach (object obj in directObjs) objectives.Add(obj);
            }
        }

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

            if (cocok)
            {
                m.Invoke(target, args);
                return;
            }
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