using System.Collections;
using UnityEngine;

// 포물선으로 투사체를 던지는 원거리 공격 (포탑형 적에 붙임. 3D 버전)
// - 플레이어가 범위 안에 들어오면 공격 모션 → Hit Delay 뒤에 투사체를 위로 던짐
// - 투사체는 심장 보스의 피 덩어리(BloodGlob)를 그대로 씀: 떨어질 자리에 붉은 예고 표시 → 착지 → 장판(BloodPuddle) 생성
// - 장판은 몇 초 동안 남아서, 플레이어가 위에 있으면 일정 간격으로 피해를 줌 (피해/시간은 장판 프리팹에서 조절)
// 기존 RangedEnemyAttack3D 대신 붙이면 됨 (둘 다 켜 두면 두 가지 공격을 다 함)
public class LobEnemyAttack3D : MonoBehaviour
{
    [Header("투사체")]
    [SerializeField] private BloodGlob projectilePrefab;   // BloodGlob이 붙은 프리팹 (장판 프리팹은 그 안에서 연결)
    [SerializeField] private float flightTime = 1.0f;      // 날아가는 시간(초). 길수록 피하기 쉬움

    [Header("범위 / 쿨타임")]
    [SerializeField] private float attackRange = 12f;      // 이 거리 안에 플레이어가 있으면 공격
    [SerializeField] private float minRange = 0f;          // 이보다 가까우면 공격 안 함 (0이면 제한 없음)
    [SerializeField] private float attackCooldown = 3f;    // 공격 간격(초)
    [SerializeField] private float firstAttackDelay = 1f;  // 깨어난 뒤 첫 공격까지 기다리는 시간(초)

    [Header("여러 발")]
    [SerializeField, Min(1)] private int projectileCount = 1;   // 한 번에 던지는 수
    [SerializeField] private float scatterRadius = 2f;          // 2발째부터 플레이어 주변 이 반경 안에 흩어져 떨어짐
    [SerializeField] private float launchInterval = 0.15f;      // 여러 발일 때 사이 간격(초)
    [Tooltip("켜면 플레이어가 움직이는 방향을 보고 조금 앞쪽에 떨어뜨림")]
    [SerializeField] private bool leadTarget = false;
    [SerializeField, Range(0f, 1f)] private float leadAmount = 0.6f;

    [Header("발사 위치")]
    [Tooltip("켜면 몸 그림의 중심에서 나감. 끄면 적 발 기준 Muzzle Height 높이에서 나감")]
    [SerializeField] private bool spawnFromBodyCenter = true;
    [SerializeField] private Vector3 spawnOffset = new Vector3(0f, 0.3f, 0f);   // 그 위치에서 더 옮길 거리(월드)
    [SerializeField] private float muzzleHeight = 1f;

    [Header("죽을 때")]
    [Tooltip("켜면 이 적이 죽을 때 이 적이 만든 장판과 아직 날아가는 투사체가 모두 사라짐")]
    [SerializeField] private bool clearOnDeath = true;
    [SerializeField] private float puddleFadeTime = 0.3f;   // 장판이 사라지는 시간(초). 0이면 즉시

    [Header("공격 모션")]
    [SerializeField] private float hitDelay = 0.4f;         // 모션이 시작되고 실제로 던지는 시점
    [SerializeField] private float attackDuration = 0.8f;   // 공격 모션 전체 길이

    private PlayerHealth target;
    private Rigidbody targetRb;
    private Vector3 lastTargetPos;
    private Vector3 targetVelocity;
    private EnemyAnimation anim;
    private EnemyHealth health;
    private SpriteRenderer sprite;
    private float nextAttackTime;
    private bool attacking;

    // 투사체(피 덩어리, 착지 표시, 장판) 크기 배율 (터렛 엘리트면 MapGenerator가 키움)
    public float ProjectileScale { get; set; } = 1f;

    private void Awake()
    {
        anim = GetComponent<EnemyAnimation>();
        health = GetComponent<EnemyHealth>();
        sprite = GetComponentInChildren<SpriteRenderer>();
        if (health != null) health.Died += OnOwnerDied;
    }

    // 죽는 순간 (EnemyHealth가 다른 스크립트를 끄기 전에 알려줌)
    private void OnOwnerDied(EnemyHealth h) => ClearMine();

    // 죽지 않고 사라지는 경우(방 정리 등)에도 남지 않게
    private void OnDestroy()
    {
        if (health != null) health.Died -= OnOwnerDied;
        ClearMine();
    }

    private void ClearMine()
    {
        if (!clearOnDeath) return;
        BloodGlob.ClearOwnedBy(gameObject);
        BloodPuddle.ClearOwnedBy(gameObject, puddleFadeTime);
    }

    private void Start()
    {
        target = FindAnyObjectByType<PlayerHealth>();
        if (target != null)
        {
            targetRb = target.GetComponent<Rigidbody>();
            lastTargetPos = target.transform.position;
        }
        if (projectilePrefab == null)
            Debug.LogWarning($"[LobEnemyAttack3D] {name}: Projectile Prefab(BloodGlob)이 비어 있어요.", this);
    }

    // 깨어날 때(EnemySleep이 다시 켤 때) 바로 쏘지 않게
    private void OnEnable() => nextAttackTime = Time.time + firstAttackDelay;
    private void OnDisable() => attacking = false;

    private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

    private void Update()
    {
        if (target == null) return;

        // 플레이어 이동 속도 (앞쪽 조준용)
        Vector3 p = target.transform.position;
        if (Time.deltaTime > 0f) targetVelocity = Vector3.Lerp(targetVelocity, (p - lastTargetPos) / Time.deltaTime, 0.2f);
        lastTargetPos = p;

        if (attacking || projectilePrefab == null || Time.time < nextAttackTime) return;

        float dist = (Flat(p) - Flat(transform.position)).magnitude;
        if (dist > attackRange || dist < minRange) return;

        nextAttackTime = Time.time + attackCooldown;
        StartCoroutine(AttackRoutine());
    }

    private IEnumerator AttackRoutine()
    {
        attacking = true;
        if (anim != null) anim.PlayAttack(attackDuration);

        yield return new WaitForSeconds(hitDelay);

        for (int i = 0; i < projectileCount; i++)
        {
            if (IsDead() || target == null) break;
            Throw(i == 0 ? AimPoint() : ScatterPoint());
            if (i < projectileCount - 1 && launchInterval > 0f) yield return new WaitForSeconds(launchInterval);
        }

        float rest = attackDuration - hitDelay - launchInterval * (projectileCount - 1);
        if (rest > 0f) yield return new WaitForSeconds(rest);
        attacking = false;
    }

    private bool IsDead() => health != null && health.IsDead;

    // 첫 발: 플레이어 발밑 (켜져 있으면 움직이는 방향 앞쪽)
    private Vector3 AimPoint()
    {
        Vector3 v = targetRb != null && !targetRb.isKinematic ? targetRb.linearVelocity : targetVelocity;
        Vector3 aim = target.transform.position;
        if (leadTarget) aim += new Vector3(v.x, 0f, v.z) * flightTime * leadAmount;
        aim.y = target.transform.position.y;   // 장판 높이 = 플레이어 발 높이 (심장 보스와 같은 기준)
        return aim;
    }

    // 2발째부터: 플레이어 주변에 흩어짐
    private Vector3 ScatterPoint()
    {
        Vector2 r = Random.insideUnitCircle * scatterRadius;
        Vector3 aim = target.transform.position + new Vector3(r.x, 0f, r.y);
        aim.y = target.transform.position.y;
        return aim;
    }

    private Vector3 SpawnPoint()
    {
        Vector3 basePos = spawnFromBodyCenter && sprite != null
            ? sprite.bounds.center
            : transform.position + Vector3.up * muzzleHeight;
        return basePos + spawnOffset;
    }

    private void Throw(Vector3 landPos)
    {
        BloodGlob glob = Instantiate(projectilePrefab, SpawnPoint(), Quaternion.identity);
        glob.Owner = gameObject;   // 이 적이 죽으면 지울 수 있게 표시
        glob.Scale = ProjectileScale;
        glob.Launch(landPos, flightTime);
    }

    // Scene 창: 빨간 원 = 공격 범위, 노란 원 = 최소 거리, 초록 점 = 발사 위치
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
        if (minRange > 0f) { Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, minRange); }
        Gizmos.color = Color.green;
        SpriteRenderer sr = sprite != null ? sprite : GetComponentInChildren<SpriteRenderer>();
        Vector3 sp = (spawnFromBodyCenter && sr != null ? sr.bounds.center : transform.position + Vector3.up * muzzleHeight) + spawnOffset;
        Gizmos.DrawSphere(sp, 0.12f);
    }
}
