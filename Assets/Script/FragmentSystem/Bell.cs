using DG.Tweening;
using UnityEngine;

/// <summary>
/// 종: 공이 튕기면 꼭대기 고리를 축으로 좌우로 흔들리고, 바닥에서 파동이 퍼져 주변 적에게 데미지.
/// 흔들리는 건 그림만이라 충돌 판정(바닥 콜라이더)은 그대로.
/// </summary>
public class Bell : SpecialObject
{
    [Header("파동")]
    [SerializeField] private float waveRadius = 4.5f;
    [Tooltip("파동 데미지 = 이번 콤보 × 이 값 (최소 1)")]
    [SerializeField] private float waveDamageRatio = 1f;
    [SerializeField] private Color waveColor = new(1f, 0.85f, 0.4f, 0.9f);
    [SerializeField] private float waveTime = 0.35f;

    [Header("흔들림")]
    [SerializeField] private float swingAngle = 15f;
    [SerializeField] private float swingTime = 1f;

    private Transform swingPivot;
    private Collider2D body;

    private void Awake()
    {
        body = GetComponent<Collider2D>();
        swingPivot = CreateSwingVisual();
    }

    public override void OnBallHit(BallContext ctx)
    {
        PlaySfx();
        Swing(ctx.ball != null && ctx.ball.transform.position.x < transform.position.x);
        Wave(ctx.Damage);
    }

    // 왼쪽에서 맞으면 아래쪽이 오른쪽으로 밀려남 (꼭대기 축 기준 반시계 = +각도)
    private void Swing(bool fromLeft)
    {
        if (swingPivot == null) return;
        swingPivot.DOKill(true);
        swingPivot.DOPunchRotation(new Vector3(0f, 0f, fromLeft ? swingAngle : -swingAngle), swingTime, 4, 0.6f)
            .SetLink(gameObject);
    }

    private void Wave(int combo)
    {
        Vector2 origin = body != null ? (Vector2)body.bounds.center : (Vector2)transform.position; // 종 바닥(땅)에서 퍼짐
        int damage = Mathf.Max(1, Mathf.RoundToInt(combo * waveDamageRatio));
        foreach (var enemy in FindObjectsByType<EnemyHealth>())
            if (Vector2.Distance(origin, enemy.transform.position) <= waveRadius)
                enemy.TakeDamage(damage, waveColor);
        SpawnRing(origin);
        CameraFollowing.Shake(0.3f);
    }

    // 퍼지면서 흐려지는 고리
    private void SpawnRing(Vector2 origin)
    {
        var sr = new GameObject("BellWave").AddComponent<SpriteRenderer>();
        sr.sprite = Ring;
        sr.color = waveColor;
        sr.sortingOrder = 2; // 종(3) 뒤, 바닥 위
        sr.transform.position = origin;
        sr.transform.localScale = Vector3.one * 0.5f;
        sr.transform.DOScale(waveRadius * 2f, waveTime).SetEase(Ease.OutCubic).SetLink(sr.gameObject);
        sr.DOFade(0f, waveTime).SetEase(Ease.InQuad).SetLink(sr.gameObject);
        Destroy(sr.gameObject, waveTime);
    }

    // 원래 그림을 끄고, 꼭대기(고리)를 축으로 도는 자식에 같은 그림을 다시 그림
    private Transform CreateSwingVisual()
    {
        if (!TryGetComponent(out SpriteRenderer original) || original.sprite == null) return null;
        Bounds b = original.sprite.bounds; // 종 로컬 단위
        var pivot = new GameObject("SwingPivot").transform;
        pivot.SetParent(transform, false);
        pivot.localPosition = new Vector3(b.center.x, b.max.y, 0f);

        var visual = new GameObject("Visual").AddComponent<SpriteRenderer>();
        visual.transform.SetParent(pivot, false);
        visual.transform.localPosition = -pivot.localPosition; // 그림 자리는 원래 그대로
        visual.sprite = original.sprite;
        visual.color = original.color;
        visual.sharedMaterial = original.sharedMaterial;
        visual.sortingLayerID = original.sortingLayerID;
        visual.sortingOrder = original.sortingOrder;
        visual.flipX = original.flipX;
        original.enabled = false;
        return pivot;
    }

    // 1유닛 지름 고리 (흰색이라 color로 칠함)
    private static Sprite ring;
    private static Sprite Ring
    {
        get
        {
            if (ring != null) return ring;
            const int size = 128;
            const float thickness = 6f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d) * Mathf.Clamp01(d - (r - thickness)); // 바깥 가장자리 띠만
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return ring = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
        }
    }
}
