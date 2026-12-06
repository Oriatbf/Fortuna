using System.Collections;
using UnityEngine;

// 창자 보스 머리가 공에 맞으면 하얗게 반짝임 (보스 머리 루트 'IntestineBoss'에 붙음. Director가 자동으로 붙여 줌)
// - 머리는 피해를 받지 않고 공이 벽처럼 튕기지만, 맞았다는 느낌을 주기 위해 반짝임만 보여 줌
// - 몸 그림과 같은 마스크 설정/그리는 순서를 매번 따라가서, 굴 속에 숨은 부분은 반짝여도 보이지 않음
public class IntestineHeadFlash : MonoBehaviour, IBallHitReceiver
{
    [SerializeField] private float duration = 0.12f;   // 반짝이는 시간(초). 앞쪽 절반은 완전 흰색, 뒤쪽 절반은 서서히 사라짐
    [SerializeField, Range(0f, 1f)] private float strength = 1f;   // 흰색 세기

    private SpriteRenderer source;    // 보스 머리 그림
    private SpriteRenderer overlay;   // 그 위에 겹치는 흰색 그림
    private Coroutine routine;

    [SerializeField] private string blockSfx = "EnemyBlock";

    private void Awake()
    {
        source = EnemyHitFlash.FindBodySprite(gameObject);
    }

    // 공이 머리에 튕길 때 Ball이 부름
    public void OnBallHit(Ball ball) => Flash();

    public void Flash()
    {
        if (source == null) source = EnemyHitFlash.FindBodySprite(gameObject);
        if (source == null || !isActiveAndEnabled) return;
        if (overlay == null)
        {
            GameObject go = new GameObject("HitFlash");   // EnemyHitFlash가 몸 그림으로 착각하지 않는 이름
            go.transform.SetParent(source.transform, false);
            overlay = go.AddComponent<SpriteRenderer>();
            overlay.sharedMaterial = source.sharedMaterial;
            overlay.enabled = false;
        }
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(FlashRoutine());
        AudioManager.Inst.PlaySFX(blockSfx);
    }

    private void OnDisable()
    {
        if (overlay != null) overlay.enabled = false;
        routine = null;
    }

    private IEnumerator FlashRoutine()
    {
        overlay.enabled = true;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            // 그림이 코드로 바뀌고(대기/공격 프레임), 뒤집히고, 그리는 순서와 마스크가 구멍마다 바뀌어도 따라감
            overlay.sprite = EnemyHitFlash.GetWhiteSprite(source.sprite);
            overlay.flipX = source.flipX;
            overlay.flipY = source.flipY;
            overlay.sortingLayerID = source.sortingLayerID;
            overlay.sortingOrder = source.sortingOrder + 1;
            overlay.maskInteraction = source.maskInteraction;

            float k = t / duration;
            float alpha = (k < 0.5f ? 1f : 1f - (k - 0.5f) * 2f) * strength;
            overlay.color = new Color(1f, 1f, 1f, alpha);
            yield return null;
        }
        overlay.enabled = false;
        routine = null;
    }
}
