using System.Linq;
using _Project.Pooling;
using _Project.Script.Caster;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerShooter : MonoBehaviour
{

   // [SerializeField] private Projectile projectilePrefab;
    [SerializeField] private Ball ballPrefab;              // Ball 스크립트가 붙은 프리팹 (TemporaryTestSCript/Ball.prefab)
    [SerializeField] private int bounceCount = 5;          // 사라지기 전까지 튕기는 횟수
    [SerializeField] private float spawnOffset = 0.6f;     // 플레이어 중심에서 얼마나 떨어진 곳에서 발사할지

    [Header("차징 설정")]
    [SerializeField] private float maxChargeTime = 2f;     // 최대 차징 시간(초)
    [SerializeField] private float minSpeed = 10f;          // 클릭만 했을 때(차징 0초) 속도
    [SerializeField] private float maxSpeed = 80f;         // 3초 이상 눌렀을 때 속도
    [Tooltip("이만큼(0~1) 차야 발사됨. 덜 찬 상태로 떼면 발사 취소. 1이면 가득 찼을 때만")]
    [SerializeField, Range(0f, 1f)] private float minChargeToFire = 1f;
    [Tooltip("켜면 누르고 있는 동안 가득 찰 때마다 자동으로 발사하고 다시 차징")]
    [SerializeField] private bool autoFire = false;

    [Header("공격 이펙트")]
    [Tooltip("발사할 때 공이 나가는 방향에 터지는 파편(Resources/AttackShardFx, 6프레임) 재생 속도")]
    [SerializeField] private float attackFxFps = 18f;
    [Tooltip("이펙트 크기 배율 (1 = 캐릭터 그림과 같은 비율)")]
    [SerializeField] private float attackFxScale = 1.3f;
    [Tooltip("섬광 중심을 발사 지점에서 조준 방향으로 얼마나 앞에 둘지 (월드 단위)")]
    [SerializeField] private float attackFxForward = 0.5f;

    private Camera cam;
    private Sprite[] attackFx;         // 그림의 앞쪽이 왼쪽. 피벗 = 섬광 중심(원래 구슬 자리)
    private SpriteRenderer bodySprite; // 이펙트 정렬 순서를 캐릭터와 맞춤
    private Animator animator; // 쏠 때 공격 애니메이션 (PlayerTest_0의 Attack 트리거)
    private static readonly int AttackTrigger = Animator.StringToHash("Attack");
    private bool isCharging;
    private float chargeTime; // 차징한 시간. 조각이 무거우면 천천히 쌓임
    private InventoryManager inventory; // 씬에 있으면 격자판에 설치된 조각 능력을 공에 넘김

    // 현재 차징 정도 (0 ~ 1). ChargeGauge가 사용
    public float ChargeRatio => isCharging ? Mathf.Clamp01(chargeTime / maxChargeTime) : 0f;

    // 날아가는 공(분열/추가 발사 포함)이 다 사라져야 다음 발사. 그동안은 차징도 안 쌓임 (미리 장전 불가)
    public bool CanFire => Ball.Alive == 0;

    // 인벤토리 미리보기: 모양 크기 구간/튕김 계산은 공 프리팹 값으로
    public Ball BallPrefab => ballPrefab;
    public int BaseBounces => bounceCount;

    private void Awake()
    {
        cam = Camera.main;
    }

    private void Start()
    {
        // Inst는 없으면 에러 로그를 남겨서 직접 찾음 (조각 시스템이 없는 씬에서도 발사는 되게)
        inventory = FindAnyObjectByType<InventoryManager>();
        AimCursor.Create(this); // 마우스 커서 대신 차징이 차오르는 조준점
        assembly = gameObject.AddComponent<ChargeAssembly>();
        animator = GetComponentInChildren<Animator>();
        if (animator != null) bodySprite = animator.GetComponent<SpriteRenderer>();
        attackFx = Resources.LoadAll<Sprite>("AttackShardFx").OrderBy(s => s.name).ToArray(); // _0, _1, _2 순서
    }

    // 파편 이펙트를 발사 지점 바닥에 눕혀서, 그림의 앞쪽이 공이 날아가는 방향을 보게
    private void SpawnAttackFx(Vector2 dir)
    {
        bool right = dir.x >= 0f; // 오른쪽이면 좌우로 뒤집음 (180° 돌리면 위아래가 거꾸로 됨). 캐릭터 뒤집기와 같음
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + (right ? 0f : 180f);
        float s = Mathf.Abs(transform.lossyScale.x) * attackFxScale; // Attack.png와 같은 PPU라 1이면 캐릭터 그림과 같은 비율
        Transform g = Ground3D.Root;
        SpriteRenderer fx = SpriteFrameEffect.Spawn(attackFx, attackFxFps, g.TransformPoint(FirePoint(dir) + dir * attackFxForward),
            g.rotation * Quaternion.Euler(0f, 0f, angle), new Vector3(right ? -s : s, s, 1f), bodySprite);
        // 캐릭터·공(둘 다 3)과 같은 순서면 거리로 정렬돼서 서 있는 몸에 가려짐 → 한 칸 위로 고정 (휘감는 파편이 몸 앞으로 지나감)
        if (fx != null && bodySprite != null) fx.sortingOrder = bodySprite.sortingOrder + 1;
        if (fx != null) fx.transform.SetParent(transform, true); // 플레이어 자식으로: 이동하면 같이 따라감 (월드 위치/크기는 그대로)
    }

    private ChargeAssembly assembly; // 차징하는 동안 조각이 발사 지점으로 날아와 붙는 연출

    // 차징이 쌓이는 동안만 조각을 모음 (공이 날아가는 중엔 안 모음). 그만두면 모이던 조각은 다시 떨어짐
    private void UpdateAssembly(Mouse mouse)
    {
        if (!isCharging || !CanFire)
        {
            if (assembly.Active) assembly.Cancel();
            return;
        }
        Vector2 at = FirePoint(AimDir(mouse.position.ReadValue()));
        if (!assembly.Active) assembly.Begin(ballPrefab, inventory != null ? inventory.PlacedCells : null, at);
        assembly.Tick(ChargeRatio, at);
    }

    // 조준/발사 지점은 바닥 좌표 (공은 Ground3D.Root 아래에서 바닥 좌표로 움직임)
    private Vector2 AimDir(Vector2 screenPos)
    {
        Vector2 mouse = Ground3D.ScreenToGround(cam, screenPos); // 마우스가 가리키는 공 높이 평면 위의 점
        return (mouse - Ground3D.ToGround(transform.position)).normalized; // 플레이어에서 마우스 방향
    }

    // 3D에선 몸이 발끝에 서 있어서 2D 때처럼 위(+0.5)로 올리지 않음. 높이는 Ground3D.Height
    // 튜토리얼 조준 안내선(TutorialAimGuide)도 같은 자리에서 그림
    public Vector2 FirePoint(Vector2 dir) => Ground3D.ToGround(transform.position) + dir * spawnOffset;

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || cam == null) return;
        if (InventoryManager.BlocksPlayerInput)
        {
            isCharging = false; // 차징 중에 인벤토리를 열면 취소 (닫은 뒤 버튼을 떼도 발사 안 됨)
            UpdateAssembly(mouse); // 모으던 조각도 내려놓음
            return;              // 인벤토리 클릭(조각 설치)이 발사로 이어지지 않게
        }

        // 우클릭: 날아가는 공 회수 (콤보가 끊기는 대신 바로 다시 쏠 수 있음)
        if (mouse.rightButton.wasPressedThisFrame && !CanFire) Ball.RecallAll();

        // 버튼을 누르면 차징 시작
        if (mouse.leftButton.wasPressedThisFrame)
        {
            isCharging = true;
            chargeTime = 0f;
        }
        // 시간이 느려져도 차징은 원래 속도(unscaled), 조각이 무거우면 느리게
        // 공이 날아가는 동안은 0에 묶여 있다가, 공이 다 사라지면 그때부터 차오름 (누르고 있으면 이어서)
        if (isCharging) chargeTime = CanFire ? chargeTime + Time.unscaledDeltaTime * InventoryManager.SpeedMultiplier : 0f;

        // 자동 발사: 누르고 있는 동안 가득 차면 바로 발사하고 처음부터 다시 차징
        if (autoFire && isCharging && mouse.leftButton.isPressed && ChargeRatio >= 1f && CanFire)
        {
            FireCharged(mouse);
            chargeTime = 0f;
        }

        // 버튼을 떼면 누른 시간에 비례한 속도로 발사 (데미지는 콤보로 정해짐)
        if (mouse.leftButton.wasReleasedThisFrame && isCharging)
        {
            // 덜 찼거나 공이 아직 날아가는 중이면 발사하지 않고 차징만 취소
            if (ChargeRatio >= minChargeToFire && CanFire) FireCharged(mouse);
            isCharging = false;
        }

        UpdateAssembly(mouse);
    }

    // 지금 차징량에 비례한 속도로 마우스 방향 발사
    private void FireCharged(Mouse mouse)
    {
        float speed = Mathf.Lerp(minSpeed, maxSpeed, ChargeRatio);
        Shoot(mouse.position.ReadValue(), speed);
    }

    private void Shoot(Vector2 screenPos, float speed)
    {
        AudioManager.Inst.PlaySFX("Shoot");
        if (animator != null) animator.SetTrigger(AttackTrigger);

        Vector2 dir = AimDir(screenPos);
        if (dir == Vector2.zero) return;

        assembly.Clear(); // 모여 있던 조각 자리에 진짜 공이 생김
        SpawnAttackFx(dir);
        Ball ball = Instantiate(ballPrefab, Ground3D.Root); // 바닥 평면 아래 (눕혀서 바닥 좌표로 움직임)
        ball.transform.SetLocalPositionAndRotation(FirePoint(dir), Quaternion.identity);
        var ctx = new BallContext(bounceCount,ball); // 콤보 0에서 시작 (데미지 = 콤보, 최소 1)
        if (inventory != null) ctx.armed = inventory.TakeArmed(); // Shift로 장전한 조각을 이 공에 부여
        ball.Init(ctx, dir, inventory != null ? inventory.PlacedFragments : null, speed, inventory != null ? inventory.PlacedCells : null);
    }
}