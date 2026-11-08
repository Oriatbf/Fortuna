using System.Collections;
using UnityEngine;

// 플레이어가 일정 거리 안에 들어오면 공격모션을 재생, 모션 중간에 피해를 준다
// 공격하는 동안에는 멈춰서 모션을 끝까지 보여줌
public class EnemyAttack : MonoBehaviour
{
    [SerializeField] private float attackRange = 1.3f;    // 공격 범위 (두 오브젝트의 중심 사이 거리)
    [SerializeField] private float attackCooldown = 1f;   // 공격 쿨타임(초)
    [SerializeField] private int damage = 1;              // 공격 한 번에 깎는 체력

    [Header("공격 모션 타이밍 (시간 = 프레임 수 ÷ 애니메이션 Samples)")]
    [SerializeField] private float hitDelay = 0.3f;        // 모션이 시작되고 실제로 피해가 들어가는 시점 (붉은 베기 이펙트가 나오는 프레임)
    [SerializeField] private float attackDuration = 0.6f;  // 공격 모션 전체 길이 (이 동안 멈춤)

    private PlayerHealth target;
    private float nextAttackTime;
    private EnemyChase chase;
    private EnemyAnimation anim;
    private Rigidbody2D rb;
    private bool isAttacking;

    private void Awake()
    {
        chase = GetComponent<EnemyChase>();
        anim = GetComponent<EnemyAnimation>();
        rb = GetComponent<Rigidbody2D>();
    }

    private void Start()
    {
        target = FindAnyObjectByType<PlayerHealth>();
    }

    // 이 스크립트가 꺼지면(사망 등) 진행 중이던 공격도 즉시 중단
    private void OnDisable()
    {
        StopAllCoroutines();
        isAttacking = false;
    }

    private void Update()
    {
        // 플레이어를 못 찾았거나 공격 중이면 아무것도 안 함
        if (target == null || isAttacking) return;

        float distance = Vector2.Distance(transform.position, target.transform.position);

        // 범위 안이고, 쿨타임이 끝났으면 공격
        if (distance <= attackRange && Time.time >= nextAttackTime)
        {
            //target.TakeDamage(damage);
            //nextAttackTime = Time.time + attackCooldown;
            StartCoroutine(AttackRoutine());
        }
    }

    private IEnumerator AttackRoutine()
    {
        isAttacking = true;

        // 공격 모션 동안 이동을 멈춤
        if (chase != null) chase.enabled = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;

        if (anim != null) anim.PlayAttack(attackDuration);

        // 모션이 휘두르는 순간까지 기다림
        yield return new WaitForSeconds(hitDelay);

        // 피해가 들어가는 순간: 아직 범위 안에 있을 때만 맞음 (그 사이에 피하면 안 맞음)
        if (target != null && Vector2.Distance(transform.position, target.transform.position) <= attackRange)
            target.TakeDamage(damage);

        // 모션이 끝날 때까지 기다림
        yield return new WaitForSeconds(Mathf.Max(0f, attackDuration - hitDelay));

        if (chase != null) chase.enabled = true;   // 다시 쫓아가기 시작
        isAttacking = false;
        nextAttackTime = Time.time + attackCooldown;
    }

    // Scene 창에서 공격 범위를 빨간 원으로 보여줌
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}