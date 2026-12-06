using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인벤토리 매니저 (InventoryManager.Inst로 접근). I키로 여닫는 인벤토리. 먹은 조각 목록을 보여주고 (격자판은 항상 보임),
/// 조각을 클릭 → 격자판 위에서 클릭하면 설치한다. 들고 있을 때 R은 시계 방향 회전, 우클릭은 선택 취소.
/// 격자판은 크기 제한이 없고, 첫 조각은 시작 칸을 덮어야 하며 그 뒤로는 이미 붙인 칸에 맞닿게만 붙일 수 있다.
/// 붙인 모양이 그대로 공 모양이 된다 (PlacedCells → Ball).
/// 선택 중이 아닐 때 격자판의 조각을 우클릭하면 제거되어 목록으로 돌아온다.
/// </summary>
public class InventoryManager : Singleton<InventoryManager>
{
    [SerializeField] private FragmentGrid grid; // 비우면 씬에서 찾음
    [SerializeField] private int itemsPerRow = 6;
    [SerializeField] private float flashDuration = 0.3f; // 능력 발동 시 반짝이는 시간
    [SerializeField] private float flashScale = 1.3f;    // 반짝일 때 칸 크기 배율

    [Header("무게")]
    [SerializeField] private float weightLimit = 5f;      // 격자판에 설치한 조각 무게 합이 이 배수를 넘을 때마다 한 단계씩 느려짐 (인벤토리에만 있는 조각은 상관없음)
    [SerializeField] private float slowPerStep = 0.1f;    // 한 단계당 느려지는 비율 (5 넘으면 10%, 10 넘으면 20% ...)
    [SerializeField, Range(0.05f, 1f)] private float minSpeedMultiplier = 0.3f; // 아무리 무거워도 이 배율 아래로는 안 느려짐
    private float PlacedWeight => placed.Values.Distinct().Sum(d => d.weight);

    // 이동 속도/차징 속도 배율 (1 = 정상). static이라 씬에 인벤토리가 없어도 1
    public static float SpeedMultiplier { get; private set; } = 1f;

    private readonly List<FragmentData> items = new();                    // 먹은 조각
    private readonly Dictionary<Vector2Int, FragmentData> placed = new(); // 설치된 칸
    private int selected = -1;
    private RectTransform ghost; // 마우스를 따라다니는 선택한 조각 (InventoryCanvas.ghost 아래)


    public bool IsOpen { get; private set; }
    public int ItemCount => items.Count; // 아직 설치하지 않은 조각 수

    // 플레이어 조작(이동/발사)을 막아야 하는지: 인벤토리나 디버그 콘솔이 열려 있을 때
    // static이라 씬에 인벤토리가 없어도 Inst 에러 없이 바로 확인 가능
    public static bool BlocksPlayerInput => isAnyOpen || T_DebugConsole.IsOpen || FragmentPicker.IsOpen || SettingUI.IsOpen || EndingComic.IsPlaying;
    private static bool isAnyOpen;

    public FragmentData[] PlacedFragments => placed.Values.Distinct().ToArray(); // 격자판에 설치된 조각 (능력 발동 대상)
    public IReadOnlyDictionary<Vector2Int, FragmentData> PlacedCells => placed;   // 붙인 칸 모양 (공 모양)
    public SpriteRenderer CellPrefab => grid.cellPrefab;

    void Awake()
    {
        if (grid == null) grid = FindAnyObjectByType<FragmentGrid>();
        isAnyOpen = false; // Domain Reload를 꺼도 이전 플레이 값이 남지 않게
        SpeedMultiplier = 1f;
    }

    void Start() => ShowStartCell();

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
            view.rectTransform.localScale = Vector3.one * scale;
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
            grid.RemoveView(c);
        }
        ShowStartCell();
        UpdateWeight();
        items.Add(data);
        RefreshTray();
    }

    public void Add(FragmentData data)
    {
        items.Add(data);
        RefreshTray();
    }

    // 설치/제거할 때마다 다시 계산
    void UpdateWeight()
    {
        int steps = Mathf.Max(0, Mathf.CeilToInt(PlacedWeight / weightLimit) - 1); // 5 → 0, 6~10 → 1, 11~15 → 2
        SpeedMultiplier = Mathf.Clamp(1f - steps * slowPerStep, minSpeedMultiplier, 1f);
    }

    void Update()
    {
        if (T_DebugConsole.IsOpen || FragmentPicker.IsOpen || SettingUI.IsOpen || GameOverUI.IsOpen) return; // 명령어에 i를 쳐도 / 조각 고르는 중 / 설정 중 / 게임 오버엔 인벤토리가 안 열리게
        if (Input.GetKeyDown(KeyCode.I)) SetOpen(!IsOpen);
        if (!IsOpen)
        {
            CheckPlayerKeyCasts(); // 인벤토리가 열려 있을 땐 시전 안 함
            return;
        }

        Vector2 mouse = Input.mousePosition; // 화면 좌표 (조각판/창이 Canvas라서)
        bool onBoard = grid.ViewContains(mouse); // 확대해서 판 밖으로 나간(안 보이는) 칸은 건드리지 않게
        if (onBoard && Input.mouseScrollDelta.y != 0f) grid.Zoom(Input.mouseScrollDelta.y);
        if (selected >= 0) DragSelected(mouse, onBoard);
        else if (Input.GetMouseButtonDown(0))
        {
            int pick = PickTrayItem(mouse);
            if (pick >= 0) PlayClick(); // 빈 곳 클릭은 소리 없음
            Select(pick);
        }
        else if (Input.GetMouseButtonDown(1) && onBoard && placed.TryGetValue(grid.ScreenToCell(mouse), out var data))
        {
            PlayClick();
            Remove(data);
        }

        UpdateTooltip(mouse);
    }

    private Transform player; // 플레이어 시전 위치 (처음 쓸 때 찾음)

    private readonly List<FragmentData> armed = new(); // 키로 장전해서 다음 공에 부여할 조각
    public bool IsArmed(FragmentData data) => armed.Contains(data);

    /// <summary>장전된 조각을 꺼내고 비움 (PlayerShooter가 쏠 때). 그새 조각판에서 뗀 조각은 빼고, 없으면 null</summary>
    public List<FragmentData> TakeArmed()
    {
        var list = armed.Where(placed.ContainsValue).ToList();
        armed.Clear();
        return list.Count > 0 ? list : null;
    }

    // 격자판에 설치된 조각 중 "플레이어 시전"(CastOrigin.Player) 키 조건이 있으면 플레이어 위치에서 바로 발동
    // "다음 공에 부여"(CastOrigin.NextShot)는 장전만 해 둠. 공에서 발동(CastOrigin.Balls)은 각 Ball이 처리
    void CheckPlayerKeyCasts()
    {
        foreach (var data in placed.Values.Distinct())
        {
            if (data.conditions == null) continue;
            foreach (var c in data.conditions)
            {
                if (c is KeyBindingCondition n && n.origin == CastOrigin.NextShot)
                {
                    if (Input.GetKeyDown(n.key) && !armed.Contains(data) && n.IsReady(data))
                    {
                        armed.Add(data);
                        n.MarkUsed(data); // 쿨타임은 장전하는 순간부터
                        Flash(data);      // 조각판에서 반짝여서 장전된 걸 알려줌
                    }
                    continue;
                }
                if (c is not KeyBindingCondition k || k.origin != CastOrigin.Player || !Input.GetKeyDown(k.key)) continue;
                if (player == null)
                {
                    var p = FindAnyObjectByType<PlayerMovement>();
                    if (p == null) return;
                    player = p.transform;
                }
                // 공이 없으니 빈 컨텍스트에 플레이어 위치만 담아서 발동 (효과는 ctx.Position을 씀)
                var ctx = new BallContext(0, null) { pressedKey = k.key, castOrigin = CastOrigin.Player, castPosition = Ground3D.ToGround(player.position) };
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
        int hovered = selected < 0 ? PickTrayItem(mouse) : -1;
        for (int s = 0; s < traySlots.Count; s++) // 마우스 올린 칸 밝게
            traySlots[s].background.color = s == hovered ? traySlots[s].hoverColor : traySlots[s].normalColor;
        if (selected < 0)
        {
            if (hovered >= 0) { owner = traySlots[hovered]; data = items[hovered]; } // 목록 칸마다 owner가 달라야 옮겨 다닐 때 내용이 바뀜
            else if (grid.ViewContains(mouse) && placed.TryGetValue(grid.ScreenToCell(mouse), out var p)) { owner = p; data = p; }
            else if (RectTransformUtility.RectangleContainsScreenPoint(grid.View.trayWeight.rectTransform, mouse, grid.View.EventCamera))
                owner = grid.View.trayWeight; // 무게 글자 → 무게 제한 설명
        }

        if (tooltipOwner != null && tooltipOwner != owner) FragmentTooltip.Hide(tooltipOwner);
        if (data != null) FragmentTooltip.Show(owner, data);
        else if (owner != null) FragmentTooltip.Show(owner, WeightHelp());
        tooltipOwner = owner;
    }

    // 무게 글자에 마우스를 올리면 나오는 설명 (Inspector 값이 바뀌어도 맞게 숫자는 계산해서 넣음)
    // TextMesh는 자동 줄바꿈이 없어서 줄을 직접 나눔
    string WeightHelp()
    {
        int slow = Mathf.RoundToInt(slowPerStep * 100f);
        string L(float v) => v.ToString("0.#");
        string s = "<b>무게 제한</b>\n"
                 + "격자판에 설치한 조각의 무게만 더해요.\n"
                 + "<color=#BBBBBB>인벤토리에 들고만 있는 조각은 상관없어요.</color>\n"
                 + "조각 무게 = 칸 수 / 2 (소수점 버림)\n"
                 + $"설치 무게가 {L(weightLimit)}보다 커질 때마다\n"
                 + $"이동 속도와 차징 속도가 {slow}%씩 느려져요.\n"
                 + $"<color=#BBBBBB>{L(weightLimit)} 이하: 그대로  ·  {L(weightLimit + 1)}~{L(weightLimit * 2)}: -{slow}%  ·  {L(weightLimit * 2 + 1)}~{L(weightLimit * 3)}: -{slow * 2}%  …\n"
                 + $"(최대 -{Mathf.RoundToInt((1f - minSpeedMultiplier) * 100f)}%까지)</color>";
        return SpeedMultiplier < 1f ? s + $"\n<color=#FF7366>지금: 이동/차징 {Mathf.RoundToInt(SpeedMultiplier * 100f)}%</color>" : s;
    }

    public void Close() => SetOpen(false); // 설정 창의 ESC가 인벤토리부터 닫을 때

    void SetOpen(bool open)
    {
        IsOpen = open; // 격자판은 항상 보이고, 조각 목록과 설치만 열렸을 때 동작
        isAnyOpen = open;
        Select(-1);
        if (!open && tooltipOwner != null) FragmentTooltip.Hide(tooltipOwner); // 닫으면 설명도 닫기
        if (!open) tooltipOwner = null;
        if (open) DropLayout();
        if (!open)
        {
            grid.SetHints(null);
            grid.SetFrame(null, default);
            grid.SetFooter(null, Color.white);
        }
    }

    private Vector2? layoutRest; // 조각판+창 묶음의 원래 자리 (처음 열 때 기억)

    // 사슬에 매달린 조각판이 위에서 떨어져 내려옴. 묶음(Layout)째 움직여야 레이아웃이 자리를 덮어쓰지 않음
    void DropLayout()
    {
        var layout = (RectTransform)grid.View.board.transform.parent;
        layoutRest ??= layout.anchoredPosition;
        ChainDrop.Play(layout, layoutRest.Value);
    }

    private PlayerShooter shooter; // 계산은 공 프리팹 값으로

    static readonly Color LimitColor = new(1f, 1f, 1f, 0.6f); // 넘어선 크기 구간 경계
    static readonly Color WarnColor = new(1f, 0.45f, 0.35f);  // 붙이면 다음 구간으로 넘어갈 때

    // cells 모양일 때 크기 구간/튕김을 조각판 아래에 표시하고 넘어선 구간의 경계(4x4, 5x5 ...)를 그림
    // preview: 조각을 붙일 자리에 올렸을 때 노랗게, 붙이면 다음 구간으로 넘어가 튕김이 줄면 빨갛게 알림
    // adding: 지금 붙이려는 조각 (튕김 보너스를 미리 더함)
    void ShowStats(IEnumerable<Vector2Int> cells, bool preview, FragmentData adding = null)
    {
        if (shooter == null) shooter = FindAnyObjectByType<PlayerShooter>();
        if (shooter == null) { grid.SetFooter("", Color.white); return; }
        Ball ball = shooter.BallPrefab;
        var list = cells.ToList();
        int tier = ball.LostBounces(Ball.ShapeSide(list));
        int size = ball.TierSize(tier);
        // 공과 같은 순서: 모양으로 깎은 뒤 발사 조각(튕김횟수+, ++)이 더함
        var frags = placed.Values.Distinct().ToList();
        int before = ball.ShapeBounces(placed.Keys, shooter.BaseBounces) + BounceBonus(frags);
        if (adding != null && !frags.Contains(adding)) frags.Add(adding);
        int bounces = ball.ShapeBounces(list, shooter.BaseBounces) + BounceBonus(frags);
        bool grew = preview && bounces < before;

        string text = grew ? $"{size}x{size} 구간 진입! 튕김 {before} → {bounces}회" : $"크기 {size}x{size} 이내 · 튕김 {bounces}회";
        grid.SetFooter(text, grew ? WarnColor : preview ? Color.yellow : Color.white);

        // 넘어선 구간의 경계 하나만: 4x4를 넘으면 4x4, 5x5를 넘으면 5x5 (4x4 이내면 없음). 모양 가운데에 맞춰서 튀어나온 칸이 보이게
        RectInt? frame = null;
        if (tier > 0)
        {
            int n = ball.TierSize(tier - 1);
            int minX = list.Min(c => c.x), minY = list.Min(c => c.y);
            int w = list.Max(c => c.x) - minX + 1, h = list.Max(c => c.y) - minY + 1;
            frame = new RectInt(minX - (n - w) / 2, minY - (n - h) / 2, n, n);
        }
        grid.SetFrame(frame, grew ? WarnColor : LimitColor);
    }

    // 발사할 때 튕김을 늘리는 조각 효과(IncreaseBounce)의 합. 조건이 있는 효과는 쏠 때마다 다를 수 있어서 빼고, alwaysEffects는 항상 셈
    static int BounceBonus(IEnumerable<FragmentData> frags) =>
        frags.Where(f => f.trigger == BallEventType.Launch)
             .Sum(f => (f.conditions == null || f.conditions.Length == 0 ? f.effects ?? new FragmentEffect[0] : new FragmentEffect[0])
                 .Concat(f.alwaysEffects ?? new FragmentEffect[0]).OfType<IncreaseBounce>().Sum(e => e.count));

    // 조각 칸이 닿을 수 있는 빈 칸 (빈 판이면 시작 칸)
    List<Vector2Int> AttachableCells()
    {
        if (placed.Count == 0) return new List<Vector2Int> { grid.startCell };
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        return placed.Keys.SelectMany(c => dirs.Select(d => c + d)).Where(c => !placed.ContainsKey(c)).Distinct().ToList();
    }

    // 조각판/창은 Button이 아니라 직접 클릭을 판정해서 소리도 직접 냄
    static void PlayClick() => AudioManager.Inst.PlaySFX("UIClick");

    void Select(int index)
    {
        if (ghost != null) Destroy(ghost.gameObject);
        selected = index;
        if (index >= 0) ghost = CreateView(items[index], 0.7f, grid.View.ghost);
        RefreshTray();
    }

    void DragSelected(Vector2 mouse, bool onBoard)
    {
        var data = items[selected];
        if (Input.GetKeyDown(KeyCode.R))
        {
            // 조각마다 따로 복제된 데이터라 cells를 바로 돌려도 다른 조각엔 영향 없음. 칸 순서는 그대로라 미리보기 렌더러와 짝이 유지됨
            data.cells = Cell.RotateClockwise(data.cells);
            RefreshTray(); // 목록 칸의 모양도 돌아간 대로
        }
        Vector2Int offset = PlacementOffset(data, mouse); // 칸 c는 c + offset 자리에 놓임
        var renderers = ghost.GetComponentsInChildren<Image>(); // cells와 같은 순서
        ghost.localScale = Vector3.one * grid.ZoomScale; // 확대/축소한 판의 칸과 같은 크기

        bool free = true, touches = false;
        for (int i = 0; i < data.cells.Length; i++)
        {
            Vector2Int target = data.cells[i] + offset;
            free &= !placed.ContainsKey(target);
            touches |= Touches(target);
            renderers[i].transform.position = grid.CellToWorld(target);
        }
        KeyBindingCondition sameKey = SameKeySkill(data);
        bool canPlace = free && touches && onBoard && sameKey == null;

        Color color = canPlace ? data.color : Color.red;
        color.a = 0.7f;
        foreach (var r in renderers) r.color = color;
        if (sameKey != null) grid.SetFooter($"{sameKey.KeyName} 스킬은 하나만 설치할 수 있어요", Color.red);
        else ShowStats(canPlace ? placed.Keys.Concat(data.cells.Select(c => c + offset)) : placed.Keys, canPlace, canPlace ? data : null); // 붙이면 어떻게 되는지 미리

        if (Input.GetMouseButtonDown(1))
        {
            PlayClick();
            Select(-1);
        }
        else if (Input.GetMouseButtonDown(0) && canPlace)
        {
            PlayClick();
            Place(data, offset);
        }
    }

    // 키 스킬은 키마다 하나만: data의 키를 이미 설치된 다른 조각이 쓰고 있으면 그 키 조건 (없으면 null)
    KeyBindingCondition SameKeySkill(FragmentData data)
    {
        foreach (var k in KeySkills(data))
            if (placed.Values.Any(p => p != data && KeySkills(p).Any(o => o.key == k.key))) return k;
        return null;
    }

    static IEnumerable<KeyBindingCondition> KeySkills(FragmentData data) =>
        data.conditions == null ? Enumerable.Empty<KeyBindingCondition>() : data.conditions.OfType<KeyBindingCondition>();

    /// <summary>격자판에 설치된 조각 중 key로 발동하는 스킬 (키마다 하나만 설치되니 하나). 없으면 null</summary>
    public FragmentData PlacedKeySkill(KeyCode key, out KeyBindingCondition condition)
    {
        foreach (var d in placed.Values)
        {
            condition = KeySkills(d).FirstOrDefault(k => k.key == key);
            if (condition != null) return d;
        }
        condition = null;
        return null;
    }

    // 빈 판이면 시작 칸, 아니면 이미 붙인 칸의 상하좌우 이웃이어야 붙일 수 있음
    // ponytail: 떼어낼 때 연결 검사 없음. 가운데 조각을 떼면 모양이 끊길 수 있음 (막으려면 Remove에서 BFS)
    bool Touches(Vector2Int c) => placed.Count == 0
        ? c == grid.startCell
        : placed.ContainsKey(c + Vector2Int.up) || placed.ContainsKey(c + Vector2Int.down)
          || placed.ContainsKey(c + Vector2Int.left) || placed.ContainsKey(c + Vector2Int.right);

    // 빈 판일 때만 첫 조각을 붙일 시작 칸을 빈 칸 색으로 보여 줌
    void ShowStartCell()
    {
        if (placed.ContainsKey(grid.startCell)) return;
        if (placed.Count == 0) grid.GetOrCreateView(grid.startCell);
        else grid.RemoveView(grid.startCell);
    }

    // 마우스가 조각 모양의 가운데에 오도록, 조각 칸 좌표 → 격자판 칸 좌표로 옮기는 양
    // 모양 폭이 짝수면 가운데가 칸 경계라서, 마우스를 반 칸 당겨서 계산해야 양쪽이 고르게 맞음
    Vector2Int PlacementOffset(FragmentData data, Vector2 mouse)
    {
        Vector2 center = data.CellCenter;
        Vector2Int pivot = Vector2Int.FloorToInt(center);
        Vector2 frac = center - pivot; // 0 또는 0.5
        return grid.ScreenToCell(mouse, frac) - pivot;
    }

    void Place(FragmentData data, Vector2Int offset)
    {
        foreach (var c in data.cells)
        {
            Vector2Int target = c + offset;
            placed[target] = data;
            grid.GetOrCreateView(target).color = data.color;
        }
        ShowStartCell();
        UpdateWeight();
        items.RemoveAt(selected);
        Select(-1);
    }

    // ───────────────────────── 목록 표시 ─────────────────────────

    private readonly List<InventorySlotView> traySlots = new(); // items와 같은 순서. 클릭/호버 판정

    // 조각판 오른쪽에 인벤토리 창: 제목(개수, 무게) + 조각 칸들 + 조작 안내. 배치/색은 InventoryCanvas 프리팹
    void RefreshTray()
    {
        var v = grid.View;
        foreach (var s in traySlots)
        {
            s.gameObject.SetActive(false); // Destroy는 프레임 끝이라, 그전에 레이아웃에서 빠지게
            Destroy(s.gameObject);
        }
        traySlots.Clear();
        v.tray.SetActive(IsOpen);
        if (!IsOpen) return;

        grid.SetHints(AttachableCells());
        ShowStats(placed.Keys, false);

        v.trayTitle.text = $"인벤토리  {items.Count}";
        bool heavy = SpeedMultiplier < 1f;
        v.trayWeight.text = $"설치 무게 {PlacedWeight:0.#} / {weightLimit:0.#}" + (heavy ? $"  ·  이동/차징 {Mathf.RoundToInt(SpeedMultiplier * 100f)}%" : "") + "  (?)"; // (?) = 마우스 올리면 설명
        v.trayWeight.color = heavy ? v.heavyColor : v.weightColor;
        v.trayEmpty.gameObject.SetActive(items.Count == 0);
        v.slots.gameObject.SetActive(items.Count > 0); // 빈 격자가 높이를 잡아먹지 않게
        v.slots.constraintCount = Mathf.Clamp(items.Count, 1, itemsPerRow); // 조각이 적으면 창도 좁게

        for (int i = 0; i < items.Count; i++)
        {
            var data = items[i];
            var slot = Instantiate(v.slotTemplate, v.slots.transform);
            slot.name = data.displayName;
            slot.label.text = data.displayName;
            Color ringColor = data.color;
            ringColor.a = i == selected ? 1f : 0.5f; // 들고 있는 조각은 테두리 진하게
            slot.ring.color = ringColor;
            CreateView(data, i == selected ? 0.3f : 1f, slot.piece).localScale = Vector3.one * v.pieceScale;
            traySlots.Add(slot);
        }
    }

    // 조각 모양을 UI 칸들로. 모양 가운데가 parent 위치에 옴
    RectTransform CreateView(FragmentData data, float alpha, RectTransform parent)
    {
        var root = new GameObject(data.displayName, typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(parent, false);
        Color color = data.color;
        color.a = alpha;
        Vector2 center = new(data.CellCenter.x * grid.Step + grid.CellSize * 0.5f, -(data.CellCenter.y * grid.Step + grid.CellSize * 0.5f));
        foreach (var c in data.cells)
        {
            var cell = Instantiate(grid.View.cellTemplate, root);
            cell.rectTransform.anchoredPosition = grid.CellToLocal(c) - center;
            cell.rectTransform.sizeDelta = Vector2.one * grid.CellSize;
            cell.color = color;
        }
        return root;
    }

    // 마우스가 올라간 목록 칸 (칸 전체가 클릭 영역)
    int PickTrayItem(Vector2 mouse)
    {
        for (int i = 0; i < traySlots.Count; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(traySlots[i].Rect, mouse, grid.View.EventCamera))
                return i;
        return -1;
    }
}
