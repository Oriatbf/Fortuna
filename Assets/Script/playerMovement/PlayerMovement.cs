using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 8f;

    private Rigidbody2D rb;
    private Vector2 moveInput;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;       // 중력 제거
        rb.freezeRotation = true;   // 충돌 시 회전 방지
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
        float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);

        moveInput = new Vector2(x, y).normalized;
    }

    private void FixedUpdate()
    {
        // fixedUnscaledDeltaTime = fixedDeltaTime / timeScale (실제 흐른 시간)
        // 시간을 느리게 해도(TimeManager.SetTimeScale) 플레이어는 원래 속도로 움직임
        rb.MovePosition(rb.position + moveInput * moveSpeed * Time.fixedUnscaledDeltaTime);
    }
}
