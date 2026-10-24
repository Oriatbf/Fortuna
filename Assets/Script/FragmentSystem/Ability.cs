using UnityEngine;

public abstract class FragmentEffect : ScriptableObject {
    public abstract void Apply(BallContext ctx, Rarity rarity);
}

[CreateAssetMenu(menuName = "Fragment/Effect/Apply Burn")]
//n초간 m의 데미지를 입히는 화상 디버프
public class BurnStatus : FragmentEffect {
    public int[] stacksByRarity = { 1, 2, 3, 4 }; // 일반~전설

    public override void Apply(BallContext ctx, Rarity r)
    {
        
    }
      
}