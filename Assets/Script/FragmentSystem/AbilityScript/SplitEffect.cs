using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Effect/SplitEffect")]
// 공을 여러 개로 분열. 실제 분열(공 생성, 각도 계산)은 Ball이 튕긴 직후에 처리하고, 여기선 요청만 남김
// 보통 trigger는 Bounce (벽/적에 튕길 때 반사 방향 기준 부채꼴로 퍼짐)
public class SplitEffect : FragmentEffect {
    public int[] countByRarity = { 2, 3, 4, 5 }; // 일반~전설, 이 조각 하나로 분열 후 공 개수 (원래 공 포함)
    [Tooltip("공 사이 각도 (도)")]
    public float spread = 20f;
    [Tooltip("이 횟수만큼 분열한 공은 더 분열하지 않음. 1이면 원래 공만 한 번 분열")]
    public int maxSplitGeneration = 1;

    public override void Apply(BallContext ctx, Rarity r)
    {
        if (ctx.splitGeneration >= maxSplitGeneration) return; // 무한 분열 방지

        // 같은 튕김에 분열 조각이 여러 개 발동하면, 조각마다 늘어나는 공 수(count - 1)를 더함
        // 예: 2갈래 + 2갈래 → 1 + 1 + 1 = 3개, 3갈래 + 3갈래 → 1 + 2 + 2 = 5개
        int current = ctx.splitCount > 0 ? ctx.splitCount : 1; // 아직 요청이 없으면 원래 공 1개부터
        ctx.splitCount = current + (countByRarity[(int)r] - 1);
        ctx.splitSpread = spread;
    }
}
