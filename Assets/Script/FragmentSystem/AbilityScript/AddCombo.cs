using UnityEngine;

// 콤보를 바로 올림 (예: 발사할 때 콤보 +1 → 첫 타부터 더 아픔)
[CreateAssetMenu(menuName = "Fragment/Effect/AddCombo")]
public class AddCombo : FragmentEffect
{
    public int count = 1;
    public override void Apply(BallContext ctx)
    {
        ctx.combo += count;
    }
}
