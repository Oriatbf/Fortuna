using DG.Tweening;
using UnityEngine;

/// <summary>
/// 범퍼: 맞으면 크게 출렁이며 번쩍이고, 공이 잠깐 빨라짐 (콤보는 SpecialObject.comboGain).
/// 둥근 콜라이더라 맞은 자리에 따라 튕겨 나가는 방향이 달라짐. Wall 레이어여야 공이 튕김.
/// </summary>
public class Bumper : SpecialObject
{
    [Header("범퍼")]
    [Tooltip("맞은 공 속도 배율 (boostTime초 동안 원래 속도로 줄어듦)")]
    [SerializeField] private float boost = 1.6f;
    [SerializeField] private float boostTime = 0.8f;
    [SerializeField] private Color flashColor = Color.white;

    private SpriteRenderer body;
    private Color baseColor;

    private void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        if (body != null) baseColor = body.color;
    }

    public override void OnBallHit(BallContext ctx)
    {
        base.OnBallHit(ctx); // 출렁임 + 소리
        if (ctx.ball != null) ctx.ball.Boost(boost, boostTime);
        if (body == null) return;
        body.DOKill();
        body.color = flashColor;
        body.DOColor(baseColor, 0.25f).SetLink(gameObject);
    }
}
