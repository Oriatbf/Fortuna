using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 적에게 걸린 상태이상 목록. 시간에 따른 틱/만료를 한 곳에서 처리한다.
/// T_Enemy.Status로 접근 (없으면 자동으로 붙음).
/// </summary>
public class StatusHolder : MonoBehaviour
{
    // ponytail: 적마다 Update. 적이 수백 마리면 전역 매니저가 Tick(dt)를 부르게 바꾸면 됨
    private readonly List<StatusInstance> statuses = new();
    // 처음 쓸 때 찾음: 코드로 EnemyHealth를 붙이면 RequireComponent로 이 컴포넌트가 먼저 붙어서 Awake 땐 아직 없음 (창자 보스 3페이즈 머리)
    private EnemyHealth _enemy;
    private EnemyHealth enemy => _enemy != null ? _enemy : _enemy = GetComponent<EnemyHealth>();
    private StatusVisuals visuals; // 몸에 보이는 효과 (불꽃/거품/얼음)
    private bool is3D; // 3D 물리(Rigidbody나 Collider)가 있으면 3D 씬 (Y축이 위)
    private Renderer body; // 3D: 몸 그림 (Visual). 화면에서 이 그림 바로 아래에 아이콘을 둠
    private const float Gap3D = 0f; // 3D: 몸 그림 아래끝과 아이콘 사이 (화면 기준). 그림 아래 투명 여백이 있어서 0이어도 살짝 떨어져 보임

    [SerializeField] private float uiOffset = 0.8f;  // 디버프 UI를 적 아래로 띄우는 거리
    [SerializeField] private float iconSize = 0.55f; // 아이콘 한 변 크기 (월드 단위, 스프라이트 해상도와 무관)
    [SerializeField] private Color timerColor = new(0f, 0f, 0f, 0.6f); // 아이콘 뒤 남은 시간 배경
    private Transform uiRoot;                        // 아이콘들의 부모
    private bool uiDirty;                            // 상태가 바뀐 프레임에만 다시 그림
    private readonly List<(StatusInstance s, Transform fill)> timerFills = new(); // 매 프레임 높이 갱신

    // 바닥이 피벗인 1x1 흰 사각형: y 스케일만 줄이면 위에서 아래로 줄어듦
    private static Sprite _fillSprite;
    private static Sprite FillSprite => _fillSprite != null ? _fillSprite
        : _fillSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0f), 4f);

    void Awake()
    {
        if (!TryGetComponent(out visuals)) visuals = gameObject.AddComponent<StatusVisuals>();
        // 움직이지 않는 보스(심장 보스)는 Rigidbody 없이 Collider만 있어서 Collider도 봄. 2D 적은 Collider2D라 해당 없음
        is3D = GetComponent<Rigidbody>() != null || GetComponent<Collider>() != null;
        if (is3D) body = transform.Find("Visual")?.GetComponent<Renderer>();
        // 적의 자식으로 두지 않음: 적이 회전/스케일돼도 아이콘은 똑바로
        uiRoot = new GameObject("StatusUI").transform;
    }

    void OnDestroy()
    {
        if (uiRoot != null) Destroy(uiRoot.gameObject);
    }

    void LateUpdate()
    {
        // 화면에서 적 아래쪽
        Camera cam = Camera.main;
        if (is3D && cam != null) PlaceUI3D(cam);
        else uiRoot.position = transform.position + Vector3.down * uiOffset;
        if (uiDirty)
        {
            uiDirty = false;
            RebuildUI();
        }

        // 남은 시간 비율만큼 배경 높이 (다시 걸려서 지속시간이 갱신되면 다시 꽉 참)
        // 독(stackIsDuration)은 시간 대신 남은 스택 / 최대 스택
        foreach (var (s, fill) in timerFills)
        {
            int fullStacks = s.def.unlimitedStacks ? s.peakStacks : s.def.maxStacks; // 무한이면 최대치가 없어서 최고 기록 기준
            float ratio = s.def.stackIsDuration ? Mathf.Clamp01((float)s.stacks / Mathf.Max(1, fullStacks))
                : s.def.duration > 0f ? Mathf.Clamp01(s.remaining / s.def.duration) : 1f;
            fill.localScale = new Vector3(iconSize, iconSize * ratio, 1f);
        }
    }

    // 3D: 카메라와 같은 방향으로 세워서 기울어진 화면에서도 똑바로 보이게 하고 (아이콘은 모두 uiRoot 기준 로컬 배치),
    // 화면에서 몸 그림 아래끝 바로 밑에 둠. 아이콘 아래끝이 바닥에 묻히지 않게 아이콘 반만큼 띄우고 그만큼 앞(-z)으로 당김
    void PlaceUI3D(Camera cam)
    {
        uiRoot.rotation = cam.transform.rotation;
        Vector3 up = cam.transform.up; // 화면 위쪽 방향
        Vector3 bottom = transform.position;
        if (body != null) // 그림 아래끝 가운데 (기울어진 그림의 월드 bounds는 실제보다 커서 그림 자체 기준으로)
        {
            Bounds lb = body.localBounds;
            bottom = body.transform.TransformPoint(new Vector3(lb.center.x, lb.min.y, lb.center.z));
        }
        float target = Vector3.Dot(bottom, up) - Gap3D - iconSize * 0.5f; // 아이콘 가운데가 와야 할 화면 높이
        float y = iconSize * 0.5f;
        uiRoot.position = new Vector3(bottom.x, y, (target - y * up.y) / up.z); // ponytail: 카메라가 바로 위(up.z = 0)에서 보는 경우는 없음
    }

    // 아이콘을 가운데 정렬로 한 줄에 나열하고, 스택이 2 이상이면 오른쪽 아래에 숫자
    // ponytail: 바뀔 때마다 전부 새로 만듦. 상태 수가 적어서 충분, 많아지면 재사용으로
    void RebuildUI()
    {
        foreach (Transform child in uiRoot) Destroy(child.gameObject);
        timerFills.Clear();

        float gap = iconSize * 1.15f;
        for (int i = 0; i < statuses.Count; i++)
        {
            var s = statuses[i];
            Vector3 pos = Vector3.right * ((i - (statuses.Count - 1) * 0.5f) * gap);

            // 아이콘 뒤 어두운 배경: 바닥에 붙어 있고 높이가 남은 시간만큼
            var fill = new GameObject("Timer").AddComponent<SpriteRenderer>();
            fill.sprite = FillSprite;
            fill.color = timerColor;
            fill.sortingOrder = 99; // 아이콘(100) 뒤
            fill.transform.SetParent(uiRoot, false);
            fill.transform.localPosition = pos + Vector3.down * (iconSize * 0.5f);
            timerFills.Add((s, fill.transform));

            if (s.def.icon != null)
            {
                var icon = new GameObject(s.def.displayName).AddComponent<SpriteRenderer>();
                icon.sprite = s.def.icon;
                icon.sortingOrder = 100;
                icon.transform.SetParent(uiRoot, false);
                icon.transform.localPosition = pos;
                Vector2 size = s.def.icon.bounds.size; // 스프라이트 크기가 달라도 iconSize에 맞춤
                icon.transform.localScale = Vector3.one * (iconSize / Mathf.Max(size.x, size.y));
            }

            // 아이콘 없으면 이름 첫 글자 + 스택 (예: B3)
            string label = s.def.icon != null
                ? (s.stacks > 1 ? s.stacks.ToString() : "")
                : $"{(string.IsNullOrEmpty(s.def.displayName) ? "?" : s.def.displayName.Substring(0, 1))}{s.stacks}";
            if (label == "") continue;

            Vector3 labelPos = s.def.icon != null ? pos + new Vector3(iconSize * 0.35f, -iconSize * 0.3f) : pos;
            var text = T_Enemy.CreateText("Stacks", Vector3.zero, s.def.icon != null ? Color.white : s.def.color);
            text.characterSize = iconSize * 0.086f; // 아이콘 크기에 맞춤 (0.35일 때 0.03)
            text.text = label;
            text.GetComponent<MeshRenderer>().sortingOrder = 101; // 아이콘 위
            text.transform.SetParent(uiRoot, false);
            text.transform.localPosition = labelPos;
        }
    }

    /// <summary>상태이상 걸기. 이미 걸려 있으면 스택을 더하고 지속시간 갱신</summary>
    public void Add(StatusEffect def, int stacks = 1)
    {
        var s = statuses.Find(x => x.def == def);
        bool isNew = s == null;
        if (isNew)
        {
            s = new StatusInstance(def);
            statuses.Add(s);
        }
        s.stacks = (int)System.Math.Min((long)s.stacks + stacks, def.StackCap); // long: 무한 스택에서 int 넘침 방지
        s.peakStacks = Mathf.Max(s.peakStacks, s.stacks);
        s.remaining = def.duration;
        if (isNew)
        {
            def.OnApply(enemy, s);
            visuals.Show(def.visual, true);
        }
        uiDirty = true;
        Debug.Log($"[Status] {name}: {def.displayName} 적용 (스택 {s.stacks})");
    }

    public bool Has(StatusEffect def) => statuses.Exists(x => x.def == def);

    public int GetStacks(StatusEffect def) => statuses.Find(x => x.def == def)?.stacks ?? 0;

    // 상태이상과 상관없는 기본 이동속도 배율 (근접 엘리트면 MapGenerator가 올림)
    public float BaseSpeedMultiplier { get; set; } = 1f;

    // 기본 배율 × 모든 상태이상의 이동속도 배율 (얼음 등). 적 이동 코드에서 속도에 곱해서 쓰면 됨
    public float SpeedMultiplier
    {
        get
        {
            float m = BaseSpeedMultiplier;
            foreach (var s in statuses) m *= s.def.GetSpeedMultiplier(s); // 만료되면 목록에서 빠지니까 자동으로 1로 돌아옴
            return m;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime; // timeScale 0이면 틱도 멈춤
        for (int i = statuses.Count - 1; i >= 0; i--)
        {
            var s = statuses[i];
            if (s.def.tickInterval > 0f)
            {
                s.tickTimer += dt;
                // if가 아니라 while: 프레임이 끊겨도 틱이 빠지지 않음
                while (s.tickTimer >= s.def.tickInterval && s.stacks > 0)
                {
                    s.tickTimer -= s.def.tickInterval;
                    s.def.OnTick(enemy, s);
                    if (!s.def.stackIsDuration) continue;
                    s.stacks /= 2; // 독: 데미지를 준 뒤 스택 절반 (내림: 10→5→2→1→0)
                    uiDirty = true;
                }
            }

            // 화상: 시간이 다 되면 끝 / 독: 스택이 0이 되면 끝
            s.remaining -= dt;
            bool expired = s.def.stackIsDuration ? s.stacks <= 0 : s.remaining <= 0f;
            if (!expired) continue;
            statuses.RemoveAt(i);
            s.def.OnExpire(enemy, s);
            visuals.Show(s.def.visual, false);
            uiDirty = true;
            Debug.Log($"[Status] {name}: {s.def.displayName} 만료");
        }
    }
}
