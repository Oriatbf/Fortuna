using UnityEngine;
using UnityEngine.InputSystem;

// 2D 씬: Rigidbody2D로 XY 평면 이동. 3D 씬(Y축이 위): Rigidbody로 바닥(XZ) 이동, 스프라이트는 세워 둔 자식(Body)
// ponytail: 게임 전체가 3D로 넘어가는 동안만 둘 다 지원. 2D 씬이 없어지면 Rigidbody2D 쪽을 지우면 됨
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 8f;

    private Rigidbody2D rb;
    private Rigidbody rb3;      // 있으면 3D 씬
    private Transform body;     // 좌우로 뒤집는 대상 (2D면 자기 자신, 3D면 스프라이트가 붙은 자식)
    private Animator animator;
    private Vector2 moveInput;  // x = 좌우, y = 위아래(2D) / 앞뒤(3D의 z)
    private float scale = 1;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        rb3 = GetComponent<Rigidbody>();
        if (rb3 != null)
        {
            rb3.useGravity = false;
            rb3.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY; // 바닥(y = 0)에 붙어서 넘어지지 않게
            rb3.interpolation = RigidbodyInterpolation.Interpolate;
            body = animator.transform;
        }
        else
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;       // 중력 제거
            rb.freezeRotation = true;   // 충돌 시 회전 방지
            // 물리(FixedUpdate)는 초당 50번인데 화면은 그보다 자주 그려져서, 보간이 없으면 플레이어가 계단처럼 끊겨 보임
            // Interpolate: 물리 스텝 사이를 매 프레임 부드럽게 채워 줌 (카메라도 이 위치를 따라가서 같이 부드러워짐)
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            body = transform;
        }
        scale = Mathf.Abs(body.localScale.x);
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || InventoryManager.BlocksPlayerInput) // 인벤토리/콘솔이 열려 있으면 멈춤
        {
            moveInput = Vector2.zero;
            return;
        }

        float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
        float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
        FaceMouse();

        if(x==0 && y==0)animator.SetBool("isMove",false);
        else animator.SetBool("isMove",true);
        moveInput = new Vector2(x, y).normalized;
    }

    private Camera cam;

    // 마우스 포인터가 있는 쪽을 바라봄 (조준 방향). 이동 방향과는 상관없음
    private void FaceMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        Vector2 screen = mouse.position.ReadValue();
        float mouseX;
        if (rb3 == null) mouseX = View25D.GroundPoint(cam, screen).x;
        else
        {
            Ray ray = cam.ScreenPointToRay(screen);  // 3D: 바닥(y = 0) 위의 마우스
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float d)) return;
            mouseX = ray.GetPoint(d).x;
        }
        float dx = mouseX - transform.position.x;
        if (Mathf.Abs(dx) < 0.05f) return; // 거의 바로 위/아래면 그대로 (좌우로 떨리지 않게)
        body.localScale = new Vector3(dx < 0f ? -scale : scale, body.localScale.y, body.localScale.z); // 세로는 그대로 (3D면 Stand3D가 늘림)
    }

    private void FixedUpdate()
    {
        // fixedUnscaledDeltaTime = fixedDeltaTime / timeScale (실제 흐른 시간)
        // 시간을 느리게 해도(TimeManager.SetTimeScale) 플레이어는 원래 속도로 움직임
        Vector2 step = moveInput * (moveSpeed * InventoryManager.SpeedMultiplier) * Time.fixedUnscaledDeltaTime; // 조각이 무거우면 느려짐
        if (rb3 != null) rb3.linearVelocity = new Vector3(step.x, 0f, step.y) / Time.fixedDeltaTime; // 속도로 움직여야 벽에 막힘 (W = +Z)
        else rb.MovePosition(rb.position + step);
    }
}
