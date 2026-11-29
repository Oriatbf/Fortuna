using UnityEngine;
[CreateAssetMenu(menuName = "Fragment/Effect/IncreaseBounce")]
public class IncreaseBounce : FragmentEffect
{
    public int count = 1;
    public override void Apply(BallContext ctx)
    {
        ctx.leftBounceCnt += count;
    }
}
