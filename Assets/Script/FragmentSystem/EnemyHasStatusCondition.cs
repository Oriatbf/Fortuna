using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Condition/Enemy Has Status")]
// 맞은 적에게 해당 상태이상이 걸려 있을 때만 발동 (예: 화상 걸린 적을 맞히면 추가 데미지)
public class EnemyHasStatusCondition : Condition {
    public StatusEffect status;

    public override bool Check(BallContext ctx) =>
        ctx.target != null && ctx.target.Status.Has(status);
}
