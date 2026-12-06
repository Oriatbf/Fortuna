using UnityEngine;

// 플레이어가 가까워지면 잠깐 멈춰서 힘을 모은 뒤(예고) 그 방향으로 빠르게 돌진하는 근거리 적. (2.5D / 3D 물리 버전)
// 흐름: 추적(Chase) -> 예고(Windup) -> 돌진(Dash) -> 휴식(Recover) -> 다시 추적
// 평소 이동은 같은 오브젝트의 EnemyChase3D를 사용함. 바닥 평면은 월드 XZ.
// 애니메이션: Animator에 Windup / Dash / Recover / Resume 트리거가 있으면 상태에 맞춰 자동으로 켜줌 (없으면 무시)
[RequireComponent(typeof(Rigidbody))]
public class EnemyCharge3D : MonoBehaviour
{
    private enum State { Chase, Windup, Dash, Recover }

    [Header("돌진 조건")]
    [SerializeField] private float triggerRange = 6f;     // 플레이어가 이 거리 안에 들어오면 돌진 준비 시작
    [SerializeField] private float dashCooldown = 1.5f;   // 돌진 쿨타임

    [Header("돌진 동작")]
    [SerializeField] private float windupTime = 0.7f;     // 예고 시간 (이 시간 동안 잠시 멈춤)
    [SerializeField] private float dashSpeed = 14f;       // 돌진 속도
    [SerializeField] private float dashDistance = 8f;     // 돌진하는 최대 거리
    [SerializeField] private float recoverTime = 1f;      // 돌진 후 멈춰 있는 시간
    [SerializeField] private int damage = 2;              // 돌진 데미지

    [Header("예고 연출")]
    [SerializeField] private bool tintOnWindup = false;   // 예고 중에 색을 붉게 바꿀지 (그림으로 예고하면 끄기)
    [SerializeField] private Color windupColor = Color.red;

    [Header("사운드")]
    [SerializeField] private string dashSfx = "ChargingEnemyDash";

    private static readonly int WindupTrigger = Animator.StringToHash("Windup");
    private static readonly int DashTrigger = Animator.StringToHash("Dash");
    private static readonly int RecoverTrigger = Animator.StringToHash("Recover");
    private static readonly int ResumeTrigger = Animator.StringToHash("Resume");
    private static readonly int HitTrigger = Animator.StringToHash("Hit");

    private Rigidbody rb;
    private EnemyChase3D chase;        // 평소 이동을 담당 (돌진 중에는 꺼둠)
    private EnemyAnimation enemyAnim;  // 돌진 중 바라보는 방향 고정용
    private Animator animator;
    private bool hasWindup, hasDash, hasRecover, hasResume;
    private SpriteRenderer sprite;
    private Color originalColor;
    private PlayerHealth target;

    private State state = State.Chase;
    private float stateEndTime;
    private float windupStartTime;
    private float nextDashTime;
    private Vector2 dashStartPos;      // (x, z)
    private Vector3 dashDir;           // 길이 1, y = 0
    private StatusHolder status;
    private bool hasHit;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        // 빠르게 돌진해도 벽을 뚫고 지나가지 않도록
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        if (TryGetComponent(out Collider col))
            col.sharedMaterial = new PhysicsMaterial
            {
                dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum
            };

        chase = GetComponent<EnemyChase3D>();
        enemyAnim = GetComponent<EnemyAnimation>();

        sprite = GetComponentInChildren<SpriteRenderer>();
        if (sprite != null) originalColor = sprite.color;

        animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.nameHash == WindupTrigger) hasWindup = true;
                else if (p.nameHash == DashTrigger) hasDash = true;
                else if (p.nameHash == RecoverTrigger) hasRecover = true;
                else if (p.nameHash == ResumeTrigger) hasResume = true;
            }
    }

    private void Start()
    {
        target = FindAnyObjectByType<PlayerHealth>();
        TryGetComponent(out status);
    }

    private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

    private Vector3 DashVelocity => dashDir * (dashSpeed * (status != null ? status.SpeedMultiplier : 1f));

    private void FixedUpdate()
    {
        switch (state)
        {
            case State.Chase:
                if (target != null && Time.time >= nextDashTime &&
                    Vector2.Distance(Flat(rb.position), Flat(target.transform.position)) <= triggerRange)
                {
                    StartWindup();
                }
                break;

            case State.Windup:
                if (tintOnWindup && sprite != null)
                {
                    float t = Mathf.Clamp01((Time.time - windupStartTime) / windupTime);
                    sprite.color = Color.Lerp(originalColor, windupColor, t);
                }
                if (Time.time >= stateEndTime) StartDash();
                break;

            case State.Dash:
                if (Vector2.Distance(dashStartPos, Flat(rb.position)) >= dashDistance || Time.time >= stateEndTime)
                    EndDash();
                else
                    rb.linearVelocity = DashVelocity;
                break;

            case State.Recover:
                if (Time.time >= stateEndTime) EndRecover();
                break;
        }
    }

    private void StartWindup()
    {
        state = State.Windup;
        windupStartTime = Time.time;
        stateEndTime = Time.time + windupTime;

        SetChaseEnabled(false);
        rb.linearVelocity = Vector3.zero;

        // 예고 중 맞아서 쌓인 피격 트리거가 나중에 튀어나오지 않게 비움
        if (animator != null && hasWindup) { animator.ResetTrigger(HitTrigger); animator.SetTrigger(WindupTrigger); }
    }

    private void StartDash()
    {
        if (sprite != null) sprite.color = originalColor;

        if (target == null)
        {
            EndRecover();
            return;
        }

        // 돌진을 시작하는 순간의 플레이어 위치로 방향을 고정
        Vector2 d = (Flat(target.transform.position) - Flat(rb.position)).normalized;
        if (d == Vector2.zero) d = Vector2.right;

        state = State.Dash;
        hasHit = false;
        dashStartPos = Flat(rb.position);
        dashDir = new Vector3(d.x, 0f, d.y);
        float dashTime = dashDistance / dashSpeed + 0.2f;
        stateEndTime = Time.time + dashTime;
        rb.linearVelocity = DashVelocity;

        // 돌진하는 동안 그림이 뒤집히지 않게 방향 고정 (돌진 시작 시점의 좌우로)
        if (enemyAnim != null) enemyAnim.LockFacing(dashTime + recoverTime);
        if (animator != null && hasDash) animator.SetTrigger(DashTrigger);
        AudioManager.Inst.PlaySFX(dashSfx);
    }

    private void EndDash()
    {
        if (state != State.Dash) return;
        state = State.Recover;
        stateEndTime = Time.time + recoverTime;
        rb.linearVelocity = Vector3.zero;

        if (animator != null && hasRecover) animator.SetTrigger(RecoverTrigger);
    }

    private void EndRecover()
    {
        state = State.Chase;
        nextDashTime = Time.time + dashCooldown;
        SetChaseEnabled(true);

        // 돌진 중에 쌓인 피격 트리거 제거 (이제 와서 늦게 재생되지 않도록)
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.ResetTrigger(HitTrigger);
            animator.ResetTrigger(RecoverTrigger);
            if (hasResume) animator.SetTrigger(ResumeTrigger);   // 걷기 상태로 복귀
        }
    }

    private void SetChaseEnabled(bool value)
    {
        if (chase != null) chase.enabled = value;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (state != State.Dash) return;

        // 플레이어의 투사체에 맞은 것은 돌진을 멈출 이유가 아님
        if (collision.collider.GetComponentInParent<Projectile>() != null) return;

        PlayerHealth player = collision.collider.GetComponentInParent<PlayerHealth>();
        if (player != null && !hasHit)
        {
            player.TakeDamage(damage);
            hasHit = true;
        }

        EndDash();
    }
}
