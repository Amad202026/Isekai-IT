using UnityEngine;

public class ItemGudang : MonoBehaviour
{
    [Tooltip("Isi 'dinamo' untuk objek Dinamo, dan 'baterai' untuk objek Baterai")]
    public string namaItem = "dinamo";
    private bool dekatPlayer = false;

    void Update()
    {
        if (dekatPlayer && Input.GetKeyDown(KeyCode.F))
        {
            World2QuestManager.Instance.AmbilItem(namaItem);
            gameObject.SetActive(false);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) dekatPlayer = true;
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) dekatPlayer = false;
    }
}