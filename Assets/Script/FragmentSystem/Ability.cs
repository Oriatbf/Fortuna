using UnityEngine;

// SO 클래스는 파일 이름과 클래스 이름이 같아야 에셋으로 만들 수 있어서 effect마다 파일 분리
// (DamageStatus.cs, BurnStatus.cs)
public abstract class FragmentEffect : ScriptableObject {
    public abstract void Apply(BallContext ctx, Rarity rarity);
}
