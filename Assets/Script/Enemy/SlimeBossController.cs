using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 슬라임 보스: 체력 66% / 33%에서 분열하고, 모든 슬라임이 하나의 체력을 공유한다.
//   1마리(크기0) -> 66% -> 2마리(크기1) -> 33% -> 4마리(크기2)
// - 이동은 EnemyChase가 담당 (이 스크립트는 그림/분열만 담당)
// - 분열된 슬라임은 이 오브젝트를 복제해서 만들고, EnemyHealth.JoinMaster로 체력을 원본과 공유함
// - 그림은 코드로 바꿈: Visual의 Animator는 쓰지 않음 (있으면 자동으로 꺼짐)
[RequireComponent(typeof(EnemyHealth))]
public class SlimeBossController : MonoBehaviour
{
    [Header("기어가기 그림 (각 8장, 순서대로)")]
    [SerializeField] private Sprite[] crawlBig;      // 크기0 (원래 보스)
    [SerializeField] private Sprite[] crawlMedium;   // 크기1 (1번 분열)
    [SerializeField] private Sprite[] crawlSmall;    // 크기2 (2번 분열)

    [Header("분열 그림 (각 10장, 순서대로)")]
    [SerializeField] private Sprite[] splitBig;      // 보스 -> 중간 슬라임 2마리 (128x96)
    [SerializeField] private Sprite[] splitMedium;   // 중간 -> 작은 슬라임 2마리 (80x64)

    [Header("애니메이션 속도")]
    [SerializeField] private float crawlFps = 9f;           // 움직일 때 기어가는 속도
    [SerializeField] private float idleCrawlFactor = 0.35f; // 멈춰 있을 때 꿈틀거림 속도 (움직일 때 대비 비율)
    [SerializeField] private float splitFps = 12f;
    [SerializeField] private float referenceSpeed = 2.5f;   // 이 속도일 때 crawlFps 그대로 (EnemyChase 이동 속도)

    [Header("분열")]
    [Range(0f, 1f)][SerializeField] private float firstSplitRatio = 0.66f;
    [Range(0f, 1f)][SerializeField] private float secondSplitRatio = 0.33f;
    [SerializeField] private float[] splitDistancePixels = { 28f, 18f };   // 분열 후 좌우로 벌어지는 거리(픽셀). 그림 마지막 장과 맞춰져 있음
    [SerializeField] private AudioClip splitClip;
    [SerializeField, Range(0f, 2f)] private float splitVolume = 1f;

    [Header("크기별 설정 (0=큰, 1=중간, 2=작은) - 그림 크기에 맞춘 기본값")]
    [SerializeField] private float[] colliderScale = { 1f, 0.6f, 0.36f };            // 콜라이더 크기 배율
    [SerializeField] private float[] colliderDropPixels = { 0f, 12.5f, 20.5f };      // 몸이 작아진 만큼 콜라이더 중심을 아래로 내리는 양(픽셀)
    [SerializeField] private float[] visualOffsetPixels = { 0f, -13f, -22f };        // 그림(Visual)을 내려서 바닥선을 맞추는 양(픽셀)
    [SerializeField] private float[] groundBelowCenterPixels = { 37f, 24f, 15f };    // 그림 중심에서 바닥선까지 거리 (사망 연출용)
    private const float PPU = 32f;

    [Header("사망 연출")]
    [SerializeField] private float deathDuration = 0.7f;
    [SerializeField] private AudioClip deathClip;
    [SerializeField, Range(0f, 2f)] private float deathVolume = 1f;

    public float DeathDuration => deathDuration;
    public bool IsClone { get; private set; }
    public int Stage => stage;

    // 원본이 가진 '처음 상태' (분신이 같은 기준을 쓰도록)
    private struct ColBase { public Vector2 size, offset; public float radius; }
    private List<ColBase> colBases;
    private Vector3 visualBaseLocal;

    private EnemyHealth health;
    private EnemyChase chase;
    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private Transform visual;
    private SlimeBossController master;

    private int stage;
    private bool splitting, dying;
    private float animTime;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        chase = GetComponent<EnemyChase>();
        rb = GetComponent<Rigidbody2D>();

        sr = EnemyHitFlash.FindBodySprite(gameObject);
        if (sr == null) { Debug.LogError("[SlimeBossController] SpriteRenderer를 찾지 못했습니다.", this); enabled = false; return; }
        visual = sr.transform;

        // 그림을 코드로 바꾸므로 Animator는 방해만 됨
        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;

        // 처음 상태 기억 (원본일 때만. 분신은 InitAsClone에서 원본 것을 받음)
        visualBaseLocal = visual.localPosition;
        colBases = new List<ColBase>();
        foreach (Collider2D c in GetComponents<Collider2D>())
        {
            ColBase b = new ColBase { offset = c.offset };
            if (c is CircleCollider2D cc) b.radius = cc.radius;
            else if (c is BoxCollider2D bc) b.size = bc.size;
            else if (c is CapsuleCollider2D cp) b.size = cp.size;
            else Debug.LogWarning("[SlimeBossController] Circle/Box/Capsule 콜라이더만 크기가 자동으로 바뀝니다: " + c.GetType().Name, this);
            colBases.Add(b);
        }
    }

    private void Start()
    {
        if (!IsClone) ApplyStage(0);
    }

    private void Update()
    {
        if (dying || health.IsDead) return;

        // 체력 비율에 따라 필요한 분열 단계 (공유 체력이므로 모든 슬라임이 같은 때에 분열)
        if (!splitting && stage < 2 && stage < TargetStage())
            StartCoroutine(SplitRoutine());

        if (splitting) return;

        // 기어가기 애니메이션: 움직이는 속도에 맞춰 재생
        Vector2 v = rb != null ? rb.linearVelocity : Vector2.zero;
        float speed = v.magnitude;
        float factor = speed > 0.15f ? Mathf.Clamp(speed / Mathf.Max(0.01f, referenceSpeed), 0.5f, 1.3f) : idleCrawlFactor;
        animTime += Time.deltaTime * crawlFps * factor;

        Sprite[] frames = CrawlFrames(stage);
        if (frames != null && frames.Length > 0)
            sr.sprite = frames[(int)animTime % frames.Length];

        // 그림은 오른쪽을 보고 있음. 왼쪽으로 가면 뒤집음
        if (v.x < -0.05f) sr.flipX = true;
        else if (v.x > 0.05f) sr.flipX = false;
    }

    private int TargetStage()
    {
        float r = health.HealthRatio;
        if (r <= secondSplitRatio) return 2;
        if (r <= firstSplitRatio) return 1;
        return 0;
    }

    private Sprite[] CrawlFrames(int s) => s == 0 ? crawlBig : s == 1 ? crawlMedium : crawlSmall;

    // ---------------- 분열 ----------------
    private IEnumerator SplitRoutine()
    {
        splitting = true;
        health.Invulnerable = true;
        if (chase != null) chase.enabled = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;

        Sprite[] frames = stage == 0 ? splitBig : splitMedium;
        if (splitClip != null) AudioSource.PlayClipAtPoint(splitClip, transform.position, splitVolume);

        if (frames != null && frames.Length > 0)
        {
            float t = 0f;
            int last = frames.Length - 1;
            while (true)
            {
                if (health.IsDead) yield break;
                int i = Mathf.Min((int)(t * splitFps), last);
                sr.sprite = frames[i];
                if (i >= last) break;
                t += Time.deltaTime;
                yield return null;
            }
            yield return null;   // 마지막 장을 한 프레임 보여줌
        }
        if (health.IsDead) yield break;

        // 마지막 장은 이미 '두 마리가 좌우로 벌어진 모습' -> 원본은 왼쪽, 분신은 오른쪽에 놓고 각자의 그림으로 교체
        float dx = splitDistancePixels[Mathf.Clamp(stage, 0, splitDistancePixels.Length - 1)] / PPU;
        Vector2 center = rb != null ? rb.position : (Vector2)transform.position;
        bool flip = sr.flipX;

        int newStage = stage + 1;
        SlimeBossController clone = Instantiate(gameObject, center + Vector2.right * dx, transform.rotation).GetComponent<SlimeBossController>();
        clone.InitAsClone(this, newStage, flip);

        MoveTo(center + Vector2.left * dx);
        stage = newStage;
        ApplyStage(stage);
        sr.flipX = flip;

        health.Invulnerable = false;
        if (chase != null) chase.enabled = true;
        splitting = false;
    }

    private void InitAsClone(SlimeBossController from, int newStage, bool flip)
    {
        IsClone = true;
        master = from.master != null ? from.master : from;
        visualBaseLocal = from.visualBaseLocal;
        colBases = from.colBases;
        stage = newStage;
        animTime = Random.value * 8f;   // 같은 동작으로 움직이지 않도록 어긋나게

        // 복제된 '피격 반짝임' 자식은 지움 (새로 만들어짐)
        foreach (Transform child in visual)
            if (child.name == "HitFlash") Destroy(child.gameObject);

        health.JoinMaster(master.health);
        health.Invulnerable = false;

        // EnemySleep이 복제 직후 잠들게 하므로 바로 깨움
        EnemySleep sleep = GetComponent<EnemySleep>();
        if (sleep != null) { sleep.Locked = false; sleep.Wake(); }
        if (chase != null) chase.enabled = true;

        ApplyStage(stage);
        sr.flipX = flip;
    }

    private void MoveTo(Vector2 pos)
    {
        if (rb != null) rb.position = pos;
        transform.position = pos;
    }

    // 크기 단계에 맞게 그림 높이/콜라이더를 바꿈
    private void ApplyStage(int s)
    {
        s = Mathf.Clamp(s, 0, 2);
        visual.localPosition = visualBaseLocal + new Vector3(0f, visualOffsetPixels[s] / PPU, 0f);

        Sprite[] frames = CrawlFrames(s);
        if (frames != null && frames.Length > 0) sr.sprite = frames[0];

        Collider2D[] cols = GetComponents<Collider2D>();
        for (int i = 0; i < cols.Length && i < colBases.Count; i++)
        {
            ColBase b = colBases[i];
            float f = colliderScale[s];
            Vector2 off = new Vector2(b.offset.x * f, b.offset.y - colliderDropPixels[s] / PPU);
            cols[i].offset = off;
            if (cols[i] is CircleCollider2D cc) cc.radius = b.radius * f;
            else if (cols[i] is BoxCollider2D bc) bc.size = b.size * f;
            else if (cols[i] is CapsuleCollider2D cp) cp.size = b.size * f;
        }
    }

    // ---------------- 사망 (EnemyHealth가 부름) ----------------
    public void BeginDeath()
    {
        if (dying) return;
        dying = true;
        StopAllCoroutines();
        if (deathClip != null && !IsClone) AudioSource.PlayClipAtPoint(deathClip, transform.position, deathVolume);
        StartCoroutine(DeathRoutine());
    }

    private IEnumerator DeathRoutine()
    {
        int s = Mathf.Clamp(stage, 0, 2);
        float bottomY = visualBaseLocal.y + (visualOffsetPixels[s] - groundBelowCenterPixels[s]) / PPU;   // 바닥선 높이(Visual 로컬)
        float below = groundBelowCenterPixels[s] / PPU;
        Vector3 baseScale = visual.localScale;
        Color c = sr.color;

        for (float t = 0f; t < deathDuration; t += Time.deltaTime)
        {
            float p = t / deathDuration;
            float sy = Mathf.Lerp(1f, 0.08f, p * p);       // 납작해짐
            float sx = Mathf.Lerp(1f, 1.35f, p);           // 옆으로 퍼짐
            visual.localScale = new Vector3(baseScale.x * sx, baseScale.y * sy, baseScale.z);
            visual.localPosition = new Vector3(visualBaseLocal.x, bottomY + below * sy, visualBaseLocal.z);   // 바닥선 고정
            sr.color = new Color(c.r, c.g, c.b, 1f - Mathf.Clamp01((p - 0.4f) / 0.6f));
            yield return null;
        }
        sr.color = new Color(c.r, c.g, c.b, 0f);
    }
}