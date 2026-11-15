using DG.Tweening;
using UnityEngine;

/// <summary>
/// 회전판: 맞을 때마다 angleStep도씩 휙 돌아감. 다음에 맞을 땐 각도가 바뀌어 있어서 튕기는 방향이 달라짐.
/// 도는 동안은 콜라이더를 꺼서 공이 판에 끼지 않게 함 (도는 판이 방금 튕긴 공을 쓸어 담는 것 방지).
/// Wall 레이어여야 공이 튕김.
/// </summary>
public class RotatingPanel : SpecialObject
{
    [Header("회전판")]
    [Tooltip("한 번 맞을 때 도는 각도. 음수면 반시계. 45면 가로 → 대각선 → 세로 → 대각선")]
    [SerializeField] private float angleStep = -45f;
    [SerializeField] private float rotateTime = 0.2f;

    private Collider2D col;
    private float targetAngle;

    private void Awake()
    {
        col = GetComponent<Collider2D>();
        targetAngle = transform.eulerAngles.z;
    }

    // 출렁임(크기) 대신 회전. 소리는 그대로
    public override void OnBallHit(BallContext ctx)
    {
        PlaySfx();
        targetAngle += angleStep; // 연달아 맞아도 각도가 칸에 맞게 쌓임
        transform.DOKill();
        if (col != null) col.enabled = false;
        transform.DORotate(new Vector3(0f, 0f, targetAngle), rotateTime)
            .SetEase(Ease.OutBack)
            .SetLink(gameObject)
            .OnComplete(() => { if (col != null) col.enabled = true; });
    }
}
