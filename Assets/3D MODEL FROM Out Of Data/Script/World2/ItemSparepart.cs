using UnityEngine;

public class ItemSparepart : MonoBehaviour
{
    [Tooltip("Isi 'baterai' untuk Baterai, dan 'dinamo' untuk Dinamo")]
    public string itemId = "baterai";
    public float jarakKlikKanan = 5f;

    private bool dekatPlayer = false;

    void Update()
    {
        if (!dekatPlayer) return;

        if (NarasumberLLMQuest.CekInputInteraksi(transform, jarakKlikKanan))
        {
            if (NarasumberLLMQuest.Instance != null)
            {
                NarasumberLLMQuest.Instance.AmbilSparepart(itemId);
                gameObject.SetActive(false);
            }
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") || other.transform.root.CompareTag("Player"))
        {
            dekatPlayer = true;
            if (NarasumberLLMQuest.Instance != null)
            {
                string namaTampil = char.ToUpper(itemId[0]) + itemId.Substring(1).ToLower();
                NarasumberLLMQuest.Instance.TampilkanPrompt($"Tekan <b>[F]</b> atau <b>Klik Kanan</b> untuk mengambil {namaTampil}");
            }
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player") || other.transform.root.CompareTag("Player"))
        {
            dekatPlayer = false;
            if (NarasumberLLMQuest.Instance != null)
                NarasumberLLMQuest.Instance.SembunyikanPrompt();
        }
    }
}