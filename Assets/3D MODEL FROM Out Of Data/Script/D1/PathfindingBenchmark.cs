using System.IO;
using UnityEngine;
using IsekaiIT.Pathfinding;

/// <summary>
/// ISEKAI IT - menjalankan eksperimen A* vs BFS dan menyimpan hasilnya ke CSV
/// (bahan laporan AI: keberhasilan dan biaya jalur pada grid sederhana).
///
/// Cara pakai: pasang di GameObject kosong, klik kanan judul komponen di Inspector,
/// pilih "Run benchmark (A* vs BFS)". Lokasi file muncul di Console.
/// Hasil sama persis tiap dijalankan karena memakai seed tetap.
/// </summary>
public class PathfindingBenchmark : MonoBehaviour
{
    [Header("Pengaturan eksperimen")]
    public int gridSize = 64;
    public int trialsPerSetting = 300;
    public float[] densities = { 0.10f, 0.25f, 0.35f };   // proporsi sel penghalang
    public int seed = 2026;

    [Header("Opsional")]
    public bool runOnStart = false;

    void Start()
    {
        if (runOnStart) RunBenchmark();
    }

    [ContextMenu("Run benchmark (A* vs BFS)")]
    public void RunBenchmark()
    {
        var rows = PathfindingExperiment.Run(gridSize, trialsPerSetting, densities, seed);
        string csv = PathfindingExperiment.ToCsv(rows);
        string path = Path.Combine(Application.persistentDataPath, "astar_vs_bfs.csv");
        File.WriteAllText(path, csv);
        Debug.Log("A* vs BFS selesai. File: " + path + "\n" + csv);
    }
}
