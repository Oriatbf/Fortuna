using DG.Tweening;
using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Effect/Sandevistan")]
public class Sandevistan : FragmentEffect
{
    [SerializeField] private float duration = 3;

    public override void Apply(BallContext ctx, Rarity rarity)
    {
        TimeManager.Inst.SetTimeScale(0.3f,0.25f);
        PostProcessingManager.Inst.SetChromaticAberration(0.7f,0.25f);
        DOVirtual.DelayedCall(duration, () =>
        {
            TimeManager.Inst.SetTimeScale(1f, 0.25f);
            PostProcessingManager.Inst.SetChromaticAberration(0,0.25f);
        }).SetUpdate(true);
        PostProcessingManager.Inst.PingPongHueShift(duration);
        
        
    }
}
