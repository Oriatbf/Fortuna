using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 창자 보스 전체를 지휘하는 스크립트 (보스 프리팹의 루트에 붙임)
//   - 구멍 6개 중 하나에서 보스가, 나머지 중 하나에서 꼬리가 나와서 한동안 있다가 들어감 -> 반복
//   - 보스는 나온 동안 광선을 쏨. 꼬리의 보석을 전부 부수면 보스가 죽음 (체력바 없음)
//   - 루트에는 EnemyHealth(최대 체력 1)와 StatusHolder가 필요함 (방 클리어 판정용). 공에 맞지는 않음.
[RequireComponent(typeof(EnemyHealth))]
public class IntestineBossDirector : MonoBehaviour
{
    [Header("구멍 (비워 두면 아래 설정으로 자동 생성: 왼쪽 벽 3 + 오른쪽 벽 3)")]
    [SerializeField] private BossHole holePrefab;             // BossHole 프리팹
    [SerializeField] private Vector2 roomInnerSize = new Vector2(28f, 16f);   // 방 바닥 영역 크기(유닛). 벽 안쪽 경계선까지의 가로세로
    [SerializeField] private float[] holeY = { -4f, 0f, 4f }; // 각 벽에서 구멍의 높이 (방 중심 기준). 개수만큼 양쪽 벽에 생김
    [SerializeField] private BossHole[] holes;                // 직접 배치한 구멍을 쓰려면 여기에 넣음 (그러면 자동 생성 안 함)

    [Header("구성 요소")]
    [SerializeField] private Transform boss;                  // 보스 (자식 Visual에 SpriteRenderer, IntestineBeamAttack 포함)
    [SerializeField] private IntestineTail tail;              // 꼬리

    [Header("마스크 (벽 안쪽을 가려 구멍에서 나오는 것처럼 보이게)")]
    [SerializeField] private Sprite maskSprite;               // BossMask_Square (비우면 마스크 없이 진행)

    [Header("타이밍 (초)")]
    [SerializeField] private float startDelay = 1.5f;         // 깨어난 뒤 첫 등장까지
    [SerializeField] private float emergeTime = 0.9f;         // 구멍에서 나오는 시간
    [SerializeField] private float holdBeforeAttack = 0.3f;   // 나온 뒤 공격 시작까지
    [SerializeField] private int attacksPerAppearance = 1;    // 한 번 나왔을 때 광선 횟수
    [SerializeField] private float attackGap = 0.8f;          // 광선 사이 간격 (횟수가 2 이상일 때)
    [SerializeField] private float holdAfterAttack = 1.2f;    // 공격이 끝난 뒤 머무는 시간 (이때 꼬리 보석을 때릴 수 있음)
    [SerializeField] private float retractTime = 0.8f;        // 구멍으로 들어가는 시간
    [SerializeField] private float hiddenTime = 1.6f;         // 모두 숨어 있는 시간

    [Header("위치 (그림 크기 기준 기본값, 어긋나면 조절)")]
    [SerializeField] private float extendedOffset = 3.1f;     // 완전히 나왔을 때 그림 중심이 몸 시작 위치에서 떨어진 거리
    [SerializeField] private float retractedOffset = -3.0f;   // 완전히 숨었을 때 (벽 안)
    [SerializeField] private float bossYOffset = -0.44f;      // 보스 몸이 구멍 높이에 맞도록 보정
    [SerializeField] private float tailYOffset = 0.19f;
    [Tooltip("보스를 구멍 방향(방 안쪽 +, 벽 쪽 -)으로 미세 이동. 가로 어긋남 보정")]
    [SerializeField] private float bossSideOffset = 0f;
    [Tooltip("꼬리를 구멍 방향(방 안쪽 +, 벽 쪽 -)으로 미세 이동. 가로 어긋남 보정")]
    [SerializeField] private float tailSideOffset = 0f;       // 꼬리 몸이 구멍 높이에 맞도록 보정

    [Header("사망 연출")]
    [SerializeField] private float deathDuration = 2.2f;

    [Header("소리 (비워 두면 무음)")]
    [SerializeField] private AudioClip emergeClip;
    [SerializeField] private AudioClip retractClip;
    [SerializeField, Range(0f, 2f)] private float sfxVolume = 0.8f;

    public float DeathDuration => deathDuration;

    private EnemyHealth health;
    private IntestineBeamAttack bossAttack;
    private SpriteRenderer bossSr;
    private BossHole lastBossHole, lastTailHole;
    private bool dying;
    private Coroutine loop;
    private bool useMask;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        health.Invulnerable = true;   // 이 보스는 보석으로만 죽음

        // Boss/Tail 칸에 Project의 프리팹 '원본'이 들어가 있으면 씬의 보스가 아니라 원본을 움직이게 됨
        if ((boss != null && !boss.gameObject.scene.IsValid()) || (tail != null && !tail.gameObject.scene.IsValid()))
        {
            Debug.LogError("[IntestineBossDirector] Boss/Tail 칸이 Project의 프리팹 원본을 가리키고 있습니다! Director 프리팹을 열어 Hierarchy의 자식(IntestineBoss, IntestineTail)을 끌어다 넣으세요.", this);
            return;
        }

        if (boss != null)
        {
            bossAttack = boss.GetComponentInChildren<IntestineBeamAttack>(true);
            bossSr = EnemyHitFlash.FindBodySprite(boss.gameObject);
            if (bossAttack != null) bossAttack.AutoAttack = false;   // 공격 시점은 이 스크립트가 정함
            boss.gameObject.SetActive(false);
        }
        if (tail != null)
        {
            tail.AllGemsBroken += OnAllGemsBroken;
            tail.gameObject.SetActive(false);
        }
        BuildHolesAndMask();
        if (holes == null || holes.Length < 2)
            Debug.LogWarning("[IntestineBossDirector] 구멍이 2개 이상 필요합니다 (보스 1 + 꼬리 1).", this);
    }

    // 구멍(양쪽 벽)과 방 바닥 마스크를 코드로 만듦
    private void BuildHolesAndMask()
    {
        if ((holes == null || holes.Length == 0) && holePrefab != null && holeY != null)
        {
            var list = new List<BossHole>();
            float wx = roomInnerSize.x * 0.5f;
            foreach (float y in holeY)
            {
                BossHole l = Instantiate(holePrefab, transform.position + new Vector3(-wx, y, 0f), Quaternion.identity, transform);
                l.Configure(true);    // 왼쪽 벽: 오른쪽으로 나옴
                BossHole r = Instantiate(holePrefab, transform.position + new Vector3(wx, y, 0f), Quaternion.identity, transform);
                r.Configure(false);   // 오른쪽 벽: 왼쪽으로 나옴
                list.Add(l); list.Add(r);
            }
            holes = list.ToArray();
        }

        useMask = maskSprite != null;
        if (useMask)
        {
            GameObject go = new GameObject("RoomMask");
            go.transform.SetParent(transform, false);
            SpriteMask m = go.AddComponent<SpriteMask>();
            m.sprite = maskSprite;
            Vector2 sz = maskSprite.bounds.size;   // 유닛 단위 그림 크기
            go.transform.localScale = new Vector3(roomInnerSize.x / sz.x, roomInnerSize.y / sz.y, 1f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        // 씬 화면에서 방 영역(하늘색)과 구멍 위치(초록)를 미리 확인하는 용도
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(transform.position, new Vector3(roomInnerSize.x, roomInnerSize.y, 0f));
        if (holeY == null) return;
        Gizmos.color = Color.green;
        float wx = roomInnerSize.x * 0.5f;
        foreach (float y in holeY)
        {
            Gizmos.DrawWireSphere(transform.position + new Vector3(-wx, y, 0f), 0.4f);
            Gizmos.DrawWireSphere(transform.position + new Vector3(wx, y, 0f), 0.4f);
        }
    }

    private void OnEnable()
    {
        Debug.Log($"[IntestineBossDirector] OnEnable (boss={(boss != null)}, tail={(tail != null)}, holes={(holes != null ? holes.Length : 0)}, dying={dying}, timeScale={Time.timeScale})", this);
        if (!dying && loop == null) loop = StartCoroutine(Loop());
    }

    // 잠들었다 깨어나는 경우에 대비해, 꺼질 때 반복을 끊음 (죽는 연출은 따로 돌아감)
    private void OnDisable()
    {
        if (dying) return;
        if (loop != null) { StopCoroutine(loop); loop = null; }
        if (boss != null) boss.gameObject.SetActive(false);
        if (tail != null) tail.gameObject.SetActive(false);
    }

    // ---------------- 반복: 구멍 고르기 -> 나오기 -> 공격 -> 들어가기 ----------------
    private IEnumerator Loop()
    {
        Debug.Log("[IntestineBossDirector] Loop 시작, 대기 중...", this);
        yield return new WaitForSeconds(startDelay);
        Debug.Log("[IntestineBossDirector] 대기 끝", this);

        while (!dying)
        {
            if (holes == null || holes.Length < 2) yield break;

            // 보스 구멍과 꼬리 구멍(서로 다른 구멍)을 무작위로 고름. 가능하면 직전과 다른 구멍.
            BossHole bossHole = PickHole(null, lastBossHole);
            BossHole tailHole = PickHole(bossHole, lastTailHole);
            lastBossHole = bossHole; lastTailHole = tailHole;
            Debug.Log($"[IntestineBossDirector] 보스 구멍: {bossHole.name} {bossHole.transform.position} / 꼬리 구멍: {tailHole.name} {tailHole.transform.position} / 구멍 총 {holes.Length}개", this);

            PrepareBody(boss, bossHole, bossYOffset);
            PrepareBody(tail.transform, tailHole, tailYOffset);

            bossSr.sortingOrder = bossHole.BodyOrder;
            bossSr.maskInteraction = useMask ? SpriteMaskInteraction.VisibleInsideMask : SpriteMaskInteraction.None;
            tail.Setup(tailHole.FacingRight, useMask, tailHole.BodyOrder);
            bossAttack.LockFacing(bossHole.FacingRight);

            Play(emergeClip);
            Debug.Log($"[IntestineBossDirector] 보스 켜짐={boss.gameObject.activeInHierarchy} 위치={boss.position} 꼬리 켜짐={tail.gameObject.activeInHierarchy} 위치={tail.transform.position} bossSr={(bossSr != null)} 정렬={(bossSr != null ? bossSr.sortingOrder : -1)}", this);
            yield return Move(bossHole, tailHole, 0f, 1f, emergeTime);
            Debug.Log("[IntestineBossDirector] 나오기 완료 → 공격", this);
            tail.SetExposed(true);

            yield return new WaitForSeconds(holdBeforeAttack);
            for (int i = 0; i < Mathf.Max(1, attacksPerAppearance) && !dying; i++)
            {
                bossAttack.StartAttack();
                yield return null;
                float guard = 0f;
                while (bossAttack.IsAttacking && guard < 20f) { guard += Time.deltaTime; yield return null; }   // 광선이 끝날 때까지
                if (i < attacksPerAppearance - 1) yield return new WaitForSeconds(attackGap);
            }
            yield return new WaitForSeconds(holdAfterAttack);

            Debug.Log("[IntestineBossDirector] 공격 끝 → 들어가기", this);
            tail.SetExposed(false);
            Play(retractClip);
            yield return Move(bossHole, tailHole, 1f, 0f, retractTime);
            boss.gameObject.SetActive(false);
            tail.gameObject.SetActive(false);

            yield return new WaitForSeconds(hiddenTime);
        }
    }

    private BossHole PickHole(BossHole exclude, BossHole avoid)
    {
        var pool = new List<BossHole>();
        foreach (BossHole h in holes)
        {
            if (h == null || h == exclude) continue;
            // 같은 자리에 겹쳐 놓인 구멍도 같은 구멍으로 취급
            if (exclude != null && Vector2.Distance(h.transform.position, exclude.transform.position) < 0.5f) continue;
            pool.Add(h);
        }
        if (pool.Count > 1 && avoid != null) pool.Remove(avoid);
        return pool[Random.Range(0, pool.Count)];
    }

    // 몸을 숨은 위치에 놓고 켬
    private void PrepareBody(Transform body, BossHole hole, float yOffset)
    {
        // 부모(빈 오브젝트 Boss/Tail 등)가 꺼져 있으면 자식을 켜도 안 보이므로 Director까지 모두 켬
        for (Transform t = body.parent; t != null && t != transform; t = t.parent) t.gameObject.SetActive(true);
        body.gameObject.SetActive(true);
        SetPose(body, hole, 0f, yOffset);
    }

    private void SetPose(Transform body, BossHole hole, float e, float yOffset)
    {
        float off = Mathf.Lerp(retractedOffset, extendedOffset, e);
        off += (body == boss) ? bossSideOffset : tailSideOffset;
        Vector2 p = hole.AnchorPosition + hole.Direction * off;
        body.position = new Vector3(p.x, p.y + yOffset, body.position.z);
    }

    // 보스와 꼬리를 함께 e: from -> to 로 이동 (부드럽게)
    private IEnumerator Move(BossHole bossHole, BossHole tailHole, float from, float to, float time)
    {
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float e = Mathf.SmoothStep(from, to, t / time);
            SetPose(boss, bossHole, e, bossYOffset);
            SetPose(tail.transform, tailHole, e, tailYOffset);
            yield return null;
        }
        SetPose(boss, bossHole, to, bossYOffset);
        SetPose(tail.transform, tailHole, to, tailYOffset);
    }

    // ---------------- 죽음 ----------------
    private void OnAllGemsBroken()
    {
        if (dying) return;
        health.Invulnerable = false;
        health.Kill();    // EnemyHealth가 BeginDeath()를 부르고, 방 클리어 판정(IsDead)도 처리
    }

    public void BeginDeath()
    {
        if (dying && deathStarted) return;
        dying = true;
        deathStarted = true;
        if (loop != null) { StopCoroutine(loop); loop = null; }
        StopAllCoroutines();
        StartCoroutine(DeathRoutine());
    }

    private bool deathStarted;

    private IEnumerator DeathRoutine()
    {
        // 진행 중이던 공격을 끊고, 나와 있는 보스/꼬리를 구멍으로 되돌려 보냄
        if (bossAttack != null) bossAttack.enabled = false;
        if (tail != null) tail.SetExposed(false);

        Play(retractClip);
        float t = 0f;
        float time = Mathf.Max(0.5f, deathDuration - 0.4f);
        BossHole bh = lastBossHole, th = lastTailHole;
        // 현재 위치에서 구멍 안쪽으로 천천히 후퇴
        Vector3 b0 = boss != null ? boss.position : Vector3.zero;
        Vector3 t0 = tail != null ? tail.transform.position : Vector3.zero;
        while (t < time)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            if (boss != null && boss.gameObject.activeSelf && bh != null)
                boss.position = b0 + (Vector3)(-bh.Direction) * (extendedOffset - retractedOffset) * k;
            if (tail != null && tail.gameObject.activeSelf && th != null)
                tail.transform.position = t0 + (Vector3)(-th.Direction) * (extendedOffset - retractedOffset) * k;
            t += Time.deltaTime;
            yield return null;
        }
        if (boss != null) boss.gameObject.SetActive(false);
        if (tail != null) tail.gameObject.SetActive(false);
    }

    private void Play(AudioClip clip)
    {
        if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position, sfxVolume);
    }
}