using System.Collections;
using UnityEngine;

public class Health : MonoBehaviour
{
    [Header("Health")]
    public float maxHealth = 100f;
    private float currentHealth;
    public bool isDead { get; private set; }

    [Header("Death Screen")]
    [SerializeField] private GameObject deathPanel;
    [SerializeField] private float deathPanelDelay = 0.5f;

    private void Start()
    {
        currentHealth = maxHealth;

        if (deathPanel != null)
            deathPanel.SetActive(false);
    }

    public void IsDamaged(float damage)
    {
        if (isDead) return;

        currentHealth -= damage;

        if (currentHealth <= 0f)
            Die();
    }

    private void Die()
    {
        isDead = true;
        Debug.Log("Salam");

        // Отключаем управление персонажем, чтобы он не бегал во время взрыва
        if (TryGetComponent(out PlayerMovement movement))
            movement.enabled = false;

        StartCoroutine(ShowDeathPanelRoutine());
    }

    private IEnumerator ShowDeathPanelRoutine()
    {
        // Ждём, пока проиграется взрыв
        yield return new WaitForSeconds(deathPanelDelay);

        if (deathPanel != null)
            deathPanel.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;
    }
}