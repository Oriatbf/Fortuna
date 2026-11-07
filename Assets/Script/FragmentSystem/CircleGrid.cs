using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 화면 왼쪽 위에 원 모양 격자를 생성한다.
/// maxWidth = 가장 긴 가로줄의 칸 수 = 원의 지름(칸 단위).
/// 셀 좌표: (x, y), 왼쪽 위가 (0, 0), y는 아래로 증가.
/// </summary>
public class CircleGrid : MonoBehaviour
{
    [Header("Shape")]
    [Min(1)] public int maxWidth = 5;
    [Tooltip("원 판정 반지름 여유. 0.4 전후가 가장 원처럼 보임 (5칸 → 3,5,5,5,3)")]
    [Range(0f, 0.7f)] public float roundness = 0.4f;

    [Header("Layout")]
    public float cellSize = 1f;
    public float spacing = 0.05f;
    [Tooltip("화면 왼쪽 위 모서리에서 떨어진 거리 (월드 단위)")]
    public Vector2 screenMargin = new Vector2(0.5f, 0.5f);

    [Header("References")]
    public Camera targetCamera;
    public SpriteRenderer cellPrefab;

    bool[,] mask;                                   // 사용 가능한 칸
    readonly Dictionary<Vector2Int, SpriteRenderer> cellViews = new();
    Vector2 lastScreenSize;

    public int Size => maxWidth;
    float Step => cellSize + spacing;

    void Awake()
    {
        if (targetCamera == null) targetCamera = Camera.main;

    }

    void Start()
    {
        Build();
    }

    void LateUpdate()
    {
        // 해상도/창 크기가 바뀌면 위치만 다시 맞춤
         var screen = new Vector2(Screen.width, Screen.height);
         if (screen != lastScreenSize) AnchorToTopLeft();

    }

    // ───────────────────────── 생성 ─────────────────────────

    [ContextMenu("Rebuild")]
    public void Build()
    {
        Clear();
        mask = CreateCircleMask(maxWidth, roundness);

        for (int y = 0; y < maxWidth; y++)
        for (int x = 0; x < maxWidth; x++)
        {
            if (!mask[x, y]) continue;

            var cell = Instantiate(cellPrefab, transform);
            cell.name = $"Cell_{x}_{y}";
            cell.transform.localPosition = CellToLocal(new Vector2Int(x, y));
            cell.transform.localScale = Vector3.one * cellSize;
            cellViews[new Vector2Int(x, y)] = cell;
        }

        AnchorToTopLeft();
    }

    void Clear()
    {
        foreach (var view in cellViews.Values)
            if (view != null) Destroy(view.gameObject);
        cellViews.Clear();
    }

    /// <summary>
    /// 지름 n칸짜리 원 마스크. 칸 중심이 원 안에 들어오면 사용 가능.
    /// n이 짝수/홀수 모두 좌우·상하 대칭이 유지된다.
    /// </summary>
    public static bool[,] CreateCircleMask(int n, float roundness)
    {
        var result = new bool[n, n];
        float c = (n - 1) * 0.5f;          // 중심 (짝수면 칸 사이에 위치)
        float r = c + roundness;
        float r2 = r * r;

        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = x - c, dy = y - c;
            result[x, y] = dx * dx + dy * dy <= r2;
        }

        // 가운데 줄은 항상 maxWidth를 꽉 채우도록 보장
        int mid = n / 2;
        for (int x = 0; x < n; x++)
        {
            result[x, mid] = true;
            if (n % 2 == 0) result[x, mid - 1] = true;
        }
        return result;
    }

    // ───────────────────────── 위치 ─────────────────────────

    /// <summary>판의 왼쪽 위 모서리를 카메라 화면 왼쪽 위 + margin에 맞춘다.</summary>
    public void AnchorToTopLeft()
    {
        lastScreenSize = new Vector2(Screen.width, Screen.height);
        if (targetCamera == null) return;

        float z = transform.position.z - targetCamera.transform.position.z;
        Vector3 topLeft = targetCamera.ViewportToWorldPoint(new Vector3(0f, 1f, z));
        transform.position = new Vector3(
            topLeft.x + screenMargin.x,
            topLeft.y - screenMargin.y,
            transform.position.z);
    }

    // transform.position = 판 전체(정사각형 bounding box)의 왼쪽 위 모서리
    public Vector3 CellToLocal(Vector2Int cell)
    {
        float half = cellSize * 0.5f;
        return new Vector3(cell.x * Step + half, -(cell.y * Step + half), 0f);
    }

    public Vector3 CellToWorld(Vector2Int cell) =>
        transform.TransformPoint(CellToLocal(cell));

    public Vector2Int WorldToCell(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world);
        int x = Mathf.FloorToInt(local.x / Step);
        int y = Mathf.FloorToInt(-local.y / Step);
        return new Vector2Int(x, y);
    }

    // ───────────────────────── 판정 ─────────────────────────

    public bool InBounds(Vector2Int c) =>
        c.x >= 0 && c.y >= 0 && c.x < maxWidth && c.y < maxWidth;

    /// <summary>원 안에 있는 칸인지 (GridModel.CanPlace에서 사용)</summary>
    public bool IsUsable(Vector2Int c) => InBounds(c) && mask[c.x, c.y];

    public bool TryGetCellView(Vector2Int c, out SpriteRenderer view) =>
        cellViews.TryGetValue(c, out view);

    /// <summary>각 줄의 칸 수 (디버그용)</summary>
    public int[] GetRowWidths()
    {
        var rows = new int[maxWidth];
        for (int y = 0; y < maxWidth; y++)
        for (int x = 0; x < maxWidth; x++)
            if (mask[x, y]) rows[y]++;
        return rows;
    }

#if UNITY_EDITOR
    // 씬 뷰에서 플레이 전에도 모양 미리보기
    void OnDrawGizmos()
    {
        var preview = CreateCircleMask(Mathf.Max(1, maxWidth), roundness);
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
        for (int y = 0; y < maxWidth; y++)
        for (int x = 0; x < maxWidth; x++)
        {
            if (!preview[x, y]) continue;
            Vector3 p = transform.TransformPoint(CellToLocal(new Vector2Int(x, y)));
            Gizmos.DrawWireCube(p, Vector3.one * cellSize);
        }
    }
#endif
}