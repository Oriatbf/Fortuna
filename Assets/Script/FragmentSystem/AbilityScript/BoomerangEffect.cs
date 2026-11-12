using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Effect/Boomerang")]
// 튕김을 다 쓴 공이 사라지지 않고, 튕긴 자리들을 거꾸로 되짚어 발사한 자리까지 돌아옴 (한 번만)
// 돌아오는 길엔 벽을 무시하고 길 위의 적을 관통하며 한 번씩 때림. 실제 이동은 Ball이 처리
// 보통 trigger는 Launch
public class BoomerangEffect : FragmentEffect {
    public override void Apply(BallContext ctx, Rarity r) => ctx.boomerang = true;
}
