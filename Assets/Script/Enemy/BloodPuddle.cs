using System.Collections.Generic;
using UnityEngine;

// 바닥에 깔리는 피 장판. 플레이어가 위에 서 있으면 일정 간격으로 피해를 준다.
// 시간이 지나면 서서히 옅어지다가 사라진다.
[RequireComponent(typeof(Collider2D))]
public class BloodPuddle : MonoBehaviour
{
    [SerializeField] private int damage = 1;              // 한 번에 깎는 체력
    [SerializeField] private float tickInterval = 0.7f;   // 위에 서 있을 때 피해가 들어가는 간격(초)
    [SerializeField] private float lifetime = 8f;         // 장판이 남아 있는 시간(초)
    [SerializeField] private float fadeTime = 1.5f;       // 사라지기 전에 서서히 옅어지는 시간(초)
    [SerializeField] private float growTime = 0.25f;      // 바닥에 퍼지는 시간(초). 퍼지는 동안은 피해 없음

    private static readonly List<BloodPuddle> all = new List<BloodPuddle>();

    private SpriteRenderer sr;
    private Vector3 baseScale;
    private float age;
    private float nextDamageTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all.Clear(); }

    private void Awake()
    {
        sr = GetComponentInChildren<SpriteRenderer>();
        baseScale = transform.localScale;
        transform.localScale = baseScale * 0.2f;   // 작게 시작해서 퍼짐

        Collider2D col = GetComponent<Collider2D>();
        col.isTrigger = true;   // 막지 않고 '닿음'만 감지

        all.Add(this);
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

        if (age >= lifetime) Destroy(gameObject);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (age < growTime) return;                          // 아직 퍼지는 중
        if (age > lifetime - fadeTime * 0.5f) return;        // 거의 사라질 때는 안전
        if (Time.time < nextDamageTime) return;

        PlayerHealth player = other.GetComponentInParent<PlayerHealth>();
        if (player == null) return;

        player.TakeDamage(damage);
        nextDamageTime = Time.time + tickInterval;
    }

    // 보스가 죽으면 남아 있는 장판을 모두 지움
    public static void ClearAll()
    {
        foreach (BloodPuddle p in new List<BloodPuddle>(all))
            if (p != null) Destroy(p.gameObject);
    }
}