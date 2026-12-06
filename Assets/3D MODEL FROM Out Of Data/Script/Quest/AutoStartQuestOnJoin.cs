using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using AnyRPG;

public class AutoStartQuestOnJoin : MonoBehaviour
{
    [Header("Pengaturan Quest")]
    [Tooltip("Harus sama persis dengan Resource Name di ScriptableObject Quest AnyRPG")]
    public string namaQuest = "Quest_AlamBaka";
    public float delayDetik = 0.5f;

    private static readonly HashSet<string> questSudahDiambilSesiIni = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSesi()
    {
        questSudahDiambilSesiIni.Clear();
    }

    private void Start()
    {
        StartCoroutine(ProsesMulaiQuestOtomatis());
    }

    private IEnumerator ProsesMulaiQuestOtomatis()
    {
        yield return new WaitForSeconds(delayDetik);

        if (string.IsNullOrEmpty(namaQuest)) yield break;

        // Cegah quest yang sama dijalankan ulang saat pemain kembali ke Alam Baka
        if (questSudahDiambilSesiIni.Contains(namaQuest))
        {
            Debug.Log($"[AutoStartQuest] Quest '{namaQuest}' sudah pernah diambil di sesi ini, dilewati.");
            yield break;
        }

        SystemGameManager gameManager = FindFirstObjectByType<SystemGameManager>();
        if (gameManager == null)
        {
            Debug.LogError("[AutoStartQuest] SystemGameManager tidak ditemukan. Jalankan game dari Main Menu.");
            yield break;
        }

        object dataFactory = AmbilMember(gameManager, "SystemDataFactory");
        Quest targetQuest = AmbilQuestDariFactory(dataFactory, namaQuest);
        if (targetQuest == null)
        {
            Debug.LogError($"[AutoStartQuest] Quest '{namaQuest}' tidak ditemukan di database! Pastikan file ada di folder Resources/Quest/ dan Resource Name-nya '{namaQuest}'.");
            yield break;
        }

        float batasWaktu = 10f;
        while (batasWaktu > 0f)
        {
            if (CobaAktifkanQuest(gameManager, targetQuest))
            {
                questSudahDiambilSesiIni.Add(namaQuest);
                Debug.Log($"[AutoStartQuest] BERHASIL! Quest '{namaQuest}' aktif dan tampil di layar.");
                yield break;
            }

            batasWaktu -= Time.deltaTime;
            yield return null;
        }

        Debug.LogError("[AutoStartQuest] Gagal mengaktifkan quest setelah menunggu 10 detik. Pastikan scene dijalankan lewat Main Menu.");
    }

    private bool CobaAktifkanQuest(SystemGameManager gameManager, Quest targetQuest)
    {
        // Jalur 1: Lewat PlayerManagerClient.UnitController
        object playerMgrClient = AmbilMember(gameManager, "PlayerManagerClient");
        if (playerMgrClient != null)
        {
            object unitCtrl = AmbilMember(playerMgrClient, "UnitController") ?? AmbilMember(playerMgrClient, "ActiveUnitController");
            if (AktifkanLewatUnitController(unitCtrl, targetQuest)) return true;
        }

        // Jalur 2: Cari UnitController di scene dengan UnitControllerMode == Player
        UnitController[] semuaUnit = FindObjectsByType<UnitController>(FindObjectsSortMode.None);
        foreach (UnitController uc in semuaUnit)
        {
            if (uc == null) continue;

            object mode = AmbilMember(uc, "UnitControllerMode");
            bool isPlayerMode = mode != null && mode.ToString() == "Player";
            object isOwnerObj = AmbilMember(uc, "IsOwner");
            bool isOwner = isOwnerObj is bool b && b;

            if (isPlayerMode || isOwner || uc.CompareTag("Player"))
            {
                if (AktifkanLewatUnitController(uc, targetQuest)) return true;
            }
        }

        // Jalur 3: Lewat SystemGameManager.QuestLog langsung
        object systemQuestLog = AmbilMember(gameManager, "QuestLog");
        if (systemQuestLog != null && PanggilAcceptQuest(systemQuestLog, targetQuest))
        {
            return true;
        }

        return false;
    }

    private bool AktifkanLewatUnitController(object unitCtrl, Quest targetQuest)
    {
        if (unitCtrl == null) return false;

        object charQuestLog = AmbilMember(unitCtrl, "CharacterQuestLog");
        if (charQuestLog != null && PanggilAcceptQuest(charQuestLog, targetQuest))
            return true;

        object baseChar = AmbilMember(unitCtrl, "BaseCharacter");
        if (baseChar != null)
        {
            object baseQuestLog = AmbilMember(baseChar, "CharacterQuestLog") ?? AmbilMember(baseChar, "MyCharacterQuestLog");
            if (baseQuestLog != null && PanggilAcceptQuest(baseQuestLog, targetQuest))
                return true;
        }

        return false;
    }

    private Quest AmbilQuestDariFactory(object dataFactory, string resourceName)
    {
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

    private bool CekQuestSudahAda(object questLog, string questName)
    {
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        MethodInfo hasQuest = questLog.GetType().GetMethod("HasQuest", flags);
        if (hasQuest != null && hasQuest.GetParameters().Length == 1 && hasQuest.GetParameters()[0].ParameterType == typeof(string))
        {
            if (hasQuest.Invoke(questLog, new object[] { questName }) is bool b && b) return true;
        }

        MethodInfo getQuest = questLog.GetType().GetMethod("GetQuest", flags);
        if (getQuest != null && getQuest.GetParameters().Length == 1 && getQuest.GetParameters()[0].ParameterType == typeof(string))
        {
            if (getQuest.Invoke(questLog, new object[] { questName }) != null) return true;
        }

        return false;
    }

    private bool PanggilAcceptQuest(object questLog, Quest targetQuest)
    {
        // Jika quest sudah tercatat di QuestLog (aktif/selesai), jangan terima ulang
        if (CekQuestSudahAda(questLog, namaQuest))
            return true;

        foreach (MethodInfo m in questLog.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
        {
            if (m.Name != "AcceptQuest") continue;

            ParameterInfo[] parameters = m.GetParameters();
            if (parameters.Length == 1 && parameters[0].ParameterType.IsAssignableFrom(typeof(Quest)))
            {
                m.Invoke(questLog, new object[] { targetQuest });
                return true;
            }
            if (parameters.Length == 2 && parameters[0].ParameterType.IsAssignableFrom(typeof(Quest)) && parameters[1].ParameterType == typeof(bool))
            {
                m.Invoke(questLog, new object[] { targetQuest, true });
                return true;
            }
        }
        return false;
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