using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 크기 제한 없는 조각 격자판. 칸은 조각을 붙일 때만 생긴다 (빈 판이면 시작 칸 하나만 보임).
/// 셀 좌표: (0, 0)이 화면 왼쪽 위 기준점, x는 오른쪽, y는 아래로 증가. 음수 좌표도 가능.
/// 닫혀 있을 땐 모양에 딱 맞는 작은 판, 인벤토리를 열면 크기가 고정된 큰 판이 되고 마우스 휠로 확대/축소.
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

    [Header("인벤토리 열었을 때")]
    [Tooltip("칸이 보이는 영역 크기 (월드 단위, 제목/아래 글 제외). 열려 있는 동안 고정")]
    public Vector2 openBoardSize = new Vector2(12f, 12f);
    [SerializeField] private float minZoom = 0.3f;
    [SerializeField] private float maxZoom = 2.5f;
    [Tooltip("휠 한 칸에 몇 배씩")]
    [SerializeField] private float zoomStep = 1.15f;

    [Header("References")]
    public Camera targetCamera;
    public SpriteRenderer cellPrefab;

    readonly Dictionary<Vector2Int, SpriteRenderer> cellViews = new();
    private Transform content; // 칸/붙일 수 있는 칸의 부모. 열었을 때 이걸 키우고 옮겨서 확대/축소
    private float zoom = 1f;   // 열었을 때 배율 (닫았다 열어도 유지)

    float Step => cellSize + spacing;

    /// <summary>지금 칸 하나의 화면 배율 (들고 있는 조각 미리보기를 판과 같은 크기로)</summary>
    public float ZoomScale => Content.localScale.x;

    private Transform Content
    {
        get
        {
            if (content != null) return content;
            content = new GameObject("Content").transform;
            content.SetParent(transform, false);
            return content;
        }
    }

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
        view = Instantiate(cellPrefab, Content);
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
    private Rect viewRect; // 칸이 보이는 영역 (이 오브젝트 로컬). 밖으로 나간 칸은 숨김
    private TextMesh title, footer;
    private readonly Dictionary<Vector2Int, SpriteRenderer> hints = new();

    /// <summary>판 오른쪽 끝 (로컬 x). 인벤토리 창이 이 오른쪽에 붙음</summary>
    public float BoardRight { get; private set; }

    // 인벤토리가 열렸는지 = 아래 글이 보이는지 (InventoryManager가 열 때 SetFooter, 닫을 때 SetFooter(null))
    private bool Open => footer != null && footer.gameObject.activeSelf;

    /// <summary>열린 큰 판의 칸 영역 위에 있는지 (휠 확대, 설치/제거 판정)</summary>
    public bool ViewContains(Vector2 world)
    {
        return Open && viewRect.Contains(transform.InverseTransformPoint(world));
    }

    /// <summary>마우스 휠 값만큼 확대(+)/축소(-). 판 가운데 기준</summary>
    public void Zoom(float wheel)
    {
        zoom = Mathf.Clamp(zoom * Mathf.Pow(zoomStep, wheel), minZoom, maxZoom);
        RefreshBoard();
    }

    /// <summary>붙일 수 있는 칸에 옅은 테두리 표시. null이면 지움 (인벤토리 닫을 때)</summary>
    public void SetHints(IEnumerable<Vector2Int> cells)
    {
        foreach (var h in hints.Values) if (h != null) Destroy(h.gameObject);
        hints.Clear();
        if (cells != null)
            foreach (var c in cells)
            {
                var h = UIPanel.Create("Hint", Content, Vector2.one * cellSize, HintColor, BoardOrder + 2, outline: true);
                h.transform.localPosition = CellToLocal(c);
                hints[c] = h;
            }
        RefreshBoard();
    }

    /// <summary>판 아래 글 (공 속도/튕김). null이면 제목과 같이 숨김 = 인벤토리 닫힘 (작은 판으로)</summary>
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

    // 닫힘: 칸 + 붙일 수 있는 칸에 딱 맞는 작은 판 (배율 1)
    // 열림: openBoardSize로 고정된 큰 판, 모양 가운데를 판 가운데에 두고 zoom배
    private void RefreshBoard()
    {
        EnsureBoard();
        var keys = cellViews.Keys.Concat(hints.Keys).ToList();
        boardBack.enabled = boardEdge.enabled = keys.Count > 0;
        if (keys.Count == 0) return;

        // 모양을 감싸는 사각형 (content 로컬, 배율 1 기준)
        float minX = keys.Min(k => k.x) * Step, maxX = (keys.Max(k => k.x) + 1) * Step - spacing;
        float minY = -((keys.Max(k => k.y) + 1) * Step - spacing), maxY = -keys.Min(k => k.y) * Step;

        float left, right, top, bottom; // 판 전체 (제목/아래 글 포함)
        Rect view;                      // 칸이 보이는 영역
        if (Open)
        {
            left = 0f;
            right = openBoardSize.x;
            top = 0f;
            bottom = -(HeadHeight + openBoardSize.y + FootHeight);
            view = new Rect(0f, -HeadHeight - openBoardSize.y, openBoardSize.x, openBoardSize.y);
            var shapeCenter = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            Content.localScale = Vector3.one * zoom;
            Content.localPosition = view.center - shapeCenter * zoom;
        }
        else
        {
            left = minX - BoardPad;
            right = maxX + BoardPad;
            top = maxY + BoardPad;
            bottom = minY - BoardPad;
            view = Rect.MinMaxRect(left, bottom, right, top);
            Content.localScale = Vector3.one;
            Content.localPosition = Vector3.zero;
        }

        boardBack.transform.localPosition = boardEdge.transform.localPosition = new Vector3((left + right) * 0.5f, (top + bottom) * 0.5f, 0f);
        boardBack.size = boardEdge.size = new Vector2(right - left, top - bottom);
        viewRect = view;
        // 판 밖으로 조금이라도 나간 칸은 숨김
        // ponytail: SpriteMask(스텐실)로 자르면 렌더러/후처리 설정에 따라 칸 그래픽이 깨져서 칸 단위로 숨김. 경계에서 칸이 반만 보이는 건 없음
        foreach (var (c, r) in cellViews) r.enabled = CellInView(c, view);
        foreach (var (c, r) in hints) r.enabled = CellInView(c, view);
        title.transform.localPosition = new Vector3(left + BoardPad, top - 0.12f, 0f);
        footer.transform.localPosition = new Vector3(left + BoardPad, bottom + FootHeight - 0.1f, 0f);
        BoardRight = right;
    }

    // 칸 하나(확대 반영)가 영역 안에 통째로 들어가는지 (이 오브젝트 로컬)
    private bool CellInView(Vector2Int c, Rect view)
    {
        float s = Content.localScale.x;
        Vector2 center = (Vector2)Content.localPosition + (Vector2)CellToLocal(c) * s;
        float half = cellSize * 0.5f * s - 0.001f; // 경계에 딱 붙은 칸은 보이게
        return view.Contains(center - new Vector2(half, half)) && view.Contains(center + new Vector2(half, half));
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

    // 칸 좌표 ↔ content 로컬 (배율 1 기준). 월드 변환은 content를 거쳐서 확대/이동이 반영됨
    public Vector3 CellToLocal(Vector2Int cell)
    {
        float half = cellSize * 0.5f;
        return new Vector3(cell.x * Step + half, -(cell.y * Step + half), 0f);
    }

    public Vector3 CellToWorld(Vector2Int cell) =>
        Content.TransformPoint(CellToLocal(cell));

    public Vector2Int WorldToCell(Vector3 world)
    {
        Vector3 local = Content.InverseTransformPoint(world);
        int x = Mathf.FloorToInt(local.x / Step);
        int y = Mathf.FloorToInt(-local.y / Step);
        return new Vector2Int(x, y);
    }
}
