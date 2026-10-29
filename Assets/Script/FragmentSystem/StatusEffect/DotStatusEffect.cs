using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Status/Damage Over Time")]
// 틱마다 (스택 × damagePerStack) 데미지. 화상/독 등은 이 클래스로 에셋만 따로 만든다
public class DotStatusEffect : StatusEffect
{
    public int damagePerStack = 1;

    // 데미지 숫자는 StatusEffect.color (화상 주황, 독 초록 등)
    public override void OnTick(T_Enemy target, StatusInstance s) =>
        target.GetDamage(damagePerStack * s.stacks, color);
}
