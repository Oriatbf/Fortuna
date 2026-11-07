using UnityEngine;
[CreateAssetMenu(menuName = "Fragment/Effect/HealEffect")]
public class HealEffect : FragmentEffect
{
    public int[] countByRarity = { 1, 2, 3, 4 };
    public override void Apply(BallContext ctx, Rarity rarity)
    {
        var playerhealth = FindAnyObjectByType<PlayerHealth>();
        playerhealth.IncreaseHealth(countByRarity[(int)rarity]);
    }
}
