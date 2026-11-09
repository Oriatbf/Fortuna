using UnityEngine;

// 카메라가 목표를 부드럽게 따라다니게 하는 스크립트
public class CameraFollowing : MonoBehaviour
{
    [SerializeField] private Transform target;          // 따라갈 대상 (비워두면 플레이어를 자동으로 찾음)
    [SerializeField] private float smoothTime = 0.15f;  // 따라가는 부드러움 (작을수록 빨리 따라붙음, 0이면 즉시)
    [SerializeField] private Vector2 offset = Vector2.zero;   // 플레이어 기준으로 카메라를 얼마나 어긋나게 둘지

    private Vector3 velocity;   // SmoothDamp가 내부적으로 쓰는 값

    private void Start()
    {
        if (target == null)
        {
            PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
            if (player != null) target = player.transform;
        }
    }

    // 플레이어가 먼저 움직인 뒤에 카메라가 따라가도록 LateUpdate를 사용
    private void LateUpdate()
    {
        if (target == null) return;   // 플레이어가 없거나 사라졌으면 제자리에 멈춤

        // 카메라의 z값(깊이)은 그대로 두고 x, y만 목표 위치로 이동
        Vector3 goal = new Vector3(
            target.position.x + offset.x,
            target.position.y + offset.y,
            transform.position.z);

        // unscaledDeltaTime: 시간이 느려져도(산데비스탄) 플레이어는 원래 속도로 움직이니 카메라도 원래 속도로 따라감
        transform.position = Vector3.SmoothDamp(transform.position, goal, ref velocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
    }
}