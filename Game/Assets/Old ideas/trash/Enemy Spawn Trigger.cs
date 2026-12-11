using UnityEngine;

public class EnemySpawnerTrigger : MonoBehaviour
{
    [Header("Spawn Settings")]
    [SerializeField] private GameObject enemyPrefab; // Перетащи сюда синий префаб из папки Project
    [SerializeField] private int enemyCount = 5;     // Сколько скелетов заспавнить
    [SerializeField] private float spawnRadius = 4f; // В каком радиусе разбросать их

    private bool hasSpawned; // Защита, чтобы триггер сработал только один раз

    private void OnTriggerEnter(Collider other)
    {
        // Если уже спавнили ИЛИ в триггер зашёл не игрок — выходим
        if (hasSpawned || !other.CompareTag("Player")) return;

        hasSpawned = true;
        SpawnEnemies();
    }

    private void SpawnEnemies()
    {
        for (int i = 0; i < enemyCount; i++)
        {
            // Берём случайную точку внутри круга на плоскости (X, Z)
            Vector2 randomPoint = Random.insideUnitCircle * spawnRadius;
            Vector3 spawnPosition = transform.position + new Vector3(randomPoint.x, 0f, randomPoint.y);

            // Создаём копию префаба в этой точке с нулевым поворотом
            Instantiate(enemyPrefab, spawnPosition, Quaternion.identity);
        }
    }

    // Рисует жёлтый круг зоны спавна в окне Scene
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, spawnRadius);
    }
}