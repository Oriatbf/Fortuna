using UnityEngine;

// 적의 애니메이션과 좌우 방향을 관리하는 스크립트
/*[RequireComponent(typeof(Animator))]*/
public class EnemyAnimation : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spriteRenderer;   // 비워두면 자동으로 찾음
    [SerializeField] private bool spriteFacesRight = true;    // 원본 그림이 오른쪽을 보고 있으면 체크
    [SerializeField] private float turnDeadZone = 0.05f;      // 플레이어와 가로 위치가 거의 같을 때 방향이 떨리지 않게 하는 여유

    // Animator의 Trigger 이름 (Animator 창의 Parameters에 똑같이 만들어야 함)
    private static readonly int AttackTrigger = Animator.StringToHash("Attack");
    private static readonly int DieTrigger = Animator.StringToHash("Die");
    private static readonly int HitTrigger = Animator.StringToHash("Hit");

    [Header("피격 모션")]
    [SerializeField] private float hitCooldown = 0.6f;   // 피격 모션을 다시 재생하기까지 최소 간격(초). 피격 클립 길이와 비슷하게

    private Animator animator;

    // Animator가 붙어 있는지
    public bool HasAnimator => animator != null;
    private Transform target;
    private bool isDead;
    private float facingLockedUntil;   // 공격 중에는 방향을 바꾸지 않기 위한 시각
    private float attackingUntil;      // 이 시각까지는 공격 모션 중 (피격 모션이 끼어들지 않게)
    private float nextHitTime;
    private bool hasHitParam;          // Animator에 Hit 트리거가 있는지 (없는 적/보스는 피격 모션을 건너뜀)

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();   // 자신 또는 자식(Visual)에 붙은 Animator
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.nameHash == HitTrigger) hasHitParam = true;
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

    // 공격 모션 재생. lockFacingTime 동안은 바라보는 방향을 고정
    public void PlayAttack(float lockFacingTime)
    {
        facingLockedUntil = Time.time + lockFacingTime;
        attackingUntil = Time.time + lockFacingTime;
        if (animator != null) animator.SetTrigger(AttackTrigger);
    }

    // 피격 모션 재생. 공격 중이거나, 직전에 이미 재생했거나, Animator에 Hit가 없으면 무시
    public void PlayHit()
    {
        if (isDead || animator == null || !hasHitParam) return;
        if (Time.time < attackingUntil || Time.time < nextHitTime) return;
        nextHitTime = Time.time + hitCooldown;
        animator.SetTrigger(HitTrigger);
    }

    // 이름으로 Animator 상태를 바로 재생 (상태 사이에 전환선을 만들지 않아도 됨)
    public void PlayState(string stateName)
    {
        if (animator != null) animator.Play(stateName, 0, 0f);
    }

    // duration초 동안 바라보는 방향을 고정 (돌진하는 동안 뒤집히지 않게)
    public void LockFacing(float duration)
    {
        facingLockedUntil = Time.time + duration;
    }

    // 사망 모션 재생. 이후로는 방향을 바꾸지 않음
    public void PlayDeath()
    {
        isDead = true;
        if (animator == null) return;   // Animator가 없으면 재생할 모션이 없음

        // Animator에 'Death' 상태가 있으면 바로 재생하고, 없으면 Die 트리거로 전환
        int deathState = Animator.StringToHash("Death");
        if (animator.HasState(0, deathState)) animator.Play(deathState, 0, 0f);
        else animator.SetTrigger(DieTrigger);
    }
}