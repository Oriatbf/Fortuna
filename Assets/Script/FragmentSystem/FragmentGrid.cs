using System.Collections.Generic;
using System.Linq;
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
        view.sortingOrder = CellOrder; // 화면 UI라 플레이어/적보다 위
        cellViews[c] = view;
        RefreshBoard();
        return view;
    }

    public void RemoveView(Vector2Int c)
    {
        if (cellViews.Remove(c, out var view) && view != null) Destroy(view.gameObject);
        RefreshBoard();
    }

    // ───────────────────────── 판 UI (배경, 붙일 수 있는 칸, 제목/아래 글) ─────────────────────────

    private const int BoardOrder = 20;   // 배경 20, 테두리 21, 붙일 수 있는 칸 22, 칸 23, 글자 24
    public const int CellOrder = 23;
    private const float BoardPad = 0.35f, HeadHeight = 0.6f, FootHeight = 0.55f;
    private static readonly Color BoardColor = new(0.07f, 0.08f, 0.11f, 0.6f);
    private static readonly Color EdgeColor = new(1f, 1f, 1f, 0.15f);
    private static readonly Color HintColor = new(1f, 1f, 1f, 0.35f);

    private SpriteRenderer boardBack, boardEdge;
    private TextMesh title, footer;
    private readonly Dictionary<Vector2Int, SpriteRenderer> hints = new();

    /// <summary>판 오른쪽 끝 (로컬 x). 인벤토리 창이 이 오른쪽에 붙음</summary>
    public float BoardRight { get; private set; }

    /// <summary>붙일 수 있는 칸에 옅은 테두리 표시. null이면 지움 (인벤토리 닫을 때)</summary>
    public void SetHints(IEnumerable<Vector2Int> cells)
    {
        foreach (var h in hints.Values) if (h != null) Destroy(h.gameObject);
        hints.Clear();
        if (cells != null)
            foreach (var c in cells)
            {
                var h = UIPanel.Create("Hint", transform, Vector2.one * cellSize, HintColor, BoardOrder + 2, outline: true);
                h.transform.localPosition = CellToLocal(c);
                hints[c] = h;
            }
        RefreshBoard();
    }

    /// <summary>판 아래 글 (공 속도/튕김). null이면 제목과 같이 숨김 (인벤토리 닫을 때)</summary>
    public void SetFooter(string text, Color color)
    {
        EnsureBoard();
        bool show = text != null;
        title.gameObject.SetActive(show);
        footer.gameObject.SetActive(show);
        if (show) { footer.text = text; footer.color = color; }
        RefreshBoard();
    }

    private void EnsureBoard()
    {
        if (boardBack != null) return;
        boardBack = UIPanel.Create("BoardBack", transform, Vector2.one, BoardColor, BoardOrder);
        boardEdge = UIPanel.Create("BoardEdge", transform, Vector2.one, EdgeColor, BoardOrder + 1, outline: true);
        title = CreateLabel("BoardTitle", 0.045f, new Color(1f, 1f, 1f, 0.85f));
        title.text = "조각판";
        footer = CreateLabel("BoardFooter", 0.035f, Color.white);
        title.gameObject.SetActive(false);
        footer.gameObject.SetActive(false);
    }

    private TextMesh CreateLabel(string name, float size, Color color)
    {
        var t = EnemyHealth.CreateText(name, Vector3.zero, color);
        t.anchor = TextAnchor.UpperLeft;
        t.alignment = TextAlignment.Left;
        t.characterSize = size;
        t.GetComponent<MeshRenderer>().sortingOrder = BoardOrder + 4;
        t.transform.SetParent(transform, false);
        return t;
    }

    // 칸 + 붙일 수 있는 칸을 감싸는 배경. 제목/아래 글이 보이면 그만큼 위아래로 늘림
    private void RefreshBoard()
    {
        EnsureBoard();
        var keys = cellViews.Keys.Concat(hints.Keys).ToList();
        boardBack.enabled = boardEdge.enabled = keys.Count > 0;
        if (keys.Count == 0) return;

        bool labels = footer.gameObject.activeSelf;
        float head = labels ? HeadHeight : 0f, foot = labels ? FootHeight : 0f;
        float left = keys.Min(k => k.x) * Step - BoardPad;
        float right = (keys.Max(k => k.x) + 1) * Step - spacing + BoardPad;
        float top = -keys.Min(k => k.y) * Step + BoardPad + head;
        float bottom = -((keys.Max(k => k.y) + 1) * Step - spacing) - BoardPad - foot;

        var center = new Vector3((left + right) * 0.5f, (top + bottom) * 0.5f, 0f);
        var size = new Vector2(right - left, top - bottom);
        boardBack.transform.localPosition = boardEdge.transform.localPosition = center;
        boardBack.size = boardEdge.size = size;
        title.transform.localPosition = new Vector3(left + BoardPad, top - 0.12f, 0f);
        footer.transform.localPosition = new Vector3(left + BoardPad, bottom + foot - 0.1f, 0f);
        BoardRight = right;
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
