using UnityEngine;

[RequireComponent(typeof(StatusHolder))]    //StatusHolder가 없을 시 항상 붙이기

public class EnemyHealth : MonoBehaviour
{
    [SerializeField] private int enemyMaxHealth = 10;

    private int enemyCurrentHealth;
    
    public StatusHolder Status;



    private void Awake()
    {
        enemyCurrentHealth = enemyMaxHealth;
        // RequireComponent는 에디터에서 새로 붙일 때만 동작해서, 이미 씬에 있던 적은 없을 수 있음
        if (!TryGetComponent(out Status)) Status = gameObject.AddComponent<StatusHolder>();
    }

    public void TakeDamage(int damage,Color? color = null)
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
