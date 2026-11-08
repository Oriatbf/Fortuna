using UnityEngine;

// 적의 애니메이션과 좌우 방향을 관리하는 스크립트
[RequireComponent(typeof(Animator))]
public class EnemyAnimation : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spriteRenderer;   // 비워두면 자동으로 찾음
    [SerializeField] private bool spriteFacesRight = true;    // 원본 그림이 오른쪽을 보고 있으면 체크
    [SerializeField] private float turnDeadZone = 0.05f;      // 플레이어와 가로 위치가 거의 같을 때 방향이 떨리지 않게 하는 여유

    // Animator의 Trigger 이름 (Animator 창의 Parameters에 똑같이 만들어야 함)
    private static readonly int AttackTrigger = Animator.StringToHash("Attack");
    private static readonly int DieTrigger = Animator.StringToHash("Die");

    private Animator animator;
    private Transform target;
    private bool isDead;
    private float facingLockedUntil;   // 공격 중에는 방향을 바꾸지 않기 위한 시각

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    private void Start()
    {
        PlayerHealth player = FindAnyObjectByType<PlayerHealth>();
        if (player != null) target = player.transform;
    }

    // 플레이어가 있는 쪽을 바라보도록 그림을 좌우로 뒤집음
    private void Update()
    {
        if (isDead || target == null || spriteRenderer == null) return;
        if (Time.time < facingLockedUntil) return;

        float dx = target.position.x - transform.position.x;
        if (Mathf.Abs(dx) < turnDeadZone) return;

        bool targetOnRight = dx > 0f;
        spriteRenderer.flipX = spriteFacesRight ? !targetOnRight : targetOnRight;
    }

    // 공격 모션 재생. lockFacingTime 동안은 바라보는 방향을 고정 (휘두르는 도중 뒤집히지 않게)
    public void PlayAttack(float lockFacingTime)
    {
        facingLockedUntil = Time.time + lockFacingTime;
        animator.SetTrigger(AttackTrigger);
    }

    // 사망 모션 재생. 이후로는 방향을 바꾸지 않음
    public void PlayDeath()
    {
        isDead = true;
        animator.SetTrigger(DieTrigger);
    }
}