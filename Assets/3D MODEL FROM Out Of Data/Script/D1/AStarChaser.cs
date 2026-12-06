using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using AnyRPG;
using IsekaiIT.Pathfinding;

[DisallowMultipleComponent]
public class AStarChaser : MonoBehaviour
{
    [Header("Target")]
    public string targetTag = "Player";
    public string targetObjectName = "";
    public Transform target;

    [Header("Kejar")]
    public float chaseRange = 30f;
    public float stopDistance = 2.0f;
    public float speed = 3.5f;
    public float turnSpeed = 540f;
    public float repathInterval = 0.4f;
    public bool useNavMeshAgent = false;

    [Header("Grid A*")]
    public float cellSize = 1f;
    public int margin = 6;
    public int maxHalfCells = 30;
    public float navMeshSampleRadius = 2.5f;
    public MoveMode moveMode = MoveMode.EightWay;

    [Header("Debug")]
    public bool logMetrics = false;
    public bool drawGizmos = true;

    public PathResult LastResult { get; private set; }
    public int Repaths { get; private set; }
    public long TotalExpanded { get; private set; }

    readonly List<Vector3> waypoints = new List<Vector3>();
    int waypointIndex;
    float repathTimer;
    float findTimer;
    NavMeshAgent agent;
    Transform rootTransform;
    Animator anim;
    bool sedangJalan = false;

    void Awake()
    {
        UnitController uc = GetComponentInParent<UnitController>();
        rootTransform = uc != null ? uc.transform : transform;
        agent = rootTransform.GetComponent<NavMeshAgent>() ?? GetComponent<NavMeshAgent>();
        anim = rootTransform.GetComponentInChildren<Animator>();
    }

    void Update()
    {
        if (anim == null)
            anim = rootTransform.GetComponentInChildren<Animator>();

        if (!useNavMeshAgent && agent != null && agent.enabled)
        {
            agent.updatePosition = false;
            agent.updateRotation = false;
        }

        if (target == null)
        {
            FindTarget();
            if (target == null) return;
        }

        Vector3 flat = target.position - rootTransform.position;
        flat.y = 0f;
        float dist = flat.magnitude;

        if (dist > chaseRange)
        {
            waypoints.Clear();
            SetAnimasiJalan(0f);
            return;
        }

        if (dist <= stopDistance)
        {
            waypoints.Clear();
            SetAnimasiJalan(0f);
            if (flat.sqrMagnitude > 0.001f)
            {
                Quaternion lookTarget = Quaternion.LookRotation(flat.normalized, Vector3.up);
                rootTransform.rotation = Quaternion.RotateTowards(rootTransform.rotation, lookTarget, turnSpeed * Time.deltaTime);
            }
            if (!useNavMeshAgent && agent != null && agent.enabled)
                agent.nextPosition = rootTransform.position;
            return;
        }

        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f)
        {
            repathTimer = repathInterval;
            Repath();
        }
        Follow();
    }

    void FindTarget()
    {
        findTimer -= Time.deltaTime;
        if (findTimer > 0f) return;
        findTimer = 0.5f;

        GameObject go = null;
        if (!string.IsNullOrEmpty(targetObjectName)) go = GameObject.Find(targetObjectName);

        if (go == null && !string.IsNullOrEmpty(targetTag))
        {
            try { go = GameObject.FindWithTag(targetTag); }
            catch (UnityException) { }
        }

        if (go == null)
        {
            UnitController[] semuaUnit = FindObjectsByType<UnitController>(FindObjectsSortMode.None);
            foreach (UnitController uc in semuaUnit)
            {
                if (uc == null || uc.transform == rootTransform) continue;

                PropertyInfo modeProp = uc.GetType().GetProperty("UnitControllerMode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                object mode = modeProp != null ? modeProp.GetValue(uc) : null;
                PropertyInfo ownerProp = uc.GetType().GetProperty("IsOwner", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                bool isOwner = ownerProp != null && ownerProp.GetValue(uc) is bool b && b;

                if ((mode != null && mode.ToString() == "Player") || isOwner)
                {
                    go = uc.gameObject;
                    break;
                }
            }
        }

        if (go != null) target = go.transform;
    }

    void Repath()
    {
        Vector3 a = rootTransform.position;
        Vector3 b = target.position;
        Vector3 center = (a + b) * 0.5f;
        float far = Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.z - b.z));
        int half = Mathf.Clamp(Mathf.CeilToInt(far / (2f * cellSize)) + margin, margin, maxHalfCells);
        int size = half * 2 + 1;
        Vector3 origin = new Vector3(center.x - half * cellSize, a.y, center.z - half * cellSize);

        Vector2Int start = ToCell(a, origin);
        Vector2Int goal = ToCell(b, origin);
        PathGrid grid = new PathGrid(size, size);

        waypoints.Clear();
        waypointIndex = 0;

        if (grid.InBounds(start.x, start.y) && grid.InBounds(goal.x, goal.y))
        {
            float sampleRadius = Mathf.Max(navMeshSampleRadius, 2.0f);
            NavMeshHit hit;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector3 p = origin + new Vector3(x * cellSize, 0f, y * cellSize);
                    if (!NavMesh.SamplePosition(p, out hit, sampleRadius, NavMesh.AllAreas))
                        grid.SetWalkable(x, y, false);
                }
            }
            grid.SetWalkable(start.x, start.y, true);
            grid.SetWalkable(goal.x, goal.y, true);

            PathResult result = Pathfinder.AStar(grid, start, goal, moveMode);
            LastResult = result;
            Repaths++;
            TotalExpanded += result.Expanded;

            if (result.Found)
            {
                for (int i = 1; i < result.Path.Count; i++)
                {
                    waypoints.Add(origin + new Vector3(result.Path[i].x * cellSize, 0f, result.Path[i].y * cellSize));
                }
            }
        }

        if (waypoints.Count == 0)
        {
            waypoints.Add(new Vector3(b.x, a.y, b.z));
        }

        if (logMetrics)
        {
            Debug.Log("A* ditemukan=" + LastResult.Found + " sel diproses=" + LastResult.Expanded +
                      " biaya=" + LastResult.Cost.ToString("0.0") + " waktu(ms)=" + LastResult.Milliseconds.ToString("0.000"));
        }
    }

    Vector2Int ToCell(Vector3 world, Vector3 origin)
    {
        return new Vector2Int(Mathf.RoundToInt((world.x - origin.x) / cellSize),
                              Mathf.RoundToInt((world.z - origin.z) / cellSize));
    }

    void Follow()
    {
        if (waypointIndex >= waypoints.Count)
        {
            SetAnimasiJalan(0f);
            return;
        }

        Vector3 wp = waypoints[waypointIndex];
        Vector3 pos = rootTransform.position;
        Vector3 to = new Vector3(wp.x - pos.x, 0f, wp.z - pos.z);
        if (to.magnitude < 0.35f)
        {
            waypointIndex++;
            return;
        }

        if (useNavMeshAgent && agent != null && agent.isOnNavMesh)
        {
            agent.SetDestination(wp);
            SetAnimasiJalan(speed);
            return;
        }

        Vector3 next = Vector3.MoveTowards(pos, new Vector3(wp.x, pos.y, wp.z), speed * Time.deltaTime);
        NavMeshHit hit;
        if (NavMesh.SamplePosition(next, out hit, 1.0f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - pos.y) <= 1.0f)
        {
            next.y = hit.position.y;
        }

        rootTransform.position = next;
        SetAnimasiJalan(speed);

        if (agent != null && agent.enabled)
            agent.nextPosition = rootTransform.position;

        if (to.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
            rootTransform.rotation = Quaternion.RotateTowards(rootTransform.rotation, look, turnSpeed * Time.deltaTime);
        }
    }

    void SetAnimasiJalan(float spd)
    {
        if (anim == null) return;
        bool bergerak = spd > 0.1f;

        foreach (AnimatorControllerParameter p in anim.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Float &&
                (p.name == "Speed" || p.name == "Forward" || p.name == "Velocity" || p.name == "VelocityZ" || p.name == "MoveSpeed"))
            {
                anim.SetFloat(p.name, spd);
            }
            else if (p.type == AnimatorControllerParameterType.Bool &&
                (p.name == "IsMoving" || p.name == "Moving" || p.name == "IsWalking" || p.name == "Walk" || p.name == "Run"))
            {
                anim.SetBool(p.name, bergerak);
            }
        }

        // Dukungan langsung ke Animator State bawaan AnyRPGCore
        AnimatorStateInfo state = anim.GetCurrentAnimatorStateInfo(0);
        bool sedangAksi = state.IsName("UnarmedAttack") || state.IsName("TakeDamage") || state.IsName("UnarmedDeath");
        if (sedangAksi) return;

        if (bergerak && !sedangJalan)
        {
            sedangJalan = true;
            if (anim.HasState(0, Animator.StringToHash("OutOfCombatMovement")))
                anim.CrossFadeInFixedTime("OutOfCombatMovement", 0.12f, 0);
            else if (anim.HasState(0, Animator.StringToHash("InCombatMovement")))
                anim.CrossFadeInFixedTime("InCombatMovement", 0.12f, 0);
        }
        else if (!bergerak && sedangJalan)
        {
            sedangJalan = false;
            if (anim.HasState(0, Animator.StringToHash("OutOfCombatIdle")))
                anim.CrossFadeInFixedTime("OutOfCombatIdle", 0.12f, 0);
            else if (anim.HasState(0, Animator.StringToHash("InCombatIdle")))
                anim.CrossFadeInFixedTime("InCombatIdle", 0.12f, 0);
        }
    }

    void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;
        Gizmos.color = Color.yellow;
        Vector3 startPos = rootTransform != null ? rootTransform.position : transform.position;
        Vector3 prev = startPos;
        foreach (Vector3 wp in waypoints)
        {
            Vector3 p = new Vector3(wp.x, startPos.y + 0.2f, wp.z);
            Gizmos.DrawLine(prev, p);
            prev = p;
        }
    }
}