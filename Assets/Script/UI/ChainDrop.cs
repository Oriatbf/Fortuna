using DG.Tweening;
using UnityEngine;

/// <summary>
/// 사슬에 매달린 창이 위에서 떨어지다가 사슬에 걸려 출렁이며 멈추는 연출 (인벤토리, 설정, 게임 오버).
/// 게임을 멈추는 창(설정, 게임 오버)에서도 움직이게 실제 시간으로 재생.
/// </summary>
public static class ChainDrop
{
    private const float DropHeight = 1100f; // 화면(높이 1080) 위로 완전히 숨는 거리 (캔버스 단위)
    private const float DropTime = 0.5f;
    private const float Overshoot = 1.4f;   // 클수록 사슬에 걸려 아래로 더 내려갔다가 올라옴
    private const float SwingTime = 0.9f;

    /// <summary>피벗을 위쪽 가운데로 옮김 (화면 위치는 그대로). 흔들릴 때 사슬에 매달린 것처럼 위쪽을 축으로 돎</summary>
    public static void HangFromTop(RectTransform rt)
    {
        var top = new Vector2(0.5f, 1f);
        rt.anchoredPosition += Vector2.Scale(top - rt.pivot, rt.rect.size);
        rt.pivot = top;
    }

    /// <param name="rest">멈출 자리 (anchoredPosition)</param>
    /// <param name="swing">좌우로 흔들리는 각도. 피벗이 위쪽 가운데면 매달린 채 흔들림. 0이면 안 흔들림</param>
    public static void Play(RectTransform rt, Vector2 rest, float swing = 0f)
    {
        rt.DOKill(true); // 떨어지던 중에 다시 열면 이전 연출을 끝내고 처음부터
        rt.anchoredPosition = rest + Vector2.up * DropHeight;
        rt.DOAnchorPos(rest, DropTime).SetEase(Ease.OutBack, Overshoot).SetUpdate(true).SetLink(rt.gameObject);
        if (swing <= 0f) return;
        rt.localRotation = Quaternion.identity;
        rt.DOPunchRotation(new Vector3(0f, 0f, swing), SwingTime, 5, 0.6f)
            .SetDelay(DropTime * 0.7f).SetUpdate(true).SetLink(rt.gameObject);
    }
}
