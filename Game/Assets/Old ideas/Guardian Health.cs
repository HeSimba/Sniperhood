using System;
using UnityEngine;

public class GuardianHealth : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private float hp = 100f;

    [Header("Artefact")]
    [SerializeField] private GameObject unusualArtefact;

    public bool isDead { get; private set; }

    public void TakeDamage(float damage)
    {
        if (isDead) return;

        hp -= damage;
        if (hp <= 0f) Die();
    }

    private void Die()
    {
        isDead = true;

        Destroy(gameObject);

        Instantiate(unusualArtefact, new Vector3(transform.position.x, transform.position.y - 0.7f, transform.position.z), Quaternion.identity);
    }
}