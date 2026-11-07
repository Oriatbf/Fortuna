using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Effect/BurnStatus")]
//맞은 적에게 effect(상태이상 SO)를 건다. 화상/독/얼음 모두 effect만 바꿔 끼우면 됨
//ctx.target이 있어야 해서 조각 trigger는 HitEnemy처럼 적을 맞힌 이벤트와 같이 써야 함
public class BurnStatus : FragmentEffect {
    public int[] stacksByRarity = { 1, 2, 3, 4 }; // 일반~전설, 한 번에 거는 스택 수

    public StatusEffect effect;

    public override void Apply(BallContext ctx, Rarity r)
    {
        if (ctx.target == null || effect == null) return;
        ctx.target.Status.Add(effect, stacksByRarity[(int)r]);
        Debug.Log("Burn!!");
    }
}
