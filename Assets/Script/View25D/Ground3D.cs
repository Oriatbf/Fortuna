using UnityEngine;

/// <summary>
/// 3D 씬(Y축이 위)의 "바닥 평면": 높이 Height에 X 90°로 눕힌 부모(Root).
/// 이 아래 자식의 localPosition (x, y) = 바닥 좌표 = 월드 (x, Height, y→z). 스프라이트는 바닥과 평행하게 눕고, local z 회전 = 바닥 위 회전.
/// 공, 충돌 이펙트, 불꽃, 공 조각처럼 2D로 계산하던 것을 이 아래에 두면 계산은 그대로 두고 바닥 위에서 움직임.
/// </summary>
public static class Ground3D
{
    public const float Height = 0.5f; // 공이 나는 높이 (벽 1.5, 플레이어 1.2보다 낮게)

    private static Transform root;

    public static Transform Root
    {
        get
        {
            if (root != null) return root; // 씬이 바뀌면 같이 사라져서 다시 만듦
            root = new GameObject("[Ground3D]").transform;
            root.SetPositionAndRotation(new Vector3(0f, Height, 0f), Quaternion.Euler(90f, 0f, 0f));
            return root;
        }
    }

    /// <summary>월드 → 바닥 좌표 (x, z)</summary>
    public static Vector2 ToGround(Vector3 world) => new(world.x, world.z);

    /// <summary>바닥 좌표 → 월드. y = 높이</summary>
    public static Vector3 ToWorld(Vector2 ground, float y) => new(ground.x, y, ground.y);

    /// <summary>화면 좌표가 가리키는 공 높이 평면 위의 점 (바닥 좌표)</summary>
    public static Vector2 ScreenToGround(Camera cam, Vector2 screen)
    {
        Ray r = cam.ScreenPointToRay(screen);
        if (r.direction.y >= -1e-4f) return ToGround(r.origin); // ponytail: 지평선 위를 가리킴. 내려다보는 카메라면 안 생김
        return ToGround(r.GetPoint((Height - r.origin.y) / r.direction.y));
    }

    /// <summary>화면에 보이는 공 높이 평면 중 가장 큰 안쪽 직사각형 (바닥 좌표). 원근이면 사다리꼴이라 좁은 쪽에 맞춤</summary>
    public static Rect ViewRect(Camera cam)
    {
        Rect px = cam.pixelRect;
        Vector2 bl = ScreenToGround(cam, new Vector2(px.xMin, px.yMin)), br = ScreenToGround(cam, new Vector2(px.xMax, px.yMin));
        Vector2 tl = ScreenToGround(cam, new Vector2(px.xMin, px.yMax)), tr = ScreenToGround(cam, new Vector2(px.xMax, px.yMax));
        return Rect.MinMaxRect(Mathf.Max(bl.x, tl.x), Mathf.Max(bl.y, br.y), Mathf.Min(br.x, tr.x), Mathf.Min(tl.y, tr.y));
    }
}
