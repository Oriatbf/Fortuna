using UnityEngine;

// 조건마다 파일 분리 (EveryNBounceCondition.cs, EnemyHasStatusCondition.cs)
public abstract class Condition : ScriptableObject {
    public abstract bool Check(BallContext ctx);

    // 조건을 모두 통과해서 실제로 발동했을 때 한 번 불림 (쿨타임 시작 등).
    // Check에서 바로 쿨타임을 걸면 다른 조건이 실패해도 쿨타임이 돌아버려서 따로 둠
    public virtual void OnActivated(BallContext ctx) { }
}
