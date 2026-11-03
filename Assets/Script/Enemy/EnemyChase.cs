using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyChase : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 2.5f;     // 이동 속도
    [SerializeField] private float stopDistance = 0.1f;  // 이 거리 안으로 들어오면 멈춤

    private Rigidbody2D rb;
    private Transform target;   // 쫓아갈 대상 (플레이어)
    private StatusHolder status; // 얼음 등 이동속도 디버프 (없으면 속도 그대로)

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;       // 중력 제거
        rb.freezeRotation = true;   // 충돌 시 회전 방지
    }

    private void Start()
    {
        // PlayerMovement 스크립트가 붙은 오브젝트를 찾아서 목표로 삼음
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) target = player.transform;
        status = GetComponent<StatusHolder>(); // EnemyHealth.Awake에서 없으면 붙여 주니까 Start에서 가져옴
    }

    private void FixedUpdate()
    {
        // 플레이어가 없으면 멈춤
        if (target == null)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        // 적에서 플레이어까지 가는 방향
        Vector2 toTarget = (Vector2)target.position - rb.position;

        if (toTarget.magnitude <= stopDistance)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        // 방향만 남기고 속도를 곱해서 이동
        float speedMultiplier = status != null ? status.SpeedMultiplier : 1f;
        rb.linearVelocity = toTarget.normalized * (moveSpeed * speedMultiplier);
    }
}