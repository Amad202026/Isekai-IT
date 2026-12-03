using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// ISEKAI IT - panel kecil untuk mengisi alamat wallet di scene pagoda.
/// </summary>
public class WalletPanel : MonoBehaviour
{
    [Header("UI (seret dari Hierarchy)")]
    public GameObject panelRoot;        // panel yang muncul/hilang
    public TMP_InputField addressInput; // kotak ketik alamat
    public TMP_Text feedbackText;       // teks pesan di bawah kotak
    public Button submitButton;         // tombol Simpan
    public Button closeButton;          // tombol Nanti (tutup)
    public Button openButton;           // tombol "Isi Wallet" yang selalu terlihat

    [Header("Portal AnyRPG (aman untuk InteractableBase)")]
    [Tooltip("Masukkan objek Portal AnyRPG di sini. Root tetap aktif agar Init() AnyRPG tidak rusak, hanya visual & collider yang disembunyikan.")]
    public GameObject[] anyRpgPortals;

    [Header("Objek Biasa Non-AnyRPG (opsional)")]
    [Tooltip("Khusus objek biasa tanpa script AnyRPG (misalnya lampu, teks petunjuk, atau tembok penghalang biasa).")]
    public GameObject[] enableWhenWalletSaved;

    [Header("Lain-lain")]
    public float closeDelay = 1.5f;
    public UnityEvent onWalletSaved;

    static readonly Color OkColor = new Color(0.4f, 0.9f, 0.5f);
    static readonly Color ErrorColor = new Color(1f, 0.5f, 0.45f);
    static readonly Color HintColor = new Color(0.85f, 0.85f, 0.85f);

    void Awake()
    {
        if (submitButton != null) submitButton.onClick.AddListener(Submit);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (openButton != null) openButton.onClick.AddListener(Open);
    }

    void Start()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
        RefreshGate();
    }

    public void Open()
    {
        if (panelRoot == null) return;
        panelRoot.SetActive(true);
        if (addressInput != null)
        {
            addressInput.text = PlayerWallet.Address;
            addressInput.ActivateInputField();
        }
        Show("Tempel alamat wallet latihanmu (diawali 0x, total 42 karakter).", HintColor);
    }

    public void Close()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    public void Submit()
    {
        string text = addressInput != null ? addressInput.text : string.Empty;
        PlayerWallet.Result result;
        if (!PlayerWallet.TrySave(text, out result))
        {
            Show(MessageFor(result), ErrorColor);
            return;
        }

        Show("Tersimpan! " + PlayerWallet.Short(PlayerWallet.Address), OkColor);
        RefreshGate();
        if (onWalletSaved != null) onWalletSaved.Invoke();
        StartCoroutine(CloseLater());
    }

    IEnumerator CloseLater()
    {
        yield return new WaitForSecondsRealtime(closeDelay);
        Close();
    }

    void RefreshGate()
    {
        bool has = PlayerWallet.HasWallet;

        // 1. Tangani Portal AnyRPG tanpa mematikan root GameObject-nya
        if (anyRpgPortals != null)
        {
            foreach (GameObject portal in anyRpgPortals)
            {
                if (portal == null) continue;

                if (!portal.activeSelf)
                    portal.SetActive(true);

                // Matikan/nyalakan semua Collider agar tidak bisa di-hover atau diklik sebelum wallet diisi
                Collider[] colliders = portal.GetComponentsInChildren<Collider>(true);
                foreach (Collider col in colliders)
                    col.enabled = has;

                // Sembunyikan/tampilkan visual mesh & efek partikel (child object)
                for (int i = 0; i < portal.transform.childCount; i++)
                    portal.transform.GetChild(i).gameObject.SetActive(has);
            }
        }

        // 2. Tangani objek biasa non-AnyRPG
        if (enableWhenWalletSaved != null)
        {
            foreach (GameObject go in enableWhenWalletSaved)
                if (go != null) go.SetActive(has);
        }
    }

    void Show(string message, Color color)
    {
        if (feedbackText == null) return;
        feedbackText.text = message;
        feedbackText.color = color;
    }

    static string MessageFor(PlayerWallet.Result r)
    {
        switch (r)
        {
            case PlayerWallet.Result.Empty:
                return "Kosong nih. Goddess belum bisa ngirim apa-apa ke ruang hampa.";
            case PlayerWallet.Result.LooksLikeSeedPhrase:
                return "Ada spasi di dalamnya. Kalau itu seed phrase, JANGAN diketik di mana pun, termasuk di sini!";
            case PlayerWallet.Result.LooksLikePrivateKey:
                return "Itu kelihatannya private key! Rahasiakan. Yang diminta cuma alamat: 0x + 40 karakter.";
            default:
                return "Alamat belum valid. Harus diawali 0x lalu 40 karakter (angka 0-9 atau huruf a-f).";
        }
    }

    /// <summary>Klik kanan judul komponen di Inspector > "Reset wallet (testing)".</summary>
    [ContextMenu("Reset wallet (testing)")]
    public void ResetForTesting()
    {
        PlayerWallet.Clear();
        RefreshGate();
    }
}