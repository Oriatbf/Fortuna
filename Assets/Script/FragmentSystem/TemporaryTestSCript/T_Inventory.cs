using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// I키로 여닫는 인벤토리. 먹은 조각 목록과 CircleGrid 격자판을 보여주고,
/// 조각을 클릭 → 격자판 위에서 클릭하면 설치한다. 우클릭은 선택 취소.
/// </summary>
public class T_Inventory : MonoBehaviour
{
    [SerializeField] private CircleGrid grid; // 비우면 씬에서 찾음
    [SerializeField] private int itemsPerRow = 6;

    // ponytail: 회전/설치 취소 없음. 필요해지면 Place 반대로 placed에서 빼면 됨
    private readonly List<FragmentData> items = new();                    // 먹은 조각
    private readonly Dictionary<Vector2Int, FragmentData> placed = new(); // 설치된 칸
    private readonly List<GameObject> trayViews = new();                  // items와 같은 순서
    private int selected = -1;
    private GameObject ghost; // 마우스를 따라다니는 선택한 조각

    private static readonly Vector2Int Pivot = new(1, 1); // GetCell 3x3의 가운데 칸을 마우스 위치에

    public bool IsOpen { get; private set; }
    public FragmentData[] PlacedFragments => placed.Values.Distinct().ToArray(); // 격자판에 설치된 조각 (능력 발동 대상)
    public SpriteRenderer CellPrefab => grid.cellPrefab;

    void Awake()
    {
        if (grid == null) grid = FindAnyObjectByType<CircleGrid>();
    }

    void Start()
    {
        grid.gameObject.SetActive(false); // 인벤토리를 열 때만 보임
    }

    public void Add(FragmentData data)
    {
        items.Add(data);
        RefreshTray();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.I)) SetOpen(!IsOpen);
        if (!IsOpen) return;

        Vector2 mouse = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        if (selected >= 0) DragSelected(mouse);
        else if (Input.GetMouseButtonDown(0)) Select(PickTrayItem(mouse));
    }

    void SetOpen(bool open)
    {
        IsOpen = open;
        grid.gameObject.SetActive(open);
        Select(-1);
    }

    void Select(int index)
    {
        if (ghost != null) Destroy(ghost);
        selected = index;
        if (index >= 0) ghost = CreateView(items[index], 0.7f);
        RefreshTray();
    }

    void DragSelected(Vector2 mouse)
    {
        var data = items[selected];
        Vector2Int hovered = grid.WorldToCell(mouse);
        var renderers = ghost.GetComponentsInChildren<SpriteRenderer>(); // cells와 같은 순서

        bool canPlace = true;
        for (int i = 0; i < data.cells.Length; i++)
        {
            Vector2Int target = hovered + data.cells[i] - Pivot;
            canPlace &= grid.IsUsable(target) && !placed.ContainsKey(target);
            renderers[i].transform.position = grid.CellToWorld(target);
        }

        Color color = canPlace ? data.color : Color.red;
        color.a = 0.7f;
        foreach (var r in renderers) r.color = color;

        if (Input.GetMouseButtonDown(1)) Select(-1);
        else if (Input.GetMouseButtonDown(0) && canPlace) Place(data, hovered);
    }

    void Place(FragmentData data, Vector2Int hovered)
    {
        foreach (var c in data.cells)
        {
            Vector2Int target = hovered + c - Pivot;
            placed[target] = data;
            if (grid.TryGetCellView(target, out var view)) view.color = data.color;
        }
        items.RemoveAt(selected);
        Select(-1);
    }

    // ───────────────────────── 목록 표시 ─────────────────────────

    void RefreshTray()
    {
        foreach (var v in trayViews) Destroy(v);
        trayViews.Clear();
        if (!IsOpen) return;

        grid.AnchorToTopLeft(); // 처음 열 때 격자판 위치가 아직 안 잡혀 있을 수 있음
        float step = grid.cellSize + grid.spacing;
        float slot = 4 * step; // 조각 하나(최대 3칸) + 여백
        Vector3 origin = grid.transform.position + new Vector3(grid.Size * step + 0.5f, 0f, 0f); // 격자판 오른쪽

        for (int i = 0; i < items.Count; i++)
        {
            var view = CreateView(items[i], i == selected ? 0.3f : 1f);
            view.transform.position = origin + new Vector3(i % itemsPerRow * slot, -(i / itemsPerRow) * slot, 0f);
            trayViews.Add(view);
        }
    }

    GameObject CreateView(FragmentData data, float alpha)
    {
        var root = new GameObject(data.displayName);
        Color color = data.color;
        color.a = alpha;
        foreach (var c in data.cells)
        {
            var cell = Instantiate(grid.cellPrefab, root.transform);
            cell.transform.localPosition = grid.CellToLocal(c);
            cell.transform.localScale = Vector3.one * grid.cellSize;
            cell.color = color;
            cell.sortingOrder = 10; // 격자판 위에 그리기
        }
        return root;
    }

    int PickTrayItem(Vector2 mouse)
    {
        for (int i = 0; i < trayViews.Count; i++)
            foreach (var cell in trayViews[i].GetComponentsInChildren<SpriteRenderer>())
                if (cell.bounds.Contains(new Vector3(mouse.x, mouse.y, cell.bounds.center.z)))
                    return i;
        return -1;
    }
}
