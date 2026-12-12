using UnityEngine;
using UnityEngine.InputSystem;

public class Sword : MonoBehaviour
{
    [Header("Input Actions")]
    [SerializeField] private InputActionReference attackAction;

    [Header("Attack Settings")]
    [SerializeField] private float attackRange = 2.5f;
    [SerializeField] private float attackAngle = 100f;
    [SerializeField] private float damage = 25f;
    [SerializeField] private float attackCooldown = 0.4f;
    [SerializeField] private LayerMask enemyLayer;

    private float nextAttackTime;
    private bool inputReady;

    private void Awake()
    {
        inputReady = attackAction != null;
        if (!inputReady)
            Debug.LogError("Assign Attack Action and Attack Point in the Inspector.", this);
    }

    private void OnEnable()
    {
        if (!inputReady) return;
        attackAction.action.Enable();
    }

    private void OnDisable()
    {
        if (!inputReady) return;
        attackAction.action.Disable();
    }

    private void Update()
    {
        if (!inputReady) return;

        // Проверяем: нажата ли кнопка И прошёл ли кулдаун
        if (attackAction.action.WasPressedThisFrame() && Time.time >= nextAttackTime)
        {
            Attack();
            nextAttackTime = Time.time + attackCooldown;
        }
    }

    private void Attack()
    {
        // 1. Находим всех врагов на дистанции удара от самого игрока
        Collider[] hitEnemies = Physics.OverlapSphere(
            transform.position, attackRange, enemyLayer, QueryTriggerInteraction.Ignore);

        foreach (Collider enemyCollider in hitEnemies)
        {
            // 2. Берём ближайшую точку хитбокса врага и строим вектор ОТ игрока К врагу
            Vector3 closestPoint = enemyCollider.bounds.ClosestPoint(transform.position);
            Vector3 directionToEnemy = closestPoint - transform.position;
            directionToEnemy.y = 0f; // Убираем разницу по высоте (если враг на ступеньке)

            // 3. Считаем угол между взглядом рыцаря и направлением на врага
            float angleToEnemy = Vector3.Angle(transform.forward, directionToEnemy);

            // Если угол больше половины сектора — враг сбоку или сзади, пропускаем его
            if (angleToEnemy > attackAngle * 0.5f)
                continue;

            GuardianHealth enemyHealth = enemyCollider.GetComponent<GuardianHealth>();
            enemyHealth.TakeDamage(damage);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Vector3 leftEdge = Quaternion.Euler(0f, -attackAngle * 0.5f, 0f) * transform.forward;
        Vector3 rightEdge = Quaternion.Euler(0f, attackAngle * 0.5f, 0f) * transform.forward;

        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(transform.position, leftEdge * attackRange);
        Gizmos.DrawRay(transform.position, rightEdge * attackRange);
    }
}