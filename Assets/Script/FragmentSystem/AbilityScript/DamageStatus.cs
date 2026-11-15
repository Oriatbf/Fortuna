using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Effect/DamageStatus")]
//발동할 때마다 콤보를 등급만큼 증가 (데미지 = 콤보라서 그만큼 데미지도 오름)
public class DamageStatus : FragmentEffect {
    public int[] stacksByRarity = { 1, 2, 3, 4 }; // 일반~전설

    public override void Apply(BallContext ctx, Rarity r)
    {
        ctx.combo += stacksByRarity[(int)r];
    }
}
