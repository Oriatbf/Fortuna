using System.Collections;
using UnityEngine;

// 플레이어가 공격 범위 안에 들어오면, 일정 간격으로 플레이어 방향으로 투사체를 발사하는 스크립트. (2.5D / 3D 물리 버전)
// 공격 모션이 시작되고 Hit Delay가 지나면(지팡이를 휘두르는 프레임) 투사체가 나감.
// 바닥 평면은 월드 XZ. 투사체는 적의 높이(Muzzle Height)에서 수평으로 날아감.
public class RangedEnemyAttack3D : MonoBehaviour
{
    [SerializeField] private RangedEnemyProjectile3D projectilePrefab;
    [SerializeField] private float attackRange = 7f;
    [SerializeField] private float attackCooldown = 2f;     // 발사 쿨타임(초)
    [SerializeField] private float projectileSpeed = 6f;    // 투사체 속도
    [SerializeField] private int damage = 1;                // 데미지
    [SerializeField] private float spawnOffset = 0.6f;      // 적 중심에서 얼마나 떨어진 곳에서 발사할지
    [SerializeField] private float muzzleHeight = 0.6f;     // 발사 높이 (적 발 기준). 아래 "플레이어 높이에 맞춤"이 꺼져 있을 때만 씀
    [Tooltip("켜면 투사체가 플레이어 콜라이더의 중심 높이로 날아감 (적의 높이와 상관없이 플레이어에게 맞음)")]
    [SerializeField] private bool aimAtTargetHeight = true;

    [Header("공격 모션")]
    [SerializeField] private float hitDelay = 0.25f;        // 모션이 시작되고 실제로 발사되는 시점 (지팡이를 휘두르는 4번째 프레임)
    [SerializeField] private float attackDuration = 0.67f;  // 공격 모션 전체 길이 (이 동안 멈춤)
    [SerializeField] private bool stopWhileAttacking = true; // 공격하는 동안 이동을 멈출지

    [Header("다중 발사")]
    [SerializeField] private int projectileCount = 1;       // 한 번에 쏘는 투사체 수 (1이면 한 발)
    [Tooltip("투사체가 퍼지는 전체 각도. 360이면 사방으로 고르게 발사")]
    [SerializeField][Range(0f, 360f)] private float spreadAngle = 30f;
    [SerializeField] private string rangedEnemyAttackSfx = "RangedEnemyAttack";

    private PlayerHealth target;
    private Collider targetCol;
    private EnemyAnimation anim;
    private EnemyChase3D chase;
    private EnemyHealth health;
    private Rigidbody rb;
    private float nextAttackTime;
    private bool attacking;

    // 투사체 크기 배율 (원거리 엘리트면 MapGenerator가 키움)
    public float ProjectileScale { get; set; } = 1f;

    private void Awake()
    {
        anim = GetComponent<EnemyAnimation>();
        chase = GetComponent<EnemyChase3D>();
        health = GetComponent<EnemyHealth>();
        rb = GetComponent<Rigidbody>();
    }

    private void Start()
    {
        target = FindAnyObjectByType<PlayerHealth>();
        if (target != null) targetCol = target.GetComponentInChildren<Collider>();
    }

    // 죽거나 꺼졌을 때 이동이 멈춘 채로 남지 않게
    private void OnDisable()
    {
        attacking = false;
    }

    private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

    private void Update()
    {
        // 플레이어를 못 찾았거나 공격 중이면 아무것도 안 함
        if (target == null || attacking) return;

        Vector2 toPlayer = Flat(target.transform.position) - Flat(transform.position);

        // 범위 안이고, 쿨타임이 끝났으면 공격 시작
        if (toPlayer.magnitude <= attackRange && Time.time >= nextAttackTime)
        {
            nextAttackTime = Time.time + attackCooldown;
            StartCoroutine(AttackRoutine());
        }
    }

    private IEnumerator AttackRoutine()
    {
        attacking = true;

        // 공격 모션 재생 (모션 중에는 피격 모션이 끼어들지 않고, 바라보는 방향도 고정)
        if (anim != null) anim.PlayAttack(attackDuration);

        bool stopped = stopWhileAttacking && chase != null && chase.enabled;
        if (stopped)
        {
            chase.enabled = false;
            if (rb != null && !rb.isKinematic) rb.linearVelocity = Vector3.zero;
        }

        yield return new WaitForSeconds(hitDelay);

        // 기다리는 사이에 죽었거나 플레이어가 사라졌으면 발사하지 않음. 발사 순간의 플레이어 위치로 조준
        if (!IsDead() && target != null)
        {
            Vector2 flat = Flat(target.transform.position) - Flat(transform.position);
            if (flat.sqrMagnitude > 1e-6f) Fire(flat.normalized);
        }

        yield return new WaitForSeconds(Mathf.Max(0f, attackDuration - hitDelay));

        // 이동을 다시 켬 (그 사이 죽었으면 켜지 않음)
        if (stopped && chase != null && !IsDead()) chase.enabled = true;
        attacking = false;
    }

    private bool IsDead() => health != null && health.IsDead;

    private void Fire(Vector2 baseDirection)
    {
        AudioManager.Inst.PlaySFX(rangedEnemyAttackSfx);
        int count = Mathf.Max(1, projectileCount);
        Vector3 baseDir = new Vector3(baseDirection.x, 0f, baseDirection.y);

        for (int i = 0; i < count; i++)
        {
            float angle = GetAngleOffset(i, count);
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * baseDir;   // 기준 방향을 바닥 위에서 angle만큼 회전

            Vector3 spawnPos = transform.position + dir * spawnOffset;
            spawnPos.y = (aimAtTargetHeight && targetCol != null)
                ? targetCol.bounds.center.y                      // 플레이어 몸 중심 높이
                : transform.position.y + muzzleHeight;           // 적 기준 높이
            RangedEnemyProjectile3D p = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
            p.transform.localScale *= ProjectileScale;   // 콜라이더도 같이 커짐
            p.Launch(dir, projectileSpeed, damage);
        }
    }

    private float GetAngleOffset(int i, int count)
    {
        if (count == 1) return 0f;   // 한 발이면 정면

        if (spreadAngle >= 360f)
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
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * muzzleHeight, 0.1f);   // 발사 높이 (플레이어 높이에 맞춤이 꺼져 있을 때)
    }
}
