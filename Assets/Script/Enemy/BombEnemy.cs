using UnityEngine;

// 시한 폭탄형 적
// 플레이어를 쫒다가 범위 안에 들어오면 멈춤, 일정 시간 이후 폭발
[RequireComponent(typeof(Rigidbody2D))]
public class BombEnemy : MonoBehaviour
{
    private enum State { Chase, Fuse, Explode }

    [Header("발동 조건")]
    [SerializeField] private float triggerRange = 2.5f;     // 플레이어가 이 거리 안에 들어오면 멈추고 폭발 준비 시작

    [Header("폭발")]
    [SerializeField] private float fuseTime = 1.5f;         // 멈춘 뒤 폭발까지 걸리는 시간(초)
    [SerializeField] private float explosionRadius = 3.5f;  // 폭발 범위 (반지름)
    [SerializeField] private int damage = 2;                // 폭발 데미지
    [SerializeField] private float explosionVisualTime = 0.3f;   // 폭발 이펙트가 보이는 시간(초)

    [Header("폭발 연출")]
    [SerializeField] private Color warningColor = Color.red;                                // 적 몸이 깜빡일 때의 색
    [SerializeField] private Color zoneColor = new Color(1f, 0.15f, 0.1f, 0.35f);           // 폭발 범위 표시 색
    [SerializeField] private Color explosionColor = new Color(1f, 0.6f, 0.1f, 0.9f);        // 폭발 순간의 색
    [SerializeField] private float blinkSpeedStart = 2f;    // 깜빡임 속도 (초당 횟수): 처음
    [SerializeField] private float blinkSpeedEnd = 10f;     // 깜빡임 속도 (초당 횟수): 폭발 직전

    private Rigidbody2D rb;
    private EnemyChase chase;           // 평소 이동을 담당 (폭발 준비 중에는 꺼둠)
    private SpriteRenderer sprite;
    private Color originalColor;
    private PlayerHealth target;

    private State state = State.Chase;
    private float stateStartTime;
    private float blinkPhase;

    private GameObject zone;            // 폭발 범위를 보여주는 원
    private SpriteRenderer zoneRenderer;

    private static Sprite circleSprite; // 코드로 만든 흰색 원 그림 (모든 폭탄이 공유)

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        chase = GetComponent<EnemyChase>();

        sprite = GetComponentInChildren<SpriteRenderer>();
        if (sprite != null) originalColor = sprite.color;
    }

    private void Start()
    {
        target = FindAnyObjectByType<PlayerHealth>();
    }

    // 폭발 전에 쓰러지거나 이 스크립트가 꺼지면 폭발하지 않고 표시도 지움
    private void OnDisable()
    {
        if (state != State.Fuse) return;

        if (sprite != null) sprite.color = originalColor;
        DestroyZone();
        state = State.Chase;
    }

    private void OnDestroy()
    {
        DestroyZone();
    }

    private void Update()
    {
        switch (state)
        {
            case State.Chase:
                // 플레이어가 범위 안에 들어오면 폭발 준비
                if (target != null &&
                    Vector2.Distance(transform.position, target.transform.position) <= triggerRange)
                {
                    StartFuse();
                }
                break;

            case State.Fuse:
                UpdateFuse();
                break;

            case State.Explode:
                UpdateExplosionVisual();
                break;
        }
    }

    private void FixedUpdate()
    {
        // 폭발 준비 중에는 플레이어가 밀어도 움직이지 않게 고정
        if (state == State.Fuse) rb.linearVelocity = Vector2.zero;
    }

    private void StartFuse()
    {
        state = State.Fuse;
        stateStartTime = Time.time;
        blinkPhase = 0f;

        if (chase != null) chase.enabled = false;   // 평소 이동을 끄고
        rb.linearVelocity = Vector2.zero;           // 제자리에 멈춤

        // 폭발 범위를 보여주는 원을 만듦
        zone = new GameObject("BlastZone");
        zone.transform.position = transform.position;
        zone.transform.localScale = Vector3.one * explosionRadius * 2f;   // 그림이 1칸짜리라서 지름만큼 키움

        zoneRenderer = zone.AddComponent<SpriteRenderer>();
        zoneRenderer.sprite = GetCircleSprite();
        zoneRenderer.color = zoneColor;
        if (sprite != null)
        {
            zoneRenderer.sortingLayerID = sprite.sortingLayerID;
            zoneRenderer.sortingOrder = sprite.sortingOrder + 1;
        }
    }

    private void UpdateFuse()
    {
        float t = Mathf.Clamp01((Time.time - stateStartTime) / fuseTime);   // 0 -> 1: 폭발이 가까워질수록 커짐

        // 깜빡임은 폭발이 가까워질수록 점점 빨라짐
        blinkPhase += Time.deltaTime * Mathf.Lerp(blinkSpeedStart, blinkSpeedEnd, t) * Mathf.PI * 2f;
        float blink = (Mathf.Sin(blinkPhase) + 1f) * 0.5f;
        if (sprite != null) sprite.color = Color.Lerp(originalColor, warningColor, blink);

        if (t >= 1f) Explode();
    }

    private void Explode()
    {
        state = State.Explode;
        stateStartTime = Time.time;

        // 폭발 범위 안의 플레이어에게 피해를 줌
        foreach (Collider2D col in Physics2D.OverlapCircleAll(transform.position, explosionRadius))
        {
            PlayerHealth player = col.GetComponentInParent<PlayerHealth>();
            if (player != null)
            {
                player.TakeDamage(damage);
                break;   // 플레이어는 한 번만 맞음
            }
        }

        // 폭탄 본체는 사라진 것처럼 숨김 (이펙트가 끝나면 오브젝트를 지움)
        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>())
            sr.enabled = false;
        foreach (Collider2D col in GetComponentsInChildren<Collider2D>())
            col.enabled = false;
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;

        zoneRenderer.color = explosionColor;
    }

    // 폭발 이펙트. 원이 범위 끝까지 빠르게 퍼지면서 사라짐
    private void UpdateExplosionVisual()
    {
        float t = (Time.time - stateStartTime) / explosionVisualTime;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        float eased = 1f - (1f - t) * (1f - t);   // 처음에 빠르게 퍼지고 끝에서 느려짐
        zone.transform.localScale = Vector3.one * explosionRadius * 2f * Mathf.Lerp(0.5f, 1f, eased);

        Color c = explosionColor;
        c.a = explosionColor.a * (1f - t);
        zoneRenderer.color = c;
    }

    private void DestroyZone()
    {
        if (zone != null) Destroy(zone);
        zone = null;
        zoneRenderer = null;
    }

    // 지름 1칸짜리 흰색 원 그림을 코드로 만들어서 재사용
    private static Sprite GetCircleSprite()
    {
        if (circleSprite != null) return circleSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;

        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float alpha = Mathf.Clamp01(c - d + 0.5f);   // 가장자리를 1픽셀 정도 부드럽게
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return circleSprite;
    }

    // Scene 창에서 적을 선택하면 발동 거리(노랑)와 폭발 범위(빨강)를 보여줌
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, triggerRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}