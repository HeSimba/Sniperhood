using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

/// <summary>
/// Управляет толпой: хранит зону, где люди ходят, выбирает главную цель
/// и запускает панику после выстрела.
/// Повесь на объект-родитель толпы, люди должны быть его дочерними объектами.
/// В сетевой игре толпу считает только хост (BeginSimulation), у клиента - только "вид" (BeginClientView).
/// </summary>
public class CrowdManager : MonoBehaviour
{
    [Header("Зона, где ходит толпа")]
    [SerializeField] Vector3 areaCenter = Vector3.zero;
    [Tooltip("Размер зоны по X и Z")]
    [SerializeField] Vector2 areaSize = new Vector2(30f, 30f);

    [Header("Люди")]
    [Tooltip("Автоматически собрать всех CrowdAgent из дочерних объектов")]
    [SerializeField] bool collectAgentsFromChildren = true;
    [SerializeField] List<CrowdAgent> agents = new List<CrowdAgent>();

    [Header("Запуск")]
    [Tooltip("Запускать толпу сразу при старте сцены (одиночный режим). В сетевой игре это отключает CoopGame сам")]
    [SerializeField] bool autoStart = true;

    [Header("Цель")]
    [Tooltip("При старте случайный человек из толпы становится главной целью")]
    [SerializeField] bool pickRandomTarget = true;
    [Tooltip("Если не выбирать случайно - перетащи сюда нужного человека")]
    [SerializeField] CrowdAgent targetAgent;

    [Header("Паника после выстрела")]
    [Tooltip("Сколько секунд толпа кричит и бегает до показа win/lose панели")]
    [SerializeField] float panicDuration = 2.5f;
    [Tooltip("Случайная задержка реакции у каждого человека, чтобы все не срывались одновременно")]
    [SerializeField] Vector2 reactionDelayRange = new Vector2(0f, 0.4f);
    [Tooltip("Одиночный режим: после показа панели остановить время (Time.timeScale = 0). В сетевой игре не используется - люди просто замирают")]
    [SerializeField] bool freezeTimeOnResult = true;

    [Header("События")]
    [Tooltip("Вызывается, когда паника закончилась. Параметр: true = попали в цель (победа). В сетевой игре срабатывает у обоих игроков")]
    public UnityEvent<bool> onPanicFinished = new UnityEvent<bool>();

    // Определяется автоматически: если на людях висит NavMeshAgent, ходим по NavMesh
    bool useNavMesh;
    bool networked;

    public bool UseNavMesh => useNavMesh;
    public bool PanicStarted { get; private set; }
    public CrowdAgent TargetAgent => targetAgent;

    void Start()
    {
        Time.timeScale = 1f; // на случай, если прошлый уровень остановил время

        if (autoStart)
            BeginSimulation();
    }

    /// <summary>Вызывает CoopGame до Start, чтобы толпа не запускалась сама на всех компьютерах.</summary>
    public void DisableAutoStart()
    {
        autoStart = false;
    }

    /// <summary>
    /// Запустить настоящую симуляцию толпы (одиночный режим или хост в сетевой игре).
    /// </summary>
    public void BeginSimulation(bool isNetworked = false)
    {
        networked = isNetworked;
        CollectAgents();

        useNavMesh = false;
        foreach (var a in agents)
        {
            if (a != null && a.GetComponent<NavMeshAgent>() != null)
            {
                useNavMesh = true;
                break;
            }
        }

        Debug.Log("CrowdManager: людей " + agents.Count + ", режим NavMesh: " +
                  (useNavMesh ? "ВКЛ" : "ВЫКЛ (идут по прямой, стены не учитываются)"));

        foreach (var agent in agents)
            agent.Init(this);

        if (pickRandomTarget && targetAgent == null)
            PickRandomTarget();
    }

    /// <summary>
    /// Сетевая игра, клиент: толпу не считаем, позиции приходят от хоста через NetworkTransform.
    /// Нужно только для эффектов (анимация ходьбы, крики) и для связи "номер человека - человек".
    /// </summary>
    public void BeginClientView()
    {
        networked = true;
        CollectAgents();

        foreach (var agent in agents)
            agent.InitClientView(this);
    }

    void CollectAgents()
    {
        if (collectAgentsFromChildren)
        {
            agents.Clear();
            agents.AddRange(GetComponentsInChildren<CrowdAgent>());
        }
    }

    // ---------- Номера людей (одинаковые на всех компьютерах) ----------

    public int IndexOf(CrowdAgent agent)
    {
        return agent == null ? -1 : agents.IndexOf(agent);
    }

    public CrowdAgent GetAgent(int index)
    {
        return index >= 0 && index < agents.Count ? agents[index] : null;
    }

    /// <summary>Если спавнишь людей кодом уже после Start - зарегистрируй их тут, потом вызови PickRandomTarget().</summary>
    public void RegisterAgent(CrowdAgent agent)
    {
        if (agent == null || agents.Contains(agent)) return;
        agents.Add(agent);
        agent.Init(this);
    }

    /// <summary>Выбирает случайного человека главной целью.</summary>
    public void PickRandomTarget()
    {
        if (agents.Count == 0) return;

        targetAgent = agents[Random.Range(0, agents.Count)];
        Debug.Log("Главная цель: " + targetAgent.name, targetAgent);
    }

    /// <summary>Случайная точка внутри зоны (в мировых координатах).</summary>
    public Vector3 GetRandomPoint()
    {
        for (int i = 0; i < 10; i++)
        {
            Vector3 local = areaCenter + new Vector3(
                Random.Range(-areaSize.x * 0.5f, areaSize.x * 0.5f),
                0f,
                Random.Range(-areaSize.y * 0.5f, areaSize.y * 0.5f));

            Vector3 world = transform.TransformPoint(local);

            if (!useNavMesh)
                return world;

            if (NavMesh.SamplePosition(world, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                return hit.position;
        }

        return transform.TransformPoint(areaCenter);
    }

    // ---------- Выстрел ----------

    /// <summary>
    /// Одиночный режим или хост: вызови это в момент выстрела снайпера.
    /// victim - человек, в которого попала пуля (null, если попали мимо людей).
    /// Победа, если victim - это главная цель.
    /// </summary>
    public void OnShot(CrowdAgent victim = null)
    {
        if (PanicStarted) return;
        PanicStarted = true;

        bool hitTarget = victim != null && victim == targetAgent;

        foreach (var agent in agents)
        {
            if (agent == victim)
                agent.Die();
            else
                agent.StartPanic(Random.Range(reactionDelayRange.x, reactionDelayRange.y));
        }

        StartCoroutine(PanicRoutine(hitTarget));
    }

    /// <summary>Сетевая игра, клиент: показать крики и падение жертвы. Бегут люди сами, их двигает хост.</summary>
    public void OnShotOnClient(int victimIndex)
    {
        if (PanicStarted) return;
        PanicStarted = true;

        CrowdAgent victim = GetAgent(victimIndex);

        foreach (var agent in agents)
        {
            if (agent == victim)
                agent.PlayDieVisual();
            else
                agent.ClientPanicEffects(Random.Range(reactionDelayRange.x, reactionDelayRange.y));
        }
    }

    /// <summary>Сетевая игра, клиент: хост сообщил результат - вызываем то же событие, что и на хосте.</summary>
    public void RaiseResultOnClient(bool win)
    {
        onPanicFinished?.Invoke(win);
    }

    IEnumerator PanicRoutine(bool hitTarget)
    {
        yield return new WaitForSeconds(panicDuration);
        onPanicFinished?.Invoke(hitTarget); // тут показываем win/lose панель

        if (networked)
            FreezeAgents(); // в сетевой игре время не останавливаем, просто замираем
        else if (freezeTimeOnResult)
            Time.timeScale = 0f;
    }

    void FreezeAgents()
    {
        foreach (var agent in agents)
            agent.Freeze();
    }

    void OnDrawGizmos()
    {
        // зона
        Gizmos.color = new Color(0f, 1f, 0.3f, 0.9f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(areaCenter, new Vector3(areaSize.x, 0.1f, areaSize.y));

        // красный шарик над целью (виден только в редакторе)
        if (targetAgent != null)
        {
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(targetAgent.transform.position + Vector3.up * 2.3f, 0.2f);
        }
    }
}