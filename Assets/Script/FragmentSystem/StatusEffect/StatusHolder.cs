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
    private EnemyHealth enemy;
    private bool is3D; // Rigidbody(3D)가 있으면 3D 씬 (Y축이 위)

    [SerializeField] private float uiOffset = 0.8f;  // 디버프 UI를 적 아래로 띄우는 거리
    [SerializeField] private float iconSize = 0.35f; // 아이콘 한 변 크기 (월드 단위, 스프라이트 해상도와 무관)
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
        enemy = GetComponent<EnemyHealth>();
        is3D = GetComponent<Rigidbody>() != null;
        // 적의 자식으로 두지 않음: 적이 회전/스케일돼도 아이콘은 똑바로
        uiRoot = new GameObject("StatusUI").transform;
    }

    void OnDestroy()
    {
        if (uiRoot != null) Destroy(uiRoot.gameObject);
    }

    void LateUpdate()
    {
        // 화면에서 적 아래쪽. 3D 씬(Y축이 위)이면 바닥 남쪽(-z), 아이콘이 바닥에 묻히지 않게 살짝 띄움
        uiRoot.position = is3D
            ? transform.position + Vector3.back * uiOffset + Vector3.up * iconSize
            : transform.position + Vector3.down * uiOffset;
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
            Vector3 pos = uiRoot.position + Vector3.right * ((i - (statuses.Count - 1) * 0.5f) * gap);

            // 아이콘 뒤 어두운 배경: 바닥에 붙어 있고 높이가 남은 시간만큼
            var fill = new GameObject("Timer").AddComponent<SpriteRenderer>();
            fill.sprite = FillSprite;
            fill.color = timerColor;
            fill.sortingOrder = 99; // 아이콘(100) 뒤
            fill.transform.SetParent(uiRoot, false);
            fill.transform.position = pos + Vector3.down * (iconSize * 0.5f);
            timerFills.Add((s, fill.transform));

            if (s.def.icon != null)
            {
                var icon = new GameObject(s.def.displayName).AddComponent<SpriteRenderer>();
                icon.sprite = s.def.icon;
                icon.sortingOrder = 100;
                icon.transform.SetParent(uiRoot, false);
                icon.transform.position = pos;
                Vector2 size = s.def.icon.bounds.size; // 스프라이트 크기가 달라도 iconSize에 맞춤
                icon.transform.localScale = Vector3.one * (iconSize / Mathf.Max(size.x, size.y));
            }

            // 아이콘 없으면 이름 첫 글자 + 스택 (예: B3)
            string label = s.def.icon != null
                ? (s.stacks > 1 ? s.stacks.ToString() : "")
                : $"{(string.IsNullOrEmpty(s.def.displayName) ? "?" : s.def.displayName.Substring(0, 1))}{s.stacks}";
            if (label == "") continue;

            Vector3 labelPos = s.def.icon != null ? pos + new Vector3(iconSize * 0.35f, -iconSize * 0.3f) : pos;
            var text = T_Enemy.CreateText("Stacks", labelPos, s.def.icon != null ? Color.white : s.def.color);
            text.characterSize = 0.03f;
            text.text = label;
            text.GetComponent<MeshRenderer>().sortingOrder = 101; // 아이콘 위
            text.transform.SetParent(uiRoot, true);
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
        if (isNew) def.OnApply(enemy, s);
        uiDirty = true;
        Debug.Log($"[Status] {name}: {def.displayName} 적용 (스택 {s.stacks})");
    }

    public bool Has(StatusEffect def) => statuses.Exists(x => x.def == def);

    public int GetStacks(StatusEffect def) => statuses.Find(x => x.def == def)?.stacks ?? 0;

    // 모든 상태이상의 이동속도 배율을 곱한 값 (얼음 등). 적 이동 코드에서 속도에 곱해서 쓰면 됨
    public float SpeedMultiplier
    {
        get
        {
            float m = 1f;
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
                    s.stacks--; // 독: 데미지를 준 뒤 스택 1 감소
                    uiDirty = true;
                }
            }

            // 화상: 시간이 다 되면 끝 / 독: 스택이 0이 되면 끝
            s.remaining -= dt;
            bool expired = s.def.stackIsDuration ? s.stacks <= 0 : s.remaining <= 0f;
            if (!expired) continue;
            statuses.RemoveAt(i);
            s.def.OnExpire(enemy, s);
            uiDirty = true;
            Debug.Log($"[Status] {name}: {s.def.displayName} 만료");
        }
    }
}
