using UnityEngine;

/// <summary>
/// 카메라가 기울어진 2.5D(원근/직교 모두)에서도 맞는 화면 ↔ 월드 계산. 게임 판은 그대로 z = 0 평면(2D 물리).
/// 안 기운 직교 카메라(2D 씬)에서는 예전 ScreenToWorldPoint / orthographicSize 계산과 결과가 같음.
/// </summary>
public static class View25D
{
    /// <summary>화면 좌표가 가리키는 바닥(z = 0) 위의 점</summary>
    public static Vector2 GroundPoint(Camera cam, Vector2 screen)
    {
        Ray r = cam.ScreenPointToRay(screen);
        if (r.direction.z <= 1e-4f) return r.origin; // ponytail: 지평선 위를 가리킴. 기울기 + 세로 FOV/2 < 90도면 안 생김
        return r.origin + r.direction * (-r.origin.z / r.direction.z);
    }

    /// <summary>화면에 보이는 바닥 중 가장 큰 안쪽 직사각형. 원근으로 기울이면 사다리꼴이라 좁은 쪽(아래) 폭에 맞춤</summary>
    public static Rect GroundRect(Camera cam)
    {
        Rect px = cam.pixelRect;
        Vector2 bl = GroundPoint(cam, new Vector2(px.xMin, px.yMin)), br = GroundPoint(cam, new Vector2(px.xMax, px.yMin));
        Vector2 tl = GroundPoint(cam, new Vector2(px.xMin, px.yMax)), tr = GroundPoint(cam, new Vector2(px.xMax, px.yMax));
        return Rect.MinMaxRect(Mathf.Max(bl.x, tl.x), Mathf.Max(bl.y, br.y), Mathf.Min(br.x, tr.x), Mathf.Min(tl.y, tr.y));
    }

    /// <summary>화면에 붙는 월드 UI(조각 고르기 창, 툴팁)를 놓을 깊이. 직교는 바닥 깊이(예전 그대로), 원근은 벽에 안 가리게 카메라 바로 앞</summary>
    public static float UiDepth(Camera cam) =>
        cam.orthographic ? -cam.transform.position.z / cam.transform.forward.z : cam.nearClipPlane + 1f;

    /// <summary>UiDepth 평면 위에서 화면 좌표가 가리키는 점</summary>
    public static Vector3 UiPoint(Camera cam, Vector2 screen) =>
        cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, UiDepth(cam)));

    /// <summary>UiDepth 평면에서 화면 세로 절반 = 몇 월드 단위인지. 직교면 orthographicSize</summary>
    public static float UiHalfHeight(Camera cam) =>
        cam.orthographic ? cam.orthographicSize : UiDepth(cam) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
}
