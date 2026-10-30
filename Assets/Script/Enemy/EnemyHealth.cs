using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [SerializeField] private int enemyMaxHealth = 10;

    private int enemyCurrentHealth;

    private void Awake()
    {
        enemyCurrentHealth = enemyMaxHealth;
    }

    public void TakeDamage(int damage)
    {
        if (enemyCurrentHealth <= 0) return;

        enemyCurrentHealth -= damage;
        Debug.Log($"{name} 체력: {enemyCurrentHealth} / {enemyMaxHealth} (피해 {damage})");

        if (enemyCurrentHealth <= 0) Die();
    }

    private void Die()
    {
        Destroy(gameObject);
    }
}
