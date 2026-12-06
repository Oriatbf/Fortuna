using System.Collections;
using UnityEngine;

// 플레이어가 일정 거리 안에 들어오면 공격모션을 재생, 모션 중간에 피해를 준다
// 공격하는 동안에는 멈춰서 모션을 끝까지 보여줌
public class EnemyAttack : MonoBehaviour
{
    [SerializeField] private float attackRange = 1.3f;    // 공격 범위 (범위 중심에서 플레이어까지의 거리)
    [SerializeField] private Vector2 rangeOffset = Vector2.zero;   // 범위 중심을 오브젝트 기준점에서 얼마나 옮길지 (발 기준 그림이면 Y를 + 로 올려 몸통에 맞춤)
    [Tooltip("켜면 거리를 이 오브젝트 콜라이더와 플레이어 콜라이더 사이의 틈으로 잼 (위/아래/옆 어디서든 똑같이 공격). 이때 Attack Range는 '두 몸 사이 허용 틈'(0.3~0.8 정도)이고 Range Offset은 무시됨")]
    [SerializeField] private bool measureFromCollider = false;
    [SerializeField] private float attackCooldown = 1f;   // 공격 쿨타임(초)
    [SerializeField] private int damage = 1;              // 공격 한 번에 깎는 체력

    [Header("공격 모션 타이밍 (시간 = 프레임 수 ÷ 애니메이션 Samples)")]
    [SerializeField] private float hitDelay = 0.3f;        // 모션이 시작되고 실제로 피해가 들어가는 시점 (붉은 베기 이펙트가 나오는 프레임)
    [SerializeField] private float attackDuration = 0.6f;  // 공격 모션 전체 길이 (이 동안 멈춤)
    [SerializeField] private string attackSfx = "EnemyAttack";

    private PlayerHealth target;
    private float nextAttackTime;
    private EnemyChase chase;
    private EnemyAnimation anim;
    private Rigidbody2D rb;
    private Collider2D bodyCol;
    private Collider2D targetCol;
    private bool isAttacking;

    private void Awake()
    {
        chase = GetComponent<EnemyChase>();
        anim = GetComponent<EnemyAnimation>();
        rb = GetComponent<Rigidbody2D>();
        bodyCol = GetComponent<Collider2D>();
    }

    private void Start()
    {
        target = FindAnyObjectByType<PlayerHealth>();
        if (target != null) targetCol = target.GetComponentInChildren<Collider2D>();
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

        // 범위 안이고, 쿨타임이 끝났으면 공격
        if (DistanceToTarget() <= attackRange && Time.time >= nextAttackTime)
            StartCoroutine(AttackRoutine());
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

        AudioManager.Inst.PlaySFX(attackSfx);

        // 피해가 들어가는 순간: 아직 범위 안에 있을 때만 맞음 (그 사이에 피하면 안 맞음)
        if (target != null && DistanceToTarget() <= attackRange)
            target.TakeDamage(damage);

        // 모션이 끝날 때까지 기다림
        yield return new WaitForSeconds(Mathf.Max(0f, attackDuration - hitDelay));

        if (chase != null) chase.enabled = true;   // 다시 쫓아가기 시작
        isAttacking = false;
        nextAttackTime = Time.time + attackCooldown;
    }

    // 공격 범위의 중심 (오브젝트 기준점 + 오프셋)
    private Vector2 RangeCenter => transform.TransformPoint(rangeOffset);

    private float DistanceToTarget()
    {
        Vector2 tp = target.transform.position;
        if (measureFromCollider && bodyCol != null)
        {
            // 두 콜라이더 사이의 틈 (겹쳐 있으면 음수). 기준점(피벗) 위치와 상관없이 위/아래/옆이 똑같아짐
            if (targetCol != null)
            {
                ColliderDistance2D cd = bodyCol.Distance(targetCol);
                return cd.distance;
            }
            return Vector2.Distance(bodyCol.ClosestPoint(tp), tp);
        }
        return Vector2.Distance(RangeCenter, tp);
    }

    // Scene 창에서 공격 범위를 빨간 원으로 보여줌
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        if (measureFromCollider)
        {
            // 콜라이더 둘레를 attackRange만큼 넓힌 범위를 대략 보여줌 (위/아래 끝 + 양옆)
            Collider2D c = GetComponent<Collider2D>();
            if (c != null)
            {
                Bounds b = c.bounds;
                Gizmos.DrawWireSphere(new Vector3(b.center.x, b.max.y, 0f), attackRange);
                Gizmos.DrawWireSphere(new Vector3(b.center.x, b.min.y, 0f), attackRange);
                Gizmos.DrawWireCube(b.center, b.size + Vector3.one * (attackRange * 2f));
            }
            return;
        }
        Gizmos.DrawWireSphere(transform.TransformPoint(rangeOffset), attackRange);
    }
}