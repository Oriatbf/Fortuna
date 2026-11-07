using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Status/Freeze")]
// 걸려 있는 동안 이동속도 감소 (틱 없음: tickInterval = 0)
// 이동속도 = 1 - 스택 × slowPerStack (예: 0.1이면 3스택 → 70% 속도, 10스택 → 멈춤)
public class FreezeStatusEffect : StatusEffect
{
    [Range(0f, 1f)] public float slowPerStack = 0.1f; // 스택 하나당 느려지는 비율

    // 끝날 때 되돌리는 코드는 필요 없음: 만료되면 StatusHolder 목록에서 빠져서 배율이 1이 됨
    public override float GetSpeedMultiplier(StatusInstance s) =>
        Mathf.Clamp01(1f - s.stacks * slowPerStack);
}
