using UnityEngine;

/// <summary>
/// 3D 씬(Y축이 위)에서 발끝 기준으로 수직으로 세운 스프라이트를, 비스듬히 보여 줄어드는 만큼 세로로 늘림 → 화면에선 2D 때와 같은 크기.
/// 카메라 쪽으로 눕히지 않고 수직으로 세워서 뒤쪽 벽에 파묻히지 않음. (3DTest Stand25D와 같은 계산, 복제본 없이 이 오브젝트를 직접 늘림)
/// 사용: 물리와 분리된 그림 오브젝트(피벗이 발끝)에 붙임. x 크기(좌우 뒤집기)는 건드리지 않음
/// </summary>
[DefaultExecutionOrder(1000)] // 다른 스크립트가 그림을 다 움직인 뒤
public class Stand3D : MonoBehaviour
{
    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        // 발끝을 보는 시선이 수직에서 기운 각도의 sin (원근이라 화면 위치마다 다름)
        float sin = Vector3.Cross((transform.position - cam.transform.position).normalized, Vector3.up).magnitude;
        Vector3 s = transform.localScale;
        s.y = 1f / Mathf.Max(sin, 0.2f); // ponytail: 바로 위에서 보면 무한히 길어지니 5배에서 멈춤
        transform.localScale = s;
    }
}
