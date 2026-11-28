using UnityEngine;

/// <summary>
/// HUD 오른쪽 위 초상화. 평소엔 숨쉬기(Breath), 플레이어가 맞으면 Hit 트리거로 맞는 모션을 한 번 재생하고 다시 숨쉬기.
/// PlayerHealth.TakeDamage가 PlayerPortrait.Hit()를 부름. 애니메이터는 Tools > Fortuna > 초상화 UI 만들기가 구성
/// </summary>
[RequireComponent(typeof(Animator))]
public class PlayerPortrait : MonoBehaviour
{
    public const string HitParam = "Hit";
    private static readonly int HitTrigger = Animator.StringToHash(HitParam);
    private static PlayerPortrait inst; // HUD에 하나뿐

    private Animator animator;

    private void Awake()
    {
        inst = this;
        animator = GetComponent<Animator>();
    }

    public static void Hit()
    {
        if (inst != null) inst.animator.SetTrigger(HitTrigger); // 연달아 맞으면 맞는 모션을 처음부터 다시
    }
}
