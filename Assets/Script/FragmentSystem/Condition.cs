using UnityEngine;

public abstract class Condition : ScriptableObject {
    public abstract bool Check(BallContext ctx);
}

[CreateAssetMenu(menuName = "Fragment/Condition/Every N Bounce")]
public class EveryNBounceCondition : Condition {
    public int n = 5;
    public override bool Check(BallContext ctx) => ctx.curBounceCnt % n == 0;
}

[CreateAssetMenu(menuName = "Fragment/Condition/Enemy Has Status")]
public class EnemyHasStatusCondition : Condition {

   // public StatusType status;
    public override bool Check(BallContext ctx)
    {
        //ctx.target != null && ctx.target.HasStatus(status);
        return false;
    }
        
        
}