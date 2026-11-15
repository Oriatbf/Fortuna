 using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

[Serializable]
[CreateAssetMenu(menuName = "Fragment/Fragment")]
public class FragmentData : ScriptableObject {
    public string displayName;
    [TextArea] public string description;
    public Color color;
    public Sprite pattern;
    public int cellCount = 1;
    public Vector2Int[] cells;               // 형태: (0,0) 기준 칸 좌표
    public BallEventType trigger;
    public Condition[] conditions;   // 모두 만족해야 발동, 비어 있으면 항상 발동
    public FragmentEffect[] effects;
    public Rarity rarity;            // effect 세기 (stacksByRarity 인덱스)
    public Rarity fragmentValueRarity;
    public FragmentEffect[] alwaysEffects; // 조건과 상관없이 trigger 때마다 발동 (조건 판정이 끝난 뒤 적용 → 여기서 건 화상이 이번 조건을 만족시키지 않음)
    // 무게 = 칸 수 / 2 (소수점 버림). 들고 있는 조각 무게 합이 InventoryManager.weightLimit를 넘으면 이동/차징이 느려짐
    public int weight => (cells?.Length ?? 0) / 2;

    public static event System.Action<FragmentData> Activated; // 능력 발동 알림 (격자판 반짝임 등)

    // 모양 자체의 가운데 (칸들을 감싸는 사각형의 중심).
    // 3x3 안에서 한쪽에 몰려 있어도 (1,1)이 아니라 실제 모양의 가운데. 짝수 폭이면 0.5 단위
    public Vector2 CellCenter
    {
        get
        {
            if (cells == null || cells.Length == 0) return Vector2.zero;
            return new Vector2((cells.Min(c => c.x) + cells.Max(c => c.x)) * 0.5f,
                               (cells.Min(c => c.y) + cells.Max(c => c.y)) * 0.5f);
        }
    }

    // template(SO 원본)을 복제해서 모양/색만 새로 정한 조각. 원본 에셋은 안 바뀜
    public static FragmentData CreateFrom(FragmentData fragData)
    {
        var data = fragData != null ? Instantiate(fragData) : CreateInstance<FragmentData>();
        // 칸 수만 에셋을 따르고 모양은 만들 때마다 랜덤 (에셋에 그린 칸 수, 비어 있으면 cellCount)
        int count = data.cells is { Length: > 0 } ? data.cells.Distinct().Count() : Mathf.Max(1, data.cellCount);
        data.cells = Cell.RandomShape(count);
        if (data.color.a <= 0f) data.color = Random.ColorHSV(0f, 1f, 0.6f, 0.9f, 0.8f, 1f); // SO에 색이 없으면 랜덤
        if (string.IsNullOrEmpty(data.displayName)) data.displayName = $"Fragment_{data.cells.Length}";
        return data;
    }

    // 1단계: 이 이벤트에 조건을 통과하는지 (효과는 안 씀). Ball은 모든 조각을 먼저 판정하고 효과를 적용함
    public bool Passes(BallEventType evt, BallContext ctx)
    {
        if (evt != trigger) return false;
        ctx.fragment = this; // 조건이 "어느 조각인지" 알 수 있게 (조각별 쿨타임 등)
        // 빈 슬롯(None)은 무시
        return conditions == null || conditions.All(c => c == null || c.Check(ctx));
    }

    // 2단계: 통과했으면 effects, trigger만 맞으면 alwaysEffects
    public bool Activate(BallEventType evt, BallContext ctx, bool passed)
    {
        if (evt != trigger || !passed && alwaysEffects is not { Length: > 0 }) return false;
        ctx.fragment = this;
        if (passed)
        {
            if (conditions != null)
                foreach (var c in conditions)
                    if (c != null) c.OnActivated(ctx); // 진짜 발동했을 때만 쿨타임 시작
            Apply(effects, ctx);
        }
        Apply(alwaysEffects, ctx);
        Activated?.Invoke(this);
        return true;
    }

    public bool TryActivate(BallEventType evt, BallContext ctx) => Activate(evt, ctx, Passes(evt, ctx));

    private void Apply(FragmentEffect[] list, BallContext ctx)
    {
        if (list == null) return;
        foreach (var effect in list)
            if (effect != null) effect.Apply(ctx, rarity);
    }
}

public static class Cell
{

    // 시계 방향 90도 회전 (격자판 y는 아래로 증가: 오른쪽 → 아래 → 왼쪽 → 위)
    public static Vector2Int[] RotateClockwise(Vector2Int[] cells) =>
        Normalize(cells.Select(c => new Vector2Int(-c.y, c.x)));

    // 가장 왼쪽 위 칸이 (0,0)이 되게 옮김 (UI가 3x3 안에서 가운데 맞춤)
    public static Vector2Int[] Normalize(IEnumerable<Vector2Int> cells)
    {
        var list = cells.ToList();
        var min = new Vector2Int(list.Min(c => c.x), list.Min(c => c.y));
        return list.Select(c => c - min).ToArray();
    }

    // count칸짜리 랜덤 모양 (모든 칸이 상하좌우로 이어짐). 이미 있는 칸 중 하나 옆에 한 칸씩 붙여 나감
    // 크기 제한이 없어서 일자/ㄱ자/네모 등 그 칸 수로 나올 수 있는 모양이 다 나옴
    public static Vector2Int[] RandomShape(int count)
    {
        var cells = new List<Vector2Int> { Vector2Int.zero };
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        while (cells.Count < count)
        {
            Vector2Int next = cells[Random.Range(0, cells.Count)] + dirs[Random.Range(0, 4)];
            if (!cells.Contains(next)) cells.Add(next);
        }
        return Normalize(cells);
    }
}