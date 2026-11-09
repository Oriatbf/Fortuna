using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 인벤토리 매니저 (InventoryManager.Inst로 접근). I키로 여닫는 인벤토리. 먹은 조각 목록을 보여주고 (격자판은 항상 보임),
/// 조각을 클릭 → 격자판 위에서 클릭하면 설치한다. 우클릭은 선택 취소.
/// 선택 중이 아닐 때 격자판의 조각을 우클릭하면 제거되어 목록으로 돌아온다.
/// </summary>
public class InventoryManager : Singleton<InventoryManager>
{
    [SerializeField] private CircleGrid grid; // 비우면 씬에서 찾음
    [SerializeField] private int itemsPerRow = 6;
    [SerializeField] private float flashDuration = 0.3f; // 능력 발동 시 반짝이는 시간
    [SerializeField] private float flashScale = 1.3f;    // 반짝일 때 칸 크기 배율

    // ponytail: 회전 없음
    private readonly List<FragmentData> items = new();                    // 먹은 조각
    private readonly Dictionary<Vector2Int, FragmentData> placed = new(); // 설치된 칸
    private readonly List<GameObject> trayViews = new();                  // items와 같은 순서
    private int selected = -1;
    private GameObject ghost; // 마우스를 따라다니는 선택한 조각


    public bool IsOpen { get; private set; }

    // 플레이어 조작(이동/발사)을 막아야 하는지: 인벤토리나 디버그 콘솔이 열려 있을 때
    // static이라 씬에 인벤토리가 없어도 Inst 에러 없이 바로 확인 가능
    public static bool BlocksPlayerInput => isAnyOpen || T_DebugConsole.IsOpen;
    private static bool isAnyOpen;

    public FragmentData[] PlacedFragments => placed.Values.Distinct().ToArray(); // 격자판에 설치된 조각 (능력 발동 대상)
    public SpriteRenderer CellPrefab => grid.cellPrefab;

    void Awake()
    {
        if (grid == null) grid = FindAnyObjectByType<CircleGrid>();
        isAnyOpen = false; // Domain Reload를 꺼도 이전 플레이 값이 남지 않게
    }

    void OnDestroy() => isAnyOpen = false; // 열린 채로 씬이 바뀌어도 조작이 막힌 채로 남지 않게

    // static 이벤트라 Domain Reload를 꺼도 구독이 남지 않게 꼭 해제
    void OnEnable() => FragmentData.Activated += Flash;
    void OnDisable() => FragmentData.Activated -= Flash;

    // 능력이 발동한 조각의 격자판 칸을 잠깐 하얗게 + 크게
    void Flash(FragmentData data)
    {
        var cells = CellsOf(data);
        if (cells.Count > 0) StartCoroutine(FlashRoutine(cells, data));
    }

    IEnumerator FlashRoutine(List<Vector2Int> cells, FragmentData data)
    {
        for (float t = 0f; t < flashDuration; t += Time.deltaTime)
        {
            float k = 1f - t / flashDuration; // 1 → 0 으로 줄어듦
            SetFlash(cells, data, Color.Lerp(data.color, Color.white, k), Mathf.Lerp(1f, flashScale, k));
            yield return null;
        }
        SetFlash(cells, data, data.color, 1f); // 원래대로
    }

    void SetFlash(List<Vector2Int> cells, FragmentData data, Color color, float scale)
    {
        foreach (var c in cells)
        {
            // 반짝이는 도중 제거됐으면 건드리지 않음 (빈 칸 색이 덮어써지지 않게)
            if (!placed.TryGetValue(c, out var d) || d != data || !grid.TryGetCellView(c, out var view)) continue;
            view.color = color;
            view.transform.localScale = Vector3.one * (grid.cellSize * scale);
        }
    }

    List<Vector2Int> CellsOf(FragmentData data) =>
        placed.Where(kv => kv.Value == data).Select(kv => kv.Key).ToList();

    // 격자판에서 조각을 빼서 인벤토리 목록으로 되돌림
    void Remove(FragmentData data)
    {
        foreach (var c in CellsOf(data))
        {
            placed.Remove(c);
            if (!grid.TryGetCellView(c, out var view)) continue;
            view.color = grid.cellPrefab.color; // 빈 칸 색
            view.transform.localScale = Vector3.one * grid.cellSize;
        }
        items.Add(data);
        RefreshTray();
    }

    public void Add(FragmentData data)
    {
        items.Add(data);
        RefreshTray();
    }

    void Update()
    {
        if (T_DebugConsole.IsOpen) return; // 명령어에 i를 쳐도 인벤토리가 안 열리게
        if (Input.GetKeyDown(KeyCode.I)) SetOpen(!IsOpen);
        if (!IsOpen)
        {
            CheckPlayerKeyCasts(); // 인벤토리가 열려 있을 땐 시전 안 함
            return;
        }

        Vector2 mouse = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        if (selected >= 0) DragSelected(mouse);
        else if (Input.GetMouseButtonDown(0)) Select(PickTrayItem(mouse));
        else if (Input.GetMouseButtonDown(1) && placed.TryGetValue(grid.WorldToCell(mouse), out var data)) Remove(data);

        UpdateTooltip(mouse);
    }

    private Transform player; // 플레이어 시전 위치 (처음 쓸 때 찾음)

    // 격자판에 설치된 조각 중 "플레이어 시전"(CastOrigin.Player) 키 조건이 있으면 플레이어 위치에서 바로 발동
    // 공에서 발동(CastOrigin.Balls)은 각 Ball이 처리
    void CheckPlayerKeyCasts()
    {
        if (!Input.anyKeyDown) return;
        foreach (var data in placed.Values.Distinct())
        {
            if (data.conditions == null) continue;
            foreach (var c in data.conditions)
            {
                if (c is not KeyBindingCondition k || k.origin != CastOrigin.Player || !Input.GetKeyDown(k.key)) continue;
                if (player == null)
                {
                    var p = FindAnyObjectByType<PlayerMovement>();
                    if (p == null) return;
                    player = p.transform;
                }
                // 공이 없으니 빈 컨텍스트에 플레이어 위치만 담아서 발동 (효과는 ctx.Position을 씀)
                var ctx = new BallContext(0, null) { pressedKey = k.key, castOrigin = CastOrigin.Player, castPosition = player.position };
                if (data.TryActivate(BallEventType.KeyPressed, ctx))
                    Debug.Log($"[Fragment] {data.displayName} 시전 ({k.key})");
                break; // 한 조각은 한 번만
            }
        }
    }

    private Object tooltipOwner; // 지금 설명을 띄운 대상 (목록 칸 오브젝트 또는 설치된 조각)

    // 목록이나 격자판의 조각에 마우스를 올리면 설명 표시. 설치하려고 들고 있을 땐 숨김
    void UpdateTooltip(Vector2 mouse)
    {
        Object owner = null;
        FragmentData data = null;
        if (selected < 0)
        {
            int i = PickTrayItem(mouse);
            if (i >= 0) { owner = trayViews[i]; data = items[i]; } // 목록 칸마다 owner가 달라야 옮겨 다닐 때 내용이 바뀜
            else if (placed.TryGetValue(grid.WorldToCell(mouse), out var p)) { owner = p; data = p; }
        }

        if (tooltipOwner != null && tooltipOwner != owner) FragmentTooltip.Hide(tooltipOwner);
        if (owner != null) FragmentTooltip.Show(owner, data);
        tooltipOwner = owner;
    }

    void SetOpen(bool open)
    {
        IsOpen = open; // 격자판은 항상 보이고, 조각 목록과 설치만 열렸을 때 동작
        isAnyOpen = open;
        Select(-1);
        if (!open && tooltipOwner != null) FragmentTooltip.Hide(tooltipOwner); // 닫으면 설명도 닫기
        if (!open) tooltipOwner = null;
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
        Vector2Int offset = PlacementOffset(data, mouse); // 칸 c는 c + offset 자리에 놓임
        var renderers = ghost.GetComponentsInChildren<SpriteRenderer>(); // cells와 같은 순서

        bool canPlace = true;
        for (int i = 0; i < data.cells.Length; i++)
        {
            Vector2Int target = data.cells[i] + offset;
            canPlace &= grid.IsUsable(target) && !placed.ContainsKey(target);
            renderers[i].transform.position = grid.CellToWorld(target);
        }

        Color color = canPlace ? data.color : Color.red;
        color.a = 0.7f;
        foreach (var r in renderers) r.color = color;

        if (Input.GetMouseButtonDown(1)) Select(-1);
        else if (Input.GetMouseButtonDown(0) && canPlace) Place(data, offset);
    }

    // 마우스가 조각 모양의 가운데에 오도록, 조각 칸 좌표 → 격자판 칸 좌표로 옮기는 양
    // 모양 폭이 짝수면 가운데가 칸 경계라서, 마우스를 반 칸 당겨서 계산해야 양쪽이 고르게 맞음
    Vector2Int PlacementOffset(FragmentData data, Vector2 mouse)
    {
        Vector2 center = data.CellCenter;
        Vector2Int pivot = Vector2Int.FloorToInt(center);
        Vector2 frac = center - pivot; // 0 또는 0.5
        float step = grid.cellSize + grid.spacing;
        Vector2Int hovered = grid.WorldToCell(mouse - new Vector2(frac.x * step, -frac.y * step)); // 격자판 y는 아래로 증가
        return hovered - pivot;
    }

    void Place(FragmentData data, Vector2Int offset)
    {
        foreach (var c in data.cells)
        {
            Vector2Int target = c + offset;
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
            view.transform.SetParent(grid.transform, true); // 격자판 자식이라 카메라가 움직여도 같이 따라감
            trayViews.Add(view);
        }
    }

    GameObject CreateView(FragmentData data, float alpha)
    {
        var root = new GameObject(data.displayName);
        Color color = data.color;
        color.a = alpha;
        // 한쪽에 몰린 모양도 3x3 칸의 가운데에 오게 (모양 가운데 → (1,1) 자리로)
        float step = grid.cellSize + grid.spacing;
        Vector2 shift = Vector2.one - data.CellCenter;
        Vector3 centerShift = new(shift.x * step, -shift.y * step, 0f);
        foreach (var c in data.cells)
        {
            var cell = Instantiate(grid.cellPrefab, root.transform);
            cell.transform.localPosition = grid.CellToLocal(c) + centerShift;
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
