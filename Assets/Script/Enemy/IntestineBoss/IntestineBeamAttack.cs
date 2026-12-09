using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

// 창자 보스: 녹색 액체 광선 공격 (3D 버전: 바닥 X-Z 평면. 각도 0 = +x, 90 = +z(화면 위쪽/안쪽))
//   준비 동작(기 모으기) -> 광선 3초 이상 분사(플레이어 방향으로 천천히 따라 돎) -> 마무리 동작
// - 보스 그림(대기/공격 애니메이션)은 이 스크립트가 코드로 바꿈 (Visual의 Animator는 자동으로 꺼짐)
// - 광선 그림(시작/몸통/끝)도 코드로 만들어 재생함 (프리팹에 따로 오브젝트를 만들 필요 없음)
// - 플레이어가 광선에 닿아 있는 동안 damageInterval 마다 damage 만큼 피해
public class IntestineBeamAttack : MonoBehaviour
{
    [Header("보스 그림 (스프라이트 시트에서 조각을 순서대로 끌어 넣기)")]
    [SerializeField] private Sprite[] idleFrames;            // Idle 시트 24장 (꿈틀 + 눈 깜빡임)
    [SerializeField] private Sprite[] attackFrames;          // Spray 시트 18장 (준비 7 + 분사 루프 4 + 마무리 7)
    [SerializeField] private int windupCount = 7;            // attackFrames 앞쪽 '준비 동작' 장수
    [SerializeField] private int loopCount = 4;              // 그 다음 '분사 루프' 장수 (나머지는 마무리 동작)
    [SerializeField] private float idleFps = 12f;
    [SerializeField] private float attackFps = 12f;
    [SerializeField] private bool artFacesLeft = true;       // 그림이 왼쪽을 보고 있음 (플레이어가 오른쪽이면 자동으로 뒤집음)

    [Header("광선 그림")]
    [SerializeField] private Sprite[] beamStartFrames;       // GreenBeam_Start 6장 (비워 두면 시작 부분 없이 몸통만)
    [SerializeField] private Sprite[] beamBodyFrames;        // GreenBeam_Body 8장 (Mesh Type: Full Rect)
    [SerializeField] private Sprite[] beamEndFrames;         // GreenBeam_End 6장 (비워 두면 끝 부분 없이 몸통만)
    [SerializeField] private float beamFps = 14f;
    [SerializeField] private float beamWidth = 0.875f;       // 몸통 그림 높이(28px / PPU 32)
    [SerializeField] private float startOverlap = 1f;        // 시작 그림과 몸통이 겹치는 위치(유닛). 시작 그림 폭 40px 기준 1.0
    [SerializeField] private int sortingOrderOffset = 1;     // 보스 그림보다 앞에 그림

    [Header("광선 설정")]
    [SerializeField] private Vector2 mouthOffset = new Vector2(-1.97f, -0.16f);   // 보스 그림 중심에서 입까지 (왼쪽을 볼 때 기준)
    [SerializeField] private float maxLength = 12f;          // 광선 최대 길이
    [SerializeField] private float sprayDuration = 3f;     // 분사 시간(초). 3초 미만으로는 내려가지 않음
    [SerializeField] private float extendTime = 0.3f;        // 광선이 뻗어 나가는 시간
    [SerializeField] private float retractTime = 0.25f;      // 광선이 줄어드는 시간
    [Tooltip("끄면 플레이어를 겨냥하지 않고, 구멍에서 나온 방향 그대로 반대편 벽을 향해 일직선으로 쏨")]
    [SerializeField] private bool aimAtPlayer = false;
    [Tooltip("끄면 광선이 발사되는 순간의 방향으로 일직선으로만 나감 (분사 중 따라오지 않음)")]
    [SerializeField] private bool trackPlayer = false;
    [Tooltip("분사를 시작하고 이 시간(초)이 지난 뒤부터 플레이어를 따라 돎. 그 전에는 처음 방향(일직선)으로 나감. Track Player가 켜져 있을 때만 쓰임")]
    [SerializeField] private float trackDelay = 1.5f;
    [SerializeField] private float trackSpeed = 25f;         // 분사 중 플레이어를 따라 도는 속도 (도/초). 0이면 고정
    [SerializeField] private LayerMask wallMask;             // 광선을 막는 벽 레이어 (3D 콜라이더). 비워 두면 방 끝(벽)까지
    [SerializeField] private float playerRadius = 0.3f;      // 플레이어 몸 반지름 (광선 판정에 더함)

    [Header("피해")]
    [SerializeField] private int damage = 1;                 // 한 번에 주는 피해 (체력 1 = 하트 반 칸)
    [SerializeField] private float damageInterval = 0.5f;    // 닿아 있는 동안 피해를 주는 간격(초)
    [SerializeField] private float hitWidthScale = 0.7f;     // 판정 폭 = 그림 폭 x 이 값 (너무 억울하지 않게 조금 좁게)
    [SerializeField] private bool showTelegraph = true;      // 발사 직전에 가는 예고선 표시
    [Tooltip("준비 동작이 끝난 뒤 마지막 자세로 멈춰 예고선을 더 보여 주는 시간(초). 예고선이 보이는 전체 시간 = 준비 동작 마지막 3장(약 0.25초) + 이 값")]
    [SerializeField] private float telegraphHold = 0.75f;
    [Tooltip("예고선이 플레이어를 따라 도는 속도(도/초). 작을수록 늦게 따라와서 피하기 쉬움. 0이면 즉시 따라감 (플레이어를 겨냥할 때만: 2페이즈 등)")]
    [SerializeField] private float telegraphTurnSpeed = 70f;
    [Tooltip("발사 직전 이 시간(초) 동안은 예고선이 멈추고 깜빡임 → 이때 옆으로 피하면 빔을 피할 수 있음")]
    [SerializeField] private float telegraphLockTime = 0.35f;
    [Tooltip("멈춘 예고선이 깜빡이는 속도 (초당 횟수)")]
    [SerializeField] private float telegraphBlinkRate = 12f;
    [SerializeField] private Color telegraphColor = new Color(1f, 0.35f, 0.08f, 0.45f);

    [Header("2페이즈 (보석이 절반 이하가 되면 Director가 켬)")]
    [Min(1)][SerializeField] private int phase2FanMultiplier = 2;      // 2페이즈에서 부채꼴 투사체 수 배율
    [SerializeField] private bool phase2TrackPlayer = true;            // 2페이즈에서는 Track Player가 꺼져 있어도 광선이 플레이어를 따라옴
    [Tooltip("2페이즈에서 광선이 일직선으로 나가다가 이 시간(초) 뒤부터 플레이어를 따라 돎 (1페이즈의 Track Delay와 별개)")]
    [SerializeField] private float phase2TrackDelay = 1.5f;
    [Tooltip("2페이즈: 준비할 때부터 플레이어를 겨냥해서, 처음부터 플레이어 쪽으로 쏨")]
    [SerializeField] private bool phase2AimAtPlayer = true;
    [Tooltip("2페이즈: 쏘자마자 바로 플레이어를 따라옴 (켜면 Phase2 Track Delay를 무시)")]
    [SerializeField] private bool phase2TrackFromStart = true;
    [Tooltip("2페이즈에서 광선이 플레이어를 따라 도는 속도 (도/초). 클수록 피하기 어려움")]
    [SerializeField] private float phase2TrackSpeed = 35f;
    public bool Phase2 { get; private set; }
    public void SetPhase2(bool on) { Phase2 = on; }

    [Header("부채꼴 투사체 공격 (광선 대신 쓰는 두 번째 패턴)")]
    [Tooltip("RangedEnemyProjectile3D + Rigidbody + Sphere Collider가 붙은 프리팹. 비워 두면 이 패턴은 쓰이지 않음")]
    [SerializeField] private GameObject fanProjectilePrefab;
    [Min(1)][SerializeField] private int fanCount = 7;            // 한 번에 쏘는 투사체 수
    [SerializeField] private float fanAngle = 80f;                // 부채꼴 전체 각도(도)
    [Min(1)][SerializeField] private int fanVolleys = 3;          // 연속 발사 횟수
    [SerializeField] private float fanVolleyGap = 0.7f;           // 한 발 시작부터 다음 발 시작까지 최소 간격(초). 전용 그림(8장/12fps)은 약 0.67초
    [SerializeField] private float fanSpeed = 7f;                 // 투사체 속도
    [SerializeField] private int fanDamage = 1;                   // 투사체 피해 (체력 1 = 하트 반 칸)
    [Tooltip("켜면 발사 순간의 플레이어 방향이 부채꼴 중심, 끄면 몸이 향한 방향(반대편 벽)이 중심")]
    [SerializeField] private bool fanAimAtPlayer = true;
    [Tooltip("켜면 홀수 번째 발사는 한 발 적게, 앞 발사의 빈틈 사이로 나감 (피할 틈이 생김)")]
    [SerializeField] private bool fanAlternate = true;
    [Header("투사체 공격 그림 (비우면 위 Spray 그림 18장을 대신 씀)")]
    [Tooltip("Gut_Line_Fan_Sheet 20장: 준비 6 + 한 발 사이클 8 + 마무리 6")]
    [SerializeField] private Sprite[] fanFrames;
    [SerializeField] private int fanWindupCount = 6;
    [SerializeField] private int fanCycleCount = 8;
    [Tooltip("한 발 사이클 8장 중 몇 번째(0부터)에서 투사체가 나가는지. 입을 크게 벌리고 앞으로 뻗는 장")]
    [SerializeField] private int fanFireFrame = 4;
    [SerializeField] private float fanFps = 12f;
    [SerializeField] private AudioClip fanShootClip;
    [SerializeField, Range(0f, 2f)] private float fanShootVolume = 0.7f;

    [Header("머리 후려치기 (빔 공격 중 플레이어가 머리 옆에 오면 빔을 멈추고 후려침)")]
    [Tooltip("Gut_Line_HeadSlam_Down_Sheet 19장: 머리를 그림 아래쪽으로 휘둘러 내려침. Up/Down 둘 다 넣어야 이 공격을 씀")]
    [SerializeField] private Sprite[] slamDownFrames;
    [Tooltip("Gut_Line_HeadSlam_Up_Sheet 19장: 머리를 그림 위쪽으로 휘둘러 내려침")]
    [SerializeField] private Sprite[] slamUpFrames;
    [SerializeField] private float slamFps = 12f;
    [Tooltip("몇 번째 장(0부터)에서 내려치는지 (번쩍! 하는 장). 이 순간에 피해 판정. 그 전 장들이 예고 역할")]
    [SerializeField] private int slamHitFrame = 9;
    [Header("보스 옆 구역: 보스가 있는 쪽 절반 방에서, 구멍 벽부터 입 높이까지. 이 안에 들어오면 후려치고, 내려치는 순간 이 안에 있으면 피해. 씬에서 보스를 선택하면 주황 사각형으로 보임")]
    [Tooltip("입에서 앞(빔 쪽)으로 이만큼(바닥 유닛)까지 구역에 포함. 0이면 딱 입 높이까지, 음수면 입보다 뒤에서 끝남")]
    [SerializeField] private float slamFrontReach = 0.5f;
    [Tooltip("방 범위를 모를 때만 씀: 입에서 뒤(구멍 쪽)로 이만큼까지")]
    [SerializeField] private float slamBackReach = 6f;
    [Tooltip("방 범위를 모를 때만 씀: 몸 옆으로(양쪽 각각) 이만큼까지")]
    [SerializeField] private float slamSideReach = 4f;
    [SerializeField] private int slamDamage = 1;              // 체력 1 = 하트 반 칸
    [Tooltip("빔 준비 동작을 시작하고 이 시간(초)이 지난 뒤부터 후려치기를 할 수 있음")]
    [SerializeField] private float slamCheckDelay = 0.2f;
    [SerializeField] private float slamShake = 0.5f;          // 내려칠 때 화면 흔들림 (0 = 없음)
    [Tooltip("내려치는 순간 소리 (AudioLoader 목록 이름)")]
    [SerializeField] private string slamSfx = "DebrisImpact";
    [SerializeField, Range(0f, 2f)] private float slamVolume = 1f;

    [Header("어지러움 (페이즈가 바뀔 때 Director가 부름)")]
    [Tooltip("Gut_Line_Dizzy_Sheet 18장: 눈이 빙글빙글 돌고 별이 도는 반복 동작")]
    [SerializeField] private Sprite[] dizzyFrames;
    [Tooltip("Gut_Line_DizzyRecover_Sheet 14장: 머리를 털고 정신을 차리는 동작 (한 번 재생)")]
    [SerializeField] private Sprite[] dizzyRecoverFrames;
    [SerializeField] private float dizzyFps = 12f;
    [SerializeField] private float dizzyRecoverFps = 12f;
    [Tooltip("어지러워하기 시작할 때 소리 (AudioLoader 목록 이름, 비우면 없음)")]
    [SerializeField] private string dizzySfx = "";
    [Tooltip("정신을 차릴 때 소리 (AudioLoader 목록 이름, 비우면 없음)")]
    [SerializeField] private string dizzyRecoverSfx = "";

    [Header("모션만 재생 (3페이즈에서 Director가 부름: 빔/투사체 없이 그림만)")]
    [Tooltip("빔 모션: 분사 루프 동작을 보여 주는 시간(초)")]
    [SerializeField] private float motionSprayTime = 1.2f;
    [Tooltip("부채꼴 모션: 토하는 동작을 몇 번 반복할지")]
    [Min(1)][SerializeField] private int motionFanVolleys = 2;

    [Header("반동 (빔을 쏠 때 뒤로 밀려남)")]
    [SerializeField] private float recoilDistance = 0.6f;     // 빔 반대 방향으로 밀려나는 거리(유닛). 0이면 반동 없음
    [SerializeField] private float recoilKickTime = 0.12f;    // 밀려나는 데 걸리는 시간 (짧을수록 퍽! 하고 밀림)
    [SerializeField] private float recoilTremble = 0.05f;     // 분사하는 동안 부들부들 떠는 크기
    [SerializeField] private float recoilTrembleSpeed = 38f;

    [Header("빔 끝 물 튀김 (벽에 맞는 곳)")]
    [SerializeField] private bool splashEnabled = true;
    [SerializeField] private float splashRate = 55f;                           // 1초에 튀는 물방울 수
    [SerializeField] private int splashContactBurst = 16;                      // 벽에 처음 닿을 때 한 번에 튀는 수
    [SerializeField] private Vector2 splashSpeed = new Vector2(2.5f, 7f);      // 튀는 속도 (최소, 최대)
    [SerializeField] private float splashSpread = 75f;                         // 빔이 온 방향으로 되튀는 퍼짐 각도(도)
    [SerializeField] private Vector2 splashSize = new Vector2(0.1f, 0.26f);    // 물방울 크기 (월드 단위)
    [SerializeField] private Vector2 splashLife = new Vector2(0.35f, 0.8f);
    [SerializeField] private Color[] splashColors = { new Color(1f, 0.45f, 0.08f), new Color(0.75f, 0.12f, 0.03f), new Color(1f, 0.75f, 0.25f) };

    [Header("자동 공격")]
    [SerializeField] private bool autoAttack = true;
    [SerializeField] private float firstDelay = 2f;          // 깨어난 뒤 첫 공격까지
    [SerializeField] private Vector2 cooldownRange = new Vector2(4f, 7f);   // 공격 사이 쉬는 시간
    [SerializeField] private float attackRange = 14f;        // 이 거리 안에 플레이어가 있을 때만 공격

    [Header("소리 - AudioLoader 목록의 이름 (비우면 그 소리 없음)")]
    [Tooltip("준비 동작(기 모으기) 시작할 때. 빔·부채꼴 공격 둘 다")]
    [SerializeField] private string windupSfx = "BossWindup";
    [Tooltip("빔이 입에서 뿜어져 나오는 순간 한 번")]
    [SerializeField] private string beamFireSfx = "BossBeam";
    [SerializeField, Range(0f, 2f)] private float beamFireVolume = 1f;
    [Tooltip("빔을 쏘는 동안 계속 반복되는 소리 (목록에 SFX로 등록)")]
    [SerializeField] private string sprayLoopSfx = "BossBeamLoop";
    [Tooltip("빔이 끝날 때")]
    [SerializeField] private string endSfx = "BossBeamEnd";
    [Tooltip("부채꼴 투사체를 한 번 쏠 때마다")]
    [SerializeField] private string fanShootSfx = "BossFanShoot";
    [Tooltip("(선택) 반복 소리를 효과음 볼륨 설정에 맞추려면 AudioMixer의 SFX 그룹을 넣음")]
    [SerializeField] private AudioMixerGroup sfxMixerGroup;

    [Header("소리 - 예비 (위 이름을 목록에서 못 찾을 때만 씀)")]
    [SerializeField] private AudioClip windupClip;
    [SerializeField, Range(0f, 2f)] private float windupVolume = 0.8f;
    [SerializeField] private AudioClip sprayLoopClip;        // 분사하는 동안 반복 재생
    [SerializeField, Range(0f, 2f)] private float sprayVolume = 0.7f;
    [SerializeField] private AudioClip endClip;
    [SerializeField, Range(0f, 2f)] private float endVolume = 0.7f;

    [Header("벽 구멍에서 나올 때")]
    [SerializeField] private float maxAimAngle = 80f;        // 방향을 고정한 경우, 정면에서 이 각도 안으로만 겨냥 (벽 쪽으로 쏘지 않게)

    public bool IsAttacking => attacking;
    public bool HasFanAttack => fanProjectilePrefab != null;
    public bool HasSlamAttack => slamDownFrames != null && slamDownFrames.Length > 0 && slamUpFrames != null && slamUpFrames.Length > 0;
    public bool AutoAttack { get => autoAttack; set => autoAttack = value; }

    // 방 범위를 알려주면 광선이 그 범위의 끝(반대편 벽)까지 닿음. (벽 충돌 마스크가 없어도 방 밖으로 나가지 않음)
    private bool hasBounds;
    private bool warnedNoBounds;
    private Rect bounds;
    public void SetRoomBounds(Rect room) { hasBounds = true; bounds = room; }

    // 광선이 갈 수 있는 최대 거리: 방 범위를 알면 방 끝까지, 모르면 Max Length
    private float BeamReach(Vector2 origin, Vector2 dir)
    {
        if (!hasBounds)
        {
            if (!warnedNoBounds) { warnedNoBounds = true; Debug.LogWarning("[IntestineBeamAttack] 방 범위를 모릅니다 (Director가 SetRoomBounds를 못 불렀음). Max Length로 제한됩니다. IntestineBossDirector.cs를 최신으로 교체했는지 확인하세요.", this); }
            return maxLength;
        }
        float tx = float.PositiveInfinity, ty = float.PositiveInfinity;
        if (dir.x > 0.0001f) tx = (bounds.xMax - origin.x) / dir.x;
        else if (dir.x < -0.0001f) tx = (bounds.xMin - origin.x) / dir.x;
        if (dir.y > 0.0001f) ty = (bounds.yMax - origin.y) / dir.y;
        else if (dir.y < -0.0001f) ty = (bounds.yMin - origin.y) / dir.y;
        float d = Mathf.Min(tx, ty);
        // 방 범위를 아는데 계산이 안 되는 경우(입이 범위 밖 등)에도 짧게 잘리지 않도록 넉넉히
        if (float.IsInfinity(d) || d < 0f) return Mathf.Max(maxLength, 60f);
        return d;
    }

    private bool facingLocked;
    private bool lockedFacingRight;
    private float bodyRotation;   // 위/아래 벽에서 나올 때 그림이 돌아간 각도 (= 몸이 향한 바닥 방향 보정)

    // 구멍에서 나올 때는 항상 벽 반대쪽을 보도록 방향을 고정함 (플레이어 쪽으로 몸을 돌리지 않음)
    public void LockFacing(bool facingRight, float bodyRotationDeg = 0f)
    {
        facingLocked = true;
        lockedFacingRight = facingRight;
        bodyRotation = bodyRotationDeg;
        if (sr != null) sr.flipX = artFacesLeft ? facingRight : !facingRight;
    }

    // 몸이 향한 바닥 각도 (오른쪽 0, 안쪽 90)
    private float StraightAngle(bool right) => (right ? 0f : 180f) + bodyRotation;

    public void UnlockFacing() { facingLocked = false; }

    private SpriteRenderer sr;
    private Transform player;
    private PlayerHealth playerHealth;

    private bool attacking;
    private float idleTime;
    private float nextAttackTime;

    // 광선 오브젝트 (처음 쓸 때 만들어짐)
    private Transform beamRoot;
    private SpriteRenderer beamStart, beamBody, beamEnd;
    private LineRenderer telegraph;
    private AudioSource loopSource;

    private void Awake()
    {
        sr = EnemyHitFlash.FindBodySprite(gameObject);
        if (sr == null) { Debug.LogError("[IntestineBeamAttack] SpriteRenderer를 찾지 못했습니다.", this); enabled = false; return; }
        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;   // 그림은 코드로 바꿈
    }

    private void Start()
    {
        if (idleFrames != null && idleFrames.Length > 0) sr.sprite = idleFrames[0];
    }

    private Vector3 recoilBase;
    private bool recoilActive, splashContact;
    private ParticleSystem splashPs;
    private float splashAccum;
    private static Texture2D dropTex;

    private void OnEnable()
    {
        nextAttackTime = Time.time + firstDelay;   // 깨어난 뒤 잠깐 있다가 공격
    }

    private void OnDisable()
    {
        // 죽거나 잠들면 공격을 끊고 광선을 숨김
        StopAllCoroutines();
        attacking = false;
        motionPlaying = false;
        RestoreRecoil();
        HideBeam();
    }

    private void OnDestroy()
    {
        if (beamRoot != null) Destroy(beamRoot.gameObject);
        if (telegraphObject != null) Destroy(telegraphObject);
    }

    private void Update()
    {
        if (attacking) return;

        // 대기 애니메이션 (꿈틀 + 눈 깜빡임)
        if (idleFrames != null && idleFrames.Length > 0)
        {
            idleTime += Time.deltaTime * idleFps;
            sr.sprite = idleFrames[(int)idleTime % idleFrames.Length];
        }

        if (autoAttack && Time.time >= nextAttackTime && PlayerInRange())
            StartAttack();
    }

    // 다른 스크립트(패턴 선택 등)에서 직접 부를 수도 있음
    public void StartAttack()
    {
        if (attacking || !isActiveAndEnabled) return;
        StartCoroutine(AttackRoutine());
    }

    private bool PlayerInRange()
    {
        FindPlayer();
        return player != null && Vector2.Distance(Gut3D.G(player.position), Gut3D.G(transform.position)) <= attackRange;
    }

    private void FindPlayer()
    {
        if (player != null) return;
        playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerHealth != null) player = playerHealth.transform;
    }

    // ---------------- 공격 전체 흐름 ----------------
    private IEnumerator AttackRoutine()
    {
        attacking = true;
        FindPlayer();
        EnsureBeamObjects();

        // 플레이어가 있는 쪽으로 몸을 돌림 (그림이 왼쪽을 본다면, 오른쪽에 있을 때 뒤집음)
        if (!facingLocked)
        {
            bool playerOnRight = player != null && player.position.x > transform.position.x;
            sr.flipX = artFacesLeft ? playerOnRight : !playerOnRight;
        }

        bool aimP2 = Phase2 && phase2AimAtPlayer;                  // 2페이즈: 처음부터 플레이어를 겨냥
        float aim = AngleToPlayer(aimP2);
        int windup = Mathf.Clamp(windupCount, 1, attackFrames != null ? attackFrames.Length : 1);
        int loop = Mathf.Max(1, loopCount);

        // ---- 1) 준비 동작 + 예고선 ----
        // 예고선은 플레이어를 '천천히' 따라 돌고(Telegraph Turn Speed), 발사 직전(Lock Time)에는 멈춰서 깜빡임.
        // 빔은 멈춘 예고선 방향으로 나가므로, 깜빡일 때 옆으로 움직이면 피할 수 있음
        PlaySfx(windupSfx, windupClip, windupVolume);
        float fps = Mathf.Max(0.01f, attackFps);
        float windupTime = windup / fps;
        float total = windupTime + (showTelegraph ? Mathf.Max(0f, telegraphHold) : 0f);
        float teleStart = Mathf.Max(0f, windupTime - 3f / fps);           // 예전처럼 준비 동작 마지막 3장부터 보임
        float lockAt = total - Mathf.Clamp(telegraphLockTime, 0f, total);
        float attackStart = Time.time;
        bool slamUp = false;
        for (float wt = 0f; wt < total; wt += Time.deltaTime)
        {
            // 플레이어가 머리 옆에 오면 빔을 접고 머리로 후려침
            if (SlamReady(attackStart) && PlayerBesideHead(out slamUp))
            {
                HideTelegraph();
                yield return SlamRoutine(slamUp);
                FinishAttack();
                yield break;
            }
            SetAttackFrame(Mathf.Min(windup - 1, (int)(wt * fps)));
            if (wt < lockAt)
            {
                float target = AngleToPlayer(aimP2);
                aim = telegraphTurnSpeed > 0f ? Mathf.MoveTowardsAngle(aim, target, telegraphTurnSpeed * Time.deltaTime) : target;
            }
            if (showTelegraph && wt >= teleStart)
            {
                ShowTelegraph(aim);
                if (wt >= lockAt && telegraphBlinkRate > 0f)          // 멈춘 뒤: 깜빡이며 곧 발사됨을 알림
                    telegraph.enabled = ((int)((wt - lockAt) * telegraphBlinkRate * 2f)) % 2 == 0;
            }
            yield return null;
        }
        HideTelegraph();

        // ---- 2) 광선 분사 (3초 이상) ----
        float duration = Mathf.Max(3f, sprayDuration);
        float t = 0f, nextDamage = 0f;
        PlaySfx(beamFireSfx, null, beamFireVolume);
        StartLoopSound();
        recoilBase = sr.transform.position; recoilActive = true; splashContact = false;
        mouthLift = MouthWorld() - Gut3D.W(MouthGround(), PlaneY);   // 반동으로 몸이 움직여도 광선이 바닥에서 뜬 높이는 처음 값 유지
        while (t < duration)
        {
            // 분사 중에도 플레이어가 머리 옆에 오면 빔을 끊고 후려침
            if (SlamReady(attackStart) && PlayerBesideHead(out slamUp))
            {
                RestoreRecoil();
                HideBeam();          // 광선 + 반복 소리 끔
                yield return SlamRoutine(slamUp);
                FinishAttack();
                yield break;
            }
            SetAttackFrame(windup + (int)(t * attackFps) % loop);   // 분사 루프 동작

            // 처음 Track Delay 초는 처음 방향 그대로, 그 뒤부터 플레이어를 따라 돎 (2페이즈는 바로 따라올 수 있음)
            bool p2Track = Phase2 && phase2TrackPlayer;
            float delay = p2Track ? (phase2TrackFromStart ? 0f : phase2TrackDelay) : trackDelay;
            float speed = p2Track ? phase2TrackSpeed : trackSpeed;
            if ((trackPlayer || p2Track) && speed > 0f && t >= delay)
                aim = Mathf.MoveTowardsAngle(aim, AngleToPlayer(true), speed * Time.deltaTime);

            ApplyRecoil(aim, t, 1f);                                 // 반동으로 뒤로 밀림
            float extend = extendTime > 0f ? Mathf.SmoothStep(0f, 1f, t / extendTime) : 1f;
            UpdateBeam(aim, extend, t, ref nextDamage);

            t += Time.deltaTime;
            yield return null;
        }

        // ---- 3) 광선이 줄어들며 사라짐 ----
        float r = 0f;
        while (r < retractTime)
        {
            if (SlamReady(attackStart) && PlayerBesideHead(out slamUp))
            {
                RestoreRecoil();
                HideBeam();
                yield return SlamRoutine(slamUp);
                FinishAttack();
                yield break;
            }
            float k = 1f - Mathf.SmoothStep(0f, 1f, r / retractTime);
            float dummy = float.MaxValue;   // 줄어드는 동안은 피해 없음
            ApplyRecoil(aim, t, k);                                  // 줄어드는 만큼 제자리로 돌아옴
            UpdateBeam(aim, k, t + r, ref dummy);
            r += Time.deltaTime;
            yield return null;
        }
        RestoreRecoil();
        HideBeam();
        StopLoopSound();
        PlaySfx(endSfx, endClip, endVolume);

        // ---- 4) 마무리 동작 ----
        for (int i = windup + loop; attackFrames != null && i < attackFrames.Length; i++)
        {
            SetAttackFrame(i);
            yield return new WaitForSeconds(1f / attackFps);
        }

        FinishAttack();
    }

    // ---------------- 모션만 재생 (공격 없음) ----------------
    private bool motionPlaying;
    public bool HasFanMotion => fanFrames != null && fanFrames.Length >= fanWindupCount + fanCycleCount + 1;
    public bool HasBeamMotion => attackFrames != null && attackFrames.Length > 0;

    // 모션 한 번에 걸리는 시간(초)
    public float MotionDuration(bool fan)
    {
        if (fan)
            return (fanFrames.Length + fanCycleCount * (motionFanVolleys - 1)) / Mathf.Max(0.01f, fanFps);
        int windup = Mathf.Clamp(windupCount, 1, attackFrames.Length);
        int ending = Mathf.Max(0, attackFrames.Length - windup - Mathf.Max(1, loopCount));
        return (windup + ending) / Mathf.Max(0.01f, attackFps) + motionSprayTime;
    }

    // 빔 모션에서 준비 동작이 끝나고 분사 동작(입을 크게 벌림)이 시작되기까지 시간(초)
    public float BeamWindupTime => HasBeamMotion ? Mathf.Clamp(windupCount, 1, attackFrames.Length) / Mathf.Max(0.01f, attackFps) : 0f;

    // 빔(fan = false) 또는 부채꼴(fan = true) 공격의 그림만 재생. 빔/투사체/소리/피해 없음
    // sprayTime: 빔 모션의 분사 동작 시간(초). 음수면 Motion Spray Time
    public IEnumerator PlayMotion(bool fan, float sprayTime = -1f)
    {
        if (sprayTime < 0f) sprayTime = motionSprayTime;
        if (attacking) yield break;   // 다른 동작 중이면 건너뜀
        attacking = true;             // 그동안 대기 동작을 멈춤
        motionPlaying = true;

        if (fan && HasFanMotion)
        {
            float wait = 1f / Mathf.Max(0.01f, fanFps);
            for (int i = 0; i < fanWindupCount; i++) { SetFanFrame(i); yield return new WaitForSeconds(wait); }
            for (int v = 0; v < motionFanVolleys; v++)
                for (int c = 0; c < fanCycleCount; c++) { SetFanFrame(fanWindupCount + c); yield return new WaitForSeconds(wait); }
            for (int i = fanWindupCount + fanCycleCount; i < fanFrames.Length; i++) { SetFanFrame(i); yield return new WaitForSeconds(wait); }
        }
        else if (HasBeamMotion)
        {
            float fps = Mathf.Max(0.01f, attackFps);
            int windup = Mathf.Clamp(windupCount, 1, attackFrames.Length);
            int loop = Mathf.Max(1, loopCount);
            for (int i = 0; i < windup; i++) { SetAttackFrame(i); yield return new WaitForSeconds(1f / fps); }
            for (float t = 0f; t < sprayTime; t += Time.deltaTime) { SetAttackFrame(windup + (int)(t * fps) % loop); yield return null; }
            for (int i = windup + loop; i < attackFrames.Length; i++) { SetAttackFrame(i); yield return new WaitForSeconds(1f / fps); }
        }

        EndMotion();
    }

    // 모션을 끝내고 대기 동작으로 (Director가 도중에 끊을 때도 부름)
    public void EndMotion()
    {
        if (!motionPlaying) return;
        motionPlaying = false;
        attacking = false;
        idleTime = 0f;
        if (idleFrames != null && idleFrames.Length > 0) sr.sprite = idleFrames[0];
    }

    // ---------------- 어지러움 ----------------
    public bool HasDizzy => dizzyFrames != null && dizzyFrames.Length > 0;

    // 하던 공격(빔/부채꼴/후려치기)을 바로 끊고 광선을 숨김
    public void Interrupt()
    {
        StopAllCoroutines();
        RestoreRecoil();
        HideBeam();
        attacking = false;
        motionPlaying = false;
    }

    // 어지러워했다가(반복 그림을 dizzyTime초 이상, 한 바퀴 단위로) 정신을 차림. Director가 yield return으로 기다림
    public IEnumerator Dizzy(float dizzyTime)
    {
        Interrupt();
        attacking = true;   // 그동안 대기 동작과 자동 공격을 멈춤
        PlaySfx(dizzySfx, null, 1f);

        if (HasDizzy)
        {
            float wait = 1f / Mathf.Max(0.01f, dizzyFps);
            float t = 0f;
            int i = 0;
            // 바퀴 중간에 끊기면 정신 차리는 그림과 이어지지 않으므로, 시간이 지나도 한 바퀴는 끝까지
            while (t < dizzyTime || i % dizzyFrames.Length != 0)
            {
                sr.sprite = dizzyFrames[i % dizzyFrames.Length];
                i++;
                t += wait;
                yield return new WaitForSeconds(wait);
            }
        }

        if (dizzyRecoverFrames != null && dizzyRecoverFrames.Length > 0)
        {
            PlaySfx(dizzyRecoverSfx, null, 1f);
            float wait = 1f / Mathf.Max(0.01f, dizzyRecoverFps);
            foreach (Sprite s in dizzyRecoverFrames)
            {
                sr.sprite = s;
                yield return new WaitForSeconds(wait);
            }
        }

        idleTime = 0f;   // 대기 동작은 처음 장부터 (정신 차린 마지막 장과 이어짐)
        if (idleFrames != null && idleFrames.Length > 0) sr.sprite = idleFrames[0];
        FinishAttack();
    }

    private void FinishAttack()
    {
        attacking = false;
        nextAttackTime = Time.time + Random.Range(cooldownRange.x, cooldownRange.y);
    }

    // ---------------- 머리 후려치기 ----------------
    private bool SlamReady(float attackStart) => HasSlamAttack && Time.time - attackStart >= slamCheckDelay;

    // 머리 옆 구역의 기준: 입 아래 바닥 점(origin), 몸이 향한 방향(fwd), 몸 옆 방향(side, 그림 위쪽이 +)
    private void HeadFrame(out Vector2 origin, out Vector2 fwd, out Vector2 side)
    {
        origin = MouthGround();
        bool right = facingLocked ? lockedFacingRight : (artFacesLeft ? sr.flipX : !sr.flipX);
        fwd = Gut3D.Dir2(StraightAngle(right));
        side = new Vector2(-fwd.y, fwd.x);
        // 그림의 위쪽이 바닥에서 어느 쪽인지 (위/아래 벽에서 그림이 돌아가 있어도 맞게)
        if (Vector2.Dot(side, Gut3D.G(sr.transform.up)) < 0f) side = -side;
    }

    // 보스 옆 구역의 범위 (입 기준 좌표: along = 몸 방향, lateral = 옆 방향)
    //   - 앞쪽 끝: 입에서 slamFrontReach만큼 앞
    //   - 뒤쪽 끝: 방 벽(구멍 쪽)
    //   - 옆: 방을 몸 방향으로 가르는 가운데 선 ~ 보스 쪽 벽 (= 보스가 있는 쪽 절반. 반대쪽 절반은 마그마)
    private void HeadZone(out Vector2 origin, out Vector2 fwd, out Vector2 side,
                          out float alongMin, out float latMin, out float latMax)
    {
        HeadFrame(out origin, out fwd, out side);
        if (!hasBounds)
        {
            alongMin = -slamBackReach; latMin = -slamSideReach; latMax = slamSideReach;
            return;
        }
        // 방 네 모서리를 입 기준 좌표로 바꿔서 범위를 구함 (몸 방향은 항상 벽과 나란해서 직사각형이 됨)
        alongMin = float.MaxValue; float rLatMin = float.MaxValue, rLatMax = float.MinValue;
        Vector2[] corners = { new Vector2(bounds.xMin, bounds.yMin), new Vector2(bounds.xMin, bounds.yMax),
                              new Vector2(bounds.xMax, bounds.yMin), new Vector2(bounds.xMax, bounds.yMax) };
        foreach (Vector2 c in corners)
        {
            Vector2 d = c - origin;
            alongMin = Mathf.Min(alongMin, Vector2.Dot(d, fwd));
            float l = Vector2.Dot(d, side);
            rLatMin = Mathf.Min(rLatMin, l); rLatMax = Mathf.Max(rLatMax, l);
        }
        float mid = Vector2.Dot(bounds.center - origin, side);   // 가운데 선
        if (mid >= 0f) { latMin = rLatMin; latMax = mid; }       // 가운데 선이 그림 위쪽 → 보스 쪽 절반은 아래쪽 벽까지
        else { latMin = mid; latMax = rLatMax; }
    }

    // 플레이어가 보스 옆 구역 안에 있는가. lateral > 0 = 그림 위쪽, < 0 = 그림 아래쪽 (몸 중심선 기준)
    private bool PlayerInHeadZone(out float lateral)
    {
        lateral = 0f;
        FindPlayer();
        if (player == null) return false;
        HeadZone(out Vector2 origin, out Vector2 fwd, out Vector2 side, out float alongMin, out float latMin, out float latMax);
        Vector2 p = Gut3D.G(player.position) - origin;
        float along = Vector2.Dot(p, fwd);
        lateral = Vector2.Dot(p, side);
        return along <= slamFrontReach && along >= alongMin && lateral >= latMin && lateral <= latMax;
    }

    // 플레이어가 머리 옆에 있는가. up = 플레이어가 그림 위쪽에 있음 (Up 그림을 씀)
    private bool PlayerBesideHead(out bool up)
    {
        bool inside = PlayerInHeadZone(out float lateral);
        up = lateral > 0f;
        return inside;
    }

    // 후려치기 그림을 끝까지 재생하고, 내려치는 장에서 피해 판정
    private IEnumerator SlamRoutine(bool up)
    {
        Sprite[] frames = up ? slamUpFrames : slamDownFrames;
        float wait = 1f / Mathf.Max(0.01f, slamFps);
        int hitAt = Mathf.Clamp(slamHitFrame, 0, frames.Length - 1);
        for (int i = 0; i < frames.Length; i++)
        {
            sr.sprite = frames[i];
            if (i == hitAt) SlamImpact(up);
            yield return new WaitForSeconds(wait);
        }
    }

    private void SlamImpact(bool up)
    {
        PlaySfx(slamSfx, null, slamVolume);
        if (slamShake > 0f) CameraFollowing.Shake(slamShake);
        // 내려치는 순간에도 구역 안, 휘두른 쪽(머리 바로 앞뒤 0.5는 양쪽 다 맞음)에 있으면 피해. 예고(0~8장) 동안 구역 밖으로 나가면 피할 수 있음
        if (playerHealth == null || !PlayerInHeadZone(out float lateral)) return;
        if ((up ? lateral : -lateral) >= -0.5f)
            playerHealth.TakeDamage(slamDamage);
    }


    // ---------------- 부채꼴 투사체 공격 ----------------
    // Director(패턴 선택)에서 부름. 준비 동작 -> 부채꼴 연속 발사 -> 마무리 동작
    public void StartFanAttack()
    {
        if (attacking || !isActiveAndEnabled) return;
        if (fanProjectilePrefab == null) { Debug.LogWarning("[IntestineBeamAttack] Fan Projectile Prefab이 비어 있어 부채꼴 공격을 못 합니다.", this); return; }
        StartCoroutine(FanRoutine());
    }

    private IEnumerator FanRoutine()
    {
        attacking = true;
        FindPlayer();
        if (!facingLocked)
        {
            bool playerOnRight = player != null && player.position.x > transform.position.x;
            sr.flipX = artFacesLeft ? playerOnRight : !playerOnRight;
        }

        bool useFanArt = fanFrames != null && fanFrames.Length >= fanWindupCount + fanCycleCount + 1;
        int windup = useFanArt ? fanWindupCount : Mathf.Clamp(windupCount, 1, attackFrames != null ? attackFrames.Length : 1);
        int loop = Mathf.Max(1, loopCount);
        float fps = useFanArt ? fanFps : attackFps;

        // 1) 준비 동작 (몸을 움츠리며 기 모으기)
        PlaySfx(windupSfx, windupClip, windupVolume);
        for (int i = 0; i < windup; i++)
        {
            if (useFanArt) SetFanFrame(i); else SetAttackFrame(i);
            yield return new WaitForSeconds(1f / fps);
        }

        // 2) 부채꼴 연속 발사: 한 발마다 수축 -> 앞으로 뻗으며 토함 -> 복귀
        for (int v = 0; v < Mathf.Max(1, fanVolleys); v++)
        {
            if (useFanArt)
            {
                float start = Time.time;
                for (int c = 0; c < fanCycleCount; c++)
                {
                    SetFanFrame(windup + c);
                    if (c == fanFireFrame) FireFan(v);
                    yield return new WaitForSeconds(1f / fps);
                }
                float rest = fanVolleyGap - (Time.time - start);          // 사이클이 간격보다 짧으면 마지막 자세로 기다림
                if (rest > 0f) yield return new WaitForSeconds(rest);
            }
            else
            {
                SetAttackFrame(windup + v % loop);
                FireFan(v);
                yield return new WaitForSeconds(Mathf.Max(0.05f, fanVolleyGap));
            }
        }

        // 3) 마무리 동작
        if (useFanArt)
        {
            for (int i = windup + fanCycleCount; i < fanFrames.Length; i++) { SetFanFrame(i); yield return new WaitForSeconds(1f / fps); }
        }
        else
        {
            for (int i = windup + loop; attackFrames != null && i < attackFrames.Length; i++) { SetAttackFrame(i); yield return new WaitForSeconds(1f / attackFps); }
        }

        attacking = false;
        nextAttackTime = Time.time + Random.Range(cooldownRange.x, cooldownRange.y);
    }

    private void SetFanFrame(int i)
    {
        if (fanFrames == null || fanFrames.Length == 0) return;
        sr.sprite = fanFrames[Mathf.Clamp(i, 0, fanFrames.Length - 1)];
    }

    // 부채꼴 한 번 발사. 홀수 번째(Alternate)는 한 발 적게 빈틈 사이로 쏨
    private void FireFan(int volleyIndex)
    {
        Vector2 origin = MouthGround();
        float center = FanCenterAngle(origin);
        Vector3 spawn = Gut3D.OnPlaneUnder(MouthWorld(), BulletY());   // 화면에서 입과 같은 자리, 플레이어 몸 높이
        int count = Mathf.Max(1, fanCount * (Phase2 ? phase2FanMultiplier : 1));
        bool shifted = fanAlternate && volleyIndex % 2 == 1 && count > 1;
        int shots = shifted ? count - 1 : count;

        for (int i = 0; i < shots; i++)
        {
            float t;   // -0.5 ~ +0.5
            if (shots == 1) t = 0f;
            else if (shifted) t = (i + 0.5f) / (count - 1) - 0.5f;
            else t = i / (float)(count - 1) - 0.5f;
            float ang = center + t * fanAngle;
            Vector2 dir = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));

            GameObject go = Instantiate(fanProjectilePrefab, spawn, Quaternion.identity);
            IgnoreOwnColliders(go);   // 보스 머리 콜라이더에 닿아 바로 사라지지 않게
            RangedEnemyProjectile3D ep = go.GetComponent<RangedEnemyProjectile3D>();
            if (ep != null) ep.Launch(Gut3D.Dir3(dir), fanSpeed, fanDamage);
            else Debug.LogWarning("[IntestineBeamAttack] Fan Projectile Prefab에 RangedEnemyProjectile3D 스크립트가 없습니다. (3D 투사체 프리팹을 넣어 주세요)", go);
        }
        PlaySfx(fanShootSfx, fanShootClip, fanShootVolume);
    }

    // 부채꼴의 중심 각도: 몸이 향한 방향 또는 플레이어 방향(구멍에서 나온 경우 정면 기준 ±Max Aim Angle 안으로 제한)
    private float FanCenterAngle(Vector2 from)
    {
        bool right = facingLocked ? lockedFacingRight : (artFacesLeft ? sr.flipX : !sr.flipX);
        float straight = StraightAngle(right);
        if (!fanAimAtPlayer || player == null) return straight;
        Vector2 d = Gut3D.G(player.position) - from;
        float raw = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        if (facingLocked) raw = straight + Mathf.Clamp(Mathf.DeltaAngle(straight, raw), -maxAimAngle, maxAimAngle);
        return raw;
    }

    private void SetAttackFrame(int i)
    {
        if (attackFrames == null || attackFrames.Length == 0) return;
        sr.sprite = attackFrames[Mathf.Clamp(i, 0, attackFrames.Length - 1)];
    }

    // ---------------- 광선 ----------------
    // 입의 실제 위치 (그림 위의 점, 공중에 떠 있음)
    private Vector3 MouthWorld()
    {
        Vector2 off = mouthOffset;
        bool flipped = artFacesLeft ? sr.flipX : !sr.flipX;   // 그림이 뒤집혀 있으면 입도 반대쪽
        if (flipped) off.x = -off.x;
        return sr.transform.TransformPoint(new Vector3(off.x, off.y, 0f));   // 크기/회전(기울기 포함)을 그대로 따라감
    }

    // 광선/투사체 계산에 쓰는 높이 (플레이어 발 높이 = 보스가 서는 높이)
    private float PlaneY => player != null ? player.position.y : transform.position.y;

    // 투사체가 날아가는 높이: 플레이어 몸(콜라이더) 가운데
    private float BulletY()
    {
        FindPlayer();
        if (playerHealth != null)
        {
            Collider c = playerHealth.GetComponentInChildren<Collider>();
            if (c != null) return c.bounds.center.y;
            return playerHealth.transform.position.y;
        }
        return transform.position.y;
    }

    // 화면에서 입이 보이는 자리 바로 아래 바닥 (바닥 좌표 x, z)
    private Vector2 MouthGround() => Gut3D.G(Gut3D.OnPlaneUnder(MouthWorld(), PlaneY));

    private Vector3 mouthLift;   // 바닥 점 -> 화면에서 같은 자리의 공중 점 (광선 그림을 입 높이로 띄움)

    private float AngleToPlayer(bool forceAim = false)
    {
        if (facingLocked && !aimAtPlayer && !forceAim)
            return StraightAngle(lockedFacingRight);

        Vector2 from = MouthGround();
        if (player == null)
        {
            bool right = artFacesLeft ? sr.flipX : !sr.flipX;
            return StraightAngle(right);
        }
        Vector2 d = Gut3D.G(player.position) - from;
        float raw = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        if (facingLocked)
        {
            float baseAngle = StraightAngle(lockedFacingRight);
            raw = baseAngle + Mathf.Clamp(Mathf.DeltaAngle(baseAngle, raw), -maxAimAngle, maxAimAngle);
        }
        return raw;
    }

    // 바닥 거리 full까지 (벽에 닿았으면 true)
    private float BeamFull(Vector2 origin, Vector2 dir, out bool hitWall)
    {
        float reach = BeamReach(origin, dir);
        hitWall = hasBounds;   // 방 끝 = 벽
        if (wallMask.value != 0 &&
            Physics.Raycast(Gut3D.W(origin, PlaneY + 0.5f), Gut3D.Dir3(dir), out RaycastHit hit, reach, wallMask, QueryTriggerInteraction.Ignore))
        { hitWall = true; return hit.distance; }
        return reach;
    }

    // 광선 한 프레임 갱신: 위치/방향/길이/그림/피해
    private void UpdateBeam(float angle, float extend, float animTime, ref float nextDamage)
    {
        Vector2 origin = MouthGround();
        Vector2 dir = Gut3D.Dir2(angle);
        float full = BeamFull(origin, dir, out bool hitWall);
        float length = full * extend;

        // 그림: 입(a)에서 시작해, 바닥 끝점을 입 높이만큼 띄운 점(b)까지 '실제 선분'을 따라 그림.
        // 판은 선분을 축으로 카메라 쪽을 최대한 보게 돌림 (앞뒤로 쏠 때 카메라 판에 그리면 바닥 아래로 내려가 가려지므로)
        Vector3 a = Gut3D.W(origin, PlaneY) + mouthLift;
        Vector3 b = Gut3D.W(origin + dir * length, PlaneY) + mouthLift;
        Camera cam = Camera.main;
        Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
        Vector3 camFwd = camRot * Vector3.forward, camRight = camRot * Vector3.right;
        Vector3 v = b - a;
        float drawLen = v.magnitude;
        Vector3 axis = drawLen > 1e-4f ? v / drawLen : Gut3D.Dir3(dir);
        Vector3 face = camFwd - axis * Vector3.Dot(camFwd, axis);          // 선분에 수직이면서 카메라를 보는 방향
        if (face.sqrMagnitude < 1e-6f) face = Vector3.down;
        face.Normalize();
        Vector3 upAxis = Vector3.Cross(face, axis);                          // 판의 위쪽 (빛 두께 방향)

        beamRoot.gameObject.SetActive(true);
        beamRoot.position = a;
        beamRoot.rotation = Quaternion.LookRotation(face, upAxis);          // 판의 오른쪽(x) = 선분 방향
        bool leftward = Vector3.Dot(axis, camRight) < -0.01f;                // 화면 왼쪽으로 쏠 때 빛 방향이 뒤집히지 않게
        beamRoot.localScale = new Vector3(1f, leftward ? -1f : 1f, 1f);

        int fi = (int)(animTime * beamFps);

        bool hasStart = beamStartFrames != null && beamStartFrames.Length > 0;
        float overlap = hasStart ? startOverlap : 0f;
        beamStart.enabled = hasStart && drawLen > 0.05f;
        if (hasStart) SetFrame(beamStart, beamStartFrames, fi);

        float bodyLen = drawLen - overlap;
        beamBody.enabled = bodyLen > 0.05f;
        if (beamBody.enabled)
        {
            SetFrame(beamBody, beamBodyFrames, fi);
            float spriteH = beamBody.sprite != null ? beamBody.sprite.bounds.size.y : 0.875f;
            beamBody.size = new Vector2(bodyLen, spriteH);
            beamBody.transform.localScale = new Vector3(1f, beamWidth / Mathf.Max(0.01f, spriteH), 1f);
            float pivotX = 0.5f;
            if (beamBody.sprite != null) pivotX = beamBody.sprite.pivot.x / beamBody.sprite.rect.width;
            beamBody.transform.localPosition = new Vector3(overlap + pivotX * bodyLen, 0f, 0f);
        }

        bool atWall = hitWall && extend > 0.95f && length > full - 0.05f;
        bool hasEnd = beamEndFrames != null && beamEndFrames.Length > 0;
        beamEnd.enabled = hasEnd && atWall;
        if (beamEnd.enabled)
        {
            beamEnd.transform.localPosition = new Vector3(drawLen, 0f, 0f);
            SetFrame(beamEnd, beamEndFrames, fi);
        }

        if (atWall) EmitSplash(b, Gut3D.Dir3(dir));
        else splashContact = false;

        // 피해 판정: 바닥에서 광선 선분까지의 거리. 앞뒤(z)로 가로지르는 폭은 화면 보정
        if (length > 0.3f && Time.time >= nextDamage && player != null && playerHealth != null)
        {
            Vector2 p = Gut3D.G(player.position) - origin;
            float along = Vector2.Dot(p, dir);
            float across = Mathf.Abs(p.x * -dir.y + p.y * dir.x);
            float half = beamWidth * hitWidthScale * 0.5f * (Mathf.Abs(dir.x) * Gut3D.ZStretch(60f) + Mathf.Abs(dir.y)) + playerRadius;
            if (along >= 0f && along <= length && across <= half)
            {
                playerHealth.TakeDamage(damage);
                nextDamage = Time.time + damageInterval;
            }
        }
    }

    private static void SetFrame(SpriteRenderer r, Sprite[] frames, int index)
    {
        if (frames == null || frames.Length == 0) return;
        r.sprite = frames[index % frames.Length];
    }

    private void ShowTelegraph(float angle)
    {
        Vector2 origin = MouthGround();
        Vector2 dir = Gut3D.Dir2(angle);
        float len = BeamFull(origin, dir, out _);
        Vector3 lift = MouthWorld() - Gut3D.W(origin, PlaneY);
        telegraph.enabled = true;
        telegraph.SetPosition(0, Gut3D.W(origin, PlaneY) + lift);
        telegraph.SetPosition(1, Gut3D.W(origin + dir * len, PlaneY) + lift);
    }

    private void HideTelegraph()
    {
        if (telegraph != null) telegraph.enabled = false;
    }


    // ---------------- 반동 ----------------
    // 빔 반대 방향으로 퍽 밀려났다가, 분사 동안 부들부들 떨고, 줄어들 때 제자리로 돌아옴. scale = 1 -> 0
    private void ApplyRecoil(float aimAngle, float time, float scale)
    {
        if (!recoilActive || recoilDistance <= 0f) return;
        float kick = recoilKickTime > 0f ? Mathf.SmoothStep(0f, 1f, time / recoilKickTime) : 1f;
        Vector3 back = -Gut3D.Dir3(Gut3D.Dir2(aimAngle));
        Vector3 off = back * (recoilDistance * kick * scale);
        float n = time * recoilTrembleSpeed;
        Vector2 tr = new Vector2(Mathf.PerlinNoise(n, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, n) - 0.5f) * (2f * recoilTremble * kick * scale);
        off += sr.transform.right * tr.x + sr.transform.up * tr.y;   // 그림 면 안에서 부들부들
        sr.transform.position = recoilBase + off;
    }

    private void RestoreRecoil()
    {
        if (!recoilActive) return;
        if (sr != null) sr.transform.position = recoilBase;
        recoilActive = false;
    }

    // ---------------- 빔 끝 물 튀김 ----------------
    private void EmitSplash(Vector3 point, Vector3 dir)
    {
        if (!splashEnabled) return;
        if (splashPs == null) MakeSplash();

        if (!splashContact)
        {
            splashContact = true;                                    // 벽에 처음 닿는 순간 한 번 크게 튐
            for (int i = 0; i < splashContactBurst; i++) EmitDrop(point, dir, 1.3f);
        }
        splashAccum += splashRate * Time.deltaTime;
        int n = (int)splashAccum; splashAccum -= n;
        for (int i = 0; i < n; i++) EmitDrop(point, dir, 1f);
    }

    private void EmitDrop(Vector3 point, Vector3 dir, float k)
    {
        // 바닥 방향으로 되튀고 위로도 살짝 튐
        Vector3 v = Quaternion.Euler(0f, Random.Range(-splashSpread, splashSpread), 0f) * (-dir);
        v.y = Random.Range(0.2f, 0.9f);
        Vector3 perp = Vector3.Cross(Vector3.up, dir).normalized * Random.Range(-beamWidth * 0.45f, beamWidth * 0.45f);

        var ep = new ParticleSystem.EmitParams();
        ep.position = point + perp - dir * 0.12f;
        ep.velocity = v.normalized * (Random.Range(splashSpeed.x, splashSpeed.y) * k);
        ep.startSize = Random.Range(splashSize.x, splashSize.y) * k;
        ep.startLifetime = Random.Range(splashLife.x, splashLife.y);
        ep.startColor = splashColors != null && splashColors.Length > 0 ? splashColors[Random.Range(0, splashColors.Length)] : new Color(1f, 0.45f, 0.08f);
        splashPs.Emit(ep, 1);
    }

    private void MakeSplash()
    {
        GameObject go = new GameObject("BeamSplashFX");
        go.transform.SetParent(transform, false);
        splashPs = go.AddComponent<ParticleSystem>();
        splashPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = splashPs.main;
        main.loop = true; main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.startLifetime = 0.6f; main.startSpeed = 0f; main.startSize = 0.15f;
        var em = splashPs.emission; em.enabled = false;
        var sh = splashPs.shape; sh.enabled = false;
        var col = splashPs.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var size = splashPs.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));
        var lv = splashPs.limitVelocityOverLifetime; lv.enabled = true;     // 튀어나간 물방울이 점점 느려짐
        lv.limit = 0.25f; lv.dampen = 0.12f;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        if (dropTex == null)
        {
            dropTex = new Texture2D(16, 16); dropTex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 8f)) / 7.5f;   // 둥근 물방울
                    dropTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 4f)));
                }
            dropTex.Apply();
        }
        var mat = new Material(Shader.Find("Sprites/Default")); mat.mainTexture = dropTex;
        r.material = mat;
        SpriteRenderer refSr = beamEnd != null ? beamEnd : sr;
        r.sortingLayerID = refSr.sortingLayerID;
        r.sortingOrder = refSr.sortingOrder + 1;
        splashPs.Play();
    }

    private void HideBeam()
    {
        HideTelegraph();
        StopLoopSound();
        if (beamRoot != null) beamRoot.gameObject.SetActive(false);
    }

    // 광선에 쓰는 오브젝트를 처음 한 번만 만듦
    private void EnsureBeamObjects()
    {
        if (beamRoot != null) return;

        GameObject root = new GameObject(name + "_Beam");
        beamRoot = root.transform;

        beamStart = MakeRenderer("Start", false);
        beamBody = MakeRenderer("Body", true);
        beamEnd = MakeRenderer("End", false);

        // 예고선: 광선 회전/뒤집기의 영향을 받지 않도록 따로 만듦
        telegraphObject = new GameObject(name + "_Telegraph");
        telegraph = telegraphObject.AddComponent<LineRenderer>();
        telegraph.positionCount = 2;
        telegraph.startWidth = telegraph.endWidth = 0.12f;
        telegraph.material = new Material(Shader.Find("Sprites/Default"));
        telegraph.startColor = telegraph.endColor = telegraphColor;
        telegraph.sortingLayerID = sr.sortingLayerID;
        telegraph.sortingOrder = sr.sortingOrder;
        telegraph.enabled = false;

        root.SetActive(false);
    }

    private GameObject telegraphObject;

    private SpriteRenderer MakeRenderer(string objName, bool tiled)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(beamRoot, false);
        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = sr.sortingOrder + sortingOrderOffset;
        if (tiled)
        {
            r.drawMode = SpriteDrawMode.Tiled;
            r.tileMode = SpriteTileMode.Continuous;
        }
        r.enabled = false;
        return r;
    }

    private void StartLoopSound()
    {
        if (loopSource == null)
        {
            AudioClip clip = FindSfxClip(sprayLoopSfx);
            if (clip == null) clip = sprayLoopClip;
            if (clip == null) return;
            loopSource = gameObject.AddComponent<AudioSource>();
            loopSource.clip = clip;
            loopSource.loop = true;
            loopSource.volume = Mathf.Clamp01(sprayVolume);
            loopSource.spatialBlend = 0f;   // 2D: 카메라 거리와 상관없이 같은 크기
            loopSource.playOnAwake = false;
            loopSource.outputAudioMixerGroup = SfxGroup();
        }
        if (!loopSource.isPlaying) loopSource.Play();
    }

    // 직접 트는 소리도 효과음 볼륨 설정을 따르게: 넣어 둔 그룹이 없으면 AudioCaster의 SFX 그룹
    private AudioMixerGroup SfxGroup()
    {
        if (sfxMixerGroup != null) return sfxMixerGroup;
        var caster = AudioManager.Inst != null ? AudioManager.Inst.GetAudioCaster() : null;
        return caster != null ? caster.SfxGroup : null;
    }

    // AudioLoader 목록에서 이름으로 소리 파일 찾기 (없으면 null)
    private static AudioClip FindSfxClip(string sfxName)
    {
        if (string.IsNullOrEmpty(sfxName) || AudioManager.Inst == null) return null;
        var caster = AudioManager.Inst.GetAudioCaster();
        return caster != null ? caster.GetClip(sfxName) : null;
    }

    // 효과음: 프로젝트 공통 방식(AudioManager)으로 재생. 목록에 이름이 없으면 예비 소리 파일을 2D로 재생
    private void PlaySfx(string sfxName, AudioClip fallback, float volume)
    {
        if (FindSfxClip(sfxName) != null) { AudioManager.Inst.PlaySFX(sfxName, 1f, volume); return; }
        if (!string.IsNullOrEmpty(sfxName) && fallback == null)
            Debug.LogWarning($"[IntestineBeamAttack] AudioLoader 목록에 '{sfxName}' 소리가 없습니다.", this);
        if (fallback == null) return;
        var go = new GameObject("BossSfx_" + fallback.name);
        var src = go.AddComponent<AudioSource>();
        src.clip = fallback; src.volume = Mathf.Clamp01(volume); src.spatialBlend = 0f;
        src.outputAudioMixerGroup = SfxGroup();
        src.Play();
        Destroy(go, fallback.length + 0.1f);
    }

    private void StopLoopSound()
    {
        if (loopSource != null && loopSource.isPlaying) loopSource.Stop();
    }

    // 부채꼴 투사체가 보스 자신(머리 콜라이더)에 닿아 바로 사라지지 않게
    private void IgnoreOwnColliders(GameObject projectile)
    {
        Transform bodyRoot = transform;
        IntestineBossDirector dir = GetComponentInParent<IntestineBossDirector>();
        Collider[] mine = (dir != null ? dir.transform : bodyRoot).GetComponentsInChildren<Collider>();
        foreach (Collider pc in projectile.GetComponentsInChildren<Collider>())
            foreach (Collider mc in mine)
                if (pc != null && mc != null) Physics.IgnoreCollision(pc, mc);
    }

    private void OnDrawGizmosSelected()
    {
        // 씬 화면에서 입 위치(초록 원)와 몸이 향한 방향을 확인하는 용도
        if (sr == null) sr = EnemyHitFlash.FindBodySprite(gameObject);
        if (sr == null) return;
        Gizmos.color = Color.green;
        Vector3 m = MouthWorld();
        Gizmos.DrawWireSphere(m, 0.15f);
        bool right = artFacesLeft ? sr.flipX : !sr.flipX;
        Vector2 fwd = Gut3D.Dir2(StraightAngle(right));
        Gizmos.DrawLine(m, m + Gut3D.Dir3(fwd) * maxLength);

        // 후려치기: 보스 옆 구역 (주황 사각형). 몸 중심선 위쪽 = Up 그림, 아래쪽 = Down 그림
        // (플레이 중에는 방 범위로 계산한 실제 구역, 에디터에서는 Back/Side Reach로 계산한 대략의 구역)
        HeadZone(out Vector2 o, out Vector2 f, out Vector2 s, out float aMin, out float lMin, out float lMax);
        float y = transform.position.y;
        Vector3 P(float a, float l) => Gut3D.W(o + f * a + s * l, y);
        Gizmos.color = new Color(1f, 0.6f, 0.1f);
        Vector3 c0 = P(slamFrontReach, lMax), c1 = P(aMin, lMax), c2 = P(aMin, lMin), c3 = P(slamFrontReach, lMin);
        Gizmos.DrawLine(c0, c1); Gizmos.DrawLine(c1, c2); Gizmos.DrawLine(c2, c3); Gizmos.DrawLine(c3, c0);
        Gizmos.DrawLine(P(slamFrontReach, 0f), P(aMin, 0f));
    }
}
