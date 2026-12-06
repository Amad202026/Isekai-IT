using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using AnyRPG;

public class MiningNodeInteractable : MonoBehaviour
{
    [Header("1. Pengaturan Mineral Batu Ini")]
    public MineralType jenisMineral = MineralType.Emas;
    public int hasilPerMining = 1;
    [Tooltip("Jumlah maksimal penambangan sebelum batu habis sementara (0 = tak terbatas)")]
    public int maxTambangPerSiklus = 5;
    public float waktuRespawnDetik = 10f;

    [Header("2. Pengaturan Interaksi & Minigame")]
    public float jarakInteraksi = 3.5f;
    public float kecepatanJarum = 1.35f;
    [Range(0.08f, 0.45f)]
    public float lebarZonaTengah = 0.22f;

    private int sisaTambang;
    private bool sedangRespawn = false;
    private bool pemainDekat = false;
    private Transform playerTransform;

    private static MiningNodeInteractable nodeAktifMinigame;
    private static GameObject promptObj;
    private static TextMeshProUGUI promptText;
    private static GameObject minigamePanel;
    private static TextMeshProUGUI judulMinigameText;
    private static TextMeshProUGUI statusMinigameText;
    private static RectTransform trackBarRect;
    private static RectTransform zonaTengahRect;
    private static RectTransform jarumRect;
    private static Image zonaTengahImage;

    private static float posisiJarum = 0f;
    private static int arahJarum = 1;
    private static bool sedangJedaHasil = false;

    private static readonly List<Behaviour> komponenDikunci = new List<Behaviour>();
    private static readonly List<PlayerInput> playerInputsDikunci = new List<PlayerInput>();
    private static bool gameSedangDikunci = false;

    private void Awake()
    {
        sisaTambang = maxTambangPerSiklus;
        PastikanUIMinigameTerbuat();
    }

    private void OnDisable()
    {
        if (nodeAktifMinigame == this)
            TutupMinigame();
    }

    private void Update()
    {
        if (nodeAktifMinigame == this)
        {
            UpdateMinigame();
            return;
        }

        if (nodeAktifMinigame != null || sedangRespawn)
            return;

        CekJarakPemain();

        if (pemainDekat)
        {
            bool bolehNambang = GamerWorld3Controller.Instance == null || GamerWorld3Controller.Instance.BolehMenambang();

            if (!bolehNambang)
            {
                TampilkanPrompt("<color=#FFCC55>Bicara dengan <b>Gamer</b> terlebih dahulu sebelum menambang!</color>");
                return;
            }

            string labelTambahan = jenisMineral == MineralType.Emas ? "" : " <color=#AAAAAA>(Tidak butuh)</color>";
            TampilkanPrompt($"Tekan <b>[F]</b> atau <b>[Klik Kanan]</b> untuk Menambang <b>{jenisMineral}</b>{labelTambahan}");

            if (CekInputMulaiMining())
            {
                BukaMinigame();
            }
        }
    }

    private void CekJarakPemain()
    {
        if (playerTransform == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null)
            {
                playerTransform = pObj.transform;
            }
            else
            {
                foreach (UnitController uc in FindObjectsByType<UnitController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (uc != null && uc.CompareTag("Player"))
                    {
                        playerTransform = uc.transform;
                        break;
                    }
                }
            }
        }

        if (playerTransform == null) return;

        float jarak = Vector3.Distance(playerTransform.position, transform.position);
        bool dekatSekarang = jarak <= jarakInteraksi;

        if (!dekatSekarang && pemainDekat)
        {
            pemainDekat = false;
            SembunyikanPrompt();
        }
        else if (dekatSekarang)
        {
            pemainDekat = true;
        }
    }

    private bool CekInputMulaiMining()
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
            if (Physics.Raycast(ray, out RaycastHit hit, jarakInteraksi + 2f, ~0, QueryTriggerInteraction.Collide))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform))
                    return true;
            }
        }
        return false;
    }

    private void BukaMinigame()
    {
        nodeAktifMinigame = this;
        sedangJedaHasil = false;
        posisiJarum = 0f;
        arahJarum = 1;

        SembunyikanPrompt();
        KunciKontrolGame(true);

        string warnaHex = jenisMineral == MineralType.Emas ? "#FFD54F"
                        : jenisMineral == MineralType.Berlian ? "#4FC3F7"
                        : "#CFD8DC";

        judulMinigameText.text = $"MENAMBANG: <color={warnaHex}>{jenisMineral.ToString().ToUpper()}</color>";
        statusMinigameText.text = "Tekan <b>[SPASI]</b> atau <b>[KLIK KIRI]</b> tepat saat jarum di zona tengah!  |  <b>[ESC]</b> Batal";

        float lebarTrack = trackBarRect.rect.width > 0f ? trackBarRect.rect.width : 440f;
        zonaTengahRect.sizeDelta = new Vector2(lebarTrack * lebarZonaTengah, zonaTengahRect.sizeDelta.y);
        zonaTengahRect.anchoredPosition = Vector2.zero;
        zonaTengahImage.color = new Color(0.18f, 0.78f, 0.35f, 0.90f);

        UpdatePosisiVisualJarum();
        minigamePanel.SetActive(true);
    }

    private void TutupMinigame()
    {
        if (nodeAktifMinigame == this)
            nodeAktifMinigame = null;

        sedangJedaHasil = false;
        if (minigamePanel != null)
            minigamePanel.SetActive(false);

        KunciKontrolGame(false);
    }

    private void UpdateMinigame()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            TutupMinigame();
            return;
        }

        if (sedangJedaHasil) return;

        posisiJarum += arahJarum * kecepatanJarum * Time.unscaledDeltaTime;
        if (posisiJarum >= 1f)
        {
            posisiJarum = 1f;
            arahJarum = -1;
        }
        else if (posisiJarum <= 0f)
        {
            posisiJarum = 0f;
            arahJarum = 1;
        }

        UpdatePosisiVisualJarum();

        bool tekanAksi = (Keyboard.current != null &&
                         (Keyboard.current.spaceKey.wasPressedThisFrame ||
                          Keyboard.current.fKey.wasPressedThisFrame ||
                          Keyboard.current.enterKey.wasPressedThisFrame)) ||
                         (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

        if (tekanAksi)
        {
            float jarakDariTengah = Mathf.Abs(posisiJarum - 0.5f);
            StartCoroutine(ProsesHasilMining(jarakDariTengah <= lebarZonaTengah * 0.5f));
        }
    }

    private void UpdatePosisiVisualJarum()
    {
        if (trackBarRect == null || jarumRect == null) return;
        float lebarTrack = trackBarRect.rect.width > 0f ? trackBarRect.rect.width : 440f;
        jarumRect.anchoredPosition = new Vector2((posisiJarum - 0.5f) * lebarTrack, 0f);
    }

    private IEnumerator ProsesHasilMining(bool berhasil)
    {
        sedangJedaHasil = true;

        if (berhasil)
        {
            zonaTengahImage.color = new Color(1f, 0.85f, 0.20f, 1f);
            statusMinigameText.text = $"<color=#69F0AE><b>BERHASIL! +{hasilPerMining} {jenisMineral} masuk ke Tas Mineral!</b></color>";
            MiningInventoryManager.TambahMineral(jenisMineral, hasilPerMining);

            yield return new WaitForSecondsRealtime(0.6f);

            TutupMinigame();
            ProsesPenguranganStokBatu();
        }
        else
        {
            zonaTengahImage.color = new Color(0.90f, 0.22f, 0.22f, 0.95f);
            statusMinigameText.text = "<color=#FF6E6E><b>MELESET!</b> Jarum belum di tengah. Coba ayunkan lagi...</color>";

            yield return new WaitForSecondsRealtime(0.5f);

            if (nodeAktifMinigame == this)
            {
                zonaTengahImage.color = new Color(0.18f, 0.78f, 0.35f, 0.90f);
                statusMinigameText.text = "Tekan <b>[SPASI]</b> atau <b>[KLIK KIRI]</b> tepat saat jarum di zona tengah!  |  <b>[ESC]</b> Batal";
                sedangJedaHasil = false;
            }
        }
    }

    private void ProsesPenguranganStokBatu()
    {
        if (maxTambangPerSiklus <= 0) return;

        sisaTambang--;
        if (sisaTambang <= 0)
            StartCoroutine(RespawnBatuRoutine());
    }

    private IEnumerator RespawnBatuRoutine()
    {
        sedangRespawn = true;
        pemainDekat = false;
        SembunyikanPrompt();

        SetVisualBatuTampil(false);
        yield return new WaitForSeconds(waktuRespawnDetik);

        sisaTambang = maxTambangPerSiklus;
        SetVisualBatuTampil(true);
        sedangRespawn = false;
    }

    private void SetVisualBatuTampil(bool tampil)
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            r.enabled = tampil;
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            c.enabled = tampil;
    }

    private static void KunciKontrolGame(bool kunci)
    {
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
        else if (!kunci && gameSedangDikunci)
        {
            gameSedangDikunci = false;
            foreach (Behaviour b in komponenDikunci)
                if (b != null) b.enabled = true;
            komponenDikunci.Clear();

            foreach (PlayerInput pi in playerInputsDikunci)
                if (pi != null) pi.ActivateInput();
            playerInputsDikunci.Clear();
        }
    }

    private static void TampilkanPrompt(string pesan)
    {
        if (promptObj == null || (minigamePanel != null && minigamePanel.activeSelf)) return;
        promptText.text = pesan;
        promptObj.SetActive(true);
    }

    private static void SembunyikanPrompt()
    {
        if (promptObj != null)
            promptObj.SetActive(false);
    }

    private static void PastikanUIMinigameTerbuat()
    {
        if (minigamePanel != null) return;

        GameObject canvasObj = new GameObject("World3_Mining_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 65;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        promptObj = BuatPanel(canvasObj.transform, "Prompt_Mining", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(560f, 40f), new Color(0.06f, 0.08f, 0.12f, 0.90f));
        Outline pOut = promptObj.AddComponent<Outline>();
        pOut.effectColor = new Color(0.90f, 0.75f, 0.25f, 0.9f);
        pOut.effectDistance = new Vector2(1.2f, -1.2f);
        promptText = BuatTMP(promptObj.transform, "", 15f, FontStyles.Normal, Color.white);
        promptObj.SetActive(false);

        minigamePanel = BuatPanel(canvasObj.transform, "Panel_MiningMinigame", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(520f, 155f), new Color(0.07f, 0.09f, 0.13f, 0.95f));
        Outline mOut = minigamePanel.AddComponent<Outline>();
        mOut.effectColor = new Color(0.95f, 0.78f, 0.25f, 0.95f);
        mOut.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject titleObj = BuatPanel(minigamePanel.transform, "TitleMining", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(480f, 30f), new Color(0, 0, 0, 0));
        judulMinigameText = BuatTMP(titleObj.transform, "MENAMBANG: EMAS", 18f, FontStyles.Bold, Color.white);

        GameObject trackObj = BuatPanel(minigamePanel.transform, "TrackBar", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(440f, 32f), new Color(0.15f, 0.17f, 0.22f, 1f));
        Outline tOut = trackObj.AddComponent<Outline>();
        tOut.effectColor = new Color(0.45f, 0.50f, 0.60f, 1f);
        tOut.effectDistance = new Vector2(1f, -1f);
        trackBarRect = trackObj.GetComponent<RectTransform>();

        GameObject zonaObj = BuatPanel(trackObj.transform, "ZonaTengah", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 30f), new Color(0.18f, 0.78f, 0.35f, 0.90f));
        zonaTengahRect = zonaObj.GetComponent<RectTransform>();
        zonaTengahImage = zonaObj.GetComponent<Image>();

        BuatPanel(zonaObj.transform, "GarisPusat", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 32f), new Color(1f, 1f, 1f, 0.85f));

        GameObject jarumObj = BuatPanel(trackObj.transform, "JarumIndikator", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 42f), Color.white);
        Outline jOut = jarumObj.AddComponent<Outline>();
        jOut.effectColor = Color.black;
        jOut.effectDistance = new Vector2(1f, -1f);
        jarumRect = jarumObj.GetComponent<RectTransform>();

        GameObject subObj = BuatPanel(minigamePanel.transform, "StatusMining", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(490f, 36f), new Color(0, 0, 0, 0));
        statusMinigameText = BuatTMP(subObj.transform, "", 13f, FontStyles.Normal, new Color(0.88f, 0.92f, 0.98f, 1f));

        minigamePanel.SetActive(false);
    }

    private static GameObject BuatPanel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    private static TextMeshProUGUI BuatTMP(Transform parent, string content, float size, FontStyles style, Color color)
    {
        GameObject go = new GameObject("TMP", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = content;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return t;
    }
}