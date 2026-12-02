using DG.Tweening;
using UnityEngine;

/// <summary>
/// 방의 마지막 적을 잡은 순간: 짧은 슬로모션 + 카메라가 그 자리를 비추며 줌 (RoomController가 부름).
/// 시간은 게임 시간으로 되돌려서, 연출 중에 설정 창을 열어 멈춰도 닫은 뒤 이어서 정상 속도로 돌아옴.
/// </summary>
public static class RoomClearEffect
{
    private const float SlowScale = 0.2f;    // 슬로모션 속도 (1 = 원래)
    private const float HoldTime = 1.1f;     // 느린 채로 있는 실제 시간
    private const float RecoverTime = 0.6f;  // 원래 속도로 돌아오는 실제 시간
    private const float Zoom = 0.75f;        // 줌 배율 (시야각/크기에 곱함. 작을수록 크게 당김)
    private const float ZoomInTime = 0.12f;
    private const float Shake = 0.35f;
    private const string TimeId = "RoomClearTime";

    public static void Play(Vector3 at)
    {
        Camera cam = Camera.main;
        if (cam == null || Time.timeScale <= 0f) return; // 이미 멈춘 상태(게임 오버 등)면 안 함

        DOTween.Kill(TimeId, true); // 연달아 불리면 이전 연출을 끝내고 처음부터
        float normal = Time.timeScale;
        SetTimeScale(SlowScale * normal);

        // 시간 복구는 게임 시간 기준: 느린 동안 HoldTime(실제)만큼 기다린 뒤 RecoverTime(실제)에 걸쳐 원래대로
        DOTween.Sequence().SetId(TimeId).SetLink(cam.gameObject)
            .AppendInterval(HoldTime * SlowScale * normal)
            .Append(DOTween.To(() => Time.timeScale, SetTimeScale, normal, RecoverTime * SlowScale * normal).SetEase(Ease.InQuad));

        // 카메라: 실제 시간으로 당겼다가 풀어 줌
        CameraFollowing.FocusOn(at);
        CameraFollowing.Shake(Shake);
        DOTween.Kill(cam, true); // 이전 줌을 끝내 원래 크기로 돌린 뒤 그 값을 기준으로
        bool persp = !cam.orthographic;
        float baseSize = persp ? cam.fieldOfView : cam.orthographicSize;
        Tween zoomIn = persp ? cam.DOFieldOfView(baseSize * Zoom, ZoomInTime) : cam.DOOrthoSize(baseSize * Zoom, ZoomInTime);
        Tween zoomOut = persp ? cam.DOFieldOfView(baseSize, RecoverTime + 0.2f) : cam.DOOrthoSize(baseSize, RecoverTime + 0.2f);
        DOTween.Sequence().SetTarget(cam).SetUpdate(true).SetLink(cam.gameObject)
            .Append(zoomIn.SetEase(Ease.OutCubic))
            .AppendInterval(HoldTime)
            .AppendCallback(CameraFollowing.ReleaseFocus)
            .Append(zoomOut.SetEase(Ease.InOutSine));
    }

    // TimeManager와 같은 방식: 물리 간격도 같이 줄여야 느린 동안 움직임이 끊겨 보이지 않음
    private static void SetTimeScale(float scale)
    {
        if (Time.timeScale <= 0f) return; // 설정 창/게임 오버로 멈춘 동안은 건드리지 않음
        Time.timeScale = scale;
        Time.fixedDeltaTime = 0.02f * scale;
    }
}
