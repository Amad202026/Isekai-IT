using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using TMPro;

public class World2QuestManager : MonoBehaviour
{
    public static World2QuestManager Instance;

    [Header("1. Alamat Server Python (app.py)")]
    [Tooltip("Sesuaikan port (5000 atau 8000) dan route (/chat) dengan terminal Python")]
    public string serverUrl = "http://127.0.0.1:5000/chat";

    [Header("2. Status Quest Dunia 2")]
    public bool hasDinamo = false;
    public bool hasBaterai = false;
    public bool faktaTerungkap = false;
    public bool hasTokenSurat = false;

    [Header("3. Objek Portal")]
    public GameObject portalKeAlamBaka;

    [Header("4. UI Chat Narasumber")]
    public GameObject dialogPanel;
    public TMP_InputField inputPertanyaan;
    public TMP_Text teksJawabanNPC;
    public Button tombolKirim;
    public Button tombolSerahkan;
    public Button tombolTutup;

    private bool playerDekatNPC = false;

    [System.Serializable]
    private class ChatRequest
    {
        public string message;
        public string prompt;
        public string npc_id = "kepala_dinas";
    }

    [System.Serializable]
    private class ChatResponse
    {
        public string reply;
        public string response;
        public string answer;
        public string message;
    }

    void Awake()
    {
        Instance = this;
        if (portalKeAlamBaka != null) portalKeAlamBaka.SetActive(false);
    }

    void Start()
    {
        dialogPanel.SetActive(false);
        tombolSerahkan.gameObject.SetActive(false);

        tombolKirim.onClick.AddListener(KirimPertanyaan);
        tombolSerahkan.onClick.AddListener(SerahkanBarang);
        tombolTutup.onClick.AddListener(TutupDialog);
    }

    void Update()
    {
        if (playerDekatNPC && Input.GetKeyDown(KeyCode.F) && !dialogPanel.activeSelf)
        {
            BukaDialog();
        }
    }

    public void AmbilItem(string namaItem)
    {
        string item = namaItem.Trim().ToLower();
        if (item == "dinamo") hasDinamo = true;
        if (item == "baterai") hasBaterai = true;

        Debug.Log($"[Dunia 2] Diambil: {item} | Dinamo: {hasDinamo}, Baterai: {hasBaterai}");
    }

    public void BukaDialog()
    {
        dialogPanel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        bool bisaSerahkan = !hasTokenSurat && (faktaTerungkap || (hasDinamo && hasBaterai));
        tombolSerahkan.gameObject.SetActive(bisaSerahkan);

        if (string.IsNullOrEmpty(teksJawabanNPC.text))
            teksJawabanNPC.text = "Selamat datang di Kantor Dinas. Ada yang ingin ditanyakan?";
    }

    public void TutupDialog()
    {
        dialogPanel.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void KirimPertanyaan()
    {
        string tanya = inputPertanyaan.text.Trim();
        if (string.IsNullOrEmpty(tanya)) return;

        inputPertanyaan.text = "";
        teksJawabanNPC.text = "Narasumber sedang menjawab...";
        tombolKirim.interactable = false;

        StartCoroutine(RequestKeLLM(tanya));
    }

    IEnumerator RequestKeLLM(string pesan)
    {
        ChatRequest reqData = new ChatRequest { message = pesan, prompt = pesan };
        string jsonPayload = JsonUtility.ToJson(reqData);

        using (UnityWebRequest req = new UnityWebRequest(serverUrl, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonPayload);
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 15;

            yield return req.SendWebRequest();
            tombolKirim.interactable = true;

            if (req.result == UnityWebRequest.Result.Success)
            {
                ChatResponse res = JsonUtility.FromJson<ChatResponse>(req.downloadHandler.text);
                string jawaban = !string.IsNullOrEmpty(res.reply) ? res.reply :
                                 !string.IsNullOrEmpty(res.response) ? res.response :
                                 !string.IsNullOrEmpty(res.answer) ? res.answer : res.message;

                teksJawabanNPC.text = string.IsNullOrEmpty(jawaban) ? req.downloadHandler.text : jawaban;
            }
            else
            {
                // Cadangan otomatis jika server Python belum dinyalakan saat demo
                Debug.LogWarning("Server LLM gagal dihubungi: " + req.error);
                teksJawabanNPC.text = "Mesin kantor ini rusak. Tolong ambilkan Dinamo dan Baterai di gudang sebelah!";
            }

            faktaTerungkap = true;
            if (!hasTokenSurat) tombolSerahkan.gameObject.SetActive(true);
        }
    }

    void SerahkanBarang()
    {
        if (hasDinamo && hasBaterai)
        {
            hasTokenSurat = true;
            tombolSerahkan.gameObject.SetActive(false);
            teksJawabanNPC.text = "Terima kasih! Mesin sudah menyala. Ini Token_Surat untukmu, portal ke Alam Baka sudah terbuka.";

            if (portalKeAlamBaka != null)
                portalKeAlamBaka.SetActive(true);
        }
        else
        {
            teksJawabanNPC.text = "Barangnya belum lengkap. Saya butuh Dinamo dan Baterai dari gudang.";
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) playerDekatNPC = true;
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) playerDekatNPC = false;
    }
}