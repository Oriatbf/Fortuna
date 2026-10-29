using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Status/Freeze")]
// 걸려 있는 동안 이동속도 감소 (틱 없음: tickInterval = 0)
public class FreezeStatusEffect : StatusEffect
{
    [Range(0f, 1f)] public float slow = 0.5f; // 0이면 완전히 멈춤

    public override float SpeedMultiplier => slow;
}
