using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 창자 보스 전체를 지휘하는 스크립트 (보스 프리팹의 루트에 붙임) - 3D 버전 (바닥 X-Z 평면)
//   - 구멍 중 하나에서 보스가, 나머지 중 하나에서 꼬리가 나와서 한동안 있다가 들어감 -> 반복
//   - 보스는 나온 동안 광선/부채꼴 투사체를 쏨. 꼬리의 보석을 전부 부수면 3페이즈
//   - 3페이즈: 머리만 나오고 머리를 때려 체력을 깎음 (심장보스 체력바). 구멍들에서 용암 장판 + 화면이 흔들리며 잔해
//   - 루트에는 EnemyHealth(최대 체력 1)와 StatusHolder가 필요함 (방 클리어 판정용). 공에 맞지는 않음.
//   - 방 크기: 보스룸의 'Wall' 오브젝트 아래 벽들의 범위로 자동 계산 (못 찾으면 Room Inner Size 사용)
//   - 루트의 높이(Y) = 보스/꼬리/벌레가 서는 높이. 다른 적의 루트 높이와 같게 두세요
// 카메라가 플레이어를 따라 움직인 '뒤에' 굴 마스크를 맞추도록 늦게 실행 (CameraFollowing보다 나중)
[DefaultExecutionOrder(10000)]
[RequireComponent(typeof(EnemyHealth))]
public class IntestineBossDirector : MonoBehaviour
{
    [Header("방 (벽에서 자동 계산)")]
    [Tooltip("보스룸의 벽들을 담은 부모 (보통 'Wall'). 비우면 부모들 중 'Wall'이라는 자식을 찾고, 그래도 없으면 씬에서 이 보스를 둘러싼 'Wall'을 찾음")]
    [SerializeField] private Transform wallRoot;
    [Tooltip("벽을 못 찾았을 때만 쓰는 방 바닥 크기(가로 X, 세로 Z). 보스 위치가 방 중심")]
    [SerializeField] private Vector2 roomInnerSize = new Vector2(14f, 18f);
    [Tooltip("계산된 바닥 높이 보정 (오물 바다가 바닥에 묻히거나 뜨면 조절)")]
    [SerializeField] private float floorHeightOffset = 0f;

    [Header("구멍 (Holes를 비워 두면 자동 생성)")]
    [SerializeField] private BossHole holePrefab;             // BossHole 프리팹
    [Tooltip("왼쪽/오른쪽 벽 구멍 위치. 방 중심 기준 비율 (-1 = 카메라 쪽 끝, 1 = 안쪽 끝). 개수만큼 양쪽 벽에 생김")]
    [SerializeField] private float[] sideHoleRatios = { 0.5f, -0.5f };
    [Tooltip("안쪽(위)/카메라 쪽(아래) 벽 구멍 위치. 방 중심 기준 비율 (-1 = 왼쪽 끝, 1 = 오른쪽 끝). 가운데 문을 피해서. 비우면 위아래 구멍 없음")]
    [SerializeField] private float[] endHoleRatios = { -0.55f, 0.55f };
    [SerializeField] private float holeLift = 0f;             // 구멍을 보스 높이에서 위로 올리는 정도
    [SerializeField] private BossHole[] holes;                // 직접 배치한 구멍을 쓰려면 여기에 넣음 (그러면 자동 생성 안 함)

    [Header("구성 요소")]
    [SerializeField] private Transform boss;                  // 보스 (자식 Visual에 SpriteRenderer, IntestineBeamAttack 포함)
    [SerializeField] private IntestineTail tail;              // 꼬리
    [SerializeField] private float visualTilt = 60f;          // 보스/꼬리 그림 기울기 (다른 적의 Visual Rotation X와 같게)
    [Tooltip("켜면 보스/꼬리 그림이 바닥 아래로 내려가 가려지지 않게, 화면에서 보이는 자리는 그대로 둔 채 카메라 쪽으로 띄움")]
    [SerializeField] private bool keepAboveFloor = true;
    [SerializeField] private float floorClearance = 0.05f;    // 그림의 가장 낮은 곳이 바닥보다 이만큼은 위에 있게

    [Header("마스크 (구멍/굴 입구보다 벽 쪽에 있는 몸을 잘라서, 입구에서 나오는 것처럼 보이게)")]
    [Tooltip("보스와 꼬리가 나온 구멍마다, 입구 선 너머(벽 쪽)를 가리는 마스크를 씀")]
    [SerializeField] private bool useMask = true;
    [SerializeField] private Sprite maskSprite;               // BossMask_Square (비우면 코드가 흰 사각형을 만들어 씀)
    [Tooltip("자르는 선을 방 안쪽(+)/벽 쪽(-)으로 미세 조절 (몸이 입구보다 앞에서 잘리면 음수, 굴 뒤로 삐져나오면 양수)")]
    [SerializeField] private float burrowMaskAdjust = 0f;
    [Tooltip("자르는 선을 굴 입구의 어느 높이에 맞출지 (굴 높이 대비). 0 = 바닥, 1 = 굴 꼭대기. " +
             "위쪽 벽 굴에서 몸과 굴 사이가 비면 올리고, 아래쪽 벽 굴에서 몸이 굴 위에 그려져도 올림")]
    [SerializeField, Range(0f, 1.2f)] private float burrowMaskHeight = 0.7f;
    [Tooltip("켜면 마스크가 가리는 영역을 반투명 빨간색으로 보여 줌 (위치 확인용. 확인 후 끄세요)")]
    [SerializeField] private bool showMaskArea = false;
    [Tooltip("보스 머리를 꼬리보다 이만큼 높은 그리기 순서로 둠. 머리 마스크는 머리만, 꼬리 마스크는 꼬리만 자르게 순서로 나눔 (서로의 마스크에 잘리지 않게)")]
    [SerializeField] private int bossOrderBoost = 20;

    [Header("등장 컷씬 (같은 오브젝트에 BossWakeCutscene을 붙이면 사용)")]
    [Tooltip("켜면 처음 등장할 때 컷씬: 레터박스 → 오른쪽 벽 위쪽 구멍에서 머리가 나옴(머리 포커스) → 포효 → 레터박스가 빠지며 카메라가 플레이어에게")]
    [SerializeField] private bool playIntroCutscene = true;
    [Tooltip("방에 들어오고 컷씬이 시작되기까지 시간(초)")]
    [SerializeField] private float introStartDelay = 0.4f;
    [Tooltip("머리가 나오는 구멍: 오른쪽(+)/왼쪽(-) 벽, 위쪽(+)/아래쪽(-). 기본 (1, 1) = 오른쪽 벽 위쪽")]
    [SerializeField] private Vector2Int introHoleSide = new Vector2Int(1, 1);
    [Tooltip("컷씬에서 머리가 나오는 시간(초). 평소보다 조금 천천히 나오면 더 박력 있음")]
    [SerializeField] private float introEmergeTime = 1.4f;
    [Tooltip("카메라가 비출 곳: 구멍 입구에서 방 안쪽으로 이만큼 앞(칸). 컷씬 내내 이 자리에 고정")]
    [SerializeField] private float introFocusDistance = 1.5f;
    [Tooltip("켜면 포효 소리에 맞춰 빔 발사 모션을 함 (그림만, 실제 빔 없음). 포효 소리가 날 때 분사 동작이 시작되고, 포효 시간(Roar Time) 동안 이어짐")]
    [SerializeField] private bool introRoarBeamMotion = true;
    [Tooltip("포효할 때 천장이 흔들려 머리 주위로 떨어지는 잔해 수 (0이면 없음). 컷씬용이라 피해 없음")]
    [SerializeField] private int introDebrisCount = 6;
    [SerializeField] private float introDebrisTime = 1f;                        // 잔해가 다 떨어지는 데 걸리는 시간(초). 포효와 함께 시작
    [SerializeField] private Vector2 introDebrisRange = new Vector2(2f, 6f);    // 머리에서 이 거리 사이(칸)에 떨어짐. 머리를 덮지 않게 최소 거리
    [SerializeField] private float introDebrisWarn = 0.3f;                      // 예고 그림자 시간(초)
    [SerializeField] private float introDebrisStay = 2f;                        // 남아 있는 시간(초). 컷씬이 끝나도 잠깐 장애물로 남음
    private bool introDone;

    [Header("타이밍 (초)")]
    [SerializeField] private float startDelay = 1.5f;
    [SerializeField] private float emergeTime = 0.9f;
    [SerializeField] private float holdBeforeAttack = 0.3f;
    [SerializeField] private int attacksPerAppearance = 1;
    [SerializeField, Range(0f, 1f)] private float fanAttackChance = 0.5f;
    [SerializeField] private float attackGap = 0.8f;
    [SerializeField] private float holdAfterAttack = 1.2f;
    [SerializeField] private float retractTime = 0.8f;
    [SerializeField] private float hiddenTime = 1.6f;

    [Header("크기 (1 = 원래 크기)")]
    [Min(0.1f)][SerializeField] private float bodyScale = 1f;
    [Min(0.1f)][SerializeField] private float holeScale = 1f;

    [Header("위치 (그림 크기 기준 기본값, 어긋나면 조절)")]
    [SerializeField] private float extendedOffset = 3.1f;     // 완전히 나왔을 때 몸이 몸 시작 위치에서 떨어진 거리
    [SerializeField] private float retractedOffset = -3.0f;   // 완전히 숨었을 때 (벽 안)
    [SerializeField] private float bossYOffset = -0.44f;      // 보스 그림을 그림 면 안에서 옆(몸 기준 위아래)으로 옮김
    [SerializeField] private float tailYOffset = 0.19f;
    [SerializeField] private float bossSideOffset = 0f;       // 구멍 방향(방 안쪽 +)으로 미세 이동
    [SerializeField] private float tailSideOffset = 0f;

    [Header("2페이즈 (보석이 이 비율 이하로 남으면 진입)")]
    [Range(0.1f, 0.9f)][SerializeField] private float phase2Ratio = 0.5f;
    [SerializeField] private AudioClip phase2Clip;
    private IntestineBugSpawner bugSpawner;
    public bool InPhase2 { get; private set; }

    [Header("페이즈 전환 어지러움 (1→2, 2→3페이즈에서 머리가 어지러워했다가 정신을 차림. 그림은 보스 머리의 IntestineBeamAttack에 넣음)")]
    [SerializeField] private bool dizzyOnPhaseChange = true;
    [Tooltip("어지러워하는 시간(초). 반복 그림은 한 바퀴(18장 ÷ 12fps = 1.5초) 단위로 끝까지 재생되므로 실제로는 1.5초 단위로 올림. 그 뒤 정신 차리는 동작(약 1.2초)")]
    [SerializeField] private float dizzyTime = 3f;
    [Tooltip("1→2페이즈: 정신을 차린 뒤 구멍으로 들어가기 전까지 기다리는 시간(초)")]
    [SerializeField] private float holdAfterDizzy = 0.4f;

    [Header("3페이즈 (꼬리 보석을 전부 부수면 진입: 머리만 나오고, 머리를 때려 체력을 깎음)")]
    [Tooltip("3페이즈 머리 체력 (심장보스 체력바로 보여 줌)")]
    [Min(1)][SerializeField] private int phase3Health = 300;
    [Tooltip("3페이즈에 들어갈 때 소리 (AudioLoader 목록 이름)")]
    [SerializeField] private string phase3Sfx = "BossPhase2";
    [Tooltip("머리가 나와 있는 시간(초). 이 동안 용암 장판과 잔해가 쏟아짐")]
    [SerializeField] private float phase3HoldTime = 6f;
    [SerializeField] private float phase3HiddenTime = 1f;
    [Tooltip("한 번에 용암이 나오는 구멍 수 (머리가 나온 구멍은 빼고 무작위)")]
    [SerializeField] private int phase3LavaCount = 2;
    [Tooltip("구멍 하나에서 나오는 용암 장판의 폭 (벽을 따라). 길이는 구멍에서 반대편 벽까지 끝까지")]
    [SerializeField] private float phase3LavaWidth = 4f;
    [Tooltip("용암이 다 퍼진 뒤 남아 있는 시간(초)")]
    [SerializeField] private float phase3LavaStay = 2.5f;
    [Tooltip("잔해가 떨어지는 동안 계속 화면이 흔들리는 세기 (초당)")]
    [SerializeField] private float phase3Rumble = 0.6f;
    [SerializeField] private float phase3DebrisInterval = 1.2f;   // 잔해 한 무리가 떨어지는 간격(초)
    [SerializeField] private int phase3DebrisPerWave = 3;         // 한 무리에 떨어지는 잔해 수 (방 여기저기)
    [SerializeField] private float phase3DebrisSize = 1.6f;
    [SerializeField] private float phase3DebrisWarn = 1f;
    [SerializeField] private float phase3DebrisStay = 4f;
    [SerializeField] private int phase3DebrisDamage = 1;
    [Tooltip("켜면 3페이즈에서 머리가 나와 있는 동안 가끔 빔/부채꼴 공격 모션을 함 (그림만, 실제 공격 없음)")]
    [SerializeField] private bool phase3Motions = true;
    [Tooltip("모션 사이 대기 시간(초) 범위. 나온 직후에도 이만큼 기다린 뒤 시작")]
    [SerializeField] private Vector2 phase3MotionDelay = new Vector2(0.8f, 2.2f);
    [Tooltip("모션을 할 때 부채꼴 모션을 고를 확률 (나머지는 빔 모션)")]
    [SerializeField, Range(0f, 1f)] private float phase3FanMotionChance = 0.5f;
    public bool InPhase3 { get; private set; }
    private readonly List<IntestineSludgeZone> lavaZones = new List<IntestineSludgeZone>();

    [Header("사망 연출")]
    [Tooltip("잔해 연출을 안 할 때(끄거나 1, 2페이즈) 구멍으로 들어가는 시간(초)")]
    [SerializeField] private float deathDuration = 2.2f;
    [Tooltip("켜면 3페이즈에서 죽을 때 머리가 몸부림치다가 천장 잔해에 깔려 사라짐 (머리가 숨어 있으면 구멍에서 나온 뒤). 끄거나 1, 2페이즈면 예전처럼 구멍으로 들어감")]
    [SerializeField] private bool crushOnDeath = true;
    [Tooltip("머리가 몸부림치며 반짝이는 시간(초). 이 동안 머리 주위로 작은 잔해가 떨어짐")]
    [SerializeField] private float deathStruggleTime = 1.4f;
    [SerializeField] private float deathShake = 0.15f;          // 몸부림 흔들림 폭(칸)
    [SerializeField] private int deathDebrisCount = 5;          // 몸부림 동안 머리 주위에 떨어지는 작은 잔해 수
    [SerializeField] private float deathDebrisRadius = 2.5f;    // 작은 잔해가 떨어지는 범위 (머리에서 칸)
    [Tooltip("마지막에 머리를 덮치는 큰 잔해 지름. 머리가 가려질 만큼 크게")]
    [SerializeField] private float deathFinalDebrisSize = 3.5f;
    [SerializeField] private float deathDebrisWarn = 0.5f;      // 잔해 예고 그림자 시간(초)
    [Tooltip("큰 잔해에 맞은 뒤 눌리며 투명해져 사라지는 시간(초)")]
    [SerializeField] private float deathFadeTime = 0.6f;
    [Tooltip("잔해가 남아 있는 시간(초). 잔해가 가라앉으면 연출이 끝나고 카메라가 플레이어에게 돌아감")]
    [SerializeField] private float deathDebrisStay = 1.5f;
    [Tooltip("죽을 때 보스를 확대하는 정도 (0.3 = 화면이 30% 좁아짐). 0이면 확대 없이 비추기만")]
    [SerializeField, Range(0f, 0.8f)] private float deathCloseUp = 0.3f;
    [SerializeField] private float deathZoomTime = 0.6f;        // 확대/원래대로 돌아가는 시간(초)

    [Header("연출 (흙 튀김 + 화면 떨림 + 흙가루. 비우면 자동으로 붙음)")]
    [SerializeField] private IntestineBossEffects effects;

    [Header("소리 - AudioLoader 목록의 이름 (비우면 그 소리 없음)")]
    [Tooltip("머리와 꼬리가 구멍에서 나올 때")]
    [SerializeField] private string emergeSfx = "BossEmerge";
    [Tooltip("구멍으로 들어갈 때 (죽을 때 들어가는 연출에도 씀)")]
    [SerializeField] private string retractSfx = "BossRetract";
    [Tooltip("2페이즈에 들어갈 때")]
    [SerializeField] private string phase2Sfx = "BossPhase2";
    [Tooltip("1 = 원래 크기. 1보다 크면 같은 소리를 겹쳐 더 크게")]
    [SerializeField, Range(0f, 2f)] private float sfxVolume = 0.8f;
    [Tooltip("소리 음높이 (1 = 원래). 낮추면 더 묵직하고 거대하게 들림")]
    [SerializeField, Range(0.5f, 2f)] private float sfxPitch = 1f;

    [Header("소리 - 예비 (위 이름을 목록에서 못 찾을 때만 씀)")]
    [SerializeField] private AudioClip emergeClip;
    [SerializeField] private AudioClip retractClip;

    [Header("오물 바다 (빔 공격 중 반대편 절반이 데미지 구역이 됨)")]
    [SerializeField] private bool useSludgeZone = true;
    [SerializeField] private IntestineSludgeZone sludgeZone;
    [Tooltip("켜면 반대편 절반 + 보스 머리와 가장 가까운 옆 구멍에서도 마그마가 나와 맵의 3/4를 덮음 (보스에게서 가장 먼 1/4만 안전)")]
    [SerializeField] private bool extraQuarterZone = true;
    [Tooltip("켜면 3/4 덮기는 2페이즈부터만 (1페이즈는 예전처럼 반대편 절반만). 끄면 처음부터 3/4")]
    [SerializeField] private bool quarterZoneOnlyInPhase2 = true;
    [Tooltip("두 마그마 구역이 맞닿는 곳을 이만큼 겹쳐서 틈이 안 생기게 함(유닛)")]
    [SerializeField] private float quarterOverlap = 0.6f;
    private IntestineSludgeZone sludgeZone2;   // 1/4 구역용 (코드로 자동 생성, 설정은 sludgeZone에서 복사)

    [Header("빔을 쏘는 벽")]
    [Tooltip("켜면 빔은 위쪽(안쪽)/아래쪽(카메라 쪽) 벽 구멍에서만 쏨 (세로로 긴 방). 끄면 예전처럼 좌우 벽에서만")]
    [SerializeField] private bool beamFromEndWalls = true;

    [Header("꼬리 배치 규칙")]
    [SerializeField] private bool blockTailOnBossSide = true;

    // EnemyHealth가 이 시간 뒤 보스를 지움. 연출(잔해가 가라앉고 카메라가 돌아감)이 다 끝난 뒤 (지워지면 방 클리어가 남은 잔해를 치움)
    public float DeathDuration => (crushOnDeath && InPhase3
        ? emergeTime + deathStruggleTime + deathDebrisWarn + deathFadeTime + deathDebrisStay + 0.6f
        : deathDuration) + deathZoomTime * 2f + 0.4f;
    public IReadOnlyList<BossHole> Holes => holes;
    public bool IsDying => dying;

    // 이 구멍(또는 같은 자리의 구멍)에서 지금 보스 머리나 꼬리가 나와 있는가 (벌레 소환이 피함)
    public bool IsHoleInUse(BossHole h)
    {
        if (h == null) return false;
        bool bossOut = boss != null && boss.gameObject.activeInHierarchy && curBossHole != null;
        bool tailOut = tail != null && tail.gameObject.activeInHierarchy && curTailHole != null;
        return (bossOut && (h == curBossHole || SamePlace(h, curBossHole))) ||
               (tailOut && (h == curTailHole || SamePlace(h, curTailHole)));
    }

    // ---- 방 정보 (방이 통째로 옮겨져도 맞도록 보스 위치 기준으로 저장) ----
    private Rect roomRel;            // 보스 위치 기준 방 안쪽 (바닥 x, z)
    private float floorRel, wallTopRel;
    private bool roomReady;
    public Rect Room { get { EnsureRoom(); Vector2 p = Gut3D.G(transform.position); return new Rect(roomRel.position + p, roomRel.size); } }
    public float BodyY => transform.position.y;                             // 보스/꼬리/벌레가 서는 높이
    public float FloorY { get { EnsureRoom(); return transform.position.y + floorRel + floorHeightOffset; } }   // 바닥 표면 높이
    public float WallTopY { get { EnsureRoom(); return transform.position.y + wallTopRel; } }
    private float ZStretch => Gut3D.ZStretch(visualTilt);

    private EnemyHealth health;
    private IntestineBeamAttack bossAttack;
    private SpriteRenderer bossSr;
    private BossHole lastBossHole, lastTailHole;
    private bool dying;
    private Coroutine loop;
    private SpriteMask bossCut, tailCut;          // 보스/꼬리가 나온 구멍의 입구 선 너머를 가리는 마스크
    private BossHole curBossHole, curTailHole;
    private BoxCollider headBox;      // 자동으로 붙인 보스 머리 콜라이더 (공이 튕김)
    private Vector3 bossVisualBase, tailVisualBase;   // Visual의 원래 위치 (프리팹에서 올려 둔 높이)

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        health.Invulnerable = true;   // 이 보스는 보석으로만 죽음

        if (effects == null) effects = GetComponent<IntestineBossEffects>();
        if (effects == null) effects = gameObject.AddComponent<IntestineBossEffects>();
        bugSpawner = GetComponent<IntestineBugSpawner>();
        if (useSludgeZone && sludgeZone == null) sludgeZone = GetComponent<IntestineSludgeZone>();
        if (useSludgeZone && sludgeZone == null) sludgeZone = gameObject.AddComponent<IntestineSludgeZone>();
        if (useSludgeZone && sludgeZone != null)
        {
            sludgeZone2 = gameObject.AddComponent<IntestineSludgeZone>();
            sludgeZone2.CopySettingsFrom(sludgeZone);
        }

        if ((boss != null && !boss.gameObject.scene.IsValid()) || (tail != null && !tail.gameObject.scene.IsValid()))
        {
            Debug.LogError("[IntestineBossDirector] Boss/Tail 칸이 Project의 프리팹 원본을 가리키고 있습니다! Director 프리팹을 열어 Hierarchy의 자식(IntestineBoss, IntestineTail)을 끌어다 넣으세요.", this);
            return;
        }

        EnsureRoom();

        if (boss != null)
        {
            bossAttack = boss.GetComponentInChildren<IntestineBeamAttack>(true);
            bossSr = EnemyHitFlash.FindBodySprite(boss.gameObject);
            if (bossSr != null) bossVisualBase = bossSr.transform.localPosition;
            EnsureHeadCollider();
            if (boss.GetComponent<IntestineHeadFlash>() == null) boss.gameObject.AddComponent<IntestineHeadFlash>();   // 공에 맞으면 하얗게 반짝임
            if (bossAttack != null)
            {
                bossAttack.AutoAttack = false;
                bossAttack.SetRoomBounds(Room);
            }
            boss.gameObject.SetActive(false);
        }
        if (tail != null)
        {
            if (tail.Body != null) tailVisualBase = tail.Body.transform.localPosition;
            tail.AllGemsBroken += OnAllGemsBroken;
            tail.GemsChanged += OnGemsChanged;
            tail.gameObject.SetActive(false);
        }
        BuildHoles();
        if (holes != null)
            foreach (BossHole h in holes) if (h != null) h.PlaceModel(FloorY);   // 3D 굴 모델을 바닥에 세움
        BuildMask();
        if (holes == null || holes.Length < 2)
            Debug.LogWarning("[IntestineBossDirector] 구멍이 2개 이상 필요합니다 (보스 1 + 꼬리 1).", this);
    }

    // ---------------- 방 계산 ----------------
    private void EnsureRoom()
    {
        if (roomReady) return;
        roomReady = ComputeRoom(out Rect worldRoom, out float floorY, out float wallTop);
        Vector2 p = Gut3D.G(transform.position);
        if (!roomReady)
        {
            worldRoom = new Rect(p - roomInnerSize * 0.5f, roomInnerSize);
            floorY = transform.position.y - 1f;
            wallTop = transform.position.y + 1.5f;
            roomReady = true;
            if (Application.isPlaying)
                Debug.LogWarning("[IntestineBossDirector] 보스룸 벽('Wall')을 찾지 못해 Room Inner Size를 씁니다. Wall Root 칸에 벽 부모를 넣어 주세요.", this);
        }
        roomRel = new Rect(worldRoom.position - p, worldRoom.size);
        floorRel = floorY - transform.position.y;
        wallTopRel = wallTop - transform.position.y;
        if (!Application.isPlaying) roomReady = false;   // 에디터(기즈모)에서는 매번 다시 계산
    }

    private bool ComputeRoom(out Rect room, out float floorY, out float wallTop)
    {
        room = default; floorY = 0f; wallTop = 0f;
        Transform w = wallRoot != null ? wallRoot : FindWallRoot();
        if (w == null) return false;

        bool has = false; Bounds b = default; float thick = float.MaxValue;
        foreach (Renderer r in w.GetComponentsInChildren<Renderer>())
        {
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            float t = Mathf.Min(r.bounds.size.x, r.bounds.size.z);
            if (t > 0.01f) thick = Mathf.Min(thick, t);
        }
        if (!has || thick == float.MaxValue) return false;
        room = Rect.MinMaxRect(b.min.x + thick, b.min.z + thick, b.max.x - thick, b.max.z - thick);
        floorY = b.min.y;
        wallTop = b.max.y;
        return room.width > 1f && room.height > 1f;
    }

    private Transform FindWallRoot()
    {
        for (Transform t = transform.parent; t != null; t = t.parent)
        {
            Transform c = t.Find("Wall");
            if (c != null) return c;
        }
        // 씬에서 이 보스를 둘러싼 'Wall' 찾기
        Vector3 me = transform.position;
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.name != "Wall") continue;
            bool has = false; Bounds b = default;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
            if (has && me.x > b.min.x && me.x < b.max.x && me.z > b.min.z && me.z < b.max.z) return t;
        }
        return null;
    }

    // ---------------- 구멍 ----------------
    private void BuildHoles()
    {
        if ((holes != null && holes.Length > 0) || holePrefab == null) return;
        var list = new List<BossHole>();
        Rect r = Room;
        Vector2 c = r.center, h = r.size * 0.5f;
        if (sideHoleRatios != null)
            foreach (float k in sideHoleRatios)
            {
                float z = c.y + Mathf.Clamp(k, -1f, 1f) * h.y;
                list.Add(MakeHole(new Vector2(r.xMin, z), Vector2.right));   // 왼쪽 벽: 오른쪽으로 나옴
                list.Add(MakeHole(new Vector2(r.xMax, z), Vector2.left));    // 오른쪽 벽: 왼쪽으로 나옴
            }
        if (endHoleRatios != null)
            foreach (float k in endHoleRatios)
            {
                float x = c.x + Mathf.Clamp(k, -1f, 1f) * h.x;
                list.Add(MakeHole(new Vector2(x, r.yMax), Vector2.down));    // 안쪽(위) 벽: 카메라 쪽으로 나옴
                list.Add(MakeHole(new Vector2(x, r.yMin), Vector2.up));      // 카메라 쪽(아래) 벽: 안쪽으로 나옴
            }
        holes = list.ToArray();
    }

    private BossHole MakeHole(Vector2 groundPos, Vector2 inward)
    {
        BossHole h = Instantiate(holePrefab, Gut3D.W(groundPos, BodyY + holeLift), Quaternion.identity, transform);
        h.transform.localScale = holePrefab.transform.localScale * holeScale;
        h.Configure(inward);
        return h;
    }

    // ---------------- 마스크 ----------------
    private void BuildMask()
    {
        if (!useMask) return;
        bossCut = MakeCut(name + "_BossCut");
        tailCut = MakeCut(name + "_TailCut");
    }

    private SpriteMask MakeCut(string n)
    {
        GameObject go = new GameObject(n);
        SpriteMask m = go.AddComponent<SpriteMask>();
        m.sprite = maskSprite != null ? maskSprite : WhiteSprite();
        // 확인용: 가리는 영역을 반투명 빨간색으로 표시
        GameObject dbg = new GameObject("MaskAreaDebug");
        dbg.transform.SetParent(go.transform, false);
        SpriteRenderer dsr = dbg.AddComponent<SpriteRenderer>();
        dsr.sprite = m.sprite;
        dsr.color = new Color(1f, 0f, 0f, 0.25f);
        dsr.sortingOrder = 50;
        dbg.SetActive(false);
        go.SetActive(false);
        return m;
    }

    private static Sprite whiteSprite;
    private static Sprite WhiteSprite()
    {
        if (whiteSprite != null) return whiteSprite;
        var tex = new Texture2D(4, 4); var px = new Color[16];
        for (int i = 0; i < 16; i++) px[i] = Color.white;
        tex.SetPixels(px); tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        return whiteSprite;
    }

    private void LateUpdate()
    {
        PlaceCut(bossCut, curBossHole);
        PlaceCut(tailCut, curTailHole);
        // 마스크마다 자를 대상을 그리기 순서 범위로 제한: 머리 마스크 → 머리(+반짝임)만, 꼬리 마스크 → 꼬리와 보석만
        if (bossSr != null) LimitCut(bossCut, bossSr.sortingLayerID, bossSr.sortingOrder, bossSr.sortingOrder + 2);
        if (tail != null && tail.Body != null)
            LimitCut(tailCut, tail.Body.sortingLayerID, tail.Body.sortingOrder, tail.Body.sortingOrder + Mathf.Max(3, bossOrderBoost - 3));
        // 다른 곳에서 바뀌어도 항상 '마스크 바깥만 보이게' 유지
        if (bossCut != null)
        {
            if (bossSr != null) bossSr.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
            if (tail != null && tail.Body != null) tail.Body.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
        }
    }

    // 마스크가 [from, to] 그리기 순서의 그림만 자르게 함 (같은 정렬 레이어 안에서)
    private static void LimitCut(SpriteMask m, int layerId, int from, int to)
    {
        if (m == null) return;
        m.isCustomRangeActive = true;
        m.backSortingLayerID = layerId; m.backSortingOrder = from - 1;   // 뒤쪽 경계는 포함 안 됨
        m.frontSortingLayerID = layerId; m.frontSortingOrder = to;
    }

    // 구멍 h의 입구 선(굴이 있으면 굴 입구, 없으면 벽 윗선)에서 벽 쪽 화면 전체를 덮는 사각형.
    // 몸은 이 마스크 '바깥'만 보이므로(Visible Outside Mask), 입구에서 나오는 것처럼 보임
    private void PlaceCut(SpriteMask m, BossHole h)
    {
        if (m == null) return;
        if (h == null) { if (m.gameObject.activeSelf) m.gameObject.SetActive(false); return; }
        Camera cam = Camera.main;
        if (cam == null) return;
        if (!m.gameObject.activeSelf) m.gameObject.SetActive(true);
        Transform dbg = m.transform.Find("MaskAreaDebug");
        if (dbg != null && dbg.gameObject.activeSelf != showMaskArea) dbg.gameObject.SetActive(showMaskArea);

        float dist = (h.HasModel ? h.MouthDistance : 0f) + burrowMaskAdjust;
        // 굴: 바닥이 아니라 굴 입구 높이에 선을 맞춤 → 화면에서 굴 입구 윗부분을 따라 잘림
        // (위쪽 벽 굴은 입구 구멍 안까지 몸이 보이고, 아래쪽 벽 굴은 굴 둔덕이 몸을 가림)
        float y = h.HasModel ? h.ModelFloorY + h.ModelHeight * burrowMaskHeight : WallTopY;
        Vector2 dir = h.Direction;
        Vector2 g = Gut3D.G(h.transform.position) + dir * dist;      // 입구 선 위의 한 점 (바닥 좌표)
        Vector3 p = Gut3D.W(g, y);
        Vector3 right = cam.transform.right, up = cam.transform.up;
        Plane plane = new Plane(-cam.transform.forward, p);
        Vector2 Screen2(Vector3 q)
        {
            Ray ray = cam.ScreenPointToRay(cam.WorldToScreenPoint(q));
            Vector3 w = plane.Raycast(ray, out float d) ? ray.GetPoint(d) : q;
            return new Vector2(Vector3.Dot(w - p, right), Vector3.Dot(w - p, up));
        }
        Vector2 side = new Vector2(-dir.y, dir.x);                      // 입구 선 방향
        Vector2 A = Screen2(Gut3D.W(g + side, y)), B = Screen2(Gut3D.W(g - side, y));
        Vector2 toWall = Screen2(Gut3D.W(g - dir, y));                 // 화면에서 벽 쪽
        Vector2 line = (A - B).sqrMagnitude > 1e-6f ? (A - B).normalized : Vector2.right;
        Vector2 n = new Vector2(-line.y, line.x);
        if (Vector2.Dot(toWall, n) < 0f) n = -n;

        const float size = 80f;   // 화면을 넉넉히 덮는 크기
        float ang = Mathf.Atan2(line.y, line.x) * Mathf.Rad2Deg;
        m.transform.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, ang);
        Vector2 c2 = n * (size * 0.5f);
        m.transform.position = p + right * c2.x + up * c2.y;
        Vector2 sz = m.sprite.bounds.size;
        Vector3 scale = new Vector3(size / sz.x, size / sz.y, 1f);

        // 마스크를 카메라 바로 앞으로 당김 (화면에서 덮는 모양은 그대로).
        // 벽/굴 뒤에 있으면 그 부분은 마스크가 그려지지 않아(깊이 테스트) 몸이 잘리지 않기 때문
        Vector3 camPos = cam.transform.position, fwd = cam.transform.forward;
        Vector3 pos = m.transform.position;
        float depth = Vector3.Dot(pos - camPos, fwd);
        float target = cam.nearClipPlane + 0.3f;
        if (depth > target)
        {
            if (cam.orthographic) pos -= fwd * (depth - target);
            else { float k = target / depth; pos = camPos + (pos - camPos) * k; scale *= k; }
        }
        m.transform.position = pos;
        m.transform.localScale = scale;
    }

    private void OnDestroy()
    {
        if (bossCut != null) Destroy(bossCut.gameObject);
        if (tailCut != null) Destroy(tailCut.gameObject);
        if (deathFocus) CameraFollowing.ReleaseFocus();   // 죽는 연출 도중 지워져도 카메라가 플레이어에게 돌아감
        if (zoomK > 0f) SetDeathZoom(0f);
    }

    // ---------------- 보스 머리 콜라이더 ----------------
    // 보스 머리에 (트리거가 아닌) 3D 콜라이더가 없으면 자동으로 붙여서, 공이 통과하지 않고 튕기게 함
    private void EnsureHeadCollider()
    {
        if (bossSr == null) return;
        foreach (Collider c in boss.GetComponentsInChildren<Collider>(true))
            if (!c.isTrigger) return;   // 이미 직접 붙인 콜라이더가 있으면 그대로 씀
        headBox = boss.gameObject.AddComponent<BoxCollider>();
        if (boss.GetComponent<Rigidbody>() == null)
        {
            var rb = boss.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }

    // 머리 콜라이더를 지금 몸 방향과 화면에 보이는 위치(바로 아래 바닥)에 맞춤
    private void FitHeadCollider(BossHole hole)
    {
        if (headBox == null || bossSr == null || bossSr.sprite == null) return;
        Vector3 vs = bossSr.transform.localScale;
        Vector2 sz = new Vector2(bossSr.sprite.bounds.size.x * Mathf.Abs(vs.x), bossSr.sprite.bounds.size.y * Mathf.Abs(vs.y)) * 0.8f;
        bool side = IsSideWall(hole);
        headBox.size = side ? new Vector3(sz.x, 4f, sz.y * ZStretch) : new Vector3(sz.y, 4f, sz.x * ZStretch);
        Vector3 g = Gut3D.OnPlaneUnder(bossSr.bounds.center, BodyY);
        Vector3 local = boss.InverseTransformPoint(g);
        headBox.center = new Vector3(local.x, 0f, local.z);
    }

    private void OnDrawGizmosSelected()
    {
        // 씬 화면에서 방 바닥 영역(하늘색)과 구멍 위치(초록)를 미리 확인하는 용도
        Rect r = Room;
        float y = BodyY;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(new Vector3(r.center.x, y, r.center.y), new Vector3(r.width, 0.05f, r.height));
        Gizmos.color = Color.green;
        Vector2 c = r.center, h = r.size * 0.5f;
        if (sideHoleRatios != null)
            foreach (float k in sideHoleRatios)
            {
                float z = c.y + Mathf.Clamp(k, -1f, 1f) * h.y;
                Gizmos.DrawWireSphere(new Vector3(r.xMin, y, z), 0.4f);
                Gizmos.DrawWireSphere(new Vector3(r.xMax, y, z), 0.4f);
            }
        if (endHoleRatios != null)
            foreach (float k in endHoleRatios)
            {
                float x = c.x + Mathf.Clamp(k, -1f, 1f) * h.x;
                Gizmos.DrawWireSphere(new Vector3(x, y, r.yMax), 0.4f);
                Gizmos.DrawWireSphere(new Vector3(x, y, r.yMin), 0.4f);
            }
    }

    private void OnEnable()
    {
        if (!dying && loop == null) loop = StartCoroutine(InPhase3 ? Phase3Loop(false) : Loop());
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
    }

    // 화면을 그리기 직전, 이번 프레임의 최종 카메라 위치로 굴 마스크를 다시 맞춤.
    // (마스크는 카메라 바로 앞에 붙어 있어서, 카메라가 한 프레임만 늦게 반영돼도 크게 어긋나 깜빡임)
    private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
    {
        if (cam != Camera.main) return;
        PlaceCut(bossCut, curBossHole);
        PlaceCut(tailCut, curTailHole);
    }

    // 잠들었다 깨어나는 경우에 대비해, 꺼질 때 반복을 끊음 (죽는 연출은 따로 돌아감)
    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        if (sludgeZone != null) sludgeZone.HideNow();
        if (sludgeZone2 != null) sludgeZone2.HideNow();
        foreach (IntestineSludgeZone z in lavaZones) z.HideNow();
        if (dizzyLocked) SetDizzyLock(false);   // 어지러움 도중에 꺼져도 무적이 남지 않게
        if (dying) return;
        if (loop != null) { StopCoroutine(loop); loop = null; }
        if (boss != null) boss.gameObject.SetActive(false);
        if (tail != null) tail.gameObject.SetActive(false);
    }

    // ---------------- 반복: 구멍 고르기 -> 나오기 -> 공격 -> 들어가기 ----------------
    private bool lastFan; private int sameCount;

    // resume = 어지러움 등으로 끊겼다가 이어갈 때 (처음 대기 없이 바로 다음 등장)
    private IEnumerator Loop(bool resume = false)
    {
        BossWakeCutscene introCut = playIntroCutscene && !introDone ? GetComponent<BossWakeCutscene>() : null;
        if (introCut != null && !introCut.PlayCutscene) introCut = null;
        if (introCut == null) introDone = true;
        if (!resume) yield return new WaitForSeconds(introDone ? startDelay : introStartDelay);

        while (!dying)
        {
            if (holes == null || holes.Length < 2 || boss == null || tail == null || bossAttack == null) yield break;

            bool useFan = false;
            if (bossAttack.HasFanAttack)
            {
                useFan = Random.value < fanAttackChance;
                if (fanAttackChance > 0f && fanAttackChance < 1f && sameCount >= 2) useFan = !lastFan;
            }
            sameCount = (useFan == lastFan) ? sameCount + 1 : 1; lastFan = useFan;

            BossHole bossHole = PickHole(h => useFan || (beamFromEndWalls ? !IsSideWall(h) : IsSideWall(h)), lastBossHole);
            if (bossHole == null)
            {
                bossHole = PickHole(h => true, lastBossHole);
                if (bossAttack.HasFanAttack) useFan = true;
            }
            // 등장 컷씬: 첫 등장은 정해진 구멍(기본 오른쪽 벽 위쪽)에서. 옆벽이라 빔 대신 부채꼴 공격으로 이어짐
            bool doIntro = !introDone;
            if (doIntro)
            {
                BossHole ih = FindIntroHole();
                if (ih != null) { bossHole = ih; if (bossAttack.HasFanAttack) useFan = true; }
            }
            BossHole tailHole = PickHole(h => h != bossHole && !SamePlace(h, bossHole) && TailAllowed(bossHole, h), lastTailHole);
            if (tailHole == null) tailHole = PickHole(h => h != bossHole && !SamePlace(h, bossHole), lastTailHole);
            lastBossHole = bossHole; lastTailHole = tailHole;

            PrepareBody(boss, bossHole, bossYOffset);
            PrepareBody(tail.transform, tailHole, tailYOffset);
            FitHeadCollider(bossHole);

            bossSr.sortingOrder = bossHole.BodyOrder + bossOrderBoost;
            curBossHole = bossHole; curTailHole = tailHole;
            SpriteMaskInteraction mi = bossCut != null ? SpriteMaskInteraction.VisibleOutsideMask : SpriteMaskInteraction.None;
            bossSr.maskInteraction = mi;
            tail.Setup(tailHole.FacingRight, mi, tailHole.BodyOrder);
            bossAttack.LockFacing(bossHole.FacingRight, bossHole.BodyRotation);

            // ① 컷씬: 레터박스 + 카메라가 머리가 나올 구멍을 비춤
            if (doIntro && introCut != null)
            {
                introCut.SetFocus(Gut3D.W(Gut3D.G(bossHole.transform.position) + bossHole.Direction * introFocusDistance, BodyY));   // 구멍 앞 고정
                yield return introCut.Intro();
            }

            float et = doIntro ? Mathf.Max(emergeTime, introEmergeTime) : emergeTime;
            Play(emergeSfx, emergeClip);
            if (effects != null) effects.Play(et, bodyScale, bossHole, tailHole);
            yield return Move(bossHole, tailHole, 0f, 1f, et);   // 카메라는 구멍 앞에 고정된 채 머리가 나옴

            // ② 컷씬: 포효 → 레터박스가 빠지며 카메라가 플레이어에게
            if (doIntro)
            {
                if (introCut != null)
                {
                    // 포효 소리가 나는 순간 입을 크게 벌리고 분사 동작이 시작되도록 빔 모션(그림만)을 맞춰 재생
                    bool motion = introRoarBeamMotion && bossAttack.HasBeamMotion;
                    float lead = motion ? bossAttack.BeamWindupTime - introCut.RoarDelay : 0f;   // + = 포효 단계보다 먼저 준비 동작 시작
                    Coroutine roarMotion = null;
                    if (motion)
                    {
                        roarMotion = StartCoroutine(IntroRoarMotion(Mathf.Max(0f, -lead), introCut.RoarTime));
                        if (lead > 0f) yield return new WaitForSeconds(lead);
                    }
                    if (introDebrisCount > 0) StartCoroutine(IntroDebris(introCut.RoarDelay));
                    yield return introCut.Roar(null);
                    introCut.Outro(this);
                    // 마무리 동작이 끝날 때까지 기다림 (모션 도중에 첫 공격을 부르면 공격이 건너뛰어짐)
                    while (introMotionPlaying) yield return null;
                }
                introDone = true;
            }
            tail.SetExposed(true);

            yield return new WaitForSeconds(holdBeforeAttack);
            for (int i = 0; i < Mathf.Max(1, attacksPerAppearance) && !dying; i++)
            {
                bossAttack.SetRoomBounds(Room);
                bool zoneOn = !useFan && sludgeZone != null;
                bool quarterOn = zoneOn && extraQuarterZone && sludgeZone2 != null && (!quarterZoneOnlyInPhase2 || InPhase2);   // 1페이즈: 1/2, 2페이즈: 3/4
                if (zoneOn)
                {
                    sludgeZone.SurfaceY = FloorY + 0.03f;
                    if (sludgeZone2 != null) sludgeZone2.SurfaceY = FloorY + 0.03f;
                    Vector2 rc = Room.center;
                    bool side = IsSideWall(bossHole);
                    bool bossFar = bossHole.transform.position.z >= rc.y;
                    bool bossRight = bossHole.transform.position.x >= rc.x;
                    Rect half = side ? SludgeRect(bossHole) : SludgeRectVertical(bossHole);
                    Rect quarter = BossQuarter(bossHole);
                    Vector3[] outline = quarterOn ? LOutline(SafeQuarter(bossHole, side)) : null;
                    int layer = bossHole.SortingLayerId;

                    // ① 경고: 3/4 전체를 한 번에 (테두리는 L자 하나, 1/4 구역은 줄무늬만)
                    if (quarterOn)
                    {
                        if (side) StartCoroutine(sludgeZone2.Warn(quarter, layer, bossRight, true, null, false));   // 세로 모드: 왼쪽 변이 가운데 선인지
                        else StartCoroutine(sludgeZone2.Warn(quarter, layer, bossFar, false, null, false));
                    }
                    if (side) yield return sludgeZone.Warn(half, layer, !bossFar, false, outline);
                    else yield return sludgeZone.Warn(half, layer, !bossRight, true, outline);
                    if (dying) break;

                    // ② 마그마: 두 곳에서 동시에. 맞닿는 곳은 살짝 겹치고 선을 안 그림
                    if (quarterOn)
                    {
                        Rect qMesh = QuarterMeshRect(quarter, side, bossRight, bossFar);
                        sludgeZone.SuppressEdgesIn(Expand(quarter, 0.5f));
                        sludgeZone2.SuppressEdgesIn(Expand(half, 0.5f));
                        if (side) StartCoroutine(sludgeZone2.Activate(bossFar, QuarterOriginX(bossHole, quarter), qMesh));
                        else StartCoroutine(sludgeZone2.Activate(bossRight, QuarterOriginZ(bossHole, quarter), qMesh));
                    }
                    else sludgeZone.SuppressEdgesIn(new Rect());

                    if (side)
                    {
                        // 좌우 벽 빔: 방을 가로로 나눈 반대쪽 절반, 보스 쪽 벽에서 옆으로 퍼짐
                        bool fromRight = bossHole.transform.position.x > rc.x;
                        yield return sludgeZone.Activate(fromRight, SludgeOriginZ(bossHole));
                    }
                    else
                    {
                        // 위/아래 벽 빔: 방을 세로로 나눈 반대쪽 절반, 보스 쪽 벽에서 앞뒤로 퍼짐
                        bool fromFar = bossHole.transform.position.z >= rc.y;
                        yield return sludgeZone.Activate(fromFar, SludgeOriginX(bossHole));
                    }
                }
                if (useFan) bossAttack.StartFanAttack(); else bossAttack.StartAttack();
                yield return null;
                float guard = 0f;
                while (bossAttack.IsAttacking && guard < 20f) { guard += Time.deltaTime; yield return null; }
                if (zoneOn)
                {
                    if (quarterOn) StartCoroutine(sludgeZone2.Deactivate());
                    yield return sludgeZone.Deactivate();
                }
                if (i < attacksPerAppearance - 1) yield return new WaitForSeconds(attackGap);
            }
            yield return new WaitForSeconds(holdAfterAttack);

            yield return RetractBoth(bossHole, tailHole);

            yield return new WaitForSeconds(hiddenTime);
        }
    }

    // 등장 컷씬 포효: delay초 뒤 빔 모션(준비 → 분사 sprayTime초 → 마무리)
    private bool introMotionPlaying;
    private IEnumerator IntroRoarMotion(float delay, float sprayTime)
    {
        introMotionPlaying = true;
        if (delay > 0f) yield return new WaitForSeconds(delay);
        yield return bossAttack.PlayMotion(false, sprayTime);
        introMotionPlaying = false;
    }

    // 머리와 꼬리가 구멍으로 들어감
    private IEnumerator RetractBoth(BossHole bossHole, BossHole tailHole)
    {
        tail.SetExposed(false);
        Play(retractSfx, retractClip);
        if (effects != null) effects.Play(retractTime, bodyScale, bossHole, tailHole);
        yield return Move(bossHole, tailHole, 1f, 0f, retractTime);
        boss.gameObject.SetActive(false);
        tail.gameObject.SetActive(false);
    }

    // 오물이 쏟아져 나오는 구멍의 z: 보스와 같은 쪽 벽에서, 오물 구역(반대쪽 절반)에 있는 구멍. 없으면 구역의 한가운데
    private float SludgeOriginZ(BossHole bossHole)
    {
        Vector2 c = Room.center;
        bool bossFar = bossHole.transform.position.z >= c.y;
        bool bossRight = bossHole.transform.position.x >= c.x;
        foreach (BossHole h in holes)
        {
            if (h == null || !IsSideWall(h)) continue;
            bool right = h.transform.position.x >= c.x, far = h.transform.position.z >= c.y;
            if (right == bossRight && far != bossFar) return h.transform.position.z;
        }
        return c.y + (bossFar ? -1f : 1f) * Room.height * 0.25f;
    }

    // ---- 3/4 덮기: 보스 머리가 있는 1/4 구역 (가장 가까운 옆 구멍에서 마그마가 나옴) ----
    private Rect BossQuarter(BossHole bossHole)
    {
        Rect r = Room; Vector2 c = r.center;
        bool right = bossHole.transform.position.x >= c.x, far = bossHole.transform.position.z >= c.y;
        return new Rect(right ? c.x : r.xMin, far ? c.y : r.yMin, r.width * 0.5f, r.height * 0.5f);
    }

    // 안전하게 남는 1/4 (마그마가 덮지 않는 곳)
    private Rect SafeQuarter(BossHole bossHole, bool side)
    {
        Rect r = Room; Vector2 c = r.center;
        bool right = bossHole.transform.position.x >= c.x, far = bossHole.transform.position.z >= c.y;
        // 위/아래 벽 빔: 보스와 같은 좌우, 반대쪽 앞뒤 / 좌우 벽 빔: 보스 반대쪽 좌우, 같은 앞뒤
        bool sRight = side ? !right : right;
        bool sFar = side ? far : !far;
        return new Rect(sRight ? c.x : r.xMin, sFar ? c.y : r.yMin, r.width * 0.5f, r.height * 0.5f);
    }

    // 방 전체에서 안전 1/4을 뺀 L자 모양의 테두리 점들 (경고 테두리 하나로 3/4를 감쌈)
    private Vector3[] LOutline(Rect safe)
    {
        Rect r = Room; Vector2 c = r.center;
        float y = FloorY + 0.05f;
        var corners = new Vector2[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin) };
        Vector2 sc = new Vector2(safe.center.x >= c.x ? r.xMax : r.xMin, safe.center.y >= c.y ? r.yMax : r.yMin);   // 안전 구역의 방 모서리
        var pts = new System.Collections.Generic.List<Vector3>();
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = corners[i];
            if ((p - sc).sqrMagnitude > 1e-4f) { pts.Add(new Vector3(p.x, y, p.y)); continue; }
            Vector2 prev = corners[(i + 3) % 4], next = corners[(i + 1) % 4];
            Vector2 a = Mathf.Approximately(prev.x, p.x) ? new Vector2(p.x, c.y) : new Vector2(c.x, p.y);   // 이전 변 위의 꺾이는 점
            Vector2 b = Mathf.Approximately(next.x, p.x) ? new Vector2(p.x, c.y) : new Vector2(c.x, p.y);   // 다음 변 위의 꺾이는 점
            pts.Add(new Vector3(a.x, y, a.y));
            pts.Add(new Vector3(c.x, y, c.y));
            pts.Add(new Vector3(b.x, y, b.y));
        }
        return pts.ToArray();
    }

    // 1/4 구역의 마그마는 절반 구역 쪽으로 조금 더 넓혀 겹침 (가운데 물결선과 사이에 틈이 안 생기게)
    private Rect QuarterMeshRect(Rect q, bool side, bool bossRight, bool bossFar)
    {
        float ov = quarterOverlap + (sludgeZone != null ? sludgeZone.EdgeWobble : 0f);
        if (!side)   // 위/아래 벽 빔: 절반 구역은 좌우 반대편 → 가로(x)로 넓힘
            return bossRight ? Rect.MinMaxRect(q.xMin - ov, q.yMin, q.xMax, q.yMax) : Rect.MinMaxRect(q.xMin, q.yMin, q.xMax + ov, q.yMax);
        return bossFar ? Rect.MinMaxRect(q.xMin, q.yMin - ov, q.xMax, q.yMax) : Rect.MinMaxRect(q.xMin, q.yMin, q.xMax, q.yMax + ov);
    }

    private static Rect Expand(Rect r, float m) => Rect.MinMaxRect(r.xMin - m, r.yMin - m, r.xMax + m, r.yMax + m);

    // 위/아래 벽 빔일 때: 1/4 마그마가 나오는 옆벽 구멍의 z (보스 머리와 같은 좌우 벽에서 가장 가까운 구멍). 없으면 1/4 구역 가운데
    private float QuarterOriginZ(BossHole bossHole, Rect quarter)
    {
        Vector2 c = Room.center; Vector3 bp = bossHole.transform.position;
        bool bossRight = bp.x >= c.x;
        BossHole best = null; float bd = float.MaxValue;
        foreach (BossHole h in holes)
        {
            if (h == null || !IsSideWall(h) || (h.transform.position.x >= c.x) != bossRight) continue;
            float d = (h.transform.position - bp).sqrMagnitude;
            if (d < bd) { bd = d; best = h; }
        }
        return best != null ? best.transform.position.z : quarter.center.y;
    }

    // 좌우 벽 빔일 때: 1/4 마그마가 나오는 위/아래 벽 구멍의 x (보스 머리와 같은 앞뒤 벽에서 가장 가까운 구멍). 없으면 1/4 구역 가운데
    private float QuarterOriginX(BossHole bossHole, Rect quarter)
    {
        Vector2 c = Room.center; Vector3 bp = bossHole.transform.position;
        bool bossFar = bp.z >= c.y;
        BossHole best = null; float bd = float.MaxValue;
        foreach (BossHole h in holes)
        {
            if (h == null || IsSideWall(h) || (h.transform.position.z >= c.y) != bossFar) continue;
            float d = (h.transform.position - bp).sqrMagnitude;
            if (d < bd) { bd = d; best = h; }
        }
        return best != null ? best.transform.position.x : quarter.center.x;
    }

    // 보스 머리가 나온 반대쪽 절반 (방 가운데 가로선 기준. 바닥 좌표 x, z)
    private Rect SludgeRect(BossHole bossHole)
    {
        Rect r = Room;
        bool bossFar = bossHole.transform.position.z >= r.center.y;
        float zMin = bossFar ? r.yMin : r.center.y;
        return new Rect(r.xMin, zMin, r.width, r.height * 0.5f);
    }

    // 위/아래 벽 빔: 보스가 있는 좌우 반대쪽 절반 (방 가운데 세로선 기준)
    private Rect SludgeRectVertical(BossHole bossHole)
    {
        Rect r = Room;
        bool bossRight = bossHole.transform.position.x >= r.center.x;
        float xMin = bossRight ? r.xMin : r.center.x;
        return new Rect(xMin, r.yMin, r.width * 0.5f, r.height);
    }

    // 오물이 쏟아져 나오는 구멍의 x: 보스와 같은 벽(위/아래)에서, 오물 구역 쪽에 있는 구멍. 없으면 구역 가운데
    private float SludgeOriginX(BossHole bossHole)
    {
        Vector2 c = Room.center;
        bool bossFar = bossHole.transform.position.z >= c.y;
        bool bossRight = bossHole.transform.position.x >= c.x;
        foreach (BossHole h in holes)
        {
            if (h == null || IsSideWall(h)) continue;
            bool far = h.transform.position.z >= c.y, right = h.transform.position.x >= c.x;
            if (far == bossFar && right != bossRight) return h.transform.position.x;
        }
        return c.x + (bossRight ? -1f : 1f) * Room.width * 0.25f;
    }

    // 등장 컷씬 구멍: introHoleSide 쪽 옆벽(좌/우)에서 위/아래 쪽에 있는 구멍
    private BossHole FindIntroHole()
    {
        if (holes == null) return null;
        Vector2 c = Room.center;
        BossHole best = null; float bestScore = float.MinValue;
        foreach (BossHole h in holes)
        {
            if (h == null || !IsSideWall(h)) continue;
            Vector3 p = h.transform.position;
            if ((p.x >= c.x) != (introHoleSide.x >= 0)) continue;
            float score = (p.z - c.y) * (introHoleSide.y >= 0 ? 1f : -1f);   // 위쪽이면 z가 클수록
            if (score > bestScore) { bestScore = score; best = h; }
        }
        return best;
    }

    // 머리 그림 아래 바닥 지점 (카메라가 비출 곳)
    private Vector3 HeadFocus()
    {
        if (bossSr == null) return boss != null ? boss.position : transform.position;
        return Gut3D.OnPlaneUnder(bossSr.bounds.center, BodyY);
    }

    private BossHole PickHole(System.Predicate<BossHole> allowed, BossHole avoid)
    {
        var pool = new List<BossHole>();
        foreach (BossHole h in holes)
            if (h != null && allowed(h)) pool.Add(h);
        if (pool.Count == 0) return null;
        if (pool.Count > 1 && avoid != null) pool.Remove(avoid);
        return pool[Random.Range(0, pool.Count)];
    }

    // ---------------- 구멍 위치 규칙 (바닥 좌표: Direction.y = z 방향) ----------------
    private static bool SamePlace(BossHole a, BossHole b)
    {
        return Vector2.Distance(Gut3D.G(a.transform.position), Gut3D.G(b.transform.position)) < 0.5f;
    }

    private static bool IsSideWall(BossHole h) { return Mathf.Abs(h.Direction.x) > Mathf.Abs(h.Direction.y); }
    private static bool IsLeftWall(BossHole h) { return IsSideWall(h) && h.Direction.x > 0f; }
    private static bool IsRightWall(BossHole h) { return IsSideWall(h) && h.Direction.x < 0f; }
    private static bool IsTopWall(BossHole h) { return !IsSideWall(h) && h.Direction.y < 0f; }     // 안쪽(화면 위) 벽
    private static bool IsBottomWall(BossHole h) { return !IsSideWall(h) && h.Direction.y > 0f; }  // 카메라 쪽(화면 아래) 벽

    private const float SameLine = 0.5f;

    private bool TailAllowed(BossHole bossH, BossHole tailH)
    {
        Vector2 c = Room.center;
        Vector2 bp = Gut3D.G(bossH.transform.position) - c;
        Vector2 tp = Gut3D.G(tailH.transform.position) - c;
        bool sameColumn = Mathf.Abs(bp.x - tp.x) < SameLine;
        bool sameRow = Mathf.Abs(bp.y - tp.y) < SameLine;

        if (IsTopWall(bossH)) { if (IsBottomWall(tailH) && sameColumn) return false; }
        else if (IsBottomWall(bossH)) { if (IsTopWall(tailH) && sameColumn) return false; }
        if (IsTopWall(bossH) || IsBottomWall(bossH))
        {
            if (bp.x < 0f && IsLeftWall(tailH)) return false;
            if (bp.x > 0f && IsRightWall(tailH)) return false;
        }
        if (blockTailOnBossSide && IsSideWall(bossH) && (IsTopWall(tailH) || IsBottomWall(tailH)) && bp.y * tp.y > 0f) return false;
        if (IsLeftWall(bossH) && IsRightWall(tailH) && sameRow) return false;
        if (IsRightWall(bossH) && IsLeftWall(tailH) && sameRow) return false;
        return true;
    }

    // 몸을 숨은 위치에 놓고 켬
    private void PrepareBody(Transform body, BossHole hole, float yOffset)
    {
        for (Transform t = body.parent; t != null && t != transform; t = t.parent) t.gameObject.SetActive(true);
        body.gameObject.SetActive(true);
        SetPose(body, hole, 0f, yOffset);
    }

    // e: 0 = 숨음, 1 = 완전히 나옴
    private void SetPose(Transform body, BossHole hole, float e, float yOffset)
    {
        float s = bodyScale;
        float off = (Mathf.Lerp(retractedOffset, extendedOffset, e) + ((body == boss) ? bossSideOffset : tailSideOffset)) * s;
        Vector2 move = hole.Direction * off;
        move.y *= ZStretch;                                    // 앞뒤(z)로 움직이면 화면에서 짧게 보이므로 보정
        Vector2 p = hole.AnchorPosition + move;

        body.rotation = Quaternion.identity;                   // 루트는 바닥에 똑바로 (콜라이더용)
        body.localScale = Vector3.one * s;
        body.position = Gut3D.W(p, BodyY);

        // 그림: 카메라를 향해 기울이고, 위/아래 벽이면 그림 면 안에서 90도 돌림. 높이 보정도 그림 면 기준
        SpriteRenderer sr = body == boss ? bossSr : (tail != null ? tail.Body : null);
        if (sr == null) return;
        Quaternion planeRot = Quaternion.Euler(visualTilt, 0f, 0f) * Quaternion.Euler(0f, 0f, hole.BodyRotation);
        if (sr.transform == body)
        {
            body.rotation = planeRot;
            body.position += planeRot * new Vector3(0f, yOffset * s, 0f);
        }
        else
        {
            sr.transform.rotation = planeRot;
            Vector3 baseLocal = body == boss ? bossVisualBase : tailVisualBase;
            sr.transform.localPosition = baseLocal + planeRot * new Vector3(0f, yOffset, 0f);
        }
        LiftAboveFloor(sr);
        if (body == boss) FitHeadCollider(hole);
    }

    // 그림의 가장 낮은 곳이 바닥보다 아래면, 카메라 쪽으로 당겨서 띄움.
    // 카메라 시선 방향으로만 움직이므로 화면에서 보이는 위치와 크기는 그대로이고, 바닥에 묻히지만 않게 됨
    private void LiftAboveFloor(SpriteRenderer sr)
    {
        if (!keepAboveFloor || sr == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        float need = FloorY + floorClearance - sr.bounds.min.y;
        if (need <= 0f) return;
        Vector3 toCam = -cam.transform.forward;
        if (toCam.y < 0.1f) return;
        sr.transform.position += toCam * (need / toCam.y);
    }

    private IEnumerator Move(BossHole bossHole, BossHole tailHole, float from, float to, float time)
    {
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float e = Mathf.SmoothStep(from, to, t / time);
            SetPose(boss, bossHole, e, bossYOffset);
            if (tailHole != null) SetPose(tail.transform, tailHole, e, tailYOffset);   // 3페이즈: 머리만
            yield return null;
        }
        SetPose(boss, bossHole, to, bossYOffset);
        if (tailHole != null) SetPose(tail.transform, tailHole, to, tailYOffset);
    }

    // ---------------- 죽음 ----------------
    private void OnGemsChanged(int remaining, int total)
    {
        if (InPhase2 || dying || total <= 0) return;
        if (remaining <= 0) return;
        if (remaining <= total * phase2Ratio) EnterPhase2();
    }

    private void EnterPhase2()
    {
        InPhase2 = true;
        if (bossAttack != null) bossAttack.SetPhase2(true);
        if (bugSpawner != null) bugSpawner.SetPhase2(true);
        Play(phase2Sfx, phase2Clip);
        Debug.Log("[IntestineBossDirector] 2페이즈 진입", this);

        // 어지러움: 하던 반복(공격/마그마)을 끊고 → 어지러워했다가 정신 차림 → 들어가서 반복을 이어감
        if (CanDizzy() && !InPhase3)
        {
            if (loop != null) { StopCoroutine(loop); loop = null; }
            HideSludgeZones();
            loop = StartCoroutine(Phase2DizzyRoutine(curBossHole, curTailHole));
        }
    }

    // 머리가 완전히 나와 있을 때만 (보석은 머리/꼬리가 나와 있을 때만 깨지므로 페이즈가 바뀌는 순간엔 보통 나와 있음)
    private bool CanDizzy() =>
        dizzyOnPhaseChange && !dying && bossAttack != null && bossAttack.HasDizzy &&
        boss != null && boss.gameObject.activeInHierarchy && curBossHole != null;

    // 어지러워하는 동안은 꼬리 보석과 (3페이즈) 머리가 맞아도 피해를 받지 않음 (공은 튕겨 나감)
    private IEnumerator DizzyRoutine()
    {
        SetDizzyLock(true);
        yield return bossAttack.Dizzy(dizzyTime);
        SetDizzyLock(false);
    }

    private void SetDizzyLock(bool on)
    {
        dizzyLocked = on;
        if (tail != null) tail.SetLocked(on);
        if (headHealth != null) headHealth.Invulnerable = on;
    }
    private bool dizzyLocked;
    private EnemyHealth headHealth;   // 3페이즈 머리 (공에 맞는 것. 루트와 체력 공유)

    private void HideSludgeZones()
    {
        if (sludgeZone != null) sludgeZone.HideNow();
        if (sludgeZone2 != null) sludgeZone2.HideNow();
    }

    private IEnumerator Phase2DizzyRoutine(BossHole bossHole, BossHole tailHole)
    {
        yield return DizzyRoutine();
        yield return new WaitForSeconds(holdAfterDizzy);
        if (dying) yield break;
        yield return RetractBoth(bossHole, tailHole);
        yield return new WaitForSeconds(hiddenTime);
        loop = StartCoroutine(Loop(true));   // 처음 대기 없이 다음 등장부터 이어감
    }

    // 꼬리 보석을 전부 부숨 → 3페이즈 (죽음은 3페이즈 머리 체력이 0이 될 때)
    private void OnAllGemsBroken()
    {
        if (dying || InPhase3) return;
        EnterPhase3();
    }

    // ---------------- 3페이즈 ----------------
    private void EnterPhase3()
    {
        InPhase3 = true;
        if (loop != null) { StopCoroutine(loop); loop = null; }
        StopAllCoroutines();   // 진행 중이던 마그마 경고/퍼짐도 끊음
        if (dizzyLocked) SetDizzyLock(false);   // 혹시 어지러움 도중에 끊겼으면 무적을 풂
        if (sludgeZone != null) sludgeZone.HideNow();
        if (sludgeZone2 != null) sludgeZone2.HideNow();
        if (bossAttack != null) { bossAttack.enabled = false; bossAttack.enabled = true; }   // 쏘던 빔을 끊음 (OnDisable이 숨김)

        // 체력: 루트 EnemyHealth(심장보스 체력바가 보는 것)를 3페이즈 체력으로 채움
        health.MultiplyMaxHealth(phase3Health / (float)health.MaxHealth);

        // 머리가 공에 맞으면 피해: 머리에 EnemyHealth를 붙이고 루트와 체력을 공유 (Ball은 맞은 Rigidbody의 EnemyHealth를 때림)
        IntestineHeadFlash flash = boss.GetComponent<IntestineHeadFlash>();
        if (flash != null) Destroy(flash);   // IBallHitReceiver가 남아 있으면 Ball이 피해 대신 반짝임만 줌
        Transform hitT = boss;
        foreach (Collider c in boss.GetComponentsInChildren<Collider>(true))
            if (!c.isTrigger) { hitT = c.attachedRigidbody != null ? c.attachedRigidbody.transform : c.transform; break; }
        EnemyHealth head = hitT.GetComponent<EnemyHealth>();
        if (head == null) head = hitT.gameObject.AddComponent<EnemyHealth>();
        head.JoinMaster(health);
        headHealth = head;

        Debug.Log("[IntestineBossDirector] 3페이즈 진입", this);
        loop = StartCoroutine(Phase3Loop(true));
    }

    private IEnumerator Phase3Loop(bool intro)
    {
        if (intro)
        {
            // 머리가 어지러워했다가 정신을 차림
            if (CanDizzy()) yield return DizzyRoutine();

            // 머리와 꼬리가 들어가고, 화면이 크게 흔들리며 3페이즈 시작. 꼬리는 다시 안 나옴
            tail.SetExposed(false);
            Play(retractSfx, retractClip);
            if (effects != null) effects.Play(retractTime, bodyScale, lastBossHole, lastTailHole);
            if (lastBossHole != null) yield return Move(lastBossHole, lastTailHole, 1f, 0f, retractTime);
            boss.gameObject.SetActive(false);
            tail.gameObject.SetActive(false);
            curTailHole = null;
            Play(phase3Sfx, phase2Clip);
            CameraFollowing.Shake(0.6f);
            yield return new WaitForSeconds(phase3HiddenTime);
        }

        while (!dying)
        {
            if (holes == null || holes.Length < 2 || boss == null) yield break;
            BossHole bh = PickHole(h => true, lastBossHole);
            lastBossHole = bh;
            PrepareBody(boss, bh, bossYOffset);
            bossSr.sortingOrder = bh.BodyOrder + bossOrderBoost;
            bossSr.maskInteraction = bossCut != null ? SpriteMaskInteraction.VisibleOutsideMask : SpriteMaskInteraction.None;
            curBossHole = bh;
            if (bossAttack != null) bossAttack.LockFacing(bh.FacingRight, bh.BodyRotation);

            Play(emergeSfx, emergeClip);
            if (effects != null) effects.Play(emergeTime, bodyScale, bh);
            yield return Move(bh, null, 0f, 1f, emergeTime);

            // 패턴: 여러 구멍에서 용암 장판 + 화면이 흔들리며 방 여기저기에 잔해 (그동안 머리를 때릴 수 있음)
            StartLavaWave(bh);
            Coroutine motions = phase3Motions && bossAttack != null ? StartCoroutine(Phase3Motions(phase3HoldTime)) : null;
            yield return DebrisRain(phase3HoldTime);
            if (motions != null) StopCoroutine(motions);
            if (bossAttack != null) bossAttack.EndMotion();   // 혹시 모션 도중이면 대기 그림으로 돌려놓고 들어감

            Play(retractSfx, retractClip);
            if (effects != null) effects.Play(retractTime, bodyScale, bh);
            yield return Move(bh, null, 1f, 0f, retractTime);
            boss.gameObject.SetActive(false);
            yield return new WaitForSeconds(phase3HiddenTime);
        }
    }

    // 머리가 나와 있는 time초 동안: 잠깐 쉬고 → 빔 또는 부채꼴 모션 (그림만) → 반복. 들어갈 때까지 끝낼 수 있는 모션만 함
    private IEnumerator Phase3Motions(float time)
    {
        float end = Time.time + time;
        while (!dying)
        {
            yield return new WaitForSeconds(Random.Range(phase3MotionDelay.x, Mathf.Max(phase3MotionDelay.x, phase3MotionDelay.y)));
            bool fan = bossAttack.HasFanMotion && (!bossAttack.HasBeamMotion || Random.value < phase3FanMotionChance);
            if (!fan && !bossAttack.HasBeamMotion) yield break;
            if (Time.time + bossAttack.MotionDuration(fan) > end) yield break;   // 들어가기 전에 못 끝내면 하지 않음
            yield return bossAttack.PlayMotion(fan);
        }
    }

    // 머리가 나온 구멍을 뺀 구멍 중 phase3LavaCount개에서 용암이 쏟아짐
    private void StartLavaWave(BossHole headHole)
    {
        if (sludgeZone == null) return;
        var pool = new List<BossHole>();
        foreach (BossHole h in holes)
            if (h != null && h != headHole && !SamePlace(h, headHole)) pool.Add(h);
        int n = Mathf.Min(phase3LavaCount, pool.Count);
        for (int i = 0; i < n; i++)
        {
            if (lavaZones.Count <= i)
            {
                IntestineSludgeZone z = gameObject.AddComponent<IntestineSludgeZone>();
                z.CopySettingsFrom(sludgeZone);
                lavaZones.Add(z);
            }
            int k = Random.Range(0, pool.Count);
            StartCoroutine(LavaFromHole(lavaZones[i], pool[k]));
            pool.RemoveAt(k);
        }
    }

    // 구멍에서 반대편 벽까지 폭 phase3LavaWidth의 띠 장판: 경고 → 구멍에서 쏟아져 퍼짐 → 잠시 남음 → 사라짐 (1, 2페이즈 마그마와 같은 것)
    private IEnumerator LavaFromHole(IntestineSludgeZone z, BossHole h)
    {
        Rect r = Room;
        Vector2 p = Gut3D.G(h.transform.position), d = h.Direction;
        bool side = IsSideWall(h);
        float w = phase3LavaWidth * 0.5f;
        Rect a = side
            ? Rect.MinMaxRect(r.xMin, p.y - w, r.xMax, p.y + w)    // 좌우 벽 구멍: 방을 가로질러
            : Rect.MinMaxRect(p.x - w, r.yMin, p.x + w, r.yMax);   // 위아래 벽 구멍: 방을 세로질러
        a = Rect.MinMaxRect(Mathf.Max(a.xMin, r.xMin), Mathf.Max(a.yMin, r.yMin), Mathf.Min(a.xMax, r.xMax), Mathf.Min(a.yMax, r.yMax));

        z.SurfaceY = FloorY + 0.03f;
        yield return z.Warn(a, h.SortingLayerId, false, !side);
        if (dying) yield break;
        yield return z.Activate(side ? d.x < 0f : d.y < 0f, side ? p.y : p.x);   // 오른쪽 벽 / 안쪽(위) 벽에서 나옴
        yield return new WaitForSeconds(phase3LavaStay);
        yield return z.Deactivate();
    }

    // time초 동안 화면이 계속 흔들리고, phase3DebrisInterval마다 방 여기저기에 잔해가 떨어짐
    private IEnumerator DebrisRain(float time)
    {
        float next = 0f;
        for (float t = 0f; t < time && !dying; t += Time.deltaTime)
        {
            CameraFollowing.Shake(phase3Rumble * Time.deltaTime);
            if (t >= next)
            {
                next += Mathf.Max(0.1f, phase3DebrisInterval);
                for (int i = 0; i < phase3DebrisPerWave; i++) DropDebris();
            }
            yield return null;
        }
    }

    // 방 안 아무 데나 (벽/다른 잔해와 겹치면 다시 고름. RoomController.TryDropDebris와 같은 방식)
    private void DropDebris()
    {
        Rect r = Room;
        float m = phase3DebrisSize * 0.6f;
        int wallMask = LayerMask.GetMask("Wall");
        for (int i = 0; i < 6; i++)
        {
            Vector3 ground = Gut3D.W(new Vector2(Random.Range(r.xMin + m, r.xMax - m), Random.Range(r.yMin + m, r.yMax - m)), FloorY);
            if (Physics.CheckSphere(ground + Vector3.up * 0.5f, phase3DebrisSize * 0.5f, wallMask)) continue;
            FallingDebris.Spawn(ground, phase3DebrisSize, phase3DebrisWarn, phase3DebrisStay, phase3DebrisDamage);
            return;
        }
    }

    // 연출용 잔해 (피해 없음): center에서 inner~outer 거리, 방 안 아무 데나. 방 밖/벽/다른 잔해와 겹치면 다시 고름
    private void DropDebrisAround(Vector3 center, float inner, float outer, float warn, float stay)
    {
        Rect r = Room;
        float m = phase3DebrisSize * 0.6f;
        int wallMask = LayerMask.GetMask("Wall");
        for (int i = 0; i < 10; i++)
        {
            Vector2 p = Gut3D.G(center) + Random.insideUnitCircle.normalized * Random.Range(inner, outer);
            if (p.x < r.xMin + m || p.x > r.xMax - m || p.y < r.yMin + m || p.y > r.yMax - m) continue;
            Vector3 ground = Gut3D.W(p, FloorY);
            if (Physics.CheckSphere(ground + Vector3.up * 0.5f, phase3DebrisSize * 0.5f, wallMask)) continue;
            FallingDebris.Spawn(ground, phase3DebrisSize, warn, stay, 0);
            return;
        }
    }

    // 등장 컷씬 포효: 포효 소리와 함께 천장이 흔들려 머리 주위로 잔해가 떨어짐
    private IEnumerator IntroDebris(float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        Vector3 head = Gut3D.OnPlaneUnder(bossSr.bounds.center, FloorY);   // 화면에서 머리가 보이는 자리 바로 아래 바닥
        for (int i = 0; i < introDebrisCount && !dying; i++)
        {
            DropDebrisAround(head, introDebrisRange.x, introDebrisRange.y, introDebrisWarn, introDebrisStay);
            yield return new WaitForSeconds(introDebrisTime / introDebrisCount);
        }
    }

    public void BeginDeath()
    {
        if (dying && deathStarted) return;
        dying = true;
        if (sludgeZone != null) sludgeZone.HideNow();
        if (sludgeZone2 != null) sludgeZone2.HideNow();
        foreach (IntestineSludgeZone z in lavaZones) z.HideNow();
        deathStarted = true;
        if (loop != null) { StopCoroutine(loop); loop = null; }
        StopAllCoroutines();
        StartCoroutine(DeathRoutine());
    }

    private bool deathStarted;

    // 죽음: 카메라가 보스를 비추며 확대 → 연출 (3페이즈: 잔해에 깔림 / 그 외: 구멍으로 들어감) → 다 끝나면 원래 크기로 플레이어에게
    private IEnumerator DeathRoutine()
    {
        if (bossAttack != null) bossAttack.enabled = false;
        BossHole fh = curBossHole != null ? curBossHole : lastBossHole;
        if (boss != null && boss.gameObject.activeInHierarchy && bossSr != null) CloseUpStart(Gut3D.OnPlaneUnder(bossSr.bounds.center, FloorY));
        else if (fh != null) CloseUpStart(fh.transform.position);
        if (crushOnDeath && InPhase3 && boss != null && bossSr != null && holes != null && holes.Length > 0)
            yield return CrushDeath();
        else
            yield return RetractDeath();
        CameraFollowing.ReleaseFocus();
        deathFocus = false;
        yield return ZoomTo(0f);
    }

    private IEnumerator RetractDeath()
    {
        if (tail != null) tail.SetExposed(false);

        Play(retractSfx, retractClip);
        float t = 0f;
        float time = Mathf.Max(0.5f, deathDuration - 0.4f);
        BossHole bh = lastBossHole, th = lastTailHole;
        if (effects != null) effects.Play(time, bodyScale * 1.2f, bh, th);
        Vector3 b0 = boss != null ? boss.position : Vector3.zero;
        Vector3 t0 = tail != null ? tail.transform.position : Vector3.zero;
        float dist = (extendedOffset - retractedOffset) * bodyScale;
        while (t < time)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            if (boss != null && boss.gameObject.activeSelf && bh != null)
                boss.position = b0 + BackStep(bh, dist * k);
            if (tail != null && tail.gameObject.activeSelf && th != null)
                tail.transform.position = t0 + BackStep(th, dist * k);
            t += Time.deltaTime;
            yield return null;
        }
        if (boss != null) boss.gameObject.SetActive(false);
        if (tail != null) tail.gameObject.SetActive(false);
        yield return new WaitForSeconds(0.4f);   // 들어간 자리를 잠깐 보여 준 뒤 카메라가 돌아감
    }

    // 3페이즈 죽음: (머리가 숨어 있으면 구멍에서 나옴) 머리가 몸부림치며 반짝이는 동안 주위로 잔해가 쏟아짐
    // → 큰 잔해가 머리 위로 떨어지고, 맞은 머리가 번쩍이며 눌리고 투명해져 사라짐 → 잔해가 가라앉을 때까지
    private IEnumerator CrushDeath()
    {
        if (!boss.gameObject.activeInHierarchy)
        {
            BossHole bh = lastBossHole != null ? lastBossHole : PickHole(h => true, null);
            lastBossHole = curBossHole = bh;
            PrepareBody(boss, bh, bossYOffset);
            bossSr.sortingOrder = bh.BodyOrder + bossOrderBoost;
            bossSr.maskInteraction = bossCut != null ? SpriteMaskInteraction.VisibleOutsideMask : SpriteMaskInteraction.None;
            foreach (Collider c in boss.GetComponentsInChildren<Collider>()) c.enabled = false;   // 숨어 있어서 사망 때 안 꺼진 콜라이더 (공이 튕기지 않게)
            Play(emergeSfx, emergeClip);
            if (effects != null) effects.Play(emergeTime, bodyScale, bh);
            yield return Move(bh, null, 0f, 1f, emergeTime);
        }

        Vector3 head = boss.position;
        Vector3 under = Gut3D.OnPlaneUnder(bossSr.bounds.center, FloorY);   // 화면에서 머리가 보이는 자리 바로 아래 바닥
        CameraFollowing.FocusOn(under);
        Play(retractSfx, retractClip);
        if (effects != null && lastBossHole != null) effects.Play(deathStruggleTime, bodyScale * 1.2f, lastBossHole);
        EnemyHitFlash flash = boss.GetComponentInChildren<EnemyHitFlash>(true);   // 3페이즈 머리의 EnemyHealth가 붙인 것

        int dropped = 0;
        float nextFlash = 0f;
        for (float t = 0f; t < deathStruggleTime; t += Time.deltaTime)
        {
            boss.position = head + Gut3D.Dir3(Random.insideUnitCircle * deathShake);
            CameraFollowing.Shake(phase3Rumble * Time.deltaTime);
            if (flash != null && t >= nextFlash) { flash.Flash(); nextFlash = t + 0.18f; }
            if (dropped < deathDebrisCount && t >= deathStruggleTime * dropped / deathDebrisCount)
            {
                dropped++;
                DropDebrisAround(under, 0f, deathDebrisRadius, deathDebrisWarn, deathDebrisStay);
            }
            yield return null;
        }

        // 큰 잔해: 화면에서 머리와 같은 자리에 보이되, 머리 그림보다 카메라 쪽에 떨어지게 함.
        // 머리는 2D 그림(깊이를 안 씀)이라 바닥(그림 뒤)에 떨어진 3D 바위는 거리 순서상 그림 밑에 그려지기 때문
        Bounds hb = bossSr.bounds;
        Vector3 hit = Gut3D.OnPlaneUnder(hb.center, hb.max.y + deathFinalDebrisSize * 0.5f);
        // ponytail: 0.1초 = FallingDebris의 낙하 시간(FallTime), 0.5초 = 가라앉는 시간(SinkTime). 바꾸면 같이 바꾸기
        FallingDebris.Spawn(hit, deathFinalDebrisSize, deathDebrisWarn, deathDebrisStay, 0).DrawAbove(bossSr);
        for (float t = 0f; t < deathDebrisWarn + 0.1f; t += Time.deltaTime)
        {
            boss.position = head + Gut3D.Dir3(Random.insideUnitCircle * deathShake);
            yield return null;
        }
        boss.position = head;

        // 맞음: 하얗게 번쩍 + 위아래로 납작하게 눌리며 투명해져 사라짐
        CameraFollowing.Shake(0.8f);
        if (flash != null) flash.Flash();
        Transform v = bossSr.transform;
        Vector3 s0 = v.localScale;
        Color c0 = bossSr.color;
        for (float t = 0f; t < deathFadeTime; t += Time.deltaTime)
        {
            float k = t / deathFadeTime;
            float e = 1f - (1f - k) * (1f - k) * (1f - k);   // 처음에 확 눌리고 천천히
            v.localScale = new Vector3(s0.x * (1f + 0.25f * e), s0.y * (1f - 0.4f * e), s0.z);
            bossSr.color = new Color(c0.r, c0.g, c0.b, c0.a * (1f - k));
            yield return null;
        }
        boss.gameObject.SetActive(false);
        v.localScale = s0;
        bossSr.color = c0;
        yield return new WaitForSeconds(Mathf.Max(0f, deathDebrisStay + 0.5f - deathFadeTime));   // 잔해가 가라앉을 때까지
    }

    // ---- 죽는 연출 카메라: 보스를 비추며 확대(클로즈업) ↔ 원래 크기로 ----
    private Camera deathCam;
    private float deathCamBase;   // 원래 시야각 (직교 카메라면 Size)
    private float zoomK;          // 0 = 원래, 1 = 다 확대
    private bool deathFocus;

    private void CloseUpStart(Vector3 at)
    {
        CameraFollowing.FocusOn(at);
        deathFocus = true;
        deathCam = Camera.main;
        if (deathCam != null) deathCamBase = deathCam.orthographic ? deathCam.orthographicSize : deathCam.fieldOfView;
        StartCoroutine(ZoomTo(1f));
    }

    private IEnumerator ZoomTo(float target)
    {
        float from = zoomK;
        for (float t = 0f; t < deathZoomTime; t += Time.unscaledDeltaTime)
        {
            SetDeathZoom(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / deathZoomTime)));
            yield return null;
        }
        SetDeathZoom(target);
    }

    private void SetDeathZoom(float k)
    {
        zoomK = k;
        if (deathCam == null) return;
        float v = deathCamBase * (1f - deathCloseUp * k);
        if (deathCam.orthographic) deathCam.orthographicSize = v;
        else deathCam.fieldOfView = v;
    }

    // 구멍 안쪽(벽 쪽)으로 d만큼 (앞뒤 방향은 화면 보정)
    private Vector3 BackStep(BossHole h, float d)
    {
        Vector2 m = -h.Direction * d;
        m.y *= ZStretch;
        return Gut3D.Dir3(m);
    }

    // 효과음: 프로젝트 공통 방식(AudioManager)으로 재생. 목록에 이름이 없으면 예비 소리 파일을 2D로 재생
    private void Play(string sfxName, AudioClip fallback)
    {
        if (!string.IsNullOrEmpty(sfxName) && AudioManager.Inst != null)
        {
            var caster = AudioManager.Inst.GetAudioCaster();
            if (caster != null && caster.GetClip(sfxName) != null)
            {
                AudioManager.Inst.PlaySFX(sfxName, sfxPitch, sfxVolume);
                return;
            }
            if (fallback == null) Debug.LogWarning($"[IntestineBossDirector] AudioLoader 목록에 '{sfxName}' 소리가 없습니다.", this);
        }
        if (fallback == null) return;
        var go = new GameObject("BossSfx_" + fallback.name);
        var src = go.AddComponent<AudioSource>();
        src.clip = fallback; src.volume = Mathf.Clamp01(sfxVolume); src.pitch = sfxPitch; src.spatialBlend = 0f;
        src.Play();
        Destroy(go, fallback.length / Mathf.Max(0.1f, sfxPitch) + 0.1f);
    }
}
