using UnityEngine;
using UnityEngine.InputSystem;

// 카메라가 목표를 부드럽게 따라다니게 하는 스크립트 (3D 씬: Y축이 위, 바닥 XZ)
// - 플레이어 위치 기준 offset (기본 0, 60, -30) 유지
// - 데드존: 플레이어가 화면 가운데 근처에서 조금 움직일 땐 카메라가 가만히 있음
// - 마우스 미리보기: 마우스를 화면 가장자리로 가져갈수록 카메라가 그쪽으로 살짝 밀려서 조준하는 방향이 더 보임
public class CameraFollowing3D : MonoBehaviour
{
    [SerializeField] private Transform target;          // 따라갈 대상 (비워두면 플레이어를 자동으로 찾음)
    [SerializeField] private float smoothTime = 0.15f;  // 따라가는 부드러움 (작을수록 빨리 따라붙음, 0이면 즉시)
    [SerializeField] private Vector3 offset = new(0f, 60f, -10f); // 플레이어 기준 카메라 오프셋 (X, Y, Z)

    [Header("데드존")]
    [Tooltip("플레이어가 이 범위(가로, 세로 반쪽 크기) 안에서 움직이면 카메라가 따라가지 않음. 0이면 항상 따라감")]
    [SerializeField] private Vector2 deadZone = new(0.75f, 0.5f);

    [Header("마우스 방향 미리보기")]
    [Tooltip("마우스가 화면 끝에 있을 때 카메라가 그쪽으로 밀리는 최대 거리 (월드 단위). 0이면 끔")]
    [SerializeField] private float lookAheadDistance = 2.5f;

    [Header("흔들림")]
    [Tooltip("흔들림이 최대일 때 카메라가 밀리는 거리 (월드 단위)")]
    [SerializeField] private float maxShakeOffset = 0.35f;
    [Tooltip("초당 줄어드는 흔들림 양 (클수록 빨리 멈춤)")]
    [SerializeField] private float shakeDecay = 2.5f;
    [SerializeField] private float shakeFrequency = 25f;

    [Header("연출 포커스 (보스 사망 등)")]
    [Tooltip("특정 지점을 비출 때 / 다시 플레이어로 돌아올 때 카메라가 움직이는 부드러움. 클수록 천천히 이동")]
    [SerializeField] private float focusSmoothTime = 0.5f;
    [Tooltip("연출이 끝나고 플레이어에게 돌아오는 동안 이 시간은 천천히 이동하는 속도를 유지")]
    [SerializeField] private float returnTime = 0.8f;

    private Vector3 velocity;   // SmoothDamp가 내부적으로 쓰는 값
    private Vector2 focus;      // 데드존 기준점 (플레이어가 데드존을 벗어나면 끌려감)
    private Vector3 smoothPos;  // 흔들림 빼고 따라가는 위치 (흔들린 위치로 SmoothDamp하면 따라가기가 같이 흔들림)
    private float trauma;       // 0~1. 제곱해서 써서 약한 건 살짝, 센 건 확 흔들림

    private static CameraFollowing3D inst;

    private bool focusActive;      // 특정 지점을 비추는 중인지
    private Vector2 focusPoint;    // 비출 지점 (X, Z)
    private float focusHeight;     // 비출 지점의 Y 높이
    private float returnUntil;     // 이 시간까지는 천천히 플레이어에게 돌아옴 (unscaled time)

    // 카메라가 worldPos를 비추게 함 (보스 사망 연출 등). 끝나면 ReleaseFocus()로 플레이어에게 돌려보냄. 시간이 멈춰 있어도 움직임
    public static void FocusOn(Vector3 worldPos)
    {
        if (inst == null) return;
        inst.focusActive = true;
        inst.focusPoint = Ground3D.ToGround(worldPos);
        inst.focusHeight = worldPos.y;
    }

    // FocusOn으로 비추던 것을 끝내고, 카메라를 다시 플레이어에게 부드럽게 돌려보냄
    public static void ReleaseFocus()
    {
        if (inst == null || !inst.focusActive) return;
        inst.focusActive = false;
        inst.returnUntil = Time.unscaledTime + inst.returnTime;
        if (inst.target != null) inst.focus = Ground3D.ToGround(inst.target.position);
    }

    /// <summary>카메라 흔들기. amount 0~1 (벽 0.05, 적 0.25, 피격 0.5 정도). 여러 번 맞으면 더해짐</summary>
    public static void Shake(float amount)
    {
        if (inst != null) inst.trauma = Mathf.Min(1f, inst.trauma + amount);
    }

    private void Awake()
    {
        inst = this;
        smoothPos = transform.position;
    }

    private void Start()
    {
        TryFindAndSnapTarget();
    }

    private bool TryFindAndSnapTarget()
    {
        if (target == null)
        {
            PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
            if (player != null) target = player.transform;
        }

        if (target != null)
        {
            focus = Ground3D.ToGround(target.position);
            smoothPos = target.position + offset;
            transform.position = smoothPos;
            return true;
        }

        return false;
    }

    // 플레이어가 먼저 움직인 뒤에 카메라가 따라가도록 LateUpdate를 사용
    private void LateUpdate()
    {
        if (target == null && !TryFindAndSnapTarget()) return;

        Vector2 goal2D;
        float baseY;

        if (focusActive)
        {
            goal2D = focusPoint;   // 연출 중: 데드존/마우스 미리보기 없이 그 지점만 비춤
            baseY = focusHeight;
        }
        else
        {
            UpdateFocus(Ground3D.ToGround(target.position));
            goal2D = focus + LookAhead();
            baseY = target.position.y;
        }

        // 기준 위치(X, baseY, Z)에 offset (0, 60, -30)을 더해 목표 좌표 계산
        Vector3 goal = Ground3D.ToWorld(goal2D, baseY) + offset;

        float currentSmooth = (focusActive || Time.unscaledTime < returnUntil) ? focusSmoothTime : smoothTime;

        // unscaledDeltaTime: 시간이 느려져도(산데비스탄) 플레이어는 원래 속도로 움직이니 카메라도 원래 속도로 따라감
        smoothPos = Vector3.SmoothDamp(smoothPos, goal, ref velocity, currentSmooth, Mathf.Infinity, Time.unscaledDeltaTime);
        transform.position = smoothPos + ShakeOffset();
    }

    // 펄린 노이즈로 부드럽게 흔들고, trauma는 시간이 지나면 줄어듦
    private Vector3 ShakeOffset()
    {
        if (trauma <= 0f) return Vector3.zero;
        trauma = Mathf.Max(0f, trauma - shakeDecay * Time.unscaledDeltaTime);
        float t = Time.unscaledTime * shakeFrequency;
        float s = trauma * trauma * maxShakeOffset;
        return transform.right * ((Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f * s) + transform.up * ((Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * s);
    }

    // 플레이어가 기준점에서 deadZone보다 멀어진 만큼만 기준점을 끌고 감 (축마다 따로)
    private void UpdateFocus(Vector2 player)
    {
        Vector2 d = player - focus;
        if (Mathf.Abs(d.x) > deadZone.x) focus.x = player.x - Mathf.Sign(d.x) * deadZone.x;
        if (Mathf.Abs(d.y) > deadZone.y) focus.y = player.y - Mathf.Sign(d.y) * deadZone.y;
    }

    // 마우스가 화면 가운데서 얼마나 벗어났는지(-1~1)로 계산
    private Vector2 LookAhead()
    {
        Mouse mouse = Mouse.current;
        if (lookAheadDistance <= 0f || mouse == null || Screen.width == 0 || Screen.height == 0) return Vector2.zero;
        if (InventoryManager.BlocksPlayerInput) return Vector2.zero; // 인벤토리 조작 중엔 카메라(=격자판 UI)가 흔들리지 않게

        Vector2 screen = mouse.position.ReadValue();
        Vector2 fromCenter = new Vector2(screen.x / Screen.width - 0.5f, screen.y / Screen.height - 0.5f) * 2f;
        return Vector2.ClampMagnitude(fromCenter, 1f) * lookAheadDistance;
    }
}