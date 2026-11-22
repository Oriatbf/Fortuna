using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Effect/ExtraShot")]
// 분열 공을 하나 더 날림. angle은 원래 발사 방향 기준 (180 = 반대 방향, 30 = 살짝 옆)
// 1개여도 분열 판정 (데미지 감소, 분열 세대 +1, BallSplit 발동). 같은 각도가 여러 개면 부채꼴. trigger는 Launch여야 함 (Ball이 발사 직후 처리)
public class ExtraShotEffect : FragmentEffect {
    public float angle = 180f;

    public override void Apply(BallContext ctx, Rarity r) => ctx.extraShotAngles.Add(angle);
}
