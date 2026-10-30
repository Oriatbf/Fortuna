using UnityEngine;

public class EnemyAttack : MonoBehaviour
{
    [SerializeField] private float attackRange = 1.3f;    // 공격 범위 (두 오브젝트의 중심 사이 거리)
    [SerializeField] private float attackCooldown = 1f;   // 공격 쿨타임(초)
    [SerializeField] private int damage = 1;              // 공격 한 번에 깎는 체력

    private PlayerHealth target;
    private float nextAttackTime;

    private void Start()
    {
        target = FindAnyObjectByType<PlayerHealth>();
    }

    private void Update()
    {
        // 플레이어를 못 찾았으면 아무것도 안 함
        if (target == null) return;

        float distance = Vector2.Distance(transform.position, target.transform.position);

        // 범위 안이고, 쿨타임이 끝났으면 공격
        if (distance <= attackRange && Time.time >= nextAttackTime)
        {
            target.TakeDamage(damage);
            nextAttackTime = Time.time + attackCooldown;
        }
    }

    // Scene 창에서 공격 범위를 빨간 원으로 보여줌 (Enemy를 선택했을 때만 보임)
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}