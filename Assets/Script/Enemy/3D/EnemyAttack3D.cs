using System.Collections;
using UnityEngine;

// 플레이어가 일정 거리 안에 들어오면 공격모션을 재생, 모션 중간에 피해를 준다
// 공격하는 동안에는 멈춰서 모션을 끝까지 보여줌
// 3D 버전: 3D Rigidbody/Collider 사용, 거리는 바닥 평면(X-Z)에서만 잼 (높이 차이는 무시)
public class EnemyAttack3D : MonoBehaviour
{
    [SerializeField] private float attackRange = 1.3f;    // 공격 범위 (범위 중심에서 플레이어까지의 거리)
    [SerializeField] private Vector2 rangeOffset = Vector2.zero;   // 범위 중심을 오브젝트 기준점에서 얼마나 옮길지 (x = 좌우, y = 앞뒤(월드 Z)). 높이는 안 씀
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
    private EnemyChase3D chase;
    private EnemyAnimation anim;
    private Rigidbody rb;
    private Collider bodyCol;
    private Collider targetCol;
    private bool isAttacking;

    private void Awake()
    {
        chase = GetComponent<EnemyChase3D>();
        anim = GetComponent<EnemyAnimation>();
        rb = GetComponent<Rigidbody>();
        bodyCol = GetComponent<Collider>();
    }

    private void Start()
    {
        target = FindAnyObjectByType<PlayerHealth>();
        if (target != null) targetCol = target.GetComponentInChildren<Collider>();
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
        if (rb != null) rb.linearVelocity = Vector3.zero;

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

    // 공격 범위의 중심 (오브젝트 기준점 + 오프셋, 바닥 평면)
    private Vector3 RangeCenter => transform.TransformPoint(new Vector3(rangeOffset.x, 0f, rangeOffset.y));

    private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    private float DistanceToTarget()
    {
        Vector3 tp = target.transform.position;
        if (measureFromCollider && bodyCol != null)
        {
            // 두 콜라이더 사이의 틈 (겹쳐 있으면 0). 높이는 무시하고 바닥 평면에서 잼
            if (targetCol != null)
            {
                Vector3 mine = bodyCol.ClosestPoint(targetCol.bounds.center);
                Vector3 theirs = targetCol.ClosestPoint(mine);
                return FlatDistance(mine, theirs);
            }
            return FlatDistance(bodyCol.ClosestPoint(tp), tp);
        }
        return FlatDistance(RangeCenter, tp);
    }

    // Scene 창에서 공격 범위를 빨간 원으로 보여줌
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        if (measureFromCollider)
        {
            // 콜라이더 둘레를 attackRange만큼 넓힌 범위를 대략 보여줌
            Collider c = GetComponent<Collider>();
            if (c != null)
            {
                Bounds b = c.bounds;
                Gizmos.DrawWireSphere(b.center, Mathf.Max(b.extents.x, b.extents.z) + attackRange);
            }
            return;
        }
        Gizmos.DrawWireSphere(RangeCenter, attackRange);
    }
}
