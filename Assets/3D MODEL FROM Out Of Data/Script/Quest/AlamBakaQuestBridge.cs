using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using AnyRPG;

public class AlamBakaQuestBridge : MonoBehaviour
{
    [Header("Referensi Quest & Portal")]
    [Tooltip("Harus sama persis dengan Resource Name aset Quest di AnyRPG")]
    public string namaQuest = "01_BerkatGoddess";

    [Tooltip("Target Name pada objective isi wallet (default: IsiWallet)")]
    public string targetObjectiveWallet = "IsiWallet";

    [Tooltip("Target Name pada dialog Goddess terakhir sebelum portal menyala")]
    public string targetDialogSebelumPortal = "03_GoddessGotoD1";

    [Tooltip("Masukkan objek Portal menuju Dunia 1 di Hierarchy (biarkan root-nya tetap Active)")]
    public GameObject portalDunia1;

    private bool walletSudahDiisi = false;
    private bool portalSudahNyala = false;
    private SystemGameManager gameManager;

    private void Start()
    {
        gameManager = FindFirstObjectByType<SystemGameManager>();

        if (portalDunia1 == null)
        {
            Debug.LogError("[AlamBakaQuest] Slot 'Portal Dunia 1' di Inspector masih kosong! Seret objek Portal ke slot tersebut.");
            return;
        }

        // Matikan visual & collider portal di awal tanpa mematikan root GameObject AnyRPG
        SetStatusPortal(false);

        // Pantau progres quest aktif pemain setiap 0.25 detik
        StartCoroutine(PantauProgresQuest());
    }

    /// <summary>
    /// Hubungkan fungsi ini ke event OnWalletSaved milik WalletPanel.
    /// </summary>
    public void TandaiWalletSudahDiisi()
    {
        walletSudahDiisi = true;

        UnitController playerUnit = AmbilPlayerUnitController();
        object baseChar = AmbilMember(playerUnit, "BaseCharacter");
        Quest questAktif = AmbilQuestAktifPemain(playerUnit, baseChar, namaQuest) ?? AmbilQuestTemplate(namaQuest);

        if (questAktif == null)
        {
            Debug.LogWarning($"[AlamBakaQuest] Quest '{namaQuest}' tidak ditemukan saat menyimpan wallet.");
            return;
        }

        if (SelesaikanObjectiveWallet(questAktif, playerUnit, baseChar))
        {
            RefreshSemuaDialogNPC();
            Debug.Log("[AlamBakaQuest] Objective Dompet Jiwa selesai (1/1) & ikon dialog Goddess diperbarui!");
        }
        else
        {
            Debug.LogWarning("[AlamBakaQuest] Objective Dompet Jiwa belum ditemukan di dalam quest.");
        }
    }

    private IEnumerator PantauProgresQuest()
    {
        while (!portalSudahNyala)
        {
            yield return new WaitForSeconds(0.25f);

            UnitController playerUnit = AmbilPlayerUnitController();
            object baseChar = AmbilMember(playerUnit, "BaseCharacter");
            Quest questAktif = AmbilQuestAktifPemain(playerUnit, baseChar, namaQuest);
            if (questAktif == null) continue;

            if (walletSudahDiisi)
            {
                if (SelesaikanObjectiveWallet(questAktif, playerUnit, baseChar))
                {
                    RefreshSemuaDialogNPC();
                }
            }

            if (CekDialogSebelumPortalSelesai(questAktif, playerUnit, baseChar))
            {
                NyalakanPortalSekarang();
            }
        }
    }

    private void RefreshSemuaDialogNPC()
    {
        // Paksa AnyRPG mengecek ulang prerequisite seluruh dialog & NPC di scene
        MonoBehaviour[] semuaKomponen = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
        foreach (MonoBehaviour mb in semuaKomponen)
        {
            if (mb == null) continue;
            Type t = mb.GetType();
            if (t.Namespace != "AnyRPG") continue;

            MethodInfo refreshMethod = t.GetMethod("HandlePrerequisiteUpdates", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (refreshMethod != null && refreshMethod.GetParameters().Length == 0)
            {
                refreshMethod.Invoke(mb, null);
            }
        }
    }

    [ContextMenu("Tes Nyalakan Portal Sekarang")]
    public void NyalakanPortalSekarang()
    {
        if (portalSudahNyala) return;
        portalSudahNyala = true;
        SetStatusPortal(true);
        Debug.Log("[AlamBakaQuest] Portal Dunia 1 sekarang menyala!");
    }

    private void SetStatusPortal(bool nyala)
    {
        if (portalDunia1 == null) return;

        if (!portalDunia1.activeSelf)
            portalDunia1.SetActive(true);

        Collider[] colliders = portalDunia1.GetComponentsInChildren<Collider>(true);
        foreach (Collider col in colliders)
            col.enabled = nyala;

        Renderer[] renderers = portalDunia1.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer rend in renderers)
            rend.enabled = nyala;

        for (int i = 0; i < portalDunia1.transform.childCount; i++)
            portalDunia1.transform.GetChild(i).gameObject.SetActive(nyala);

        if (nyala)
        {
            ParticleSystem[] particles = portalDunia1.GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem ps in particles)
                ps.Play(true);
        }
    }

    private bool SelesaikanObjectiveWallet(Quest quest, UnitController playerUnit, object baseChar)
    {
        List<object> objectives = AmbilDaftarObjective(quest);
        if (objectives.Count == 0) return false;

        object targetObj = null;

        foreach (object obj in objectives)
        {
            if (obj == null) continue;

            string tName = (AmbilMember(obj, "TargetName") as string) ?? string.Empty;
            string desc = (AmbilMember(obj, "Description") as string) ?? (AmbilMember(obj, "DisplayName") as string) ?? string.Empty;
            string typeName = obj.GetType().Name;

            if ((!string.IsNullOrEmpty(targetObjectiveWallet) && string.Equals(tName.Trim(), targetObjectiveWallet.Trim(), StringComparison.OrdinalIgnoreCase))
                || typeName.IndexOf("VisitZone", StringComparison.OrdinalIgnoreCase) >= 0
                || desc.IndexOf("dompet", StringComparison.OrdinalIgnoreCase) >= 0
                || desc.IndexOf("wallet", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                targetObj = obj;
                break;
            }
        }

        if (targetObj == null) return false;
        if (IsSingleObjectiveComplete(targetObj, playerUnit, baseChar)) return false;

        int amount = 1;
        object amountVal = AmbilMember(targetObj, "Amount");
        if (amountVal is int intAmount && intAmount > 0) amount = intAmount;

        bool berhasil = false;

        if (PanggilMethodDinamis(targetObj, "SetCurrentAmount", baseChar, playerUnit, amount, true, out _))
        {
            berhasil = true;
        }
        else
        {
            PropertyInfo curProp = targetObj.GetType().GetProperty("CurrentAmount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (curProp != null && curProp.CanWrite)
            {
                curProp.SetValue(targetObj, amount);
                berhasil = true;
            }
        }

        if (PanggilMethodDinamis(targetObj, "UpdateCompletionCount", baseChar, playerUnit, amount, true, out _))
            berhasil = true;

        if (PanggilMethodDinamis(targetObj, "Complete", baseChar, playerUnit, amount, true, out _))
            berhasil = true;

        object questLog = AmbilQuestLog(playerUnit, baseChar);
        if (questLog != null)
        {
            PanggilMethodDinamis(questLog, "CheckQuestCompletion", baseChar, playerUnit, amount, true, out _);
            PanggilMethodDinamis(questLog, "HandleObjectiveComplete", baseChar, playerUnit, amount, true, out _);
        }

        return berhasil;
    }

    private bool CekDialogSebelumPortalSelesai(Quest quest, UnitController playerUnit, object baseChar)
    {
        List<object> objectives = AmbilDaftarObjective(quest);
        if (objectives.Count == 0) return false;

        if (!string.IsNullOrEmpty(targetDialogSebelumPortal))
        {
            foreach (object obj in objectives)
            {
                string tName = (AmbilMember(obj, "TargetName") as string) ?? string.Empty;
                if (string.Equals(tName.Trim(), targetDialogSebelumPortal.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    if (IsSingleObjectiveComplete(obj, playerUnit, baseChar)) return true;
                }
            }
        }

        if (objectives.Count >= 2)
        {
            object dialogTerakhir = objectives[objectives.Count - 2];
            if (IsSingleObjectiveComplete(dialogTerakhir, playerUnit, baseChar)) return true;
        }

        object stepVal = AmbilMember(quest, "CurrentStep") ?? AmbilMember(quest, "currentStep");
        if (stepVal is int currentStep && currentStep >= objectives.Count - 1) return true;

        if (PanggilMethodDinamis(quest, "IsComplete", baseChar, playerUnit, 0, true, out object res) && res is bool selesai && selesai)
            return true;

        return false;
    }

    private bool IsSingleObjectiveComplete(object targetObj, UnitController playerUnit, object baseChar)
    {
        if (targetObj == null) return false;

        object isCompleteProp = AmbilMember(targetObj, "IsComplete");
        if (isCompleteProp is bool selesaiProp) return selesaiProp;

        if (PanggilMethodDinamis(targetObj, "IsComplete", baseChar, playerUnit, 0, true, out object isCompleteMethodRes)
            && isCompleteMethodRes is bool selesaiMethod)
        {
            return selesaiMethod;
        }

        int targetAmount = 1;
        object amountVal = AmbilMember(targetObj, "Amount");
        if (amountVal is int intAmount && intAmount > 0) targetAmount = intAmount;

        if (PanggilMethodDinamis(targetObj, "GetCurrentAmount", baseChar, playerUnit, 0, true, out object curRes)
            && curRes is int curInt)
        {
            return curInt >= targetAmount;
        }

        return false;
    }

    private UnitController AmbilPlayerUnitController()
    {
        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();
        if (gameManager != null)
        {
            object playerMgrClient = AmbilMember(gameManager, "PlayerManagerClient");
            if (playerMgrClient != null)
            {
                UnitController uc = (AmbilMember(playerMgrClient, "UnitController") ?? AmbilMember(playerMgrClient, "ActiveUnitController")) as UnitController;
                if (uc != null) return uc;
            }
        }

        UnitController[] semuaUnit = FindObjectsByType<UnitController>(FindObjectsSortMode.None);
        foreach (UnitController uc in semuaUnit)
        {
            if (uc == null) continue;
            object mode = AmbilMember(uc, "UnitControllerMode");
            bool isPlayerMode = mode != null && mode.ToString() == "Player";
            object isOwnerObj = AmbilMember(uc, "IsOwner");
            bool isOwner = isOwnerObj is bool b && b;

            if (isPlayerMode || isOwner || uc.CompareTag("Player"))
                return uc;
        }

        return null;
    }

    private object AmbilQuestLog(UnitController playerUnit, object baseChar)
    {
        object log = AmbilMember(playerUnit, "CharacterQuestLog")
                  ?? AmbilMember(baseChar, "CharacterQuestLog")
                  ?? AmbilMember(baseChar, "MyCharacterQuestLog");

        if (log != null) return log;

        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();
        return AmbilMember(gameManager, "QuestLog");
    }

    private Quest AmbilQuestAktifPemain(UnitController playerUnit, object baseChar, string resourceName)
    {
        object questLog = AmbilQuestLog(playerUnit, baseChar);
        if (questLog == null) return null;

        MethodInfo getQuest = questLog.GetType().GetMethod("GetQuest", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (getQuest != null && getQuest.GetParameters().Length == 1 && getQuest.GetParameters()[0].ParameterType == typeof(string))
        {
            Quest q = getQuest.Invoke(questLog, new object[] { resourceName }) as Quest;
            if (q != null) return q;
        }

        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (PropertyInfo prop in questLog.GetType().GetProperties(flags))
        {
            if (prop.GetIndexParameters().Length > 0) continue;
            Quest ditemukan = CariQuestDiKoleksi(prop.GetValue(questLog), resourceName);
            if (ditemukan != null) return ditemukan;
        }

        foreach (FieldInfo field in questLog.GetType().GetFields(flags))
        {
            Quest ditemukan = CariQuestDiKoleksi(field.GetValue(questLog), resourceName);
            if (ditemukan != null) return ditemukan;
        }

        return null;
    }

    private Quest CariQuestDiKoleksi(object koleksi, string resourceName)
    {
        if (koleksi == null || koleksi is string) return null;

        if (koleksi is IDictionary dict)
        {
            foreach (object val in dict.Values)
            {
                if (val is Quest q && CocokNamaQuest(q, resourceName))
                    return q;
            }
        }
        else if (koleksi is IEnumerable enumerable)
        {
            foreach (object val in enumerable)
            {
                if (val is Quest q && CocokNamaQuest(q, resourceName))
                    return q;
            }
        }

        return null;
    }

    private bool CocokNamaQuest(Quest q, string targetName)
    {
        if (q == null) return false;
        string resName = AmbilMember(q, "ResourceName") as string;
        if (!string.IsNullOrEmpty(resName) && string.Equals(resName.Trim(), targetName.Trim(), StringComparison.OrdinalIgnoreCase))
            return true;

        return q.name.IndexOf(targetName.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private Quest AmbilQuestTemplate(string resourceName)
    {
        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();
        if (gameManager == null) return null;

        object dataFactory = AmbilMember(gameManager, "SystemDataFactory");
        if (dataFactory == null) return null;

        foreach (MethodInfo m in dataFactory.GetType().GetMethods())
        {
            if (m.Name == "GetResource" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
            {
                MethodInfo genericMethod = m.MakeGenericMethod(typeof(Quest));
                return genericMethod.Invoke(dataFactory, new object[] { resourceName }) as Quest;
            }
        }
        return null;
    }

    private List<object> AmbilDaftarObjective(Quest quest)
    {
        List<object> hasil = new List<object>();
        if (quest == null) return hasil;

        IEnumerable steps = AmbilMember(quest, "Steps") as IEnumerable;
        if (steps != null)
        {
            foreach (object step in steps)
            {
                IEnumerable objs = AmbilMember(step, "QuestObjectives") as IEnumerable;
                if (objs != null)
                {
                    foreach (object obj in objs) hasil.Add(obj);
                }
            }
        }

        if (hasil.Count == 0)
        {
            IEnumerable directObjs = AmbilMember(quest, "QuestObjectives") as IEnumerable;
            if (directObjs != null)
            {
                foreach (object obj in directObjs) hasil.Add(obj);
            }
        }

        return hasil;
    }

    private bool PanggilMethodDinamis(object target, string methodName, object baseChar, object unitController, int amount, bool flag, out object returnValue)
    {
        returnValue = null;
        if (target == null) return false;

        MethodInfo[] methods = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (MethodInfo m in methods)
        {
            if (m.Name != methodName) continue;

            if (CocokkanArgumen(m.GetParameters(), baseChar, unitController, amount, flag, out object[] args))
            {
                returnValue = m.Invoke(target, args);
                return true;
            }
        }
        return false;
    }

    private bool CocokkanArgumen(ParameterInfo[] parameters, object baseChar, object unitController, int amount, bool flag, out object[] args)
    {
        args = new object[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            Type pType = parameters[i].ParameterType;
            if (pType == typeof(int))
            {
                args[i] = amount;
            }
            else if (pType == typeof(bool))
            {
                args[i] = flag;
            }
            else if (baseChar != null && pType.IsInstanceOfType(baseChar))
            {
                args[i] = baseChar;
            }
            else if (unitController != null && pType.IsInstanceOfType(unitController))
            {
                args[i] = unitController;
            }
            else
            {
                return false;
            }
        }
        return true;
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