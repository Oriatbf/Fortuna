using UnityEngine;

// 조건마다 파일 분리 (EveryNBounceCondition.cs, EnemyHasStatusCondition.cs)
public abstract class Condition : ScriptableObject {
    public abstract bool Check(BallContext ctx);
}
