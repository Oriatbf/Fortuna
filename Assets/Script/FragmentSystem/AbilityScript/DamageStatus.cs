using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Effect/DamageStatus")]
//발동할 때마다 공 데미지를 등급만큼 증가
public class DamageStatus : FragmentEffect {
    public int[] stacksByRarity = { 1, 2, 3, 4 }; // 일반~전설

    public override void Apply(BallContext ctx, Rarity r)
    {
        ctx.damage += stacksByRarity[(int)r];
    }
}
