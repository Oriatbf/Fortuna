using UnityEngine;

public abstract class FragmentEffect : ScriptableObject {
    public abstract void Apply(BallContext ctx, Rarity rarity);
}
