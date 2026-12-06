using UnityEngine;

// 창자 보스(3D)가 같이 쓰는 좌표 도우미
// - 바닥 좌표: Vector2 (x, y) = 월드 (x, z)
// - 그림은 카메라를 향해 기울어져(Visual Rotation X 60) 바닥보다 떠 있으므로,
//   '화면에서 그림이 보이는 자리 바로 아래 바닥'을 구할 때 카메라 광선을 씀
public static class Gut3D
{
    public static Vector2 G(Vector3 world) => new Vector2(world.x, world.z);
    public static Vector3 W(Vector2 ground, float y) => new Vector3(ground.x, y, ground.y);
    public static Vector3 Dir3(Vector2 groundDir) => new Vector3(groundDir.x, 0f, groundDir.y);
    public static Vector2 Dir2(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

    // 화면에서 p와 같은 자리에 보이는, 높이 y 평면 위의 점 (카메라가 없으면 바로 아래)
    public static Vector3 OnPlaneUnder(Vector3 p, float y)
    {
        Camera cam = Camera.main;
        if (cam == null) return new Vector3(p.x, y, p.z);
        Vector3 sp = cam.WorldToScreenPoint(p);
        if (sp.z <= 0f) return new Vector3(p.x, y, p.z);
        Ray r = cam.ScreenPointToRay(sp);
        Plane plane = new Plane(Vector3.up, new Vector3(0f, y, 0f));
        return plane.Raycast(r, out float d) ? r.GetPoint(d) : new Vector3(p.x, y, p.z);
    }

    // 기울어진 카메라에서 바닥 앞뒤(z)로 움직이면 화면에서는 짧게 보이므로, 그림 길이만큼 움직이려면 이만큼 더 움직여야 함
    public static float ZStretch(float tiltDeg) => 1f / Mathf.Max(0.2f, Mathf.Sin(tiltDeg * Mathf.Deg2Rad));
}
