using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 8f;

    private Rigidbody2D rb;
    private Animator animator;
    private Vector2 moveInput;
    private float scale = 1;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;       // 중력 제거
        rb.freezeRotation = true;   // 충돌 시 회전 방지
        // 물리(FixedUpdate)는 초당 50번인데 화면은 그보다 자주 그려져서, 보간이 없으면 플레이어가 계단처럼 끊겨 보임
        // Interpolate: 물리 스텝 사이를 매 프레임 부드럽게 채워 줌 (카메라도 이 위치를 따라가서 같이 부드러워짐)
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        scale = transform.localScale.x;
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
        float dx = View25D.GroundPoint(cam, mouse.position.ReadValue()).x - transform.position.x;
        if (Mathf.Abs(dx) < 0.05f) return; // 거의 바로 위/아래면 그대로 (좌우로 떨리지 않게)
        transform.localScale = new Vector3(dx < 0f ? -scale : scale, scale, 1f);
    }

    private void FixedUpdate()
    {
        // fixedUnscaledDeltaTime = fixedDeltaTime / timeScale (실제 흐른 시간)
        // 시간을 느리게 해도(TimeManager.SetTimeScale) 플레이어는 원래 속도로 움직임
        rb.MovePosition(rb.position + moveInput * (moveSpeed * InventoryManager.SpeedMultiplier) * Time.fixedUnscaledDeltaTime); // 조각이 무거우면 느려짐
    }
}
