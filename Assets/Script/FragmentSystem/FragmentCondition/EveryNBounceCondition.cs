using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Condition/Every N Bounce")]
public class EveryNBounceCondition : Condition {
    public int n = 5;
    [Tooltip("켜면 적에게 맞은 횟수만 셈 (조각 trigger는 HitEnemy로)")]
    public bool enemyOnly;

    public override bool Check(BallContext ctx)
    {
        int count = enemyOnly ? ctx.enemyBounceCnt : ctx.curBounceCnt;
        return count > 0 && count % n == 0;
    }
}
