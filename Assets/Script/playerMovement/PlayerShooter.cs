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

    [Header("데미지 설정")]
    [SerializeField] private int minDamage = 1;
    [SerializeField] private int maxDamage = 5;

    private Camera cam;
    private bool isCharging;
    private float chargeTime; // 차징한 시간. 조각이 무거우면 천천히 쌓임
    private InventoryManager inventory; // 씬에 있으면 격자판에 설치된 조각 능력을 공에 넘김

    // 현재 차징 정도 (0 ~ 1). ChargeGauge가 사용
    public float ChargeRatio => isCharging ? Mathf.Clamp01(chargeTime / maxChargeTime) : 0f;

    // 인벤토리 미리보기: cells칸 모양으로 쏘면 공 속도/튕김이 어떻게 되는지
    public string ShapePreview(int cells) =>
        $"공 속도 {Mathf.RoundToInt(ballPrefab.ShapeSpeedMultiplier(cells) * 100f)}% · 튕김 {ballPrefab.ShapeBounces(cells, bounceCount)}회";

    private void Awake()
    {
        cam = Camera.main;
    }

    private void Start()
    {
        // Inst는 없으면 에러 로그를 남겨서 직접 찾음 (조각 시스템이 없는 씬에서도 발사는 되게)
        inventory = FindAnyObjectByType<InventoryManager>();
        
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || cam == null) return;
        if (InventoryManager.BlocksPlayerInput)
        {
            isCharging = false; // 차징 중에 인벤토리를 열면 취소 (닫은 뒤 버튼을 떼도 발사 안 됨)
            return;              // 인벤토리 클릭(조각 설치)이 발사로 이어지지 않게
        }

        // 버튼을 누르면 차징 시작
        if (mouse.leftButton.wasPressedThisFrame)
        {
            isCharging = true;
            chargeTime = 0f;
        }
        // 시간이 느려져도 차징은 원래 속도(unscaled), 조각이 무거우면 느리게
        if (isCharging) chargeTime += Time.unscaledDeltaTime * InventoryManager.SpeedMultiplier;

        // 자동 발사: 누르고 있는 동안 가득 차면 바로 발사하고 처음부터 다시 차징
        if (autoFire && isCharging && mouse.leftButton.isPressed && ChargeRatio >= 1f)
        {
            FireCharged(mouse);
            chargeTime = 0f;
        }

        // 버튼을 떼면 누른 시간에 비례한 속도와 데미지로 발사
        if (mouse.leftButton.wasReleasedThisFrame && isCharging)
        {
            // 덜 찼으면 발사하지 않고 차징만 취소
            if (ChargeRatio >= minChargeToFire) FireCharged(mouse);
            isCharging = false;
        }
    }

    // 지금 차징량에 비례한 속도/데미지로 마우스 방향 발사
    private void FireCharged(Mouse mouse)
    {
        float speed = Mathf.Lerp(minSpeed, maxSpeed, ChargeRatio);
        int damage = Mathf.RoundToInt(Mathf.Lerp(minDamage, maxDamage, ChargeRatio));
        Shoot(mouse.position.ReadValue(), speed, damage);
    }

    private void Shoot(Vector2 screenPos, float speed, int damage)
    {
        AudioManager.Inst.PlaySFX("Shoot");
        
        // 마우스 화면 좌표 -> 월드 좌표
        Vector3 mouseWorld = cam.ScreenToWorldPoint(screenPos);
        mouseWorld.z = 0f;

        // 플레이어에서 마우스 방향
        Vector2 dir = ((Vector2)mouseWorld - (Vector2)transform.position).normalized;
        if (dir == Vector2.zero) return;

        Vector2 spawnPos = (Vector2)transform.position + dir * spawnOffset;
        Ball ball = Instantiate(ballPrefab, spawnPos, Quaternion.identity);
        var ctx = new BallContext(bounceCount,ball) { damage = damage }; // 차징 데미지를 공의 기본 데미지로
        ball.Init(ctx, dir, inventory != null ? inventory.PlacedFragments : null, speed, inventory != null ? inventory.PlacedCells : null);
    }
}