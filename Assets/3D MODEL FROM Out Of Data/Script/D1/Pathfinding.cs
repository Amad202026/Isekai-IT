using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using Random = System.Random;

namespace IsekaiIT.Pathfinding
{
    /// <summary>Arah gerak: 4 arah (atas/bawah/kiri/kanan) atau 8 arah (plus diagonal).</summary>
    public enum MoveMode { FourWay, EightWay }

    /// <summary>Grid sederhana: tiap sel bisa dilewati (walkable) atau tidak.</summary>
    public class PathGrid
    {
        public readonly int Width;
        public readonly int Height;
        readonly bool[] walkable;

        public PathGrid(int width, int height)
        {
            Width = width;
            Height = height;
            walkable = new bool[width * height];
            for (int i = 0; i < walkable.Length; i++) walkable[i] = true;
        }

        public int Index(int x, int y) { return y * Width + x; }
        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }
        public bool IsWalkable(int x, int y) { return InBounds(x, y) && walkable[y * Width + x]; }
        public void SetWalkable(int x, int y, bool value) { if (InBounds(x, y)) walkable[y * Width + x] = value; }
    }

    /// <summary>Hasil satu pencarian jalur.</summary>
    public struct PathResult
    {
        public bool Found;
        public List<Vector2Int> Path;   // dari start sampai goal (sel demi sel)
        public float Cost;              // biaya jalur: lurus = 1, diagonal = akar 2
        public int Expanded;            // jumlah sel yang diproses (ukuran "usaha" algoritma)
        public double Milliseconds;     // waktu hitung
    }

    public static class Pathfinder
    {
        public const float Diagonal = 1.41421356f;

        static readonly int[] Dx4 = { 1, -1, 0, 0 };
        static readonly int[] Dy4 = { 0, 0, 1, -1 };
        static readonly int[] Dx8 = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] Dy8 = { 0, 0, 1, -1, 1, -1, 1, -1 };

        static int DirCount(MoveMode mode) { return mode == MoveMode.FourWay ? 4 : 8; }

        // Satu langkah ke tetangga k. Diagonal tidak boleh "memotong sudut" penghalang.
        static bool TryStep(PathGrid g, int cx, int cy, int k, MoveMode mode,
                            out int nx, out int ny, out float step)
        {
            int[] dx = mode == MoveMode.FourWay ? Dx4 : Dx8;
            int[] dy = mode == MoveMode.FourWay ? Dy4 : Dy8;
            nx = cx + dx[k];
            ny = cy + dy[k];
            bool diagonal = dx[k] != 0 && dy[k] != 0;
            step = diagonal ? Diagonal : 1f;
            if (!g.IsWalkable(nx, ny)) return false;
            if (diagonal && (!g.IsWalkable(cx + dx[k], cy) || !g.IsWalkable(cx, cy + dy[k]))) return false;
            return true;
        }

        // Manhattan (4 arah) atau Octile (8 arah): tidak pernah melebihi biaya sebenarnya.
        static float Heuristic(int ax, int ay, int bx, int by, MoveMode mode)
        {
            int dx = Math.Abs(ax - bx);
            int dy = Math.Abs(ay - by);
            if (mode == MoveMode.FourWay) return dx + dy;
            int mn = Math.Min(dx, dy);
            int mx = Math.Max(dx, dy);
            return Diagonal * mn + (mx - mn);
        }

        static PathResult NewResult()
        {
            PathResult r = new PathResult();
            r.Path = new List<Vector2Int>();
            return r;
        }

        static PathResult Finish(PathResult r, Stopwatch sw)
        {
            sw.Stop();
            r.Milliseconds = sw.Elapsed.TotalMilliseconds;
            return r;
        }

        static List<Vector2Int> Rebuild(int[] parent, int goalIndex, int width)
        {
            List<Vector2Int> path = new List<Vector2Int>();
            int cur = goalIndex;
            while (cur != -1)
            {
                path.Add(new Vector2Int(cur % width, cur / width));
                cur = parent[cur];
            }
            path.Reverse();
            return path;
        }

        static float PathCost(List<Vector2Int> path)
        {
            float cost = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                bool diagonal = path[i].x != path[i - 1].x && path[i].y != path[i - 1].y;
                cost += diagonal ? Diagonal : 1f;
            }
            return cost;
        }

        /// <summary>A*: mencari jalur berbiaya terendah dengan bantuan heuristik.</summary>
        public static PathResult AStar(PathGrid grid, Vector2Int start, Vector2Int goal, MoveMode mode)
        {
            Stopwatch sw = Stopwatch.StartNew();
            PathResult result = NewResult();
            if (!grid.IsWalkable(start.x, start.y) || !grid.IsWalkable(goal.x, goal.y))
                return Finish(result, sw);

            int w = grid.Width;
            int n = w * grid.Height;
            float[] g = new float[n];
            int[] parent = new int[n];
            bool[] closed = new bool[n];
            for (int i = 0; i < n; i++) { g[i] = float.PositiveInfinity; parent[i] = -1; }

            MinHeap open = new MinHeap(64);
            int s = grid.Index(start.x, start.y);
            int t = grid.Index(goal.x, goal.y);
            g[s] = 0f;
            open.Push(s, Heuristic(start.x, start.y, goal.x, goal.y, mode));

            int expanded = 0;
            int dirs = DirCount(mode);
            while (open.Count > 0)
            {
                int cur = open.Pop();
                if (closed[cur]) continue;
                closed[cur] = true;
                expanded++;
                if (cur == t) { result.Found = true; break; }

                int cx = cur % w;
                int cy = cur / w;
                for (int k = 0; k < dirs; k++)
                {
                    int nx, ny;
                    float step;
                    if (!TryStep(grid, cx, cy, k, mode, out nx, out ny, out step)) continue;
                    int ni = grid.Index(nx, ny);
                    if (closed[ni]) continue;
                    float ng = g[cur] + step;
                    if (ng < g[ni])
                    {
                        g[ni] = ng;
                        parent[ni] = cur;
                        open.Push(ni, ng + Heuristic(nx, ny, goal.x, goal.y, mode));
                    }
                }
            }

            result.Expanded = expanded;
            if (result.Found)
            {
                result.Path = Rebuild(parent, t, w);
                result.Cost = g[t];
            }
            return Finish(result, sw);
        }

        /// <summary>BFS: mencari jalur dengan jumlah langkah paling sedikit (biaya diabaikan).</summary>
        public static PathResult BFS(PathGrid grid, Vector2Int start, Vector2Int goal, MoveMode mode)
        {
            Stopwatch sw = Stopwatch.StartNew();
            PathResult result = NewResult();
            if (!grid.IsWalkable(start.x, start.y) || !grid.IsWalkable(goal.x, goal.y))
                return Finish(result, sw);

            int w = grid.Width;
            int n = w * grid.Height;
            int[] parent = new int[n];
            bool[] visited = new bool[n];
            for (int i = 0; i < n; i++) parent[i] = -1;

            Queue<int> queue = new Queue<int>();
            int s = grid.Index(start.x, start.y);
            int t = grid.Index(goal.x, goal.y);
            visited[s] = true;
            queue.Enqueue(s);

            int expanded = 0;
            int dirs = DirCount(mode);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                expanded++;
                if (cur == t) { result.Found = true; break; }

                int cx = cur % w;
                int cy = cur / w;
                for (int k = 0; k < dirs; k++)
                {
                    int nx, ny;
                    float step;
                    if (!TryStep(grid, cx, cy, k, mode, out nx, out ny, out step)) continue;
                    int ni = grid.Index(nx, ny);
                    if (visited[ni]) continue;
                    visited[ni] = true;
                    parent[ni] = cur;
                    queue.Enqueue(ni);
                }
            }

            result.Expanded = expanded;
            if (result.Found)
            {
                result.Path = Rebuild(parent, t, w);
                result.Cost = PathCost(result.Path);   // dihitung ulang supaya sebanding dengan A*
            }
            return Finish(result, sw);
        }
    }

    /// <summary>Antrean prioritas (min-heap) untuk daftar "open" milik A*.</summary>
    sealed class MinHeap
    {
        int[] items;
        float[] keys;
        int count;

        public MinHeap(int capacity)
        {
            items = new int[capacity];
            keys = new float[capacity];
        }

        public int Count { get { return count; } }

        public void Push(int item, float key)
        {
            if (count == items.Length)
            {
                Array.Resize(ref items, count * 2);
                Array.Resize(ref keys, count * 2);
            }
            int i = count++;
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (keys[p] <= key) break;
                items[i] = items[p];
                keys[i] = keys[p];
                i = p;
            }
            items[i] = item;
            keys[i] = key;
        }

        public int Pop()
        {
            int top = items[0];
            count--;
            if (count > 0)
            {
                int lastItem = items[count];
                float lastKey = keys[count];
                int i = 0;
                while (true)
                {
                    int c = 2 * i + 1;
                    if (c >= count) break;
                    if (c + 1 < count && keys[c + 1] < keys[c]) c++;
                    if (keys[c] >= lastKey) break;
                    items[i] = items[c];
                    keys[i] = keys[c];
                    i = c;
                }
                items[i] = lastItem;
                keys[i] = lastKey;
            }
            return top;
        }
    }

    /// <summary>
    /// Eksperimen A* vs BFS pada grid acak (bahan laporan AI: keberhasilan dan biaya jalur).
    /// Kedua algoritma dijalankan pada grid dan pasangan start-goal yang SAMA.
    /// </summary>
    public static class PathfindingExperiment
    {
        public class Row
        {
            public MoveMode Mode;
            public float Density;
            public string Algorithm;
            public int Trials;
            public int Solved;
            public double SuccessRate;
            public double MeanExpanded;
            public double MeanCost;
            public double MeanMs;
            public double MeanCostExcessOverAStar;   // hanya diisi pada baris BFS
        }

        public static List<Row> Run(int gridSize, int trials, float[] densities, int seed)
        {
            List<Row> rows = new List<Row>();
            MoveMode[] modes = { MoveMode.FourWay, MoveMode.EightWay };
            foreach (MoveMode mode in modes)
            {
                foreach (float density in densities)
                {
                    Random rng = new Random(seed + (int)(density * 1000) + (int)mode * 7919);
                    int solvedA = 0, solvedB = 0, pairs = 0, both = 0, guard = 0;
                    double expA = 0, expB = 0, costA = 0, costB = 0, msA = 0, msB = 0, excess = 0;

                    for (int trial = 0; trial < trials; trial++)
                    {
                        PathGrid grid = RandomGrid(gridSize, density, rng);
                        Vector2Int start, goal;
                        if (!PickEndpoints(grid, rng, out start, out goal))
                        {
                            if (++guard > trials * 50) break;   // grid terlalu penuh, hentikan
                            trial--;
                            continue;
                        }
                        pairs++;

                        PathResult a = Pathfinder.AStar(grid, start, goal, mode);
                        PathResult b = Pathfinder.BFS(grid, start, goal, mode);

                        expA += a.Expanded; expB += b.Expanded;
                        msA += a.Milliseconds; msB += b.Milliseconds;
                        if (a.Found) { solvedA++; costA += a.Cost; }
                        if (b.Found) { solvedB++; costB += b.Cost; }
                        if (a.Found && b.Found) { both++; excess += b.Cost - a.Cost; }
                    }

                    rows.Add(MakeRow(mode, density, "A*", pairs, solvedA, expA, costA, msA, 0));
                    rows.Add(MakeRow(mode, density, "BFS", pairs, solvedB, expB, costB, msB,
                                     both > 0 ? excess / both : 0));
                }
            }
            return rows;
        }

        static Row MakeRow(MoveMode mode, float density, string algo, int pairs, int solved,
                           double expanded, double cost, double ms, double excess)
        {
            Row r = new Row();
            r.Mode = mode;
            r.Density = density;
            r.Algorithm = algo;
            r.Trials = pairs;
            r.Solved = solved;
            r.SuccessRate = pairs > 0 ? (double)solved / pairs : 0;
            r.MeanExpanded = pairs > 0 ? expanded / pairs : 0;
            r.MeanCost = solved > 0 ? cost / solved : 0;
            r.MeanMs = pairs > 0 ? ms / pairs : 0;
            r.MeanCostExcessOverAStar = excess;
            return r;
        }

        static PathGrid RandomGrid(int size, float density, Random rng)
        {
            PathGrid grid = new PathGrid(size, size);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (rng.NextDouble() < density) grid.SetWalkable(x, y, false);
            return grid;
        }

        // Start dan goal harus berjarak cukup jauh supaya soalnya tidak sepele.
        static bool PickEndpoints(PathGrid grid, Random rng, out Vector2Int start, out Vector2Int goal)
        {
            start = new Vector2Int(0, 0);
            goal = new Vector2Int(0, 0);
            int minDistance = grid.Width / 2;
            for (int attempt = 0; attempt < 200; attempt++)
            {
                int sx = rng.Next(grid.Width), sy = rng.Next(grid.Height);
                int gx = rng.Next(grid.Width), gy = rng.Next(grid.Height);
                if (!grid.IsWalkable(sx, sy) || !grid.IsWalkable(gx, gy)) continue;
                if (Math.Max(Math.Abs(sx - gx), Math.Abs(sy - gy)) < minDistance) continue;
                start = new Vector2Int(sx, sy);
                goal = new Vector2Int(gx, gy);
                return true;
            }
            return false;
        }

        public static string ToCsv(List<Row> rows)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Mode,Density,Algorithm,Trials,Solved,SuccessRate,MeanExpanded,MeanCost,MeanMs,MeanCostExcessOverAStar");
            foreach (Row r in rows)
            {
                sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0},{1:0.00},{2},{3},{4},{5:0.000},{6:0.0},{7:0.00},{8:0.0000},{9:0.000}",
                    r.Mode, r.Density, r.Algorithm, r.Trials, r.Solved, r.SuccessRate,
                    r.MeanExpanded, r.MeanCost, r.MeanMs, r.MeanCostExcessOverAStar));
            }
            return sb.ToString();
        }
    }
}
