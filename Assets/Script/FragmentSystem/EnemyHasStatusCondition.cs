using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Condition/Enemy Has Status")]
public class EnemyHasStatusCondition : Condition {

   // public StatusType status;
    public override bool Check(BallContext ctx)
    {
        //ctx.target != null && ctx.target.HasStatus(status);
        return false;
    }
}
