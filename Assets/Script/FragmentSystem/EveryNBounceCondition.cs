using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Condition/Every N Bounce")]
public class EveryNBounceCondition : Condition {
    public int n = 5;
    public override bool Check(BallContext ctx) => ctx.curBounceCnt % n == 0;
}
