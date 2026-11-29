using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Effect/DamageStatus")]
//발동할 때마다 콤보를 stacks만큼 증가 (데미지 = 콤보라서 그만큼 데미지도 오름)
public class DamageStatus : FragmentEffect {
    public int stacks = 1;

    public override void Apply(BallContext ctx)
    {
        ctx.combo += stacks;
    }
}
