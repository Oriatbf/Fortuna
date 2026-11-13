using DG.Tweening;
using UnityEngine;

/// <summary>
/// 공이 튕기면 HitSpecialObject 이벤트를 일으키는 오브젝트 (기둥 등. 종은 Bell).
/// 공이 튕기려면 Ball의 Wall Mask에 들어 있는 레이어(Wall)여야 함.
/// </summary>
public class SpecialObject : MonoBehaviour
{
    [Tooltip("여기에 튕기면 벽(+1) 대신 이만큼 콤보가 오름")]
    [SerializeField] private int comboGain = 2;
    [Tooltip("튕길 때 소리 (비우면 공의 튕김 소리만)")]
    [SerializeField] private string sfx = "Bounce";
    [SerializeField] private float sfxPitch = 0.5f;
    [SerializeField] private float punch = 0.15f; // 맞을 때 출렁이는 크기

    public int ComboGain => comboGain;

    // Ball이 콤보를 더한 직후 호출
    public virtual void OnBallHit(BallContext ctx)
    {
        transform.DOKill(true); // 이전 출렁임을 끝내서 크기가 원래대로 돌아온 뒤 다시
        transform.DOPunchScale(Vector3.one * punch, 0.25f, 8).SetLink(gameObject);
        PlaySfx();
    }

    protected void PlaySfx()
    {
        if (!string.IsNullOrEmpty(sfx)) AudioManager.Inst.PlaySFX(sfx, sfxPitch);
    }
}
