using UnityEngine;

// 무적 보호막 (EnemyShieldCaster가 대상 적에게 자동으로 붙임. 직접 붙일 필요 없음)
// - 걸려 있는 동안 EnemyHealth.Invulnerable = true → 공, 조각 효과, 넉백 등 모든 피해를 받지 않음
// - 적 몸을 감싸는 반투명 구슬이 보이고, 끝나기 직전에 깜빡임
// - 보호막을 건 사제가 죽으면 바로 깨짐 (EnemyShieldCaster가 Break를 부름)
public class ShieldBuff : MonoBehaviour
{
    private EnemyHealth health;
    private SpriteRenderer targetSprite;
    private SpriteRenderer bubble;
    private Color color;
    private float endTime;
    private float blinkTime;
    private bool wasInvulnerable;
    private Vector3 baseScale;   // 원래부터 무적이었으면(잠든 보스 등) 끝날 때 무적을 풀지 않음

    public EnemyShieldCaster Caster { get; private set; }
    public bool Active => this != null && enabled && Time.time < endTime;

    private static Sprite cachedBubble;

    // 보호막을 걸거나, 이미 걸려 있으면 시간을 새로 고침
    public static ShieldBuff Apply(EnemyHealth target, EnemyShieldCaster caster, float duration,
                                  Color color, Sprite sprite, float sizeScale, float tilt, float blinkTime)
    {
        ShieldBuff b = target.GetComponent<ShieldBuff>();
        if (b == null)
        {
            b = target.gameObject.AddComponent<ShieldBuff>();
            b.Init(target, color, sprite, sizeScale, tilt);
        }
        b.Caster = caster;
        b.endTime = Time.time + duration;
        b.blinkTime = blinkTime;
        return b;
    }

    private void Init(EnemyHealth target, Color c, Sprite sprite, float sizeScale, float tilt)
    {
        health = target;
        color = c;
        wasInvulnerable = health.Invulnerable;
        health.Invulnerable = true;
        health.Died += OnDied;

        targetSprite = GetComponentInChildren<SpriteRenderer>();

        GameObject go = new GameObject("ShieldBubble");
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.Euler(tilt, 0f, 0f);   // 카메라 기울기와 같게
        bubble = go.AddComponent<SpriteRenderer>();
        bubble.sprite = sprite != null ? sprite : BubbleSprite();
        bubble.color = color;
        if (targetSprite != null)
        {
            bubble.sortingLayerID = targetSprite.sortingLayerID;
            bubble.sortingOrder = targetSprite.sortingOrder + 5;   // 적 그림보다 앞에
            Vector3 size = targetSprite.bounds.size;
            float want = Mathf.Max(size.x, size.y) * sizeScale;     // 몸을 감싸는 크기
            float have = Mathf.Max(bubble.sprite.bounds.size.x, bubble.sprite.bounds.size.y);
            float s = have > 0f ? want / have : 1f;
            go.transform.localScale = Vector3.one * s;
            // 부모(적 루트) 스케일을 상쇄해서 월드 크기를 정확히
            Vector3 ls = transform.lossyScale;
            if (ls.x > 0f) go.transform.localScale = Vector3.one * (s / ls.x);
        }
        baseScale = go.transform.localScale;
        FollowBody();
    }

    private void FollowBody()
    {
        if (bubble == null) return;
        bubble.transform.position = targetSprite != null ? targetSprite.bounds.center : transform.position + Vector3.up;
    }

    private void LateUpdate()
    {
        if (health == null || health.IsDead) { Remove(); return; }
        float left = endTime - Time.time;
        if (left <= 0f) { Remove(); return; }

        FollowBody();
        // 살짝 숨 쉬듯 커졌다 작아짐
        bubble.transform.localScale = baseScale * (1f + Mathf.Sin(Time.time * 6f) * 0.03f);
        // 끝나기 직전에는 깜빡임
        Color c = color;
        if (left < blinkTime) c.a *= (Mathf.Sin(Time.time * 30f) > 0f) ? 1f : 0.25f;
        else c.a *= 0.85f + 0.15f * Mathf.Sin(Time.time * 4f);
        bubble.color = c;
    }

    // 사제가 죽었을 때 등, 바로 깨뜨림
    public void Break()
    {
        if (bubble != null)
            EnemyHealth.Popup("보호막 깨짐", bubble.transform.position, new Color(1f, 0.9f, 0.5f));
        Remove();
    }

    private void Remove()
    {
        if (health != null)
        {
            health.Died -= OnDied;
            if (!wasInvulnerable) health.Invulnerable = false;
        }
        if (bubble != null) Destroy(bubble.gameObject);
        Destroy(this);
    }

    private void OnDied(EnemyHealth h) => Remove();

    private void OnDestroy()
    {
        if (bubble != null) Destroy(bubble.gameObject);
    }

    // 그림이 없을 때 쓰는 기본 구슬 (가장자리가 밝은 반투명 원)
    private static Sprite BubbleSprite()
    {
        if (cachedBubble != null) return cachedBubble;
        const int N = 128;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float r = N * 0.5f - 1f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = x - N * 0.5f + 0.5f, dy = y - N * 0.5f + 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / r;       // 0(중심) ~ 1(가장자리)
                float a = 0f;
                if (d <= 1f)
                {
                    a = Mathf.Lerp(0.12f, 0.55f, d * d * d);          // 안쪽은 옅고 가장자리로 갈수록 진함
                    a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(d - 0.95f) / 0.05f));   // 테두리
                    float hx = dx + r * 0.35f, hy = dy - r * 0.4f;     // 왼쪽 위 반사광
                    if (hx * hx / (r * r * 0.04f) + hy * hy / (r * r * 0.015f) < 1f) a = 0.9f;
                    a *= Mathf.Clamp01((1f - d) * r);                 // 바깥 경계 부드럽게
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        cachedBubble = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        return cachedBubble;
    }
}
