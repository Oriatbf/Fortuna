using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Effect/ExtraShot")]
// 공을 하나 더 날림. angle은 원래 발사 방향 기준 (180 = 반대 방향, 30 = 살짝 옆)
// 데미지/튕김 횟수/조각은 원래 공과 같음 (분열처럼). trigger는 Launch여야 함 (Ball이 발사 직후 처리)
public class ExtraShotEffect : FragmentEffect {
    public float angle = 180f;

    public override void Apply(BallContext ctx, Rarity r) => ctx.extraShotAngles.Add(angle);
}
