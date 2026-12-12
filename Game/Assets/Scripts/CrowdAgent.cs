using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Один человек из толпы: стоит, ходит по зоне, иногда передумывает и идёт в другую сторону.
/// После выстрела паникует: кричит и бегает.
/// </summary>
public class CrowdAgent : MonoBehaviour
{
    enum State { Idle, Walking, Panic, Dead }

    [Header("Ходьба")]
    [SerializeField] Vector2 walkSpeedRange = new Vector2(0.8f, 1.5f);
    [Tooltip("Сколько секунд человек стоит, дойдя до точки")]
    [SerializeField] Vector2 idleTimeRange = new Vector2(1f, 6f);
    [Tooltip("Шанс в секунду, что человек остановится посреди пути и пойдёт в другую сторону")]
    [SerializeField, Range(0f, 1f)] float changeMindChancePerSecond = 0.08f;
    [Tooltip("Сколько он стоит, прежде чем пойти в другую сторону")]
    [SerializeField] Vector2 changeMindPauseRange = new Vector2(0.3f, 1.2f);
    [SerializeField] float turnSpeed = 360f;
    [SerializeField] float stoppingDistance = 0.3f;

    [Header("Маршрут (необязательно)")]
    [Tooltip("Если задан - человек ходит по точкам этого маршрута вместо случайных точек в зоне")]
    [SerializeField] WaypointPath path;
    [Tooltip("Начать со случайной точки маршрута, чтобы несколько людей на одном маршруте не шли строем")]
    [SerializeField] bool startAtRandomWaypoint = true;
    [Tooltip("Поставить человека на точку маршрута при старте, чтобы он не шёл к ней через весь уровень")]
    [SerializeField] bool snapToPathOnStart = true;
    [Tooltip("Сколько секунд человек стоит в каждой точке. 0 и 0 = не останавливается")]
    [SerializeField] Vector2 waypointPauseRange = new Vector2(0f, 2f);

    [Header("Паника")]
    [SerializeField] Vector2 runSpeedRange = new Vector2(4f, 6.5f);
    [Tooltip("Как часто паникующий выбирает новую точку, куда бежать")]
    [SerializeField] Vector2 panicRepathTimeRange = new Vector2(0.6f, 1.8f);
    [Tooltip("Шанс, что этот человек закричит (чтобы не было каши из 100 криков)")]
    [SerializeField, Range(0f, 1f)] float screamChance = 0.6f;
    [SerializeField] AudioClip[] screamClips;
    [Tooltip("Если пусто - возьмётся AudioSource с этого объекта. Поставь Spatial Blend = 1 (3D)")]
    [SerializeField] AudioSource audioSource;

    [Header("Анимации (необязательно)")]
    [SerializeField] Animator animator;
    [Tooltip("Float-параметр аниматора: 0 = стоит, ~1 = идёт, ~5 = бежит")]
    [SerializeField] string speedParam = "Speed";
    [Tooltip("Trigger-параметр аниматора для падения (если попали в этого человека)")]
    [SerializeField] string dieTrigger = "Die";

    CrowdManager manager;
    NavMeshAgent navAgent;
    State state;
    Vector3 target;
    float currentSpeed;
    float timer;
    bool initialized;

    // маршрут
    int waypointIndex;
    int waypointDir = 1;

    // сетевая игра, клиент: только показываем, не считаем
    bool viewOnly;
    Vector3 lastPos;

    // паника
    float panicDelay;
    float panicRepathTimer;
    bool panicReacted;
    bool willScream;

    public void Init(CrowdManager crowdManager)
    {
        manager = crowdManager;

        navAgent = manager.UseNavMesh ? GetComponent<NavMeshAgent>() : null;
        if (manager.UseNavMesh && navAgent == null)
            Debug.LogWarning(name + ": нет NavMeshAgent, этот человек будет ходить сквозь стены", this);
        if (navAgent != null)
        {
            navAgent.stoppingDistance = stoppingDistance;
            // разный приоритет избегания, чтобы люди расходились, а не толкались лоб в лоб
            navAgent.avoidancePriority = Random.Range(30, 70);

            if (!navAgent.isOnNavMesh)
                Debug.LogWarning(name + ": стоит вне NavMesh, он не сможет ходить. Проверь запекание и позицию", this);
        }

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();

        initialized = true;

        SetupPath();

        // половина толпы стартует стоя, половина идёт - чтобы не двигались синхронно
        if (Random.value < 0.5f)
            StartIdle(Random.Range(0f, idleTimeRange.y));
        else
            StartWalking();
    }

    void Update()
    {
        if (!initialized) return;

        if (viewOnly)
        {
            ViewUpdate(Time.deltaTime);
            return;
        }

        float dt = Time.deltaTime;

        switch (state)
        {
            case State.Idle:
                timer -= dt;
                if (timer <= 0f)
                    StartWalking();
                break;

            case State.Walking:
                if (MoveStep())
                {
                    // дошёл - постоял - пойдёт дальше
                    if (path != null)
                        OnWaypointReached();
                    else
                        StartIdle(Random.Range(idleTimeRange.x, idleTimeRange.y));
                }
                else if (Random.value < changeMindChancePerSecond * dt)
                {
                    // передумал: встал на секунду и пойдёт в другую точку
                    StartIdle(Random.Range(changeMindPauseRange.x, changeMindPauseRange.y));
                }
                break;

            case State.Panic:
                if (!panicReacted)
                {
                    panicDelay -= dt;
                    if (panicDelay > 0f) break; // ещё не отреагировал

                    panicReacted = true;
                    if (willScream) Scream();
                    PickPanicTarget();
                }

                panicRepathTimer -= dt;
                if (MoveStep() || panicRepathTimer <= 0f)
                    PickPanicTarget();
                break;

            case State.Dead:
                break;
        }

        UpdateAnimator(dt);
    }

    // ---------- Состояния ----------

    void StartIdle(float time)
    {
        state = State.Idle;
        timer = time;
        StopMoving();
    }

    void StartWalking()
    {
        state = State.Walking;
        Vector3 point = path != null ? GetWaypointPoint() : manager.GetRandomPoint();
        SetTarget(point, Random.Range(walkSpeedRange.x, walkSpeedRange.y));
    }

    /// <summary>Вызывает CrowdManager при выстреле.</summary>
    public void StartPanic(float reactionDelay)
    {
        if (!initialized || state == State.Dead) return;

        state = State.Panic;
        panicDelay = reactionDelay;
        panicReacted = false;
        willScream = Random.value < screamChance;
        StopMoving(); // на долю секунды замирает, потом срывается
    }

    /// <summary>В этого человека попала пуля.</summary>
    public void Die()
    {
        state = State.Dead;
        StopMoving();

        TriggerDieAnimation();
    }

    void TriggerDieAnimation()
    {
        if (animator != null && !string.IsNullOrEmpty(dieTrigger))
            animator.SetTrigger(dieTrigger);
    }

    /// <summary>Просто остановить человека (в сетевой игре после конца раунда).</summary>
    public void Freeze()
    {
        if (viewOnly) return;

        state = State.Dead;
        StopMoving();
    }

    // ---------- Маршрут (waypoints) ----------

    void SetupPath()
    {
        if (path == null) return;

        if (path.Count == 0)
        {
            Debug.LogWarning(name + ": в маршруте нет точек (дочерних объектов), человек ходит случайно", this);
            path = null;
            return;
        }

        waypointIndex = startAtRandomWaypoint ? path.RandomIndex() : 0;

        if (snapToPathOnStart)
        {
            Vector3 p = GetWaypointPoint();

            if (navAgent != null && navAgent.isOnNavMesh)
                navAgent.Warp(p);
            else
                transform.position = new Vector3(p.x, transform.position.y, p.z);

            // уже стоим на этой точке, идём к следующей
            path.Advance(ref waypointIndex, ref waypointDir);
        }
    }

    void OnWaypointReached()
    {
        if (!path.Advance(ref waypointIndex, ref waypointDir))
        {
            StartIdle(float.PositiveInfinity); // маршрут в режиме Once закончился - стоит на месте
            return;
        }

        float pause = Random.Range(waypointPauseRange.x, waypointPauseRange.y);
        if (pause > 0.05f)
            StartIdle(pause);
        else
            StartWalking();
    }

    Vector3 GetWaypointPoint()
    {
        Vector3 p = path.GetPoint(waypointIndex);

        if (navAgent != null && NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            p = hit.position;

        return p;
    }

    // ---------- Сетевая игра: вид на стороне клиента ----------

    /// <summary>Клиент не считает движение: позицией управляет NetworkTransform, а скрипт только анимирует и кричит.</summary>
    public void InitClientView(CrowdManager crowdManager)
    {
        manager = crowdManager;
        viewOnly = true;

        navAgent = GetComponent<NavMeshAgent>();
        if (navAgent != null)
        {
            navAgent.enabled = false; // иначе будет бороться с NetworkTransform
            navAgent = null;
        }

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();

        lastPos = transform.position;
        initialized = true;
    }

    void ViewUpdate(float dt)
    {
        if (dt <= 0f) return;

        Vector3 p = transform.position;
        currentSpeed = (p - lastPos).magnitude / dt; // скорость для анимации считаем по перемещению
        lastPos = p;

        UpdateAnimator(dt);
    }

    /// <summary>Клиент: крик с небольшой задержкой (если этому человеку выпал шанс кричать).</summary>
    public void ClientPanicEffects(float delay)
    {
        if (Random.value < screamChance)
            Invoke(nameof(Scream), delay);
    }

    /// <summary>Клиент: показать падение жертвы.</summary>
    public void PlayDieVisual()
    {
        TriggerDieAnimation();
    }

    void PickPanicTarget()
    {
        panicRepathTimer = Random.Range(panicRepathTimeRange.x, panicRepathTimeRange.y);
        SetTarget(manager.GetRandomPoint(), Random.Range(runSpeedRange.x, runSpeedRange.y));
    }

    // ---------- Движение ----------

    void SetTarget(Vector3 point, float speed)
    {
        target = point;
        currentSpeed = speed;

        if (navAgent != null && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = false;
            navAgent.speed = speed;
            navAgent.SetDestination(point);
        }
    }

    void StopMoving()
    {
        currentSpeed = 0f;

        if (navAgent != null && navAgent.isOnNavMesh)
            navAgent.isStopped = true;
    }

    /// <summary>Делает шаг к цели. Возвращает true, если дошёл.</summary>
    bool MoveStep()
    {
        if (navAgent != null)
        {
            if (navAgent.pathPending) return false;
            return navAgent.remainingDistance <= stoppingDistance;
        }

        Vector3 to = target - transform.position;
        to.y = 0f;
        float dist = to.magnitude;
        if (dist <= stoppingDistance) return true;

        Vector3 dir = to / dist;
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            Quaternion.LookRotation(dir),
            turnSpeed * Time.deltaTime);
        transform.position += dir * currentSpeed * Time.deltaTime;
        return false;
    }

    // ---------- Звук и анимации ----------

    void Scream()
    {
        if (audioSource == null || screamClips == null || screamClips.Length == 0) return;

        audioSource.pitch = Random.Range(0.9f, 1.15f); // чтобы крики звучали по-разному
        audioSource.PlayOneShot(screamClips[Random.Range(0, screamClips.Length)]);
    }

    void UpdateAnimator(float dt)
    {
        if (animator == null || string.IsNullOrEmpty(speedParam)) return;
        animator.SetFloat(speedParam, currentSpeed, 0.1f, dt);
    }
}