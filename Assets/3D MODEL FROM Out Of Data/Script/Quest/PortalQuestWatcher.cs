using System;
using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using AnyRPG;

public class PortalQuestWatcher : MonoBehaviour
{
    [Header("Target Quest & Portal")]
    [Tooltip("Nama resource quest yang harus selesai sebelum portal muncul")]
    public string targetQuestName = "03_WawancaraDinas";

    [Tooltip("Seret KantorD2StonePortal dari Hierarchy ke sini")]
    public GameObject portalObjek;

    [Header("Notifikasi Opsional")]
    public string pesanPortalMuncul = "Portal menuju Dunia 2 (Kantor Dinas) telah terbuka!";

    private SystemGameManager gameManager;
    private Quest targetQuestAsset;
    private bool portalSudahNyala = false;
    private float timerPesan = 0f;
    private string teksLayar = "";

    private void Awake()
    {
        if (portalObjek == null)
            portalObjek = CariObjekDiScene("KantorD2StonePortal");
    }

    private void Start()
    {
        gameManager = FindFirstObjectByType<SystemGameManager>();

        if (portalObjek == null)
            portalObjek = CariObjekDiScene("KantorD2StonePortal");

        // Matikan portal di awal scene
        SetPortalAktif(false);

        // Ambil referensi ScriptableObject Quest langsung dari SystemDataFactory AnyRPG
        targetQuestAsset = AmbilQuestAsset(targetQuestName);

        // Daftarkan listener ke SystemEventManager bawaan AnyRPG
        DaftarkanEventAnyRPG();

        // Cek langsung saat start (jika quest ternyata sudah pernah selesai sebelumnya)
        CekStatusQuestSekarang();
    }

    private void OnDestroy()
    {
        LepasEventAnyRPG();
    }

    private void Update()
    {
        if (timerPesan > 0f)
        {
            timerPesan -= Time.deltaTime;
            if (timerPesan <= 0f) teksLayar = "";
        }

        if (portalSudahNyala) return;

        // Pengecekan berkala ringan setiap frame terhadap status Quest Asset
        CekStatusQuestSekarang();
    }

    private void CekStatusQuestSekarang()
    {
        if (portalSudahNyala) return;

        if (targetQuestAsset == null)
            targetQuestAsset = AmbilQuestAsset(targetQuestName);

        if (targetQuestAsset != null && ApakahQuestComplete(targetQuestAsset))
        {
            NyalakanPortal();
            return;
        }

        // Cadangan: cek apakah di UI Chat / Combat Log AnyRPG sudah muncul teks "<targetQuestName> Complete"
        if (CekTeksCompleteDiUI())
        {
            NyalakanPortal();
        }
    }

    private void NyalakanPortal()
    {
        if (portalSudahNyala) return;
        portalSudahNyala = true;

        if (portalObjek == null)
            portalObjek = CariObjekDiScene("KantorD2StonePortal");

        SetPortalAktif(true);
        teksLayar = pesanPortalMuncul;
        timerPesan = 6f;

        Debug.Log($"[PortalQuestWatcher] Quest '{targetQuestName}' selesai! Portal '{(portalObjek != null ? portalObjek.name : "NULL")}' berhasil dinyalakan.");
    }

    private void SetPortalAktif(bool aktif)
    {
        if (portalObjek == null) return;

        portalObjek.SetActive(aktif);
        foreach (Transform child in portalObjek.GetComponentsInChildren<Transform>(true))
        {
            if (child == portalObjek.transform) continue;
            child.gameObject.SetActive(aktif);
        }

        if (aktif)
        {
            foreach (Collider c in portalObjek.GetComponentsInChildren<Collider>(true)) c.enabled = true;
            foreach (Renderer r in portalObjek.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            foreach (ParticleSystem ps in portalObjek.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(true);
        }
    }

    // --- Koneksi Langsung ke AnyRPG ---

    private Quest AmbilQuestAsset(string questName)
    {
        if (string.IsNullOrEmpty(questName)) return null;
        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();
        if (gameManager == null) return null;

        PropertyInfo prop = gameManager.GetType().GetProperty("SystemDataFactory", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        object factory = prop != null ? prop.GetValue(gameManager) : null;
        if (factory == null) return null;

        foreach (MethodInfo m in factory.GetType().GetMethods())
        {
            if (m.Name == "GetResource" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
            {
                return m.MakeGenericMethod(typeof(Quest)).Invoke(factory, new object[] { questName }) as Quest;
            }
        }
        return null;
    }

    private bool ApakahQuestComplete(Quest q)
    {
        if (q == null) return false;
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        foreach (string propName in new[] { "IsComplete", "TurnedIn" })
        {
            PropertyInfo p = q.GetType().GetProperty(propName, flags);
            if (p != null && p.GetValue(q) is bool b && b)
                return true;
        }
        return false;
    }

    private bool CekTeksCompleteDiUI()
    {
        // Memeriksa teks log AnyRPG di layar (misal "03_WawancaraDinas Complete!")
        foreach (TMP_Text tmp in FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (tmp == null || string.IsNullOrEmpty(tmp.text)) continue;
            if (tmp.text.IndexOf(targetQuestName + " Complete", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }

    private void DaftarkanEventAnyRPG()
    {
        if (gameManager == null) gameManager = FindFirstObjectByType<SystemGameManager>();
        if (gameManager == null) return;

        PropertyInfo evProp = gameManager.GetType().GetProperty("SystemEventManager", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        object evMgr = evProp != null ? evProp.GetValue(gameManager) : null;
        if (evMgr == null) return;

        EventInfo evInfo = evMgr.GetType().GetEvent("OnQuestStatusUpdated");
        if (evInfo != null)
        {
            Delegate handler = Delegate.CreateDelegate(evInfo.EventHandlerType, this, nameof(OnQuestUpdatedHandler), false);
            if (handler != null) evInfo.AddEventHandler(evMgr, handler);
        }
    }

    private void LepasEventAnyRPG()
    {
        if (gameManager == null) return;
        PropertyInfo evProp = gameManager.GetType().GetProperty("SystemEventManager", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        object evMgr = evProp != null ? evProp.GetValue(gameManager) : null;
        if (evMgr == null) return;

        EventInfo evInfo = evMgr.GetType().GetEvent("OnQuestStatusUpdated");
        if (evInfo != null)
        {
            Delegate handler = Delegate.CreateDelegate(evInfo.EventHandlerType, this, nameof(OnQuestUpdatedHandler), false);
            if (handler != null) evInfo.RemoveEventHandler(evMgr, handler);
        }
    }

    private void OnQuestUpdatedHandler(Quest quest)
    {
        if (quest == null) return;
        if (quest.ResourceName.Equals(targetQuestName, StringComparison.OrdinalIgnoreCase) && ApakahQuestComplete(quest))
        {
            NyalakanPortal();
        }
    }

    private GameObject CariObjekDiScene(string nama)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name.Equals(nama, StringComparison.OrdinalIgnoreCase)) return root;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Equals(nama, StringComparison.OrdinalIgnoreCase)) return t.gameObject;
            }
        }
        return null;
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(teksLayar)) return;
        GUIStyle style = new GUIStyle(GUI.skin.box) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect((Screen.width - 600f) * 0.5f, 20f, 600f, 40f), teksLayar, style);
    }
}