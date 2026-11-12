using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 제자리에서 움직이지 않고, 정해진 순서의 패턴으로 공격하는 보스.
// 패턴 순서: [링 탄막] -> [소용돌이 탄막] -> [근거리 적 소환] -> 반복
// 각 패턴 직전에 몸 색이 변하는 '예고'가 있어서, 색을 보고 어떤 패턴이 올지 알 수 있다. (플레이어가 익혀서 파훼)
// 체력이 일정 이하로 떨어지면 2페이즈: 탄이 더 많아지고 패턴 사이 휴식이 짧아진다.
[RequireComponent(typeof(EnemyHealth))]
public class BossController : MonoBehaviour
{
    [Header("공통")]
    [SerializeField] private RangedEnemyProjectile bulletPrefab;     // 보스가 쏘는 탄환 (EnemyProjectile이 붙은 프리팹)
    [SerializeField] private int bulletDamage = 1;             // 탄 한 발의 피해 (1 = 반 칸)
    [SerializeField] private float bulletSpeed = 4f;
    [SerializeField] private float spawnRadius = 0.8f;         // 보스 중심에서 이만큼 떨어진 곳에서 탄이 나감
    [SerializeField] private float startDelay = 1.5f;          // 등장 후 첫 패턴까지 대기 시간
    [SerializeField] private float restBetweenPatterns = 2f;   // 패턴 사이 휴식 (플레이어가 숨 돌리는 시간)

    [Header("패턴 1: 링 탄막 (원형으로 한 번에 퍼짐, 매 번 틈이 엇갈림)")]
    [SerializeField] private float ringWindup = 1f;            // 예고 시간
    [SerializeField] private int ringBullets = 16;             // 한 번에 나가는 탄 수
    [SerializeField] private int ringWaves = 4;                // 링을 몇 번 쏘는지
    [SerializeField] private float ringInterval = 0.6f;        // 링 사이 간격(초)
    [SerializeField] private Color ringColor = new Color(1f, 0.9f, 0.2f);   // 예고 색: 노랑

    [Header("패턴 2: 소용돌이 탄막 (빙글빙글 돌면서 발사)")]
    [SerializeField] private float spiralWindup = 1f;
    [SerializeField] private float spiralDuration = 4f;        // 소용돌이를 쏘는 시간
    [SerializeField] private float spiralFireInterval = 0.08f; // 탄 한 발 간격
    [SerializeField] private float spiralAngleStep = 17f;      // 한 발마다 회전하는 각도
    [SerializeField] private int spiralArms = 2;               // 팔 개수 (2면 반대편에서 동시에 나감)
    [SerializeField] private Color spiralColor = new Color(0.3f, 0.9f, 1f); // 예고 색: 하늘

    [Header("패턴 3: 근거리 적 소환")]
    [SerializeField] private GameObject minionPrefab;          // 소환할 근거리 적 프리팹 (CommonEnemy)
    [SerializeField] private float summonWindup = 1.2f;
    [SerializeField] private int summonCount = 3;              // 한 번에 소환하는 수
    [SerializeField] private int maxMinions = 6;               // 동시에 살아 있을 수 있는 최대 수
    [SerializeField] private float summonRadius = 2.5f;        // 보스 중심에서 이만큼 떨어진 곳에 나타남
    [SerializeField] private LayerMask obstacleMask;           // 벽 레이어 (벽 안에 소환되지 않게)
    [SerializeField] private Color summonColor = new Color(0.8f, 0.4f, 1f); // 예고 색: 보라

    [Header("2페이즈 (체력이 이 비율 이하일 때)")]
    [SerializeField, Range(0f, 1f)] private float phase2HealthRatio = 0.5f;
    [SerializeField] private float phase2Intensity = 1.5f;     // 탄 수/소환 수 배율
    [SerializeField] private float phase2RestMultiplier = 0.6f;// 패턴 사이 휴식 배율 (작을수록 빨라짐)

    [Header("사망")]
    [SerializeField] private bool killMinionsOnDeath = true;   // 보스가 죽으면 소환된 적도 같이 죽임

    private EnemyHealth health;
    private BossHeartbeat heartbeat;   // 있으면 평소 박동을 맡김 (예고 중에는 박동을 멈춤)
    private SpriteRenderer sprite;
    private Color baseColor = Color.white;
    private Vector3 baseScale;
    private Transform visual;
    private readonly List<EnemyHealth> minions = new List<EnemyHealth>();

    private bool IsPhase2 => health.HealthRatio <= phase2HealthRatio;
    private float Intensity => IsPhase2 ? phase2Intensity : 1f;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        heartbeat = GetComponent<BossHeartbeat>();
        sprite = GetComponentInChildren<SpriteRenderer>();
        if (sprite != null)
        {
            baseColor = sprite.color;
            visual = sprite.transform;
            baseScale = visual.localScale;
        }
    }

    private void OnEnable()
    {
        StartCoroutine(PatternLoop());
    }

    // 사망 등으로 꺼지면 모든 패턴을 멈추고 색/크기를 되돌림
    private void OnDisable()
    {
        StopAllCoroutines();
        ResetLook();

        if (killMinionsOnDeath && health != null && health.IsDead)
        {
            foreach (EnemyHealth m in minions)
                if (m != null) m.TakeDamage(9999);
        }
    }

    // ---------- 패턴 순서 (고정 순서 = 플레이어가 외울 수 있음) ----------
    private IEnumerator PatternLoop()
    {
        yield return new WaitForSeconds(startDelay);

        while (true)
        {
            yield return Telegraph(ringColor, ringWindup);
            yield return RingPattern();
            yield return Rest();

            yield return Telegraph(spiralColor, spiralWindup);
            yield return SpiralPattern();
            yield return Rest();

            yield return Telegraph(summonColor, summonWindup);
            SummonPattern();
            yield return Rest();
        }
    }

    private IEnumerator Rest()
    {
        float t = restBetweenPatterns * (IsPhase2 ? phase2RestMultiplier : 1f);
        yield return new WaitForSeconds(t);
    }

    // ---------- 예고: 색이 변하고 몸이 부르르 떨림 ----------
    private IEnumerator Telegraph(Color color, float duration)
    {
        if (sprite == null)
        {
            yield return new WaitForSeconds(duration);
            yield break;
        }

        if (heartbeat != null) heartbeat.Paused = true;   // 예고 중에는 박동 멈춤

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            // 깜빡이는 속도가 점점 빨라짐: 곧 시작된다는 신호
            float blink = Mathf.Sin(elapsed * Mathf.Lerp(10f, 40f, t)) * 0.5f + 0.5f;
            sprite.color = Color.Lerp(baseColor, color, blink);
            visual.localScale = baseScale * (1f + 0.08f * t);   // 가만히 있다가 점점 부풀어 오름
            yield return null;
        }
        ResetLook();
    }

    private void ResetLook()
    {
        if (heartbeat != null) heartbeat.Paused = false;   // 예고가 끝나면 박동 다시 시작
        if (sprite == null) return;
        sprite.color = baseColor;
        visual.localScale = baseScale;
    }

    // ---------- 패턴 1: 링 탄막 ----------
    private IEnumerator RingPattern()
    {
        int count = Mathf.RoundToInt(ringBullets * Intensity);
        float step = 360f / count;

        for (int wave = 0; wave < ringWaves; wave++)
        {
            // 홀수 번째 링은 반 칸 어긋나게 쏨 -> 앞 링의 틈 사이로 지나가야 피할 수 있음
            float offset = (wave % 2 == 1) ? step * 0.5f : 0f;
            for (int i = 0; i < count; i++)
                FireBullet(offset + step * i);

            yield return new WaitForSeconds(ringInterval);
        }
    }

    // ---------- 패턴 2: 소용돌이 탄막 ----------
    private IEnumerator SpiralPattern()
    {
        float interval = spiralFireInterval / (IsPhase2 ? phase2Intensity : 1f);
        float angle = 0f;
        float elapsed = 0f;

        while (elapsed < spiralDuration)
        {
            // 팔 개수만큼 같은 간격으로 동시에 발사
            for (int arm = 0; arm < spiralArms; arm++)
                FireBullet(angle + 360f / spiralArms * arm);

            angle += spiralAngleStep;   // 한 발마다 조금씩 돌아감 -> 소용돌이
            elapsed += interval;
            yield return new WaitForSeconds(interval);
        }
    }

    // ---------- 패턴 3: 소환 ----------
    private void SummonPattern()
    {
        if (minionPrefab == null) return;

        minions.RemoveAll(m => m == null || m.IsDead);   // 이미 죽은 소환수는 목록에서 정리

        int count = Mathf.RoundToInt(summonCount * Intensity);
        float startAngle = Random.Range(0f, 360f);

        for (int i = 0; i < count && minions.Count < maxMinions; i++)
        {
            // 보스 주위를 빙 둘러 소환 위치를 정하고, 벽 안이면 건너뜀
            float a = (startAngle + 360f / count * i) * Mathf.Deg2Rad;
            Vector2 pos = (Vector2)transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * summonRadius;
            if (Physics2D.OverlapCircle(pos, 0.4f, obstacleMask) != null) continue;

            GameObject m = Instantiate(minionPrefab, pos, Quaternion.identity);
            EnemyHealth mh = m.GetComponent<EnemyHealth>();
            if (mh != null) minions.Add(mh);
        }
    }

    // ---------- 탄 한 발 발사 ----------
    private void FireBullet(float angleDeg)
    {
        if (bulletPrefab == null) return;

        float rad = angleDeg * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        Vector2 pos = (Vector2)transform.position + dir * spawnRadius;

        RangedEnemyProjectile p = Instantiate(bulletPrefab, pos, Quaternion.identity);
        p.Launch(dir, bulletSpeed, bulletDamage);
    }

    // Scene 창에서 소환 반경을 보라색 원으로 보여줌 (보스를 선택했을 때만)
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = summonColor;
        Gizmos.DrawWireSphere(transform.position, summonRadius);
    }
}