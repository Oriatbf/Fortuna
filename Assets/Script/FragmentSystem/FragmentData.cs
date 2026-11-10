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
    [Min(0f)] public float weight = 1f; // 들고 있는 조각 무게 합이 InventoryManager.weightLimit를 넘으면 이동/차징이 느려짐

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
        data.cells = Cell.Cross(); // 일단 모든 조각은 십자가 (다시 랜덤 모양: Cell.GetCell(fragData.cellCount))
        if (data.color.a <= 0f) data.color = Random.ColorHSV(0f, 1f, 0.6f, 0.9f, 0.8f, 1f); // SO에 색이 없으면 랜덤
        if (string.IsNullOrEmpty(data.displayName)) data.displayName = $"Fragment_{data.cells.Length}";
        return data;
    }

    // 이벤트가 trigger와 같고 condition을 모두 만족하면 effect 발동
    public bool TryActivate(BallEventType evt, BallContext ctx)
    {
        if (evt != trigger) return false;
        ctx.fragment = this; // 조건이 "어느 조각인지" 알 수 있게 (조각별 쿨타임 등)
        // 빈 슬롯(None)은 무시
        if (conditions != null && !conditions.All(c => c == null || c.Check(ctx))) return false;
        if (conditions != null)
            foreach (var c in conditions)
                if (c != null) c.OnActivated(ctx); // 진짜 발동했을 때만 쿨타임 시작
        if (effects != null)
            foreach (var effect in effects)
                if (effect != null) effect.Apply(ctx, rarity);
        Activated?.Invoke(this);
        return true;
    }
}

public static class Cell
{
    // 3x3 십자가: 가운데 (1,1) + 상하좌우
    public static Vector2Int[] Cross() => new Vector2Int[] { new(1, 0), new(0, 1), new(1, 1), new(2, 1), new(1, 2) };

    // ponytail: 지금은 안 씀 (십자가 고정). 랜덤 모양으로 돌아갈 때 CreateFrom에서 다시 호출
    public static Vector2Int[] GetCell(int cnt)
    {
        const int maxWidth = 3;
        cnt = Mathf.Clamp(cnt, 1, maxWidth * maxWidth); // 범위 밖이면 무한 루프라 제한

        var start = new Vector2Int(Random.Range(0, maxWidth), Random.Range(0, maxWidth));
        var cells = new HashSet<Vector2Int> { start };
        var path = new Stack<Vector2Int>(); // 지나온 길 (막히면 되돌아가기용)
        path.Push(start);

        while (cells.Count < cnt)
        {
            Vector2Int cur = path.Peek();
            bool moved = false;
            foreach (var d in RandomDir())
            {
                Vector2Int next = cur + d;
                if (next.x < 0 || next.x >= maxWidth || next.y < 0 || next.y >= maxWidth) continue;
                if (!cells.Add(next)) continue; // 이미 방문한 칸은 건너뜀
                path.Push(next);
                moved = true;
                break;
            }
            if (!moved) path.Pop(); // 사방이 막히면 이전 칸으로 되돌아감
        }

        return cells.ToArray();
    }

    public static Vector2Int[] RandomDir()
    {
        Vector2Int[] dirs = {Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left};
        dirs.Shuffle();
        return dirs;
    }
}