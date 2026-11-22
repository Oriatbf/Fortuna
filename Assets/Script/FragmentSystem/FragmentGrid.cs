using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 크기 제한 없는 조각 격자판. 칸은 조각을 붙일 때만 생긴다 (빈 판이면 시작 칸 하나만 보임).
/// 셀 좌표: (0, 0)이 기준점, x는 오른쪽, y는 아래로 증가. 음수 좌표도 가능.
/// 닫혀 있을 땐 모양에 딱 맞는 작은 판, 인벤토리를 열면 크기가 고정된 큰 판이 되고 마우스 휠로 확대/축소.
/// 그림은 InventoryCanvas 프리팹(Canvas)에 그림. 크기/색/배치는 프리팹에서 고침.
/// </summary>
public class FragmentGrid : MonoBehaviour
{
    [Tooltip("첫 조각은 이 칸을 덮어야 붙일 수 있음")]
    public Vector2Int startCell = new Vector2Int(2, 2);

    [Header("References")]
    [Tooltip("비우면 Camera.main. 캔버스(Screen Space - Camera)가 이 카메라에 붙음")]
    public Camera targetCamera;
    [Tooltip("월드에 그리는 칸 (공 모양, 필드 조각). 조각판 UI 칸은 InventoryCanvas 프리팹의 Cell Template")]
    public SpriteRenderer cellPrefab;
    [Tooltip("씬에 놓은 InventoryCanvas를 그대로 씀. 프리팹 에셋을 넣으면 복제해서 씀. 비우면 Resources/InventoryCanvas를 복제")]
    [SerializeField] private InventoryCanvas inventoryCanvas;

    readonly Dictionary<Vector2Int, Image> cellViews = new();
    readonly Dictionary<Vector2Int, Image> hints = new();
    private InventoryCanvas view;
    private float zoom = 1f; // 열었을 때 배율 (닫았다 열어도 유지)

    /// <summary>UI 인스턴스. 처음 쓸 때 만듦 (다른 스크립트의 Start 순서와 상관없게)</summary>
    public InventoryCanvas View
    {
        get
        {
            if (view != null) return view;
            var src = inventoryCanvas != null ? inventoryCanvas : Resources.Load<InventoryCanvas>("InventoryCanvas");
            if (src == null)
                Debug.LogError("[FragmentGrid] InventoryCanvas가 없음. 씬에 놓고 연결하거나 Tools > Fortuna > 인벤토리 UI 프리팹 다시 만들기");
            view = src.gameObject.scene.IsValid() ? src : Instantiate(src); // 씬에 있는 건 그대로, 프리팹 에셋이면 복제 (에셋을 직접 고치지 않게)
            view.name = "InventoryCanvas";
            view.canvas.worldCamera = targetCamera != null ? targetCamera : Camera.main;
            view.boardTitle.gameObject.SetActive(false);
            view.boardFooter.gameObject.SetActive(false);
            view.tray.SetActive(false);
            return view;
        }
    }

    public float CellSize => View.cellSize;
    public float Step => View.cellSize + View.spacing;

    /// <summary>지금 칸 하나의 화면 배율 (들고 있는 조각 미리보기를 판과 같은 크기로)</summary>
    public float ZoomScale => View.content.localScale.x;

    // 인벤토리가 열렸는지 = 아래 글이 보이는지 (InventoryManager가 열 때 SetFooter, 닫을 때 SetFooter(null))
    private bool Open => View.boardFooter.gameObject.activeSelf;

    // ───────────────────────── 칸 표시 ─────────────────────────

    /// <summary>칸 표시를 가져오거나 없으면 빈 칸 색으로 만든다</summary>
    public Image GetOrCreateView(Vector2Int c)
    {
        if (cellViews.TryGetValue(c, out var cell)) return cell;
        cell = NewCell(View.cellTemplate, c);
        cell.name = $"Cell_{c.x}_{c.y}";
        cellViews[c] = cell;
        RefreshBoard();
        return cell;
    }

    public void RemoveView(Vector2Int c)
    {
        if (cellViews.Remove(c, out var cell) && cell != null) Destroy(cell.gameObject);
        RefreshBoard();
    }

    public bool TryGetCellView(Vector2Int c, out Image cell) => cellViews.TryGetValue(c, out cell);

    private Image NewCell(Image template, Vector2Int c)
    {
        var cell = Instantiate(template, View.content);
        cell.rectTransform.anchoredPosition = CellToLocal(c);
        cell.rectTransform.sizeDelta = Vector2.one * CellSize;
        return cell;
    }

    // ───────────────────────── 판 (붙일 수 있는 칸, 아래 글, 확대) ─────────────────────────

    /// <summary>열린 큰 판의 칸 영역 위에 있는지 (휠 확대, 설치/제거 판정). screen = 마우스 화면 좌표</summary>
    public bool ViewContains(Vector2 screen) =>
        Open && RectTransformUtility.RectangleContainsScreenPoint(View.viewport, screen, View.EventCamera);

    /// <summary>마우스 휠 값만큼 확대(+)/축소(-). 판 가운데 기준</summary>
    public void Zoom(float wheel)
    {
        zoom = Mathf.Clamp(zoom * Mathf.Pow(View.zoomStep, wheel), View.minZoom, View.maxZoom);
        RefreshBoard();
    }

    /// <summary>붙일 수 있는 칸에 옅은 테두리 표시. null이면 지움 (인벤토리 닫을 때)</summary>
    public void SetHints(IEnumerable<Vector2Int> cells)
    {
        foreach (var h in hints.Values) if (h != null) Destroy(h.gameObject);
        hints.Clear();
        if (cells != null)
            foreach (var c in cells)
                hints[c] = NewCell(View.hintTemplate, c);
        RefreshBoard();
    }

    private Image frame; // 모양이 넘어선 크기 구간 경계 (InventoryManager가 정함)

    /// <summary>칸 영역(area, 칸 좌표) 둘레에 테두리. 모양이 넘어선 크기 구간(4x4, 5x5 ...) 표시용. null이면 숨김</summary>
    public void SetFrame(RectInt? area, Color color)
    {
        if (frame == null)
        {
            frame = Instantiate(View.hintTemplate, View.content);
            frame.name = "SizeFrame";
            frame.pixelsPerUnitMultiplier = 1.5f; // 칸 테두리보다 굵게
        }
        frame.gameObject.SetActive(area.HasValue);
        if (area is not RectInt a) return;
        frame.transform.SetAsLastSibling(); // 칸 위에 (튀어나온 칸을 가로지르는 선이 보이게)
        float pad = View.spacing;
        var min = new Vector2(a.xMin * Step - pad, -(a.yMax * Step - View.spacing) - pad); // 왼쪽 아래 (y는 위가 +)
        var max = new Vector2(a.xMax * Step - View.spacing + pad, -a.yMin * Step + pad);  // 오른쪽 위
        frame.rectTransform.anchoredPosition = (min + max) * 0.5f;
        frame.rectTransform.sizeDelta = max - min;
        frame.color = color;
    }

    /// <summary>판 아래 글 (공 속도/튕김). null이면 제목과 같이 숨김 = 인벤토리 닫힘 (작은 판으로)</summary>
    public void SetFooter(string text, Color color)
    {
        bool show = text != null;
        View.boardTitle.gameObject.SetActive(show);
        View.boardFooter.gameObject.SetActive(show);
        if (show) { View.boardFooter.text = text; View.boardFooter.color = color; }
        RefreshBoard();
    }

    // 판 = 액자 그림(비율 유지), 칸은 액자 안쪽(frameInner)에 모양 가운데를 맞춰 그림. 안쪽 밖은 RectMask2D가 자름
    // 닫힘: 모양이 안쪽에 딱 들어가는 작은 액자 (칸 배율 1)
    // 열림: openFrameWidth로 고정된 큰 액자, 칸은 zoom배
    private void RefreshBoard()
    {
        var v = View;
        var keys = cellViews.Keys.Concat(hints.Keys).ToList();
        v.board.gameObject.SetActive(keys.Count > 0);
        if (keys.Count == 0) return;

        // 모양을 감싸는 사각형 (content 로컬, 배율 1 기준. y는 위가 +)
        float minX = keys.Min(k => k.x) * Step, maxX = (keys.Max(k => k.x) + 1) * Step - v.spacing;
        float minY = -((keys.Max(k => k.y) + 1) * Step - v.spacing), maxY = -keys.Min(k => k.y) * Step;

        Rect inner = v.frameInner;
        float pad = v.boardPad * 2f;
        float frameScale = Open // 그림 1픽셀이 캔버스 몇 픽셀인지
            ? v.openFrameWidth / v.frameSize.x
            : Mathf.Max((maxX - minX + pad) / inner.width, (maxY - minY + pad) / inner.height, v.closedMinScale);
        float cellScale = Open ? zoom : 1f;

        Vector2 viewSize = inner.size * frameScale;
        var shapeCenter = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        v.viewport.anchoredPosition = new Vector2(inner.x, -inner.y) * frameScale;
        v.viewport.sizeDelta = viewSize;
        v.content.localScale = Vector3.one * cellScale;
        v.content.anchoredPosition = new Vector2(viewSize.x * 0.5f, -viewSize.y * 0.5f) - shapeCenter * cellScale;
        v.board.preferredWidth = v.frameSize.x * frameScale;
        v.board.preferredHeight = v.frameSize.y * frameScale;
    }

    // ───────────────────────── 좌표 ─────────────────────────

    // 칸 좌표 → content 로컬 (칸 가운데, 배율 1 기준)
    public Vector2 CellToLocal(Vector2Int cell)
    {
        float half = CellSize * 0.5f;
        return new Vector2(cell.x * Step + half, -(cell.y * Step + half));
    }

    /// <summary>칸 가운데의 월드 위치 (확대/이동 반영). 들고 있는 조각 미리보기 배치용</summary>
    public Vector3 CellToWorld(Vector2Int cell) => View.content.TransformPoint(CellToLocal(cell));

    /// <summary>화면 좌표 → 칸. shift(칸 단위)만큼 마우스를 당겨서 계산 (짝수 폭 조각의 가운데 맞추기)</summary>
    public Vector2Int ScreenToCell(Vector2 screen, Vector2 shift = default)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(View.content, screen, View.EventCamera, out var local);
        local -= new Vector2(shift.x * Step, -shift.y * Step); // 격자판 y는 아래로 증가
        return new Vector2Int(Mathf.FloorToInt(local.x / Step), Mathf.FloorToInt(-local.y / Step));
    }
}
