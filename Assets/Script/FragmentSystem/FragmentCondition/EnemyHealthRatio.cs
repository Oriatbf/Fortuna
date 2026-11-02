using System;
using UnityEngine;

public enum Compare
{
    greater,less,equal
}

[CreateAssetMenu(menuName = "Fragment/Condition/EnemyHealthRatio")]
public class EnemyHealthRatio : Condition
{

    public float ratio;
    public Compare compare;
    public override bool Check(BallContext ctx)
    {

        if (ctx.target == null) return false;
        float healthRatio = 100;//ctx.target.
        
        switch (compare)
        {
            case Compare.greater:
                return healthRatio >= ratio;
            case Compare.less:
                return healthRatio <= ratio;
            case Compare.equal:
                return (int)healthRatio == (int)ratio;
            default:
                return false;
        }
        
    }
}
