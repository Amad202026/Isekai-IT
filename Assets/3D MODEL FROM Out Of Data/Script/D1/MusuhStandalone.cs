using System;
using System.Reflection;
using UnityEngine;
using AnyRPG;

public class MusuhStandalone : MonoBehaviour
{
    [Header("Status Musuh")]
    public string namaTampilan = "Pembakar Hutan";
    public int maxHP = 100;
    public int damageMusuh = 10;
    public float jarakSerang = 2.3f;
    public float cooldownSerang = 1.5f;

    [Header("Anti Terbang")]
    public bool kunciPosisiTanah = true;
    public float posisiTanahY = 0f;

    [HideInInspector] public int currentHP;

    private float timerSerang = 0f;
    private bool sudahMati = false;
    private Transform playerTransform;
    private UnitController playerUnit;
    private Dunia1HutanController dunia1Controller;
    private Animator anim;

    private void Start()
    {
        currentHP = maxHP;
        anim = GetComponentInChildren<Animator>();
        dunia1Controller = FindFirstObjectByType<Dunia1HutanController>();
    }

    private void Update()
    {
        if (sudahMati) return;

        if (playerTransform == null)
        {
            CariPemain();
            return;
        }

        if (timerSerang > 0f)
            timerSerang -= Time.deltaTime;

        Vector3 arah = playerTransform.position - transform.position;
        arah.y = 0f;

        if (arah.magnitude <= jarakSerang && timerSerang <= 0f)
        {
            timerSerang = cooldownSerang;
            SerangPemain();
        }
    }

    private void LateUpdate()
    {
        // Paksa musuh selalu menapak tanah agar tidak pernah terbang
        if (kunciPosisiTanah && !sudahMati)
        {
            Vector3 pos = transform.position;
            pos.y = posisiTanahY;
            transform.position = pos;
        }
    }

    private void CariPemain()
    {
        foreach (UnitController uc in FindObjectsByType<UnitController>(FindObjectsSortMode.None))
        {
            if (uc == null) continue;
            PropertyInfo modeProp = uc.GetType().GetProperty("UnitControllerMode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            object mode = modeProp != null ? modeProp.GetValue(uc) : null;
            PropertyInfo ownerProp = uc.GetType().GetProperty("IsOwner", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            bool isOwner = ownerProp != null && ownerProp.GetValue(uc) is bool b && b;

            if ((mode != null && mode.ToString() == "Player") || isOwner)
            {
                playerUnit = uc;
                playerTransform = uc.transform;
                break;
            }
        }
    }

    private void SerangPemain()
    {
        if (anim != null && PunyaTrigger(anim, "Attack"))
            anim.SetTrigger("Attack");

        if (playerUnit == null) return;

        // Kurangi HP pemain secara aman (sisakan minimal 20 HP agar demo tidak gagal)
        PropertyInfo statsProp = playerUnit.GetType().GetProperty("CharacterStats", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        object charStats = statsProp != null ? statsProp.GetValue(playerUnit) : null;
        if (charStats == null) return;

        PropertyInfo curHpProp = charStats.GetType().GetProperty("CurrentPrimaryResource", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (curHpProp != null && curHpProp.CanRead && curHpProp.CanWrite)
        {
            float hp = Convert.ToSingle(curHpProp.GetValue(charStats));
            if (hp > 20f)
            {
                float hpBaru = Mathf.Max(20f, hp - damageMusuh);
                curHpProp.SetValue(charStats, Convert.ChangeType(hpBaru, curHpProp.PropertyType));
            }
        }
    }

    public void TerimaDamage(int damage)
    {
        if (sudahMati) return;

        currentHP = Mathf.Max(0, currentHP - damage);
        Debug.Log($"[Pembakar Hutan] Kena pukul -{damage}! Sisa HP: {currentHP}/{maxHP}");

        if (currentHP <= 0)
        {
            sudahMati = true;
            if (dunia1Controller != null)
                dunia1Controller.ProsesMenangKalahkanMusuh();

            Destroy(gameObject);
        }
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

    // Menampilkan HP Bar otomatis di atas kepala musuh tanpa perlu setup Canvas UI
    private void OnGUI()
    {
        if (sudahMati || Camera.main == null) return;

        Vector3 screenPos = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 2.3f);
        if (screenPos.z <= 0f) return;

        float x = screenPos.x - 60f;
        float y = Screen.height - screenPos.y;

        GUI.color = Color.black;
        GUI.Box(new Rect(x - 2f, y - 2f, 124f, 22f), "");

        float rasio = Mathf.Clamp01((float)currentHP / maxHP);
        GUI.color = Color.red;
        GUI.DrawTexture(new Rect(x, y, 120f * rasio, 18f), Texture2D.whiteTexture);

        GUI.color = Color.white;
        GUIStyle style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 11, fontStyle = FontStyle.Bold };
        GUI.Label(new Rect(x, y - 1f, 120f, 20f), $"{namaTampilan}: {currentHP}/{maxHP}", style);
    }
}