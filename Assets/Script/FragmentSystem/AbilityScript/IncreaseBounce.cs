using UnityEngine;
[CreateAssetMenu(menuName = "Fragment/Effect/IncreaseBounce")]
public class IncreaseBounce : FragmentEffect
{
    public int[] countByRarity = { 1, 2, 3, 4 };
    public override void Apply(BallContext ctx, Rarity rarity)
    {
        ctx.leftBounceCnt += countByRarity[(int)rarity];
    }
}
