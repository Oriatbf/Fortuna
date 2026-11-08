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

    [Header("다중 발사")]
    [SerializeField] private int projectileCount = 1;       // 한 번에 쏘는 투사체 수 (1이면 한 발)
    [Tooltip("투사체가 퍼지는 전체 각도. 360이면 사방으로 고르게 발사")]
    [SerializeField][Range(0f, 360f)] private float spreadAngle = 30f;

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

    private void Fire(Vector2 baseDirection)
    {
        int count = Mathf.Max(1, projectileCount);

        for (int i = 0; i < count; i++)
        {
            float angle = GetAngleOffset(i, count);
            Vector2 dir = Quaternion.Euler(0f, 0f, angle) * baseDirection; // 기준 방향을 angle만큼 회전


            Vector2 spawnPos = (Vector2)transform.position + dir * spawnOffset;
            RangedEnemyProjectile p = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
            p.Launch(dir, projectileSpeed, damage);
        }
    }

    private float GetAngleOffset(int i, int count)
    {
        if(count == 1) return 0f;   // 한 발이면 정면

        if(spreadAngle >= 360f)
        {
            // 360도로 고르게 나눔
            return 360f / count * i;
        }

        // 부채꼴. 플레이어 방향을 가운데로 해서 좌우로 고르게 퍼짐
        float step = spreadAngle / (count - 1);
        return -spreadAngle / 2f + step * i;
    }

    // Scene 창에서 공격 범위를 빨간 원으로 보여줌
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}