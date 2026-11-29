using UnityEngine;

/// <summary>
/// HUD 오른쪽 위 초상화. 평소엔 숨쉬기(Breath), 가끔 하품(Yawn)이나 휘파람(Whistle), 플레이어가 맞으면 Hit 트리거로 맞는 모션을 한 번 재생하고 다시 숨쉬기.
/// PlayerHealth.TakeDamage가 PlayerPortrait.Hit()를 부름. 애니메이터는 Tools > Fortuna > 초상화 UI 만들기가 구성
/// </summary>
[RequireComponent(typeof(Animator))]
public class PlayerPortrait : MonoBehaviour
{
    public const string HitParam = "Hit";
    public const string YawnParam = "Yawn";
    public const string WhistleParam = "Whistle";
    public const string BreathState = "Breath";
    public const string YawnState = "Yawn";
    public const string WhistleState = "Whistle";
    private static readonly int HitTrigger = Animator.StringToHash(HitParam);
    private static readonly int YawnTrigger = Animator.StringToHash(YawnParam);
    private static readonly int WhistleTrigger = Animator.StringToHash(WhistleParam);
    private static PlayerPortrait inst; // HUD에 하나뿐

    [Tooltip("숨쉬기가 한 바퀴 돌 때마다 하품할 확률 (0.22면 4~5번에 1번)")]
    [SerializeField, Range(0f, 1f)] private float yawnChance = 0.22f;
    [Tooltip("숨쉬기가 한 바퀴 돌 때마다 휘파람 불 확률. 하품과 합쳐서 1을 넘지 않게")]
    [SerializeField, Range(0f, 1f)] private float whistleChance = 0.22f;

    private Animator animator;
    private int lastLoop = -1; // 숨쉬기 몇 바퀴째인지. 바퀴가 바뀔 때마다 한 번 하품을 뽑음

    private void Awake()
    {
        inst = this;
        animator = GetComponent<Animator>();
    }

    private void Update()
    {
        var state = animator.GetCurrentAnimatorStateInfo(0);
        if (!state.IsName(BreathState) || animator.IsInTransition(0)) { lastLoop = -1; return; }
        int loop = (int)state.normalizedTime;
        if (loop == lastLoop) return;
        lastLoop = loop;
        // 이번 바퀴 끝에서 하품으로 넘어감 (Breath → Yawn 전환이 바퀴 끝에서만 검사됨)
        animator.ResetTrigger(YawnTrigger);
        animator.ResetTrigger(WhistleTrigger);
        float r = Random.value;
        if (r < yawnChance) animator.SetTrigger(YawnTrigger);
        else if (r < yawnChance + whistleChance) animator.SetTrigger(WhistleTrigger);
    }

    public static void Hit()
    {
        if (inst == null) return;
        inst.animator.ResetTrigger(YawnTrigger);
        inst.animator.ResetTrigger(WhistleTrigger);
        inst.animator.SetTrigger(HitTrigger); // 연달아 맞으면 맞는 모션을 처음부터 다시
    }
}
