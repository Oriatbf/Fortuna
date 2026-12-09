using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 정해진 시간마다 랜덤한 구멍 1곳에서 벌레를 소환하는 스크립트. (3D 버전: 구멍 앞 바닥에 생김)
//   - IntestineBossDirector가 붙은 오브젝트(보스 프리팹 루트)에 함께 붙이면, 보스의 구멍 목록을 그대로 씀.
//   - 한 번에 소환하는 벌레 수는 Bugs Per Spawn에서 조절.
//   - 보스가 죽으면 소환을 멈춤 (Kill Bugs On Boss Death를 켜면 남은 벌레도 같이 죽음).
public class IntestineBugSpawner : MonoBehaviour
{
    [Header("소환할 벌레")]
    [SerializeField] private GameObject bugPrefab;              // 벌레 프리팹 (EnemyHealth 등 포함)

    [Header("소환 규칙")]
    [Min(0.5f)][SerializeField] private float spawnInterval = 8f;   // 소환 간격 (초)
    [Min(0f)][SerializeField] private float firstDelay = 3f;        // 시작 후 첫 소환까지 (초)
    [Min(1)][SerializeField] private int bugsPerSpawn = 2;          // 한 번에 소환되는 벌레 수 (같은 구멍에서 나옴)
    [Min(0)][SerializeField] private int maxAlive = 8;              // 동시에 살아있을 수 있는 최대 벌레 수 (0 = 제한 없음). 가득 차면 이번 소환은 건너뜀
    [SerializeField] private bool avoidSameHole = true;              // 직전과 같은 구멍은 피함
    [Tooltip("켜면 보스 머리와 꼬리가 나와 있는 구멍에서는 벌레가 나오지 않음")]
    [SerializeField] private bool avoidBossHoles = true;

    [Header("2페이즈 (보스 보석이 절반 이하가 되면 Director가 켬)")]
    [Min(1)][SerializeField] private int phase2Multiplier = 2;       // 2페이즈에서 한 번에 소환되는 벌레 수(와 최대 수)의 배율
    public bool Phase2 { get; private set; }
    public void SetPhase2(bool on) { Phase2 = on; }
    private int Mult => Phase2 ? phase2Multiplier : 1;

    [Header("나오는 모습")]
    [SerializeField] private float exitDistance = 1.0f;         // 구멍 입구에서 방 안쪽으로 이만큼 나온 곳에 생김
    [SerializeField] private float spread = 0.8f;               // 여러 마리일 때 서로 벌어지는 간격 (구멍 폭 방향)
    [SerializeField] private float staggerTime = 0.2f;          // 여러 마리가 이 간격으로 차례로 나옴 (초)
    [SerializeField] private float popInTime = 0.25f;           // 나올 때 작게 시작해 커지는 시간 (0 = 바로 나타남)
    [Tooltip("켜면 벌레를 바닥 표면 위에 세움: 벌레의 가장 낮은 부분(콜라이더, 없으면 그림)이 바닥에 닿도록 높이를 맞춤")]
    [SerializeField] private bool snapToFloor = true;
    [Tooltip("바닥에서 살짝 띄우는 높이 (바닥과 겹쳐 깜빡이면 조금 올리기)")]
    [SerializeField] private float floorClearance = 0.02f;

    [Header("기타")]
    [Tooltip("비우면 같은 오브젝트의 IntestineBossDirector에서 구멍 목록을 가져오고, 없으면 씬의 BossHole을 모두 찾음")]
    [SerializeField] private IntestineBossDirector director;
    [SerializeField] private bool killBugsOnBossDeath = true;
    [SerializeField] private Transform bugParent;               // 소환된 벌레를 담을 부모 (비우면 씬 루트)

    private readonly List<GameObject> alive = new List<GameObject>();
    private BossHole lastHole;
    private bool stopped;
    private Coroutine loop;

    private EnemyHealth bossHealth;   // 보스 루트 체력 (3페이즈 머리도 이것과 체력을 공유)

    private void Awake()
    {
        if (director == null) director = GetComponent<IntestineBossDirector>();
        // 보스가 죽는 순간 바로 벌레를 정리함.
        // (보스가 죽으면 EnemyHealth가 루트의 다른 스크립트를 모두 끄므로, 이 스크립트의 반복 확인만으로는 정리가 안 됨)
        bossHealth = director != null ? director.GetComponent<EnemyHealth>() : GetComponent<EnemyHealth>();
        if (bossHealth != null) bossHealth.Died += OnBossDied;
    }

    private void OnDestroy()
    {
        if (bossHealth != null) bossHealth.Died -= OnBossDied;
    }

    private void OnBossDied(EnemyHealth _) => OnBossDeath();

    private void OnEnable()
    {
        if (bossHealth != null && bossHealth.IsDead) return;   // 죽은 뒤 다시 켜져도 소환하지 않음
        stopped = false;
        if (loop == null) loop = StartCoroutine(Loop());
    }

    private void OnDisable()
    {
        if (loop != null) { StopCoroutine(loop); loop = null; }
        if (!stopped && director != null && director.IsDying) OnBossDeath();   // 혹시 죽는 신호를 놓쳤어도 정리
    }

    private IEnumerator Loop()
    {
        if (bugPrefab == null)
        {
            Debug.LogWarning("[IntestineBugSpawner] Bug Prefab이 비어 있어 소환하지 않습니다.", this);
            yield break;
        }
        yield return new WaitForSeconds(firstDelay);
        while (!stopped)
        {
            if (director != null && director.IsDying) { OnBossDeath(); yield break; }

            Prune();
            if (maxAlive <= 0 || alive.Count < maxAlive * Mult)
            {
                BossHole hole = PickHole();
                if (hole == null) { yield return new WaitForSeconds(0.5f); continue; }   // 쓸 수 있는 구멍이 없으면 잠깐 뒤 다시
                yield return SpawnBatch(hole);
            }
            yield return new WaitForSeconds(spawnInterval);
        }
    }

    private BossHole PickHole()
    {
        IReadOnlyList<BossHole> list = director != null ? director.Holes : null;
        BossHole[] found = null;
        if (list == null || list.Count == 0)
        {
            found = FindObjectsByType<BossHole>(FindObjectsSortMode.None);
            if (found.Length == 0) return null;
        }
        int n = list != null && list.Count > 0 ? list.Count : found.Length;
        Func_Get get = i => list != null && list.Count > 0 ? list[i] : found[i];

        // 쓸 수 있는 구멍: 보스 머리/꼬리가 나와 있는 구멍 제외
        var pool = new List<BossHole>();
        for (int i = 0; i < n; i++)
        {
            BossHole h = get(i);
            if (h == null || Blocked(h)) continue;
            pool.Add(h);
        }
        if (pool.Count == 0) return null;
        if (avoidSameHole && pool.Count > 1) pool.Remove(lastHole);   // 가능하면 직전과 다른 구멍
        BossHole pick = pool[Random.Range(0, pool.Count)];
        lastHole = pick;
        return pick;
    }

    private bool Blocked(BossHole h) => avoidBossHoles && director != null && director.IsHoleInUse(h);
    private delegate BossHole Func_Get(int i);

    private IEnumerator SpawnBatch(BossHole hole)
    {
        Vector2 dir = hole.Direction;                       // 구멍에서 방 안쪽으로 향하는 바닥 방향 (x, z)
        Vector2 side = new Vector2(-dir.y, dir.x);          // 구멍 폭 방향
        Vector2 basePos = Gut3D.G(hole.transform.position) + dir * exitDistance;
        float y = director != null ? director.BodyY : hole.transform.position.y;   // 적이 서는 높이
        int count = Mathf.Max(1, bugsPerSpawn * Mult);
        for (int i = 0; i < count; i++)
        {
            if (stopped || (director != null && director.IsDying)) yield break;
            if (Blocked(hole)) yield break;   // 소환하는 도중에 보스가 이 구멍에서 나오면 멈춤
            if (maxAlive > 0 && alive.Count >= maxAlive * Mult) yield break;
            // 가운데를 기준으로 좌우로 번갈아 퍼짐
            float k = i - (count - 1) * 0.5f;
            Vector2 pos = basePos + side * (k * spread);
            // 바닥에 맞춘 높이를 한 번 재 두고, 그 다음부터는 처음부터 그 높이에 만듦 (만든 뒤 옮기면 Rigidbody가 원래 자리로 되돌릴 수 있음)
            float spawnY = snapToFloor && floorLift.HasValue ? y + floorLift.Value : y;
            GameObject bug = Instantiate(bugPrefab, Gut3D.W(pos, spawnY), bugPrefab.transform.rotation, bugParent);   // 프리팹 회전 유지 (Visual 구조)
            if (snapToFloor && !floorLift.HasValue) floorLift = SnapToFloor(bug);
            alive.Add(bug);
            if (popInTime > 0f) StartCoroutine(PopIn(bug.transform));
            if (i < count - 1 && staggerTime > 0f) yield return new WaitForSeconds(staggerTime);
        }
    }

    private float? floorLift;   // 소환 높이(Director 높이)에서 바닥에 서는 높이까지 올려야 하는 양 (처음 한 번 잼)

    // 벌레의 가장 낮은 곳이 바닥 표면(Director의 FloorY)에 닿도록 올림/내림. 올린 양을 돌려줌
    private float SnapToFloor(GameObject bug)
    {
        float spawnY = bug.transform.position.y;
        float floor = director != null ? director.FloorY : bug.transform.position.y;
        Physics.SyncTransforms();   // 방금 만든 콜라이더의 위치를 바로 반영
        float minY = float.MaxValue;
        foreach (Collider c in bug.GetComponentsInChildren<Collider>())
            if (c.enabled && !c.isTrigger) minY = Mathf.Min(minY, c.bounds.min.y);
        if (minY == float.MaxValue)   // 콜라이더가 없으면 그림 기준
            foreach (Renderer r in bug.GetComponentsInChildren<Renderer>())
                minY = Mathf.Min(minY, r.bounds.min.y);
        if (minY == float.MaxValue) return 0f;
        float delta = floor + floorClearance - minY;
        Vector3 p = bug.transform.position + Vector3.up * delta;
        bug.transform.position = p;
        Rigidbody rb = bug.GetComponent<Rigidbody>();
        if (rb != null) rb.position = p;   // Rigidbody 자리도 같이 옮김 (높이 고정(Freeze Y)이면 옮기지 않으면 원래 높이로 돌아감)
        Physics.SyncTransforms();
        return p.y - spawnY;
    }

    private IEnumerator PopIn(Transform t)
    {
        if (t == null) yield break;
        Vector3 full = t.localScale;
        float e = 0f;
        while (e < popInTime && t != null)
        {
            e += Time.deltaTime;
            float u = Mathf.Clamp01(e / popInTime);
            float s = 1f - Mathf.Pow(1f - u, 3f);      // 빠르게 커졌다 천천히 멈춤
            t.localScale = full * Mathf.Max(0.05f, s);
            yield return null;
        }
        if (t != null) t.localScale = full;
    }

    private void Prune() { alive.RemoveAll(b => b == null); }

    private void OnBossDeath()
    {
        if (stopped && alive.Count == 0) return;   // 이미 정리함
        stopped = true;
        if (loop != null) { StopCoroutine(loop); loop = null; }   // 소환 도중이면 더 나오지 않게 (소환은 반복 루프 안에서 돌아감)
        if (!killBugsOnBossDeath) return;
        Prune();
        foreach (GameObject b in alive)
        {
            if (b == null) continue;
            EnemyHealth h = b.GetComponentInChildren<EnemyHealth>();
            if (h != null) h.Kill(); else Destroy(b);
        }
        alive.Clear();
    }
}