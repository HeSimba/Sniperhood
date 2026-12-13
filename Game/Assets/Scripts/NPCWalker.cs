using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Server-driven waypoint walker with Panic & Escape support for NPCs.
/// Movement runs only on the server; NetworkTransform syncs it to clients.
/// </summary>
public class NPCWalker : NetworkBehaviour
{
    [Header("Route")]
    public Transform[] waypoints;

    [Header("Movement")]
    public float speed = 2.0f;
    public float turnSpeed = 8.0f;
    public float waitTime = 0.5f;
    public bool loop = true;

    const float ArriveDistanceSqr = 0.04f; // 0.2 m
    const float ExitDistanceSqr = 2.25f;   // 1.5 m

    Vector3 initialPos;
    Quaternion initialRot;
    bool savedInitialPose;

    int currentIndex;
    float waitTimer;
    float startY;
    bool finished;
    bool initialized;

    // Panic & escape state (server-authoritative)
    bool isPanicking;
    bool hasEscaped;
    float panicDelayTimer;
    float panicSpeed;
    Vector3 panicExitPoint;

    NPCIdentity identity;
    Animator[] animators;
    Renderer[] renderers;
    Collider[] colliders;

    void Awake()
    {
        SaveInitialPose();
        CacheComponents();
    }

    void Start()
    {
        SaveInitialPose();
        CacheComponents();
        InitRoute();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        SaveInitialPose();
        CacheComponents();
        InitRoute();
    }

    void SaveInitialPose()
    {
        if (savedInitialPose) return;
        savedInitialPose = true;
        initialPos = transform.position;
        initialRot = transform.rotation;
        startY = initialPos.y;
    }

    void CacheComponents()
    {
        if (identity == null) identity = GetComponent<NPCIdentity>();
        if (animators == null) animators = GetComponentsInChildren<Animator>(true);
        if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
        if (colliders == null) colliders = GetComponentsInChildren<Collider>(true);
    }

    void InitRoute()
    {
        if (initialized) return;
        initialized = true;
        ResetRouteIndex();
    }

    void ResetRouteIndex()
    {
        finished = false;
        waitTimer = 0f;

        if (waypoints == null || waypoints.Length == 0) return;

        int nearest = 0;
        float best = float.MaxValue;
        Vector3 p = transform.position;
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] == null) continue;
            Vector3 w = waypoints[i].position;
            float dx = w.x - p.x, dz = w.z - p.z;
            float d = dx * dx + dz * dz;
            if (d < best) { best = d; nearest = i; }
        }

        currentIndex = (best <= 1.0f) ? NextIndex(nearest) : nearest;
        if (currentIndex < 0) { currentIndex = nearest; finished = true; }
    }

    int NextIndex(int index)
    {
        if (index + 1 < waypoints.Length) return index + 1;
        return loop ? 0 : -1;
    }

    /// <summary>
    /// Server-only: switches this NPC into panic/flee mode toward the assigned exit point.
    /// </summary>
    public void TriggerPanic(Vector3 exitPoint)
    {
        if (!IsServer) return;
        if (isPanicking || hasEscaped) return;

        isPanicking = true;
        panicExitPoint = new Vector3(exitPoint.x, startY, exitPoint.z);
        panicDelayTimer = Random.Range(0.1f, 0.4f);

        float baseSpd = speed > 0.1f ? speed : 2.0f;
        panicSpeed = baseSpd * Random.Range(2.2f, 3.0f);

        SetAnimatorSpeedClientRpc(1.9f);
    }

    /// <summary>
    /// Server-only: restores this NPC to its initial spawn position, visibility, and calm walking.
    /// </summary>
    public void ResetNPC()
    {
        if (!IsServer) return;

        isPanicking = false;
        hasEscaped = false;
        panicDelayTimer = 0f;

        transform.position = initialPos;
        transform.rotation = initialRot;
        ResetRouteIndex();

        SetEscapedVisualsClientRpc(false);
        SetAnimatorSpeedClientRpc(1.0f);
    }

    [ClientRpc]
    void SetEscapedVisualsClientRpc(bool escaped)
    {
        CacheComponents();
        if (renderers != null)
            foreach (var r in renderers) if (r != null) r.enabled = !escaped;
        if (colliders != null)
            foreach (var c in colliders) if (c != null) c.enabled = !escaped;
    }

    [ClientRpc]
    void SetAnimatorSpeedClientRpc(float animSpeed)
    {
        CacheComponents();
        if (animators != null)
            foreach (var a in animators) if (a != null) a.speed = animSpeed;
    }

    void Update()
    {
        if (!IsServer) return;
        if (hasEscaped) return;

        if (isPanicking)
        {
            UpdatePanic();
            return;
        }

        if (finished || waypoints == null || waypoints.Length == 0) return;

        if (waitTimer > 0f)
        {
            waitTimer -= Time.deltaTime;
            return;
        }

        Transform target = waypoints[currentIndex];
        if (target == null)
        {
            Advance();
            return;
        }

        Vector3 targetPos = new Vector3(target.position.x, startY, target.position.z);

        if ((targetPos - transform.position).sqrMagnitude <= ArriveDistanceSqr)
        {
            Advance();
            waitTimer = waitTime;
            return;
        }

        MoveToward(targetPos, speed);
    }

    void UpdatePanic()
    {
        if (panicDelayTimer > 0f)
        {
            panicDelayTimer -= Time.deltaTime;
            return;
        }

        Vector3 diff = panicExitPoint - transform.position;
        diff.y = 0f;

        if (diff.sqrMagnitude <= ExitDistanceSqr)
        {
            hasEscaped = true;
            SetEscapedVisualsClientRpc(true);

            if (identity != null && TargetManager.Instance != null &&
                identity.npcId == TargetManager.Instance.targetNpcId.Value)
            {
                Debug.Log($"[NPCWalker] Target NPC escaped: {name} (ID: {identity.npcId})");
                TargetManager.Instance.OnTargetEscaped();
            }
            return;
        }

        MoveToward(panicExitPoint, panicSpeed);
    }

    void MoveToward(Vector3 targetPos, float moveSpeed)
    {
        Vector3 prev = transform.position;
        transform.position = Vector3.MoveTowards(prev, targetPos, moveSpeed * Time.deltaTime);

        Vector3 dir = targetPos - prev;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(dir),
                turnSpeed * Time.deltaTime);
        }
    }

    void Advance()
    {
        int next = NextIndex(currentIndex);
        if (next < 0) finished = true;
        else currentIndex = next;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        if (waypoints == null || waypoints.Length == 0) return;
        Gizmos.color = Color.yellow;
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] == null) continue;
            Gizmos.DrawWireSphere(waypoints[i].position, 0.25f);
            int n = i + 1 < waypoints.Length ? i + 1 : (loop ? 0 : -1);
            if (n >= 0 && waypoints[n] != null)
                Gizmos.DrawLine(waypoints[i].position, waypoints[n].position);
        }
    }
#endif
}
