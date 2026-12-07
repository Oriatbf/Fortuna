using UnityEngine;

// 시한 폭탄형 적 (2.5D / 3D 물리 버전)
// 플레이어를 쫒다가 범위 안에 들어오면 멈춤, 일정 시간 이후 폭발
// 바닥 평면은 월드 XZ. 폭발 범위 원은 바닥에 눕혀서 표시함.
// 애니메이션: 폭발 준비를 시작할 때 EnemyAnimation.PlayAttack(fuseTime)을 불러 Attack 트리거를 켬
//   (Animator에서 Attack -> 폭탄 설치 -> 도망 클립으로 이어 붙이면 fuseTime 동안 재생됨)
[RequireComponent(typeof(Rigidbody))]
public class BombEnemy3D : MonoBehaviour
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
    [SerializeField] private bool blinkBody = false;        // 몸이 붉게 깜빡이게 할지 (그림에 불꽃이 있으면 꺼도 됨)
    [SerializeField] private Color warningColor = Color.red;                                // 적 몸이 깜빡일 때의 색
    [SerializeField] private Color zoneColor = new Color(1f, 0.15f, 0.1f, 0.35f);           // 폭발 범위 표시 색
    [SerializeField] private Color explosionColor = new Color(1f, 0.6f, 0.1f, 0.9f);        // 폭발 순간의 색
    [SerializeField] private float blinkSpeedStart = 2f;    // 깜빡임 속도 (초당 횟수): 처음
    [SerializeField] private float blinkSpeedEnd = 10f;     // 깜빡임 속도 (초당 횟수): 폭발 직전
    [SerializeField] private float zoneHeight = 0.03f;      // 범위 원을 바닥보다 살짝 띄우는 높이 (바닥과 겹쳐 깜빡이지 않게)

    [Header("사운드 (AudioLoader 이름, 비우면 없음)")]
    [SerializeField] private string explosionSfx = "BombExplosion";
    [Tooltip("카운트다운 소리. 폭발할 때까지 반복해서 재생되고, 폭발이 가까워질수록 점점 빨라짐")]
    [SerializeField] private string countdownSfx = "BombCountDown";
    [SerializeField] private float countdownIntervalStart = 0.5f;   // 처음 반복 간격(초)
    [SerializeField] private float countdownIntervalEnd = 0.12f;    // 폭발 직전 반복 간격(초)
    [Tooltip("카운트다운 음높이: 처음 → 폭발 직전 (점점 높아지며 긴장감). 둘 다 1이면 그대로")]
    [SerializeField] private Vector2 countdownPitch = new Vector2(1f, 1.3f);
    [SerializeField, Range(0f, 2f)] private float countdownVolume = 1f;


    private Rigidbody rb;
    private EnemyChase3D chase;         // 평소 이동을 담당 (폭발 준비 중에는 꺼둠)
    private EnemyAnimation enemyAnim;
    private SpriteRenderer sprite;
    private Color originalColor;
    private PlayerHealth target;

    private State state = State.Chase;
    private float stateStartTime;
    private float blinkPhase;
    private float nextCountdownTime;

    private GameObject zone;            // 폭발 범위를 보여주는 원
    private SpriteRenderer zoneRenderer;

    private static Sprite circleSprite; // 코드로 만든 흰색 원 그림 (모든 폭탄이 공유)

    // 폭발 범위를 배율만큼 키움 (폭탄 엘리트면 MapGenerator가 부름). 범위 표시 원도 같이 커짐
    public void MultiplyExplosionRadius(float multiplier) => explosionRadius *= multiplier;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        chase = GetComponent<EnemyChase3D>();
        enemyAnim = GetComponent<EnemyAnimation>();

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

    // 바닥 좌표 (x, z)
    private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

    private void Update()
    {
        switch (state)
        {
            case State.Chase:
                // 플레이어가 범위 안에 들어오면 폭발 준비
                if (target != null &&
                    Vector2.Distance(Flat(transform.position), Flat(target.transform.position)) <= triggerRange)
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
        if (state == State.Fuse) rb.linearVelocity = Vector3.zero;
    }

    private void StartFuse()
    {
        state = State.Fuse;
        stateStartTime = Time.time;
        blinkPhase = 0f;
        nextCountdownTime = Time.time;   // 멈추자마자 첫 소리

        if (chase != null) chase.enabled = false;   // 평소 이동을 끄고
        rb.linearVelocity = Vector3.zero;           // 제자리에 멈춤

        // 폭탄 설치 -> 도망 모션 재생 (이 시간 동안은 피격 모션이 끼어들지 않고, 바라보는 방향도 고정)
        if (enemyAnim != null) enemyAnim.PlayAttack(fuseTime);


        // 폭발 범위를 보여주는 원을 바닥에 눕혀서 만듦
        zone = new GameObject("BlastZone");
        zone.transform.position = transform.position + Vector3.up * zoneHeight;
        zone.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // 바닥(XZ 평면)에 눕힘
        SetZoneDiameter(explosionRadius * 2f);

        zoneRenderer = zone.AddComponent<SpriteRenderer>();
        zoneRenderer.sprite = GetCircleSprite();
        zoneRenderer.color = zoneColor;
        if (sprite != null)
        {
            zoneRenderer.sortingLayerID = sprite.sortingLayerID;
            zoneRenderer.sortingOrder = sprite.sortingOrder - 1;   // 바닥 표시라서 적 그림 뒤에 그림
        }
    }

    // 그림이 1칸짜리라서 지름만큼 키움 (눕혀 있으므로 x, y 크기가 바닥의 가로, 세로가 됨)
    private void SetZoneDiameter(float diameter)
    {
        zone.transform.localScale = new Vector3(diameter, diameter, 1f);
    }

    private void UpdateFuse()
    {
        float t = Mathf.Clamp01((Time.time - stateStartTime) / fuseTime);   // 0 -> 1: 폭발이 가까워질수록 커짐

        if (blinkBody)
        {
            // 깜빡임은 폭발이 가까워질수록 점점 빨라짐
            blinkPhase += Time.deltaTime * Mathf.Lerp(blinkSpeedStart, blinkSpeedEnd, t) * Mathf.PI * 2f;
            float blink = (Mathf.Sin(blinkPhase) + 1f) * 0.5f;
            if (sprite != null) sprite.color = Color.Lerp(originalColor, warningColor, blink);
        }

        // 카운트다운 소리 반복: 폭발이 가까워질수록 간격이 짧아지고 음이 높아짐
        if (t < 1f && Time.time >= nextCountdownTime)
        {
            PlaySfx(countdownSfx, Mathf.Lerp(countdownPitch.x, countdownPitch.y, t), countdownVolume);
            nextCountdownTime = Time.time + Mathf.Max(0.03f, Mathf.Lerp(countdownIntervalStart, countdownIntervalEnd, t));
        }

        if (t >= 1f) Explode();
    }

    private static void PlaySfx(string sfxName, float pitch = 1f, float volume = 1f)
    {
        if (string.IsNullOrEmpty(sfxName) || volume <= 0f || AudioManager.Inst == null) return;
        AudioManager.Inst.PlaySFX(sfxName, pitch, volume);
    }

    private void Explode()
    {
        state = State.Explode;
        stateStartTime = Time.time;

        PlaySfx(explosionSfx);

        // 폭발 범위 안의 플레이어에게 피해를 줌
        foreach (Collider col in Physics.OverlapSphere(transform.position, explosionRadius, ~0, QueryTriggerInteraction.Ignore))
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
        foreach (Collider col in GetComponentsInChildren<Collider>())
            col.enabled = false;
        rb.linearVelocity = Vector3.zero;
        rb.isKinematic = true;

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
        SetZoneDiameter(explosionRadius * 2f * Mathf.Lerp(0.5f, 1f, eased));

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
