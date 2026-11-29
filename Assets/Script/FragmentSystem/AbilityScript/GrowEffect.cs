using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Effect/Grow")]
// 공 크기를 키움 (보이는 크기 + 충돌 판정). 보통 trigger는 Bounce → 튕길수록 커져서 맞히기 쉬워짐
public class GrowEffect : FragmentEffect {
    public float grow = 0.1f; // 한 번에 커지는 비율
    [Tooltip("최대 보너스 (1이면 원래의 최대 2배)")]
    public float maxBonus = 1f;

    public override void Apply(BallContext ctx) =>
        ctx.sizeBonus = Mathf.Min(maxBonus, ctx.sizeBonus + grow);
}
