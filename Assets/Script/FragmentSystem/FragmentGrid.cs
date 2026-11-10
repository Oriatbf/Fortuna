using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 크기 제한 없는 조각 격자판. 칸은 조각을 붙일 때만 생긴다 (빈 판이면 시작 칸 하나만 보임).
/// 셀 좌표: (0, 0)이 화면 왼쪽 위 기준점, x는 오른쪽, y는 아래로 증가. 음수 좌표도 가능.
/// </summary>
// 카메라를 움직이는 스크립트(LateUpdate)보다 늦게 돌아야 한 프레임 늦게 따라오는 떨림이 없음
[DefaultExecutionOrder(1000)]
public class FragmentGrid : MonoBehaviour
{
    [Header("Layout")]
    public float cellSize = 1f;
    public float spacing = 0.05f;
    [Tooltip("화면 왼쪽 위 모서리에서 떨어진 거리 (월드 단위)")]
    public Vector2 screenMargin = new Vector2(0.5f, 0.5f);
    [Tooltip("첫 조각은 이 칸을 덮어야 붙일 수 있음")]
    public Vector2Int startCell = new Vector2Int(2, 2);

    [Header("References")]
    public Camera targetCamera;
    public SpriteRenderer cellPrefab;

    readonly Dictionary<Vector2Int, SpriteRenderer> cellViews = new();

    float Step => cellSize + spacing;

    void Awake()
    {
        if (targetCamera == null) targetCamera = Camera.main;
    }

    // 카메라가 움직이거나 창 크기가 바뀌어도 화면 왼쪽 위에 붙어 있게 매 프레임 맞춤
    void LateUpdate() => AnchorToTopLeft();

    // ───────────────────────── 칸 표시 ─────────────────────────

    /// <summary>칸 표시를 가져오거나 없으면 빈 칸 색으로 만든다</summary>
    public SpriteRenderer GetOrCreateView(Vector2Int c)
    {
        if (cellViews.TryGetValue(c, out var view)) return view;
        view = Instantiate(cellPrefab, transform);
        view.name = $"Cell_{c.x}_{c.y}";
        view.transform.localPosition = CellToLocal(c);
        view.transform.localScale = Vector3.one * cellSize;
        return cellViews[c] = view;
    }

    public void RemoveView(Vector2Int c)
    {
        if (cellViews.Remove(c, out var view) && view != null) Destroy(view.gameObject);
    }

    public bool TryGetCellView(Vector2Int c, out SpriteRenderer view) =>
        cellViews.TryGetValue(c, out view);

    // ───────────────────────── 위치 ─────────────────────────

    /// <summary>(0, 0) 칸의 왼쪽 위 모서리를 카메라 화면 왼쪽 위 + margin에 맞춘다.</summary>
    public void AnchorToTopLeft()
    {
        if (targetCamera == null) return;

        float z = transform.position.z - targetCamera.transform.position.z;
        Vector3 topLeft = targetCamera.ViewportToWorldPoint(new Vector3(0f, 1f, z));
        transform.position = new Vector3(
            topLeft.x + screenMargin.x,
            topLeft.y - screenMargin.y,
            transform.position.z);
    }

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
}
