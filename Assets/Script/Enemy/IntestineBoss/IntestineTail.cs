using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 창자 보스의 꼬리. 보석이 박혀 있고, 보석을 전부 부수면 보스가 죽음. (3D 버전)
// - 꼬리 그림(Visual)은 Director가 카메라를 향해 기울임. 보석 그림은 꼬리 그림 면 위에 붙고,
//   보석의 판정(콜라이더)은 화면에서 보석이 보이는 자리 바로 아래 바닥에 둠 (공이 보이는 곳을 맞히면 깨짐)
// 프리팹 구성: 루트(이 스크립트) + 자식 'Visual'(SpriteRenderer)
// 보석은 gemPrefab을 gemCount 개 만들어 꼬리 양 옆면(위/아래)에 번갈아 자동으로 붙임 (Gem Count를 바꾸면 개수가 바뀜)
// 보석 그림은 '위로 솟은 모양'이고 Pivot은 Bottom이어야 함 (꼬리 표면에 박히고 바깥쪽으로 솟도록 회전됨)
public class IntestineTail : MonoBehaviour
{
    [Header("꼬리 그림")]
    [SerializeField] private Sprite[] idleFrames;            // IntestineTail_Idle 16장 (순서 중요: 보석 위치 표와 맞물려 있음)
    [SerializeField] private float fps = 10f;
    [SerializeField] private bool artFacesLeft = true;       // 그림이 왼쪽을 향함

    [Header("보석")]
    [SerializeField] private GameObject gemPrefab;           // TailGem이 붙은 프리팹
    [Min(1)][SerializeField] private int gemCount = 4;       // ★ 보석 개수 (여기서 조절)
    [Range(0f, 1f)][SerializeField] private float gemStart = 0.3f;    // 꼬리 뿌리 쪽 첫 보석 위치 (0=뿌리, 1=끝)
    [Range(0f, 1f)][SerializeField] private float gemEnd = 0.92f;     // 꼬리 끝 쪽 마지막 보석 위치
    [SerializeField] private int gemOrderOffset = 1;
    [Tooltip("보석 하나가 깨진 뒤, 남은 보석이 깨지지 않는 시간(초). 0이면 바로 깰 수 있음")]
    [Min(0f)][SerializeField] private float gemProtectTime = 10f;

    public event Action AllGemsBroken;
    public event Action<int, int> GemsChanged;   // (남은 보석 수, 전체 보석 수) - 보석이 하나 깨질 때마다
    public int RemainingGems => gems.Count;
    public int GemCount => gemCount;
    public SpriteRenderer Body { get { Init(); return sr; } }

    private const float PPU = 64f;   // 꼬리 시트의 Pixels Per Unit (선화 꼬리 = 64)
    private SpriteRenderer sr;
    private readonly List<TailGem> gems = new List<TailGem>();
    private readonly List<float> gemT = new List<float>();
    private readonly List<bool> gemTop = new List<bool>();   // true = 위쪽 옆면, false = 아래쪽 옆면
    private bool spawned;
    private float animTime;
    private bool exposed;
    private bool useMask;
    private Coroutine flinch;
    private float protectUntil = -1f;   // 이 시간까지 남은 보석 보호
    public bool GemsProtected => protectUntil > Time.time;

    private void Awake() { Init(); }

    // Awake보다 먼저 불려도 안전하도록 (부모가 꺼져 있으면 Awake가 늦게 돌 수 있음)
    private void Init()
    {
        if (sr != null) return;
        sr = EnemyHitFlash.FindBodySprite(gameObject);
        if (sr == null) Debug.LogError("[IntestineTail] SpriteRenderer를 찾지 못했습니다 (자식 Visual에 붙이세요).", this);
        else foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;
    }

    // 보스 쪽에서 방향/마스크 설정 후 부름
    public void Setup(bool emergeRight, SpriteMaskInteraction maskMode, int sortingOrder)
    {
        Init();
        useMask = maskMode != SpriteMaskInteraction.None;
        sr.flipX = artFacesLeft ? emergeRight : !emergeRight;
        sr.sortingOrder = sortingOrder;
        sr.maskInteraction = maskMode;
        if (!spawned) SpawnGems();
        foreach (TailGem g in gems)
        {
            if (g == null) continue;
            g.Renderer.sortingOrder = sortingOrder + gemOrderOffset;
            g.Renderer.maskInteraction = maskMode;
        }
    }

    private void SpawnGems()
    {
        spawned = true;
        if (gemPrefab == null) { Debug.LogWarning("[IntestineTail] Gem Prefab이 비어 있습니다.", this); return; }
        int n = Mathf.Max(1, gemCount);
        for (int i = 0; i < n; i++)
        {
            // 위/아래로 번갈아 붙이고, 같은 순번의 위·아래 보석은 같은 위치에 마주 보게 함
            bool top = i % 2 == 0;
            int pair = i / 2;
            int pairs = (n + 1) / 2;
            float t = pairs == 1 ? (gemStart + gemEnd) * 0.5f : Mathf.Lerp(gemStart, gemEnd, pair / (float)(pairs - 1));
            GameObject go = Instantiate(gemPrefab, transform.position, Quaternion.identity, transform);
            TailGem gem = go.GetComponent<TailGem>();
            if (gem == null) { Debug.LogError("[IntestineTail] Gem Prefab에 TailGem 스크립트가 없습니다.", this); Destroy(go); continue; }
            gem.Broken += OnGemBroken;
            gem.SetExposed(false);
            gems.Add(gem);
            gemT.Add(t);
            gemTop.Add(top);
        }
        PlaceGems();
    }

    private void OnGemBroken(TailGem gem)
    {
        int i = gems.IndexOf(gem);
        if (i >= 0) { gems.RemoveAt(i); gemT.RemoveAt(i); gemTop.RemoveAt(i); }
        if (flinch != null) { StopCoroutine(flinch); if (flinchBaseSet && sr != null) sr.transform.localPosition = flinchBase; flinchBaseSet = false; }
        flinch = StartCoroutine(Flinch());
        // 남은 보석은 gemProtectTime 동안 깨지지 않음
        if (gemProtectTime > 0f && gems.Count > 0)
        {
            protectUntil = Time.time + gemProtectTime;
            foreach (TailGem g in gems) if (g != null) g.SetProtected(true);
        }
        GemsChanged?.Invoke(gems.Count, gemCount);
        if (gems.Count == 0) AllGemsBroken?.Invoke();
    }

    // 보스가 어지러워하는 동안 보석이 깨지지 않게 함 (Director가 부름)
    public void SetLocked(bool on)
    {
        foreach (TailGem g in gems) if (g != null) g.SetLocked(on);
    }

    // 꼬리가 밖으로 나와 있을 때만 보석을 맞힐 수 있음
    public void SetExposed(bool value)
    {
        if (exposed == value) return;
        exposed = value;
        foreach (TailGem g in gems) if (g != null) g.SetExposed(value);
    }

    private void LateUpdate()
    {
        // 보호 시간이 끝나면 다시 깰 수 있게
        if (protectUntil > 0f && Time.time >= protectUntil)
        {
            protectUntil = -1f;
            foreach (TailGem g in gems) if (g != null) g.SetProtected(false);
        }
        if (sr == null) return;
        if (idleFrames != null && idleFrames.Length > 0)
        {
            animTime += Time.deltaTime * fps;
            sr.sprite = idleFrames[(int)animTime % idleFrames.Length];
        }
        PlaceGems();
    }

    // 꼬리 애니메이션의 현재 프레임에 맞춰 보석을 꼬리 옆면에 붙이고, 바깥쪽으로 솟게 회전
    private void PlaceGems()
    {
        if (sr == null || gems.Count == 0) return;
        int frame = idleFrames != null && idleFrames.Length > 0 ? (int)animTime % idleFrames.Length : 0;
        frame %= IntestineTailPathData.FrameCount;
        bool flipped = sr.flipX;
        float side = flipped ? -1f : 1f;
        Transform v = sr.transform;                           // 기울어지고(위/아래 벽이면 90도 돌아간) 꼬리 그림
        float groundY = transform.position.y;                 // 꼬리 루트 높이 = 보석 판정 높이

        for (int i = 0; i < gems.Count; i++)
        {
            if (gems[i] == null) continue;
            float[] xs = gemTop[i] ? IntestineTailPathData.XTop[frame] : IntestineTailPathData.XBot[frame];
            float[] ys = gemTop[i] ? IntestineTailPathData.YTop[frame] : IntestineTailPathData.YBot[frame];
            float[] an = gemTop[i] ? IntestineTailPathData.ATop[frame] : IntestineTailPathData.ABot[frame];

            float f = Mathf.Clamp01(gemT[i]) * (IntestineTailPathData.SampleCount - 1);
            int a = Mathf.FloorToInt(f), b = Mathf.Min(a + 1, IntestineTailPathData.SampleCount - 1);
            float k = f - a;
            float px = Mathf.Lerp(xs[a], xs[b], k);
            float py = Mathf.Lerp(ys[a], ys[b], k);
            float ang = Mathf.LerpAngle(an[a], an[b], k);          // 보석이 가리키는 방향 (도, 오른쪽 0 / 위 90)
            if (flipped) ang = 180f - ang;                          // 좌우 반전이면 방향도 거울상

            Vector3 visualPos = v.TransformPoint(new Vector3(px * side / PPU, py / PPU, 0f));   // 꼬리 그림 면 위의 점
            Quaternion visualRot = v.rotation * Quaternion.Euler(0f, 0f, ang - 90f);              // 보석 그림은 위(90도)를 향해 있음
            gems[i].Place(visualPos, visualRot, Gut3D.OnPlaneUnder(visualPos, groundY));
        }
    }

    // 보석이 깨질 때 꼬리가 움찔함
    private IEnumerator Flinch()
    {
        Transform v = sr.transform;
        if (v == transform) yield break;   // 그림이 루트에 붙어 있으면 흔들지 않음
        if (!flinchBaseSet) { flinchBase = v.localPosition; flinchBaseSet = true; }   // Director가 올려 둔 위치를 기억
        Vector3 basePos = flinchBase;
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            float k = 1f - t / 0.3f;
            v.localPosition = basePos + v.localRotation * new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f), 0f) * 0.12f * k;
            yield return null;
        }
        v.localPosition = basePos;
        flinchBaseSet = false;
    }
    private Vector3 flinchBase;
    private bool flinchBaseSet;
}