using UnityEngine;

// 플레이어가 가까워지면 잠깐 멈춰서 힘을 모은 뒤(예고) 그 방향으로 빠르게 돌진하는 근거리 적.
// 흐름: 추적(Chase) -> 예고(Windup) -> 돌진(Dash) -> 휴식(Recover) -> 다시 추적
// 평소 이동은 같은 오브젝트의 EnemyChase를 그대로 사용함. (없으면 제자리에서 기다리다가 돌진)
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyCharge : MonoBehaviour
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
    [SerializeField] private Color windupColor = Color.red;   // 예고 시간 중에 점점 변하는 색

    private Rigidbody2D rb;
    private EnemyChase chase;          // 평소 이동을 담당 (돌진 중에는 꺼둠)
    private SpriteRenderer sprite;
    private Color originalColor;
    private PlayerHealth target;

    private State state = State.Chase;
    private float stateEndTime;        // 현재 상태가 끝나는 시각
    private float windupStartTime;
    private float nextDashTime;        // 이 시각이 지나야 다음 돌진을 시작할 수 있음
    private Vector2 dashStartPos;
    private Vector2 dashDir;
    private StatusHolder status;       // 둔화 등 상태이상의 이동속도 배율
    private bool hasHit;               // 이번 돌진에서 이미 플레이어를 맞혔는지

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        // 빠르게 돌진해도 벽을 뚫고 지나가지 않도록
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        // 벽에 스칠 때 마찰로 속도가 줄지 않도록
        rb.sharedMaterial = new PhysicsMaterial2D { friction = 0f, bounciness = 0f };

        chase = GetComponent<EnemyChase>();

        sprite = GetComponentInChildren<SpriteRenderer>();
        if (sprite != null) originalColor = sprite.color;
    }

    private void Start()
    {
        target = FindAnyObjectByType<PlayerHealth>();
        TryGetComponent(out status); // EnemyHealth.Awake가 붙여 줄 수 있어서 Start에서 찾음
    }

    private Vector2 DashVelocity => dashDir * (dashSpeed * (status != null ? status.SpeedMultiplier : 1f));

    private void FixedUpdate()
    {
        switch (state)
        {
            case State.Chase:
                // 플레이어가 범위 안이고 쿨타임이 끝났으면 돌진 준비
                if (target != null && Time.time >= nextDashTime &&
                    Vector2.Distance(rb.position, target.transform.position) <= triggerRange)
                {
                    StartWindup();
                }
                break;

            case State.Windup:
                // 예고 중에는 시간이 갈수록 색이 점점 변함
                if (sprite != null)
                {
                    float t = Mathf.Clamp01((Time.time - windupStartTime) / windupTime);
                    sprite.color = Color.Lerp(originalColor, windupColor, t);
                }
                if (Time.time >= stateEndTime) StartDash();
                break;

            case State.Dash:
                // 정해진 거리만큼 갔거나 시간이 다 되면 돌진 끝 (어딘가 끼어서 못 가는 경우 대비)
                if (Vector2.Distance(dashStartPos, rb.position) >= dashDistance || Time.time >= stateEndTime)
                    EndDash();
                else
                    rb.linearVelocity = DashVelocity; // 돌진 중에 둔화가 걸려도 바로 느려짐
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

        SetChaseEnabled(false);          // 평소 이동을 끄고
        rb.linearVelocity = Vector2.zero; // 제자리에 멈춤
    }

    private void StartDash()
    {
        if (sprite != null) sprite.color = originalColor;

        // 플레이어가 사라졌으면 돌진하지 않고 바로 추적 상태로 복귀
        if (target == null)
        {
            EndRecover();
            return;
        }

        // 돌진을 시작하는 순간의 플레이어 위치로 방향을 고정 (이후 플레이어가 움직이면 피할 수 있음)
        Vector2 dir = ((Vector2)target.transform.position - rb.position).normalized;
        if (dir == Vector2.zero) dir = Vector2.right;

        state = State.Dash;
        hasHit = false;
        dashStartPos = rb.position;
        stateEndTime = Time.time + dashDistance / dashSpeed + 0.2f;
        dashDir = dir;
        rb.linearVelocity = DashVelocity;
    }

    private void EndDash()
    {
        state = State.Recover;
        stateEndTime = Time.time + recoverTime;
        rb.linearVelocity = Vector2.zero;
    }

    private void EndRecover()
    {
        state = State.Chase;
        nextDashTime = Time.time + dashCooldown;
        SetChaseEnabled(true);   // 평소 이동 다시 켬
    }

    private void SetChaseEnabled(bool value)
    {
        if (chase != null) chase.enabled = value;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (state != State.Dash) return;

        // 플레이어의 투사체에 맞은 것은 돌진을 멈출 이유가 아니므로 무시
        if (collision.collider.GetComponentInParent<Projectile>() != null) return;

        // 플레이어에게 부딪혔다면 피해를 줌 (한 번의 돌진에 한 번만)
        PlayerHealth player = collision.collider.GetComponentInParent<PlayerHealth>();
        if (player != null && !hasHit)
        {
            player.TakeDamage(damage);
            hasHit = true;
        }

        // 플레이어든 벽이든 부딪히면 돌진 끝 (벽에 박으면 그대로 멈춰서 쉬는 시간이 됨)
        EndDash();
    }
}