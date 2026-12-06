using UnityEngine;
using UnityEngine.SceneManagement;

public class PortalAlamBaka : MonoBehaviour
{
    [Tooltip("Nama persis scene Alam Baka di Build Settings")]
    public string namaSceneAlamBaka = "alambaka";

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") || other.transform.root.CompareTag("Player"))
        {
            if (TokenInventoryManager.SudahPunyaToken("TokenDunia2"))
            {
                Debug.Log("[Portal] Token Dunia 2 terverifikasi! Kembali ke Alam Baka...");
                SceneManager.LoadScene(namaSceneAlamBaka);
            }
        }
    }
}