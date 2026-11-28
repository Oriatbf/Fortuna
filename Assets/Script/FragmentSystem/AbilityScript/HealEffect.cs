using UnityEngine;
[CreateAssetMenu(menuName = "Fragment/Effect/HealEffect")]
public class HealEffect : FragmentEffect
{
    public int count = 1;
    public override void Apply(BallContext ctx)
    {
        var playerhealth = FindAnyObjectByType<PlayerHealth>();
        playerhealth.IncreaseHealth(count);
    }
}
