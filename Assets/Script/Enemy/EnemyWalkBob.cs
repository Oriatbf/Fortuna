using UnityEngine;

// 걷는 그림이 없는 적(그림 한 장)이 걸어 다니는 것처럼 보이게 하는 스크립트.
// 이동 중에는 스프라이트를 위아래로 통통 튀기고, 좌우로 뒤뚱거리며, 살짝 늘었다 줄었다 한다.
// 멈추면 원래 자세로 부드럽게 돌아온다.
// 주의: 흔드는 대상은 '스프라이트가 붙은 자식 오브젝트'여야 한다. (루트를 흔들면 물리/충돌이 같이 흔들림)
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyWalkBob : MonoBehaviour
{
    [Header("흔들 대상 (비워두면 자식의 SpriteRenderer를 자동으로 찾음)")]
    [SerializeField] private Transform visual;

    [Header("걷기 모션")]
    [SerializeField] private float stepsPerSecond = 3f;     // 1초에 몇 걸음 (클수록 빠르게 총총거림)
    [SerializeField] private float bobHeight = 0.08f;       // 위아래로 튀는 높이
    [SerializeField] private float wobbleAngle = 8f;        // 좌우로 기울어지는 각도(도)
    [SerializeField] private float squashAmount = 0.06f;    // 늘었다 줄었다 하는 정도 (0이면 끔)

    [Header("움직임 판정")]
    [SerializeField] private float moveThreshold = 0.1f;    // 이 속도보다 빠르면 '걷는 중'으로 판단
    [SerializeField] private float blendSpeed = 12f;        // 걷기 <-> 멈춤 전환 부드러운 정도

    private Rigidbody2D rb;
    private Vector3 baseLocalPos;
    private Vector3 baseLocalScale;
    private float phase;      // 걸음 진행도 (라디안)
    private float strength;   // 0 = 멈춤, 1 = 완전히 걷는 중 (부드러운 전환용)

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        if (visual == null)
        {
            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) visual = sr.transform;
        }

        if (visual == null || visual == transform)
        {
            Debug.LogWarning("EnemyWalkBob: 스프라이트가 붙은 '자식' 오브젝트가 필요해요. 스프라이트를 자식(Visual)으로 옮겨 주세요.", this);
            enabled = false;
            return;
        }

        baseLocalPos = visual.localPosition;
        baseLocalScale = visual.localScale;
    }

    private void Update()
    {
        bool moving = rb.linearVelocity.magnitude > moveThreshold;

        // 걷는 중이면 1쪽으로, 멈추면 0쪽으로 부드럽게 이동
        strength = Mathf.MoveTowards(strength, moving ? 1f : 0f, blendSpeed * Time.deltaTime);

        if (moving) phase += stepsPerSecond * Mathf.PI * 2f * Time.deltaTime;

        // |sin|: 한 걸음마다 한 번씩 튀는 곡선 (0 -> 1 -> 0)
        float bounce = Mathf.Abs(Mathf.Sin(phase * 0.5f));
        // sin: 한 걸음마다 좌우로 번갈아 기울어짐 (-1 -> 1)
        float sway = Mathf.Sin(phase * 0.5f);

        visual.localPosition = baseLocalPos + Vector3.up * (bounce * bobHeight * strength);
        visual.localRotation = Quaternion.Euler(0f, 0f, sway * wobbleAngle * strength);

        // 땅에 닿을 때 납작, 올라갈 때 길쭉
        float squash = (0.5f - bounce) * 2f * squashAmount * strength;
        visual.localScale = new Vector3(
            baseLocalScale.x * (1f - squash),
            baseLocalScale.y * (1f + squash),
            baseLocalScale.z);
    }

    // 사망 등으로 이 스크립트가 꺼질 때 원래 자세로 되돌림
    private void OnDisable()
    {
        if (visual == null || visual == transform) return;
        visual.localPosition = baseLocalPos;
        visual.localRotation = Quaternion.identity;
        visual.localScale = baseLocalScale;
    }
}