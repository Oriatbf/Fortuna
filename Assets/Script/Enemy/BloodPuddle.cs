using System.Collections.Generic;
using UnityEngine;

// 바닥에 깔리는 피 장판. 플레이어가 위에 서 있으면 일정 간격으로 피해를 준다.
// 시간이 지나면 서서히 옅어지다가 사라진다.
// 3D 버전: 루트에 3D 콜라이더(Box/Sphere/Capsule 등 볼록한 것)를 두고, 그림(자식)은 바닥에 눕힘(Rotation X 90).
// 플레이어가 가만히 서 있어도(물리가 잠들어도) 피해가 들어가도록, 트리거 이벤트 대신 직접 겹침을 확인함.
[RequireComponent(typeof(Collider))]
public class BloodPuddle : MonoBehaviour
{
    [SerializeField] private int damage = 1;              // 한 번에 깎는 체력
    [SerializeField] private float tickInterval = 0.7f;   // 위에 서 있을 때 피해가 들어가는 간격(초)
    [SerializeField] private float lifetime = 8f;         // 장판이 남아 있는 시간(초)
    [SerializeField] private float fadeTime = 1.5f;       // 사라지기 전에 서서히 옅어지는 시간(초)
    [SerializeField] private float growTime = 0.25f;      // 바닥에 퍼지는 시간(초). 퍼지는 동안은 피해 없음

    private static readonly List<BloodPuddle> all = new List<BloodPuddle>();

    // 이 장판을 만든 적 (포탑 등). 그 적이 죽으면 ClearOwnedBy로 한꺼번에 지움. 보스 장판은 비어 있음
    public GameObject Owner { get; set; }

    private SpriteRenderer sr;
    private Collider[] cols;
    private Vector3 baseScale;
    private float age;
    private float nextDamageTime;
    private PlayerHealth player;
    private Collider playerCol;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all.Clear(); }

    private void Awake()
    {
        sr = GetComponentInChildren<SpriteRenderer>();
        baseScale = transform.localScale;
        transform.localScale = baseScale * 0.2f;   // 작게 시작해서 퍼짐

        cols = GetComponents<Collider>();
        foreach (Collider c in cols) c.isTrigger = true;   // 막지 않고 '닿음'만 감지

        all.Add(this);
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerHealth>();
        if (player == null) return;
        foreach (Collider c in player.GetComponentsInChildren<Collider>())
            if (!c.isTrigger) { playerCol = c; break; }   // 획득 범위 같은 트리거는 건너뜀
    }

    private void OnDestroy()
    {
        all.Remove(this);
    }

    private void Update()
    {
        age += Time.deltaTime;

        // 퍼지는 연출
        if (age < growTime)
            transform.localScale = baseScale * Mathf.Lerp(0.2f, 1f, age / growTime);
        else
            transform.localScale = baseScale;

        // 사라지기 전 서서히 옅어짐
        if (sr != null)
        {
            float fade = Mathf.Clamp01((lifetime - age) / fadeTime);
            Color c = sr.color;
            c.a = fade;
            sr.color = c;
        }

        if (age >= lifetime) { Destroy(gameObject); return; }

        TryDamage();
    }

    private void TryDamage()
    {
        if (age < growTime) return;                          // 아직 퍼지는 중
        if (age > lifetime - fadeTime * 0.5f) return;        // 거의 사라질 때는 안전
        if (Time.time < nextDamageTime) return;
        if (player == null || playerCol == null) return;

        if (!OverlapsPlayer()) return;
        player.TakeDamage(damage);
        nextDamageTime = Time.time + tickInterval;
    }

    // 장판 콜라이더와 플레이어 콜라이더가 바닥 평면(X-Z)에서 겹치는지 (높이는 무시)
    private bool OverlapsPlayer()
    {
        foreach (Collider c in cols)
        {
            if (c == null || !c.enabled) continue;
            Vector3 a = c.ClosestPoint(playerCol.bounds.center);   // 장판에서 플레이어 중심에 가장 가까운 점
            Vector3 b = playerCol.ClosestPoint(a);                 // 그 점에서 플레이어 몸까지 가장 가까운 점
            Vector2 d = new Vector2(a.x - b.x, a.z - b.z);
            if (d.sqrMagnitude < 0.0025f) return true;             // 5cm 이내면 겹친 것
        }
        return false;
    }

    // 지금 바로 서서히 사라지기 시작 (time초 뒤 완전히 사라짐). 사라지는 중에는 피해 없음
    // 장판 크기(피해 범위) 배율. Awake에서 기억한 원래 크기도 같이 바꿈
    public void MultiplyScale(float multiplier)
    {
        baseScale *= multiplier;
        transform.localScale *= multiplier;
    }

    public void FadeOutNow(float time)
    {
        time = Mathf.Max(0.01f, time);
        if (lifetime - age <= time) return;   // 이미 곧 사라지는 중
        fadeTime = time;
        lifetime = age + time;
        nextDamageTime = float.MaxValue;      // 사라지는 동안 피해 없음
    }

    // owner가 만든 장판만 지움 (포탑이 죽을 때). fadeTime이 0이면 즉시 지움
    public static void ClearOwnedBy(GameObject owner, float fadeTime = 0.3f)
    {
        if (owner == null) return;
        foreach (BloodPuddle p in new List<BloodPuddle>(all))
        {
            if (p == null || p.Owner != owner) continue;
            if (fadeTime <= 0f) Destroy(p.gameObject);
            else p.FadeOutNow(fadeTime);
        }
    }

    // 보스가 죽으면 남아 있는 장판을 모두 지움
    public static void ClearAll()
    {
        foreach (BloodPuddle p in new List<BloodPuddle>(all))
            if (p != null) Destroy(p.gameObject);
    }
}
