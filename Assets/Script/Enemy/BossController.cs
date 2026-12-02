using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 제자리형 보스 (3D 버전: 3D 콜라이더/물리, 바닥 평면은 월드 X-Z, 높이는 플레이어 콜라이더 중심에 맞춤)
// 패턴: [링 탄막] / [소용돌이 탄막] / [근거리 적 소환] / [피 장판] 중 랜덤
// 각 패턴 직전에 몸 색이 변하는 '예고'가 있어서, 색을 보고 어떤 패턴이 올지 알 수 있다
// 체력이 일정 이하로 떨어지면 2페이즈: 탄이 더 많아지고 패턴 사이 휴식이 짧아진다.
[RequireComponent(typeof(EnemyHealth))]
public class BossController : MonoBehaviour
{
    [Header("공통")]
    [SerializeField] private RangedEnemyProjectile3D bulletPrefab;   // 3D 투사체 프리팹 (다중 공격 적과 같은 것)
    [SerializeField] private int bulletDamage = 1;
    [SerializeField] private float bulletSpeed = 4f;
    [SerializeField] private float spawnRadius = 0.8f;         // 보스 중심에서 이만큼 떨어진 곳에서 탄이 나감
    [Tooltip("켜면 탄이 '화면에서 보이는 몸 그림의 중심'에서 나감 (보스 그림이 루트보다 높이 떠 있어도 탄이 몸 중심에서 나가는 것처럼 보임). 끄면 보스 루트 위치 기준")]
    [SerializeField] private bool spawnFromBodyCenter = true;
    [Tooltip("탄이 나가는 중심을 바닥 평면에서 추가로 옮김 (x = 좌우, y = 앞뒤(월드 Z)). 몸 중심에서 살짝 어긋나 보일 때 미세 조정용")]
    [SerializeField] private Vector2 spawnCenterOffset = Vector2.zero;
    [SerializeField] private float startDelay = 1.5f;          // 등장 후 첫 패턴까지 대기 시간
    [SerializeField] private float restBetweenPatterns = 2f;   // 패턴 사이 휴식
    [SerializeField] private bool avoidSamePatternTwice = true;// 체크하면 같은 패턴이 연속으로 나오지 않음

    [Header("패턴 1: 링 탄막 (원형으로 한 번에 퍼짐, 매 번 틈이 엇갈림)")]
    [SerializeField] private float ringWindup = 1f;            // 예고 시간
    [SerializeField] private int ringBullets = 16;             // 한 번에 나가는 탄 수
    [SerializeField] private int ringWaves = 4;                // 링을 몇 번 쏘는지
    [SerializeField] private float ringInterval = 0.6f;        // 링 사이 간격(초)
    [SerializeField] private Color ringColor = new Color(1f, 0.9f, 0.2f);   // 예고 색: 노랑
    [SerializeField] private string ringSfx = "BossSpiralAttack_Heavy"; // 링 발사 소리 (AudioLoader 이름, 링 한 번당 한 번 남)
    [SerializeField, Range(0f, 4f)] private float ringVolume = 0.7f;

    [Header("패턴 2: 소용돌이 탄막 (빙글빙글 돌면서 발사)")]
    [SerializeField] private float spiralWindup = 1f;
    [SerializeField] private float spiralDuration = 4f;        // 소용돌이를 쏘는 시간
    [SerializeField] private float spiralFireInterval = 0.08f; // 탄 한 발 간격
    [SerializeField] private float spiralAngleStep = 17f;      // 한 발마다 회전하는 각도
    [SerializeField] private int spiralArms = 2;               // 팔 개수 (2면 반대편에서 동시에 나감)
    [SerializeField] private Color spiralColor = new Color(0.3f, 0.9f, 1f); // 예고 색: 하늘
    [SerializeField] private string spiralShotSfx = "BossRingAttack"; // 소용돌이 발사 소리 (AudioLoader 이름, 짧은 '피융')
    [SerializeField, Range(0f, 4f)] private float spiralShotVolume = 0.4f;
    [SerializeField] private float spiralSoundsPerSecond = 5f; // 1초에 소리가 나는 횟수 (팔이 몇 개든 같음)
    [SerializeField, Range(0f, 0.3f)] private float spiralPitchJitter = 0.07f;  // 발사마다 음 높이가 랜덤하게 흔들리는 정도 (기계 같지 않게)
    [SerializeField] private float spiralPitchStart = 0.95f;    // 소용돌이가 시작할 때 음 높이
    [SerializeField] private float spiralPitchEnd = 1.15f;      // 끝날 때 음 높이 (점점 올라가며 휘몰아침)

    [Header("패턴 3: 근거리 적 소환")]
    [SerializeField] private GameObject minionPrefab;
    [SerializeField] private float summonWindup = 1.2f;
    [SerializeField] private int summonCountPhase1 = 3;        // 1페이즈에서 한 번에 소환하는 수
    [SerializeField] private int summonCountPhase2 = 6;        // 2페이즈에서 한 번에 소환하는 수
    [SerializeField] private int maxMinions = 10;               // 동시에 살아 있을 수 있는 최대 수
    [SerializeField] private float summonRadius = 2.5f;        // 보스 중심에서 이만큼 떨어진 곳에 나타남 (보스 몸 안이면 자동으로 몸 밖으로 밀어냄)
    [SerializeField] private float summonBodyMargin = 0.8f;    // 보스 몸 밖으로 나올 때 몸에서 이만큼 더 떨어뜨림
    [SerializeField] private bool minionsIgnoreBossBody = false;// 켜면 소환수가 보스 몸을 통과함. 끄면(기본) 소환수의 길찾기가 보스 몸을 돌아서 감 (소환수 EnemyChase의 Obstacle Mask에 Boss 레이어 필요)
    [SerializeField] private LayerMask obstacleMask;           // 벽 레이어 (벽 안에 소환되지 않게, 3D 콜라이더 기준)
    [SerializeField] private Color summonColor = new Color(0.8f, 0.4f, 1f); // 예고 색: 보라
    [SerializeField] private string summonChargeSfx = "BossSummonCharge"; // 기운을 모으는 소리 (AudioLoader 이름, 예고 시간에 맞춰 늘이거나 줄여 재생)
    [SerializeField, Range(0f, 4f)] private float summonChargeVolume = 0.6f;
    [SerializeField] private string summonCastSfx = "BossSummonCast"; // 소환되는 순간의 '촥' 소리 (AudioLoader 이름)
    [SerializeField, Range(0f, 4f)] private float summonCastVolume = 0.9f;

    [Header("패턴 4: 피 장판 (피를 뿜어 바닥에 피 장판을 깔음)")]
    [SerializeField] private BloodGlob bloodGlobPrefab;        // 피 덩어리 프리팹 (BloodGlob이 붙은 것)
    [SerializeField] private float bloodWindup = 1f;           // 예고 시간
    [SerializeField] private int bloodGlobsPhase1 = 5;         // 1페이즈에서 뿜는 피 덩어리 수
    [SerializeField] private int bloodGlobsPhase2 = 9;         // 2페이즈에서 뿜는 피 덩어리 수
    [SerializeField] private float bloodMinRange = 5f;       // 보스에서 이 거리 이상 떨어진 곳에 떨어짐
    [SerializeField] private float bloodMaxRange = 30f;         // 이 거리 이하
    [SerializeField] private float bloodFlightTime = 0.9f;     // 날아가는 시간(초)
    [SerializeField] private float bloodLaunchInterval = 0.15f;// 피 덩어리 사이 발사 간격(초)
    [SerializeField] private Color bloodColor = new Color(0.3f, 0f, 0.1f);   // 예고 색: 검붉은색

    [Header("2페이즈 (체력이 이 비율 이하일 때)")]
    [SerializeField, Range(0f, 1f)] private float phase2HealthRatio = 0.5f;
    [SerializeField] private float phase2Intensity = 2f;     // 탄 수/소환 수 배율
    [SerializeField] private float phase2RestMultiplier = 0.6f;// 패턴 사이 휴식 배율 (작을수록 빨라짐)

    [Header("2페이즈 전환 연출")]
    [SerializeField] private Color phase2Color = new Color(0.8f, 0.4f, 0.4f);   // 2페이즈에서 몸에 곱해지는 색
    [SerializeField] private float phase2ColorFadeTime = 1f;                    // 색이 바뀌는 데 걸리는 시간(초)

    [Header("공격 애니메이션 (선택: Animator에 Trigger 파라미터가 있을 때만 작동)")]
    [SerializeField] private Animator animator;                // 비워두면 자식(Visual)에서 자동으로 찾음
    [SerializeField] private string attackTrigger = "Attack";  // Animator의 Trigger 이름
    [SerializeField] private float attackPopTime = 0.583f;     // 공격 클립이 시작되고 '팡!' 하는 프레임까지의 시간(초). 7번째 프레임 ÷ Samples 12 = 0.583

    [Header("사망")]
    [SerializeField] private bool killMinionsOnDeath = true;   // 보스가 죽으면 소환된 적도 같이 죽임

    private EnemyHealth health;
    private SpriteRenderer sprite;
    private Color baseColor = Color.white;
    private Vector3 baseScale;
    private Transform visual;
    private bool useAttackAnim;    // Animator에 공격 Trigger가 있어서 예고를 애니메이션으로 연출하는지
    private readonly List<EnemyHealth> minions = new List<EnemyHealth>();
    private PlayerHealth player;
    private Collider playerCol;    // 탄 높이를 플레이어 몸 높이에 맞추기 위해 사용

    // 체력이 2페이즈 기준 이하로 처음 떨어지는 순간 한 번 알려주는 신호 (체력바 깜빡임 등이 받아서 사용)
    public event System.Action OnPhase2Started;

    private bool phase2Triggered;
    private bool telegraphing;     // 지금 예고 연출 중인지 (예고 중에는 색을 예고 색이 맡음)

    private bool IsPhase2 => health.HealthRatio <= phase2HealthRatio;
    private float Intensity => IsPhase2 ? phase2Intensity : 1f;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        sprite = EnemyHitFlash.FindBodySprite(gameObject);   // 루트/혈관 그림이 아니라 몸(Visual) 그림을 고름
        if (sprite != null)
        {
            baseColor = sprite.color;
            visual = sprite.transform;
            baseScale = visual.localScale;
        }

        // 공격 애니메이션: Animator에 attackTrigger 이름의 Trigger 파라미터가 있을 때만 사용
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.name == attackTrigger && p.type == AnimatorControllerParameterType.Trigger)
                    useAttackAnim = true;
        }
    }

    private void Start()
    {
        FindPlayer();
    }

    private void FindPlayer()
    {
        player = FindAnyObjectByType<PlayerHealth>();
        playerCol = null;
        if (player == null) return;
        foreach (Collider c in player.GetComponentsInChildren<Collider>())
            if (!c.isTrigger) { playerCol = c; break; }   // 획득 범위 같은 트리거는 건너뜀
    }

    // 탄/소환수가 나올 높이: 플레이어 몸 높이 (보스와 높이가 달라도 탄이 플레이어와 겹치게)
    private float BulletY => playerCol != null ? playerCol.bounds.center.y : transform.position.y;

    // 바닥 높이 기준: 플레이어 루트 높이 (적/플레이어 루트는 바닥 높이에 있음). 보스 루트 높이가 다른 적과 달라도 피 장판이 바닥에 맞게 깔림
    private float FloorY => player != null ? player.transform.position.y : transform.position.y;

    // 몸 그림의 월드 중심 (피 덩어리가 뿜어져 나오는 자리)
    private Vector3 BodyCenter => sprite != null ? sprite.bounds.center : transform.position;

    // 탄이 나가는 중심 (바닥 평면 위, 높이는 BulletY).
    // 그림이 루트보다 높이 떠 있으면 루트 위치에서 쏘면 어긋나 보임 → 카메라에서 본 몸 그림 중심이 탄 높이 평면과 만나는 점을 씀
    private Vector3 BulletOrigin()
    {
        Vector3 c = transform.position;
        Camera cam = Camera.main;
        if (spawnFromBodyCenter && sprite != null && cam != null)
        {
            Ray ray = cam.ScreenPointToRay(cam.WorldToScreenPoint(sprite.bounds.center));
            Plane plane = new Plane(Vector3.up, new Vector3(0f, BulletY, 0f));
            if (plane.Raycast(ray, out float d)) c = ray.GetPoint(d);
        }
        c += new Vector3(spawnCenterOffset.x, 0f, spawnCenterOffset.y);
        c.y = BulletY;
        return c;
    }

    // 바닥 평면 방향 (각도 → 월드 X-Z)
    private static Vector3 FlatDir(float angleDeg)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
    }

    private void OnEnable()
    {
        // 잠들었다 깨어나는 경우 등으로 다시 켜졌을 때 2페이즈 색을 유지
        if (phase2Triggered) ApplyBaseColor(phase2Color);
        StartCoroutine(PatternLoop());
    }

    private void Update()
    {
        // 체력이 기준 이하로 처음 떨어지면 2페이즈 시작 (한 번만)
        if (!phase2Triggered && health != null && !health.IsDead && health.HealthRatio <= phase2HealthRatio)
        {
            phase2Triggered = true;
            OnPhase2Started?.Invoke();
            StartCoroutine(Phase2ColorRoutine());
        }
    }

    // 몸 색을 2페이즈 색으로 서서히 바꿈
    private IEnumerator Phase2ColorRoutine()
    {
        Color start = baseColor;
        float elapsed = 0f;
        while (elapsed < phase2ColorFadeTime)
        {
            elapsed += Time.deltaTime;
            ApplyBaseColor(Color.Lerp(start, phase2Color, Mathf.Clamp01(elapsed / phase2ColorFadeTime)));
            yield return null;
        }
        ApplyBaseColor(phase2Color);
    }

    // 기본 색을 바꾸고, 예고 중이 아니면 화면에도 바로 반영
    private void ApplyBaseColor(Color c)
    {
        baseColor = c;
        if (sprite != null && !telegraphing) sprite.color = baseColor;
    }

    // 사망 등으로 꺼지면 모든 패턴을 멈추고 색/크기를 되돌림
    private void OnDisable()
    {
        StopAllCoroutines();
        if (chargeSource != null) Destroy(chargeSource.gameObject);   // 기 모으는 중 죽으면 소리도 끊음
        telegraphing = false;
        ResetLook();

        if (health != null && health.IsDead) BloodPuddle.ClearAll();   // 보스가 죽으면 피 장판도 사라짐

        if (killMinionsOnDeath && health != null && health.IsDead)
        {
            foreach (EnemyHealth m in minions)
                if (m != null) m.TakeDamage(9999);
        }
    }

    // ---------- 패턴 선택 ----------
    private const int PatternCount = 4;
    private int lastPattern = -1;

    private IEnumerator PatternLoop()
    {
        yield return new WaitForSeconds(startDelay);

        while (true)
        {
            int pattern = PickPattern();
            lastPattern = pattern;

            switch (pattern)
            {
                case 0:
                    yield return Telegraph(ringColor, ringWindup);
                    yield return RingPattern();
                    break;
                case 1:
                    yield return Telegraph(spiralColor, spiralWindup);
                    yield return SpiralPattern();
                    break;
                case 2:
                    StartChargeSound();
                    yield return Telegraph(summonColor, summonWindup);
                    SummonPattern();
                    break;
                default:
                    yield return Telegraph(bloodColor, bloodWindup);
                    yield return BloodPattern();
                    break;
            }

            yield return Rest();
        }
    }

    // 다음 패턴을 랜덤으로 고름
    private int PickPattern()
    {
        // 소환수가 이미 가득 찼거나 소환할 프리팹이 없으면 소환 패턴은 후보에서 뺌
        minions.RemoveAll(m => m == null || m.IsDead);
        bool canSummon = minionPrefab != null && minions.Count < maxMinions;

        List<int> candidates = new List<int>();
        for (int i = 0; i < PatternCount; i++)
        {
            if (i == 2 && !canSummon) continue;
            if (i == 3 && bloodGlobPrefab == null) continue;   // 피 덩어리 프리팹이 없으면 이 패턴은 뺌
            if (avoidSamePatternTwice && i == lastPattern) continue;   // 같은 패턴이 연속으로 나오지 않게
            candidates.Add(i);
        }

        // 후보가 하나도 없으면(모두 제외된 경우) 제한 없이 고름
        if (candidates.Count == 0)
            for (int i = 0; i < PatternCount; i++) candidates.Add(i);

        return candidates[Random.Range(0, candidates.Count)];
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

        // 공격 애니메이션: 예고가 끝나는 순간에 '팡!' 프레임이 오도록 재생 속도를 맞춤
        if (useAttackAnim && duration > 0.01f)
        {
            animator.speed = attackPopTime / duration;
            animator.SetTrigger(attackTrigger);
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            // 깜빡이는 속도가 점점 빨라짐: 곧 시작된다는 신호
            float blink = Mathf.Sin(elapsed * Mathf.Lerp(10f, 40f, t)) * 0.5f + 0.5f;
            sprite.color = Color.Lerp(baseColor, color, blink);
            // 애니메이션이 움츠러듦을 맡을 때는 코드로 부풀리지 않음 (겹치면 이상해 보임)
            if (!useAttackAnim) visual.localScale = baseScale * (1f + 0.08f * t);   // 가만히 있다가 점점 부풀어 오름
            yield return null;
        }
        telegraphing = false;
        ResetLook();
    }

    private void ResetLook()
    {
        if (animator != null)
        {
            animator.speed = 1f;   // '팡!' 이후 나머지 동작은 원래 속도로
            if (useAttackAnim && !isActiveAndEnabled) animator.ResetTrigger(attackTrigger);   // 예고 도중 꺼졌으면 남은 Trigger 정리
        }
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
            PlaySfx(ringSfx, ringVolume, 1f, 0.05f);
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
        float nextSoundTime = 0f;

        while (elapsed < spiralDuration)
        {
            // 소리: 팔이 몇 개든 1초에 spiralSoundsPerSecond번만 남 (시간이 갈수록 음이 높아짐)
            if (!string.IsNullOrEmpty(spiralShotSfx) && elapsed >= nextSoundTime)
            {
                PlaySpiralSound(Mathf.Lerp(spiralPitchStart, spiralPitchEnd, elapsed / spiralDuration));
                nextSoundTime += 1f / Mathf.Max(0.1f, spiralSoundsPerSecond);
            }

            // 팔 개수만큼 같은 간격으로 동시에 발사
            for (int arm = 0; arm < spiralArms; arm++)
                FireBullet(angle + 360f / spiralArms * arm);

            angle += spiralAngleStep;   // 한 발마다 조금씩 돌아감 -> 소용돌이
            elapsed += interval;
            yield return new WaitForSeconds(interval);
        }
    }

    // 소환 예고 시간(summonWindup)에 딱 맞게 늘이거나 줄여서 재생: 기운이 최고조일 때 '촥!'이 이어짐
    private AudioSource chargeSource;
    private void StartChargeSound()
    {
        AudioClip clip = AudioManager.Inst.GetAudioCaster()?.GetClip(summonChargeSfx);
        if (clip == null || summonWindup < 0.01f) return;
        if (chargeSource != null) Destroy(chargeSource.gameObject);
        // ponytail: 음 높이와 볼륨이 둘 다 정확히 1이면 끊을 수 없는 공용 재생기로 나감 (그래도 길이가 예고 시간과 같아 금방 끝남)
        chargeSource = AudioManager.Inst.PlaySFX(summonChargeSfx, Mathf.Clamp(clip.length / summonWindup, 0.5f, 2f), Mathf.Min(1f, summonChargeVolume));
    }

    // 일회용 소리 (AudioLoader 이름. 볼륨 1 초과는 겹쳐 재생, 음 높이는 조금씩 랜덤)
    private static void PlaySfx(string sfx, float volume, float pitch, float jitter)
    {
        if (string.IsNullOrEmpty(sfx) || volume <= 0f) return;
        AudioManager.Inst.PlaySFX(sfx, pitch * (1f + Random.Range(-jitter, jitter)), volume);
    }

    // 소용돌이 발사 소리: 시간이 갈수록 음이 높아짐
    private void PlaySpiralSound(float pitch) => PlaySfx(spiralShotSfx, spiralShotVolume, pitch, spiralPitchJitter);

    // ---------- 패턴 3: 소환 ----------
    private void SummonPattern()
    {
        if (minionPrefab == null) return;

        PlaySfx(summonCastSfx, summonCastVolume, 1f, 0.04f);   // '촥!'
        minions.RemoveAll(m => m == null || m.IsDead);   // 이미 죽은 소환수는 목록에서 정리

        int count = IsPhase2 ? summonCountPhase2 : summonCountPhase1;
        float startAngle = Random.Range(0f, 360f);

        for (int i = 0; i < count && minions.Count < maxMinions; i++)
        {
            // 보스 주위를 빙 둘러 소환 위치를 정하고, 벽 안이면 건너뜀
            Vector3 dir = FlatDir(startAngle + 360f / count * i);
            Vector3 pos = FindSpawnOutsideBody(dir);
            pos.y = minionPrefab.transform.position.y;   // 소환수 프리팹에 저장된 높이 (적 루트 높이)
            if (Physics.CheckSphere(pos, 0.4f, obstacleMask, QueryTriggerInteraction.Ignore)) continue;

            GameObject m = Instantiate(minionPrefab, pos, minionPrefab.transform.rotation);
            EnemyHealth mh = m.GetComponent<EnemyHealth>();
            if (mh != null) minions.Add(mh);
            if (minionsIgnoreBossBody) IgnoreBossBody(m);
        }
    }

    // summonRadius 위치가 보스 몸 안이면, 몸 밖으로 나올 때까지 바깥쪽으로 밀어냄 (보스가 크면 몸 안에 소환돼서 막히는 문제 방지)
    private Vector3 FindSpawnOutsideBody(Vector3 dir)
    {
        Collider[] body = GetComponents<Collider>();   // 보스 루트의 콜라이더만 (자식인 혈관 등은 제외)
        Vector3 center = transform.position;
        float dist = summonRadius;
        for (int step = 0; step < 40; step++)
        {
            Vector3 p = center + dir * dist;
            bool inside = false;
            foreach (Collider c in body)
                if (c != null && c.enabled && (c.ClosestPoint(p) - p).sqrMagnitude < 1e-6f) { inside = true; break; }
            if (!inside) break;
            dist += 0.25f;
        }
        return center + dir * (dist + summonBodyMargin);
    }

    // 소환수가 보스 몸(루트 콜라이더)과는 부딪히지 않게 함
    private void IgnoreBossBody(GameObject minion)
    {
        Collider[] body = GetComponents<Collider>();
        foreach (Collider mc in minion.GetComponentsInChildren<Collider>())
            foreach (Collider bc in body)
                if (mc != null && bc != null) Physics.IgnoreCollision(mc, bc, true);
    }

    // ---------- 패턴 4: 피 장판 ----------
    private IEnumerator BloodPattern()
    {
        int count = IsPhase2 ? bloodGlobsPhase2 : bloodGlobsPhase1;
        if (player == null) FindPlayer();

        for (int i = 0; i < count; i++)
        {
            // 첫 번째는 플레이어가 서 있던 자리를 노리고, 나머지는 주변에 흩뿌림
            Vector3 target = (i == 0 && player != null) ? player.transform.position : PickBloodTarget();
            target.y = FloorY;   // 바닥 높이 (플레이어 루트 높이 기준)

            BloodGlob glob = Instantiate(bloodGlobPrefab, BodyCenter, Quaternion.identity);   // 몸 그림 중심에서 뿜어냄
            glob.Launch(target, bloodFlightTime);

            yield return new WaitForSeconds(bloodLaunchInterval);
        }

        // 마지막 피 덩어리가 떨어질 때까지 기다림
        yield return new WaitForSeconds(bloodFlightTime);
    }

    // 보스 주변의 무작위 지점 (벽 안은 피함)
    private Vector3 PickBloodTarget()
    {
        Vector3 pos = transform.position;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            float r = Random.Range(bloodMinRange, bloodMaxRange);
            pos = transform.position + FlatDir(Random.Range(0f, 360f)) * r;
            if (!Physics.CheckSphere(pos, 0.5f, obstacleMask, QueryTriggerInteraction.Ignore)) return pos;
        }
        return pos;   // 8번 다 벽이면 마지막 위치 그대로
    }

    // ---------- 탄 한 발 발사 ----------
    private void FireBullet(float angleDeg)
    {
        if (bulletPrefab == null) return;

        Vector3 dir = FlatDir(angleDeg);
        Vector3 pos = BulletOrigin() + dir * spawnRadius;   // 몸 중심에서 spawnRadius만큼 떨어진 곳 (높이는 플레이어 몸 높이: 너무 높거나 낮으면 트리거에 안 닿음)

        RangedEnemyProjectile3D p = Instantiate(bulletPrefab, pos, Quaternion.identity);
        p.Launch(dir, bulletSpeed, bulletDamage);
    }

    // Scene 창에서 소환 반경을 보라색 원으로 보여줌 (보스를 선택했을 때만)
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = summonColor;
        Gizmos.DrawWireSphere(transform.position, summonRadius);
    }
}