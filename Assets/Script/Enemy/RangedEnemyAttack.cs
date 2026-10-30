using UnityEngine;

// 플레이어가 공격 범위 안에 들어오면, 일정 간격으로 플레이어 방향으로 투사체를 발사하는 스크립트.
public class RangedEnemyAttack : MonoBehaviour
{
    [SerializeField] private RangedEnemyProjectile projectilePrefab;
    [SerializeField] private float attackRange = 7f;
    [SerializeField] private float attackCooldown = 2f;     // 발사 쿨타임(초)
    [SerializeField] private float projectileSpeed = 6f;    // 투사체 속도
    [SerializeField] private int damage = 1;                // 데미지
    [SerializeField] private float spawnOffset = 0.6f;      // 적 중심에서 얼마나 떨어진 곳에서 발사할지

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

        Vector2 toPlayer = (Vector2)target.transform.position - (Vector2)transform.position;

        // 범위 안이고, 쿨타임이 끝났으면 발사
        if (toPlayer.magnitude <= attackRange && Time.time >= nextAttackTime)
        {
            Fire(toPlayer.normalized);
            nextAttackTime = Time.time + attackCooldown;
        }
    }

    private void Fire(Vector2 direction)
    {
        Vector2 spawnPos = (Vector2)transform.position + direction * spawnOffset;
        RangedEnemyProjectile p = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        p.Launch(direction, projectileSpeed, damage);
    }

    // Scene 창에서 공격 범위를 빨간 원으로 보여줌
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}